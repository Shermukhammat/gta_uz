using System;
using System.Collections.Generic;
using UnityEngine;

/// The brain of all NPC cars, without any scene objects, so it can be tested on its own.
/// Along the lane: Intelligent Driver Model. Across junctions: lights, right of way, room behind the junction.
/// Everything that is not traffic (player, people, wrecks) comes in as an Obstacle.
public class TrafficSim
{
    public struct Obstacle
    {
        public Vector3 pos, dir, vel;
        public float halfLength, halfWidth;
        public bool person;
        public int owner;             // index + 1 of the traffic car this is, so that it does not avoid itself
    }

    /// Somebody on or at a crosswalk. at = metres from kerb node a, way = +1 towards b, -1 towards a.
    public struct Crosser { public int crosswalk; public float at, way, speed; public bool waiting; }

    public readonly RoadNetwork net;
    public readonly RoadIndex roads;
    public readonly SignalClock lights;
    public readonly List<TrafficAgent> agents = new List<TrafficAgent>();
    public readonly List<Obstacle> obstacles = new List<Obstacle>(16);
    public readonly List<Crosser> crossers = new List<Crosser>(32);
    public readonly List<TrafficAgent> honks = new List<TrafficAgent>(8);   // filled by Step, read and cleared by the owner
    public Vector3 focus;                 // traffic likes to drive around here
    /// Set by the TrafficManager: is there a wall, a pole or a tree in this box (middle, direction, half width, half length)?
    public System.Func<Vector3, Vector3, float, float, bool> Built;
    public bool useFocus;
    public float time;

    readonly System.Random rnd;

    // Who is on which lane, rebuilt every step.
    struct Place { public int agent, next; public float front, rear, v; }
    Place[] places = new Place[256];
    int placeCount;
    readonly int[] laneHead;
    readonly List<int> usedLanes = new List<int>(64);
    readonly int[] junctionHead;
    readonly List<int> usedJunctions = new List<int>(16);
    int[] nextAtJunction = new int[64];
    int tick;

    const float Far = 1e6f;
    const float StopGap = 0.6f;           // bumper to stop line
    const float HardBrake = 7.5f;

    public TrafficSim(RoadNetwork net, SignalClock lights, int seed = 1)
    {
        this.net = net; this.lights = lights;
        roads = new RoadIndex(net);
        rnd = new System.Random(seed);
        laneHead = new int[net.lanes.Length];
        for (int i = 0; i < laneHead.Length; i++) laneHead[i] = -1;
        junctionHead = new int[net.junctions.Length];
        for (int i = 0; i < junctionHead.Length; i++) junctionHead[i] = -1;
    }

    float Rnd(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

    // ======================================================================== cars in and out
    /// Puts a new car on a lane. halfWidth and the distances are those of the car model.
    public TrafficAgent Add(int lane, float s, float halfWidth, float wheelbase, float nose, float tail, float speed = -1f)
    {
        TrafficAgent g = null;
        foreach (var x in agents) if (!x.active) { g = x; break; }
        if (g == null) { g = new TrafficAgent { index = agents.Count }; agents.Add(g); }
        g.Clear();
        g.active = true;
        g.halfWidth = halfWidth; g.wheelbase = wheelbase; g.nose = nose; g.tail = tail;
        float temper = (float)rnd.NextDouble();            // 0 calm .. 1 pushy
        bool big = g.Length > 6.5f;
        g.speedFactor = Mathf.Lerp(0.86f, 1.1f, temper) * (big ? 0.88f : 1f);
        g.headway = Mathf.Lerp(1.7f, 1.05f, temper) + (big ? 0.3f : 0f);
        g.accel = Mathf.Lerp(1.35f, 2.15f, temper) * (big ? 0.6f : 1f);
        g.brake = Mathf.Lerp(1.8f, 2.7f, temper);
        g.gap = Mathf.Lerp(2.4f, 1.6f, temper);
        g.reaction = Rnd(0.35f, 1.1f);
        g.patience = Mathf.Lerp(8f, 3f, temper) * Rnd(0.8f, 1.2f);
        g.polite = temper < 0.8f;
        g.bias = Rnd(-0.22f, 0.22f);
        g.phase = Rnd(0f, 100f);
        g.offset = g.bias;
        g.lane = lane; g.s = Mathf.Clamp(s, 0f, net.lanes[lane].length);
        g.v = speed >= 0f ? speed : Mathf.Min(roads.SafeSpeed(lane, g.s) * 0.85f, Mathf.Sqrt(3f * Mathf.Max(0f, roads.stopLine[lane] - g.s - nose - 1f)));
        g.changeCheck = Rnd(1f, 4f);
        net.lanes[lane].Sample(g.s, out g.front, out g.dir);
        g.dir.y = 0f; g.dir.Normalize();
        net.lanes[lane].Sample(g.s - wheelbase, out var rear, out _);
        g.rearY = rear.y;
        g.front += Right(g.dir) * g.offset;
        FillRoute(g, 80f);
        return g;
    }

    public void Remove(TrafficAgent g) => g.Clear();

    /// Is there room for a car whose front axle is at s? Looks at all cars and obstacles around.
    public bool IsFree(int lane, float s, float nose, float tail, float margin = 7f)
    {
        net.lanes[lane].Sample(s, out var p, out var d);
        Vector3 mid = p + d * ((nose - tail) * 0.5f);
        float half = (nose + tail) * 0.5f;
        foreach (var g in agents)
        {
            if (!g.active) continue;
            Vector3 m = g.front + g.dir * ((g.nose - g.tail) * 0.5f);
            float r = half + g.Length * 0.5f + margin + g.v * 0.8f;
            if ((m - mid).sqrMagnitude < r * r) return false;
        }
        foreach (var o in obstacles)
        {
            float r = half + o.halfLength + margin;
            if ((o.pos - mid).sqrMagnitude < r * r) return false;
        }
        return true;
    }

    static Vector3 Right(Vector3 d) => new Vector3(d.z, 0f, -d.x);

    // ======================================================================== route
    void FillRoute(TrafficAgent g, float ahead)
    {
        float d = net.lanes[g.lane].length - g.s;
        for (int i = 0; i < g.routeCount; i++) d += net.lanes[g.route[i]].length;
        while (g.routeCount < g.route.Length && (d < ahead || g.routeCount < 2))
        {
            int last = g.routeCount > 0 ? g.route[g.routeCount - 1] : g.lane;
            int n = PickNext(last, g.Length > 6.5f);
            if (n < 0) return;
            g.route[g.routeCount++] = n;
            d += net.lanes[n].length;
        }
    }

    int PickNext(int lane, bool isLong)
    {
        var next = net.lanes[lane].next;
        if (next.Length == 0) return -1;
        if (next.Length == 1) return next[0];
        float sum = 0f;
        for (int i = 0; i < next.Length; i++) sum += Weight(next[i], isLong);
        float r = (float)rnd.NextDouble() * sum;
        for (int i = 0; i < next.Length; i++) { r -= Weight(next[i], isLong); if (r <= 0f) return next[i]; }
        return next[next.Length - 1];
    }

    float Weight(int lane, bool isLong)
    {
        var l = net.lanes[lane];
        float w = !l.IsConnector ? 1f : l.turn == TurnType.Straight ? 1f : l.turn == TurnType.Right ? 0.45f : l.turn == TurnType.Left ? 0.4f : 0.02f;
        var after = l;
        if (l.next.Length > 0) after = net.lanes[l.next[0]];
        if (isLong && (l.turn != TurnType.Straight || !SuitsLong(after.id))) w *= 0.02f;   // buses stay on big streets
        if (after.next.Length == 0) return 1e-4f;                      // leads nowhere
        if (useFocus)
        {
            Vector3 to = focus - after.points[0]; to.y = 0f;
            float far = to.magnitude;
            if (far > 70f)
            {
                Vector3 d = after.points[after.points.Length - 1] - after.points[0]; d.y = 0f;
                w *= 1f + 1.6f * Mathf.Clamp01((far - 70f) / 90f) * Vector3.Dot(d.normalized, to / far) * 0.6f;
            }
        }
        return w;
    }

    /// Buses and trucks: only the outer lane of bigger streets.
    public bool SuitsLong(int lane) => net.lanes[lane].right < 0 && (net.lanes[lane].left >= 0 || net.lanes[lane].speedKmh >= 55f);

    /// Point on the route, d metres in front of the front axle (without the sideways offset).
    public void PathPoint(TrafficAgent g, float d, out Vector3 pos, out Vector3 dir)
    {
        float s = g.s + d;
        int lane = g.lane, k = 0;
        while (s > net.lanes[lane].length && k < g.routeCount) { s -= net.lanes[lane].length; lane = g.route[k++]; }
        net.lanes[lane].Sample(s, out pos, out dir);
    }

    // ======================================================================== one step
    /// every = 1 thinks for all cars in this step, 3 = a third of them (they keep their last decision in between).
    public void Step(float dt, int every = 1)
    {
        time += dt; tick++;
        int given = obstacles.Count;
        for (int i = 0; i < agents.Count; i++)                                          // cars that use the other half of the road
        {
            var g = agents[i];
            if (!g.active || g.physical || g.AtKerbLane || g.oldLane >= 0 || !(g.Detour || Mathf.Abs(g.offset) > 1.1f)) continue;
            // The whole strip it is about to use counts, up to where it will be back in its own lane.
            float more = g.Detour ? g.around - g.offset : 0f, ahead = Mathf.Max(0f, g.aroundLeft) + Mathf.Abs(g.offset + more) * 1.7f + g.nose;
            var l = net.lanes[g.lane]; float deep = (ahead + g.tail) * 0.5f;
            for (int k = 0; k < 2; k++)                                                   // in two pieces, streets bend
            {
                l.Sample(Mathf.Min(g.s - g.tail + deep * (k + 0.5f), l.length), out var c, out var d); d.y = 0f; d.Normalize();
                obstacles.Add(new Obstacle { pos = c + Right(d) * (g.offset + more * 0.5f), dir = d, vel = d * g.v, halfLength = deep * 0.5f, halfWidth = g.halfWidth + Mathf.Abs(more) * 0.5f, owner = i + 1 });
            }
        }
        FindPlaces();
        for (int i = 0; i < agents.Count; i++)
        {
            var g = agents[i];
            if (!g.active) continue;
            if (every <= 1 || (tick + i) % every == 0) Think(g, dt * Mathf.Max(1, every));
        }
        for (int i = 0; i < agents.Count; i++)
        {
            var g = agents[i];
            if (g.active && !g.physical) Move(g, dt);
        }
        obstacles.RemoveRange(given, obstacles.Count - given);
    }

    void FindPlaces()
    {
        foreach (int l in usedLanes) laneHead[l] = -1;
        usedLanes.Clear();
        foreach (int j in usedJunctions) junctionHead[j] = -1;
        usedJunctions.Clear();
        placeCount = 0;
        if (nextAtJunction.Length < agents.Count) nextAtJunction = new int[agents.Count * 2];
        for (int i = 0; i < agents.Count; i++)
        {
            var g = agents[i];
            if (!g.active) continue;
            if (g.AtKerbLane)
            {
                if (g.kerb != KerbMove.Wait && g.kerb != KerbMove.Done && g.offset < g.halfWidth + 1.15f) Put(g, g.lane, g.s);
                if (g.s < g.tail && g.from >= 0) Put(g, g.from, net.lanes[g.from].length + g.s);
                g.connector = -1; g.entered = g.held = false;
                continue;                                             // it stops before the junction, or has not started yet
            }
            var l = net.lanes[g.lane];
            Put(g, g.lane, g.s);
            if (g.s < g.tail && g.from >= 0) Put(g, g.from, net.lanes[g.from].length + g.s);
            if (g.s + g.nose > l.length && g.routeCount > 0) Put(g, g.route[0], g.s - l.length);
            if (g.oldLane >= 0) { net.lanes[g.oldLane].Project(g.front, out float os); Put(g, g.oldLane, os); }

            // Which junction is it coming to?
            int c = -1; float u = 0f;
            if (l.IsConnector) { c = g.lane; u = g.s; }
            else
            {
                float d = l.length - g.s;
                for (int k = 0; k < g.routeCount && d < 70f; k++)
                {
                    var r = net.lanes[g.route[k]];
                    if (r.IsConnector) { c = r.id; u = -d; break; }
                    d += r.length;
                }
            }
            if (c != g.connector) { g.connector = c; g.entered = false; g.held = false; g.arrive = 0f; }
            g.u = u;
            if (c < 0) continue;
            g.entered = u + g.nose > LineU(g, c) + 0.5f || g.committed == c;
            int j = net.lanes[c].junction;
            if (junctionHead[j] < 0) usedJunctions.Add(j);
            nextAtJunction[i] = junctionHead[j] < 0 ? -1 : junctionHead[j];
            junctionHead[j] = i;
        }
    }

    void Put(TrafficAgent g, int lane, float s)
    {
        if (placeCount == places.Length) Array.Resize(ref places, places.Length * 2);
        if (laneHead[lane] < 0) usedLanes.Add(lane);
        places[placeCount] = new Place { agent = g.index, front = s + g.nose, rear = s - g.tail, v = g.v, next = laneHead[lane] };
        laneHead[lane] = placeCount++;
    }

    /// Stop line in the connector's own metres (0 = its start).
    float LineU(TrafficAgent g, int connector)
    {
        int before = g.lane == connector ? g.from : g.lane;
        for (int k = 0; k < g.routeCount && before != connector; k++) { if (g.route[k] == connector) break; before = g.route[k]; }
        return before >= 0 ? roads.stopLine[before] - net.lanes[before].length : 0f;
    }

    // ======================================================================== decisions
    float limitA;
    HoldReason reason;

    void Limit(float a, HoldReason why) { if (a < limitA) { limitA = a; reason = why; } }

    float Idm(TrafficAgent g, float gap, float leaderV)
    {
        gap = Mathf.Max(0.15f, gap);
        float want = g.gap + Mathf.Max(0f, g.v * g.headway + g.v * (g.v - leaderV) / (2f * Mathf.Sqrt(g.accel * g.brake)));
        float q = want / gap, a = g.accel * (1f - q * q);
        // The model overreacts when somebody pulls in front: never brake much harder than the situation needs.
        float dv = Mathf.Max(0f, g.v - leaderV);
        return Mathf.Max(a, -1.3f - 1.5f * dv * dv / (2f * Mathf.Max(0.2f, gap - 0.8f)));
    }

    /// Smooth stop with the bumper d metres further on.
    float StopIn(TrafficAgent g, float d)
    {
        if (d < 0.1f) return -Mathf.Max(g.brake, g.v * 2.5f);
        float must = g.v * g.v / (2f * d);                               // constant braking that ends at the line
        float a = Mathf.Max(Idm(g, d + g.gap, 0f), -must * 1.3f - 0.3f);
        return must > g.brake * 0.8f ? Mathf.Min(a, -must * 1.05f) : a;
    }

    void Think(TrafficAgent g, float dt)
    {
        if (g.kerb == KerbMove.Done) { g.wantA = -4f; g.turn = 0; g.why = HoldReason.None; return; }
        if (g.kerb == KerbMove.Wait)
        {
            g.turn = -1; g.wantA = -4f; g.why = HoldReason.None; g.kerbTime += dt;
            if (g.kerbTime < 1.2f || !LaneIsFree(g)) return;
            g.kerb = KerbMove.Out;
        }
        float look = Mathf.Clamp(g.v * g.v / 3.2f + g.v * 1.2f + 16f, 26f, 95f);
        FillRoute(g, look + 12f);

        // ---- speed: limit, bends, next lanes
        float vmax = roads.SafeSpeed(g.lane, g.s) * g.speedFactor;
        float d = net.lanes[g.lane].length - g.s;
        for (int k = 0; k < g.routeCount && d < look; k++)
        {
            float n = roads.SafeSpeed(g.route[k], 0f) * g.speedFactor;
            vmax = Mathf.Min(vmax, Mathf.Sqrt(n * n + 3.4f * Mathf.Max(0f, d - 1f)));
            d += net.lanes[g.route[k]].length;
        }
        if (g.oldLane >= 0) vmax = Mathf.Max(4f, vmax * 0.97f);
        float r = g.v / Mathf.Max(0.5f, vmax);
        limitA = r <= 1f ? g.accel * (1f - r * r * r * r) : -Mathf.Min(3f, (g.v - vmax) * 1.1f);
        reason = HoldReason.None;

        if (g.kerb == KerbMove.In) ToKerb(g);
        if (g.kerb != KerbMove.In || g.offset < g.halfWidth + 1.15f) FollowTraffic(g, look);
        bool wasHeld = g.held;
        g.held = false;
        AtJunction(g, look, dt);
        AtZebras(g, look);
        AtObstacles(g, look, dt);
        if (g.Detour) Limit((2.7f - g.v) * 1.5f, HoldReason.None);
        else if (g.ready > 0f) Limit(-2f, HoldReason.Obstacle);                           // has backed up, waits for a free moment
        AtRoadEnd(g, look);
        if (g.hold > 0f) { g.hold -= dt; Limit(-6f, HoldReason.Obstacle); }

        // The first car needs a moment after the light turns green.
        if (g.held && reason == HoldReason.Light) g.goDelay = g.reaction;
        else if (wasHeld && !g.held && g.v < 0.3f && g.goDelay > 0f) { g.goDelay -= dt; g.held = true; Limit(-1f, HoldReason.Light); }

        g.wantA = Mathf.Clamp(limitA, -HardBrake, g.accel);
        g.why = g.wantA < 0.2f ? reason : HoldReason.None;
        g.stopped = g.v < 0.25f ? g.stopped + dt : 0f;
        if (g.held && g.v < 1f && g.arrive == 0f) g.arrive = time;
        if (g.why == HoldReason.Obstacle && g.v < 1.5f) g.blocked += dt; else g.blocked = Mathf.Max(0f, g.blocked - dt * 2f);
        if (g.blocked > g.patience && time > g.nextHonk) { g.nextHonk = time + Rnd(2.5f, 7f); honks.Add(g); }
        if (g.ready > 0f) { g.ready -= dt; if (g.blocked > 4.5f) StartDetour(g); }
        else if (g.blocked > 6.5f && g.v < 0.1f && !g.physical) StartDetour(g);

        LaneChange(g, dt);
        Indicate(g);
    }

    void FollowTraffic(TrafficAgent g, float look)
    {
        float best = Far, bestV = 0f;
        float start = -g.s;                                              // lane start, seen from my front axle
        int lane = g.lane;
        for (int k = -1; ;)
        {
            for (int e = laneHead[lane]; e >= 0; e = places[e].next)
            {
                if (places[e].agent == g.index) continue;
                float front = start + places[e].front;
                if (front < g.nose || (front == g.nose && places[e].agent < g.index)) continue;   // behind me
                float gap = start + places[e].rear - g.nose;
                if (gap < best) { best = gap; bestV = places[e].v; }
            }
            start += net.lanes[lane].length;
            if (++k >= g.routeCount || start > look) break;
            int before = lane;
            lane = g.route[k];
            // Two lanes that become one (outside junctions): line up behind whoever is closer.
            if (!net.lanes[lane].IsConnector && !net.lanes[before].IsConnector && roads.prev[lane].Length > 1)
                foreach (int other in roads.prev[lane])
                {
                    if (other == before) continue;
                    for (int e = laneHead[other]; e >= 0; e = places[e].next)
                    {
                        float rest = net.lanes[other].length - places[e].front, mine = start - g.nose;
                        if (places[e].agent == g.index || rest > mine || rest < 0f) continue;
                        float gap = Mathf.Max(mine - rest - (places[e].front - places[e].rear), 0.5f + mine * 0.35f);
                        if (gap < best) { best = gap; bestV = places[e].v; }
                    }
                }
        }
        if (g.oldLane >= 0 && Mathf.Abs(g.offset - g.bias) > 1.3f)
        {
            // Still partly in the lane it is leaving: do not clip the car in front there.
            net.lanes[g.oldLane].Project(g.front, out float os);
            for (int e = laneHead[g.oldLane]; e >= 0; e = places[e].next)
            {
                if (places[e].agent == g.index || places[e].front < os + g.nose) continue;
                float gap = places[e].rear - os - g.nose + 1f;
                if (gap < best) { best = gap; bestV = places[e].v; }
            }
        }
        if (best < Far) Limit(best < -1f ? -HardBrake : Idm(g, best, bestV), HoldReason.Traffic);
    }

    // ------------------------------------------------------------------------ junctions
    static float Arrival(float dist, float v, float a)
    {
        if (dist <= 0f) return 0f;
        return (-v + Mathf.Sqrt(v * v + 2f * a * dist)) / a;
    }

    void AtJunction(TrafficAgent g, float look, float dt)
    {
        int c = g.connector;
        if (c < 0 || -g.u - g.nose > look) return;
        var lane = net.lanes[c];
        int j = lane.junction;
        float line = LineU(g, c), bumper = g.u + g.nose;
        float toLine = line - StopGap - bumper;

        if (toLine > -1f)
        {
            var colour = lights.Color(j, lane.group);
            if (colour == SignalColor.Yellow)
            {
                // Goes through only if it is over the line before red, or could stop only with squealing tyres.
                float need = g.v * g.v / (2f * Mathf.Max(0.5f, toLine));
                bool makesIt = toLine + 2.5f < g.v * (lights.YellowLeft(j) - 0.1f);
                g.entered = need > (makesIt ? 2.4f : 5f);
                g.committed = g.entered ? c : -1;
            }
            if (colour != SignalColor.Green && !g.entered) { Hold(g, toLine, HoldReason.Light); return; }
            if (!g.entered && !RoomBehind(g, c)) { Hold(g, toLine, HoldReason.ExitFull); return; }
        }

        // Everybody else at this junction.
        var clashes = roads.ConflictsOf(c);
        if (clashes.Length == 0) return;
        float stop = Far;
        bool lit = lights.HasLights(j);
        if (!lit && !g.entered && !roads.IsMainStreet(c))
        {
            float roll = Mathf.Sqrt(36f + 3.2f * Mathf.Max(0f, toLine));
            if (g.v > roll) Limit(-Mathf.Min(3f, (g.v - roll) * 1.5f + 1f), HoldReason.Junction);
        }
        bool squeeze = g.entered && g.stopped > 9f && LongestStuck(g, j);
        for (int i = junctionHead[j]; i >= 0; i = nextAtJunction[i])
        {
            var o = agents[i];
            if (o == g || o.connector == c || o.connector < 0) continue;
            if (squeeze && o.v < 0.2f) continue;
            int k = 0;
            while (k < clashes.Length && clashes[k].lane != o.connector) k++;
            if (k == clashes.Length) continue;
            var z = clashes[k];

            float oFront = o.u + o.nose, oRear = o.u - o.tail, myRear = g.u - g.tail;
            if (oRear > z.otherTo + 0.4f || myRear > z.to) continue;                       // one of us is through

            if (z.from < 0.6f && z.otherFrom < 0.6f)                                       // same start: drive behind it
            {
                if (o.u > g.u || (o.u == g.u && o.index < g.index)) Limit(Idm(g, oRear - bumper, o.v), HoldReason.Traffic);
                continue;
            }
            bool iIn = bumper > z.from, oIn = oFront > z.otherFrom;          // same test for both, or they could wait for each other
            bool merge = z.to > lane.length - 0.6f && z.otherTo > net.lanes[o.connector].length - 0.6f;
            if (iIn && oIn)
            {
                if (merge)
                {
                    float mine = lane.length - g.u, its = net.lanes[o.connector].length - o.u;
                    if (its < mine || (its == mine && o.index < g.index)) Limit(Idm(g, mine - its - o.tail - g.nose, o.v), HoldReason.Junction);
                }
                else if (!First(g, o, lit)) Limit(-HardBrake, HoldReason.Junction);
                continue;
            }
            if (iIn) continue;

            bool yield;
            if (oIn) yield = true;
            else if (o.held && !o.entered) yield = false;
            else
            {
                float oStop = o.v * o.v / 7f;
                bool oCannotStop = o.entered && o.v > 0.6f && z.otherFrom - oFront < oStop + 0.5f;
                float itsStart = Arrival(z.otherFrom - oFront, o.v, 0.9f), itsEnd = Arrival(z.otherTo - oRear, Mathf.Max(o.v, 1f), 0.7f);
                float myStart = Arrival(z.from - bumper, g.v, g.accel), myEnd = Arrival(z.to - myRear, Mathf.Max(g.v, 0.3f), g.accel * 0.8f);
                float margin = g.stopped > 8f ? 0.4f : 1.1f;
                if (First(g, o, lit)) yield = oCannotStop && itsStart < myEnd;
                else yield = !(myEnd + margin < itsStart || itsEnd + 0.4f < myStart);
            }
            if (!yield) continue;
            float zone = z.from - 0.9f - bumper;
            // Turning left at a light: wait in the middle, not at the line.
            bool wait = g.entered || (lit && lane.turn != TurnType.Straight && z.from > line + 6f);
            if (!wait) { g.held = true; stop = Mathf.Min(stop, toLine); }
            else if (zone > -0.8f || g.v < 2f) stop = Mathf.Min(stop, zone);
        }
        // Too close to stop without drama: it goes, and everybody else can count on that.
        if (!g.entered && !g.held && g.v * g.v / (2f * Mathf.Max(0.4f, toLine)) > 2.4f) { g.committed = c; g.entered = true; }
        if (stop < Far)
        {
            if (g.held) Hold(g, stop, HoldReason.Junction);
            else Limit(StopIn(g, stop), HoldReason.Junction);
        }
    }

    /// Everybody inside waits for somebody else: the one that stands there longest pushes through.
    bool LongestStuck(TrafficAgent g, int junction)
    {
        for (int i = junctionHead[junction]; i >= 0; i = nextAtJunction[i])
        {
            var o = agents[i];
            if (o == g || !o.entered) continue;
            if (o.v > 0.4f) return false;
            if (o.why == HoldReason.Junction && (o.stopped > g.stopped || (o.stopped == g.stopped && o.index < g.index))) return false;
        }
        return true;
    }

    void Hold(TrafficAgent g, float d, HoldReason why) { g.held = true; Limit(StopIn(g, d), why); }

    /// Does g go before o? Always the opposite answer when asked the other way round.
    bool First(TrafficAgent g, TrafficAgent o, bool lit)
    {
        var a = net.lanes[g.connector]; var b = net.lanes[o.connector];
        // Left over from the last phase or already inside: leaves first.
        bool gOut = g.entered && (!lit || lights.Color(a.junction, a.group) != SignalColor.Green);
        bool oOut = o.entered && (!lit || lights.Color(b.junction, b.group) != SignalColor.Green);
        if (gOut != oOut) return gOut;
        if (!lit)
        {
            bool gLong = g.stopped > 11f, oLong = o.stopped > 11f;
            if (gLong != oLong) return gLong;
            bool bothWait = g.stopped > 0.6f && o.stopped > 0.6f;
            if (!bothWait && !gLong)
            {
                float diff = Approach(g) - Approach(o);
                if (Mathf.Abs(diff) > 14f) return diff > 0f;                               // the bigger street
                a.Sample(0f, out _, out var da); b.Sample(0f, out _, out var db);
                float side = Vector3.Dot(Right(da), db);
                if (Mathf.Abs(side) > 0.35f) return side > 0f;                             // it comes from my left: I go
                int ra = Rank(a.turn), rb = Rank(b.turn);
                if (ra != rb) return ra > rb;
            }
        }
        else
        {
            int ra = Rank(a.turn), rb = Rank(b.turn);
            if (ra != rb) return ra > rb;
        }
        float ta = g.arrive > 0f ? g.arrive : time - g.u, tb = o.arrive > 0f ? o.arrive : time - o.u;
        if (Mathf.Abs(ta - tb) > 0.01f) return ta < tb;
        return g.index < o.index;
    }

    static int Rank(TurnType t) => t == TurnType.Left ? 1 : t == TurnType.UTurn ? 0 : 2;

    float Approach(TrafficAgent g)
    {
        int l = g.lane == g.connector ? g.from : g.lane;
        return l >= 0 ? net.lanes[l].speedKmh : 50f;
    }

    /// Never drive into a junction that cannot be left again.
    bool RoomBehind(TrafficAgent g, int connector)
    {
        int exit = -1;
        for (int k = 0; k < g.routeCount; k++) if (g.route[k] == connector && k + 1 < g.routeCount) exit = g.route[k + 1];
        if (exit < 0) return true;
        float room = Far; float slow = 99f;
        for (int e = laneHead[exit]; e >= 0; e = places[e].next)
            if (places[e].agent != g.index && places[e].rear < room) { room = places[e].rear; slow = places[e].v; }
        if (room > 60f || slow > 3f) return true;
        for (int i = junctionHead[net.lanes[connector].junction]; i >= 0; i = nextAtJunction[i])
        {
            var o = agents[i];
            if (o == g || !o.entered || o.connector < 0 || net.lanes[o.connector].next.Length == 0) continue;
            if (net.lanes[o.connector].next[0] == exit && o.u - o.tail < net.lanes[o.connector].length) room -= o.Length + 2f;
        }
        return room > g.Length + 1.5f;
    }

    // ------------------------------------------------------------------------ people
    void AtZebras(TrafficAgent g, float look)
    {
        if (crossers.Count == 0) return;
        float start = -g.s;
        int lane = g.lane;
        for (int k = -1; ;)
        {
            var zs = roads.ZebrasOn(lane);
            for (int i = 0; i < zs.Length; i++)
            {
                float d = start + zs[i].s - RoadIndex.ZebraHalf - 0.7f - g.nose;         // bumper to where it should stop
                if (d > look || d < -1.6f) continue;
                if (d > 0.3f && g.v * g.v / (2f * d) > 5f) continue;                      // too late, obstacles handle the rest
                if (!ZebraBusy(g, zs[i], d)) continue;
                Limit(StopIn(g, d), HoldReason.Zebra);
            }
            start += net.lanes[lane].length;
            if (++k >= g.routeCount || start > look) return;
            lane = g.route[k];
        }
    }

    bool ZebraBusy(TrafficAgent g, RoadIndex.Zebra z, float d)
    {
        var cw = net.crosswalks[z.crosswalk];
        bool lit = cw.walkGroup >= 0 && lights.HasLights(cw.junction);
        float mySpeed = Mathf.Max(g.v, 2.5f);
        float gone = (d + 2f * RoadIndex.ZebraHalf + g.Length) / mySpeed;                 // when my tail has left the zebra
        for (int i = 0; i < crossers.Count; i++)
        {
            var p = crossers[i];
            if (p.crosswalk != z.crosswalk) continue;
            float rel = (z.at - p.at) * p.way;                                            // still to walk to my lane centre
            float side = g.halfWidth + 0.75f;
            if (p.waiting)
            {
                if (!lit && g.polite && rel < 9f && g.v * g.v / (2f * Mathf.Max(0.3f, d)) < 2.6f) return true;
                continue;
            }
            if (rel < -side) continue;                                                    // already past
            if (rel < side || (rel - side) / Mathf.Max(0.5f, p.speed) < gone + 0.9f) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------------ obstacles
    void AtObstacles(TrafficAgent g, float look, float dt)
    {
        float swerve = 0f;
        g.blockGap = Far;
        for (int i = 0; i < obstacles.Count; i++)
        {
            var o = obstacles[i];
            if (o.owner == g.index + 1) continue;
            Vector3 to = o.pos - g.front; to.y = 0f;
            float reach = look + 10f + o.halfLength;
            if (to.sqrMagnitude > reach * reach || Vector3.Dot(to, g.dir) < -g.wheelbase - o.halfLength) continue;
            if (Mathf.Abs(o.pos.y - g.front.y) > 3.5f) continue;                          // on a bridge above or below
            if (!Ahead(g, o, 0f, look, out float gap, out float lat, out float half, out float along) &&
                !Ahead(g, o, Mathf.Min(2.2f, to.magnitude / Mathf.Max(3f, g.v)), look, out gap, out lat, out half, out along)) continue;

            if (g.Detour)
            {
                // On the way around it: only what stands on the new way counts.
                if (Mathf.Abs(lat - g.around) > g.halfWidth + half + 0.1f) continue;
                if (gap < -g.Length || (along > 0.3f && gap < 0f)) continue;
                Limit(Idm(g, gap - 1f, Mathf.Max(0f, along)), HoldReason.Traffic);
                continue;
            }
            bool still = o.vel.sqrMagnitude < 1.2f;
            float keep = o.person ? 1.2f : still ? 3.5f : 0f;                             // distance to things that do not move
            if (o.owner > 0 && Vector3.Dot(o.dir, g.dir) < -0.3f) keep = 3f;             // a car needs my half of the road for a moment
            if (still || o.person)
            {
                // Pass it inside the lane if there is room.
                float room = net.lanes[g.lane].width * 0.5f - g.halfWidth + 0.35f;
                float side = g.halfWidth + half + (o.person ? 0.55f : 0.35f);
                float left = lat - side, right = lat + side;
                float go = Mathf.Abs(left) < Mathf.Abs(right) ? left : right;
                if (still && Mathf.Abs(go) < room + (go < 0f ? 0.35f : 0.1f))
                {
                    if (Mathf.Abs(go) > Mathf.Abs(swerve)) swerve = go;
                    float done = Mathf.Abs(g.offset - go);
                    if (done < 0.25f || gap > done * 3.2f + 2f)                           // will be clear of it in time
                    {
                        float slow = Mathf.Max(2.6f, 7f - 2f * half);
                        if (g.v > slow && gap < 16f) Limit(-Mathf.Min(2.5f, (g.v - slow) * 1.2f), HoldReason.None);
                        continue;
                    }
                }
            }
            if (still && !o.person && gap < g.blockGap)
            {
                g.blockGap = gap; g.blockLat = lat; g.blockHalf = half; g.blockPos = o.pos;
                float ca = Mathf.Abs(Vector3.Dot(o.dir, g.dir)); g.blockLong = o.halfLength * ca + o.halfWidth * Mathf.Sqrt(Mathf.Max(0f, 1f - ca * ca));
            }
            float a = Idm(g, gap - keep, Mathf.Max(0f, along));
            if (gap < 0.8f + keep * 0.5f && g.v < 0.5f && along < 0.5f) a = Mathf.Min(a, -1f);   // stand still, no creeping
            Limit(a, HoldReason.Obstacle);
        }
        g.swerve = Mathf.MoveTowards(g.swerve, swerve, dt * 1.6f);
    }

    /// Is the obstacle on my way (t seconds from now)? gap = bumper to it, lat = its place right of the lane centre,
    /// half = half its size across the lane, along = its speed in my direction.
    bool Ahead(TrafficAgent g, in Obstacle o, float t, float look, out float gap, out float lat, out float half, out float along)
    {
        gap = Far; lat = half = along = 0f;
        Vector3 p = o.pos + o.vel * t;
        float start = -g.s;
        int lane = g.lane;
        for (int k = -1; ;)
        {
            var l = net.lanes[lane];
            float reach = l.width + 3f + o.halfLength;
            if (l.Project(p, out float s) < reach * reach)
            {
                l.Sample(s, out var c, out var dir);
                Vector3 right = Right(dir);
                float x = Vector3.Dot(p - c, right);
                float ca = Mathf.Abs(Vector3.Dot(o.dir, dir)), sa = Mathf.Sqrt(Mathf.Max(0f, 1f - ca * ca));
                float hw = o.halfWidth * ca + o.halfLength * sa, hl = o.halfLength * ca + o.halfWidth * sa;
                float end = Vector3.Dot(p - c, dir);                                      // beyond the end of the lane
                float dist = start + s + end - hl - g.nose;
                float when = 1.2f * Mathf.Max(0f, dist) / Mathf.Max(1.5f, g.v);                 // how far it will have moved sideways by then
                float offsetThere = g.bias + (g.offset - g.bias) * (1f + when) * Mathf.Exp(-when);
                if (dist + 2f * hl > -0.5f && dist < look && Mathf.Abs(x - offsetThere) < g.halfWidth + hw + 0.25f && Mathf.Abs(end) < 2.5f)
                {
                    gap = dist; lat = x; half = hw; along = Vector3.Dot(o.vel, dir);
                    return true;
                }
            }
            start += l.length;
            if (++k >= g.routeCount || start > look) return false;
            lane = g.route[k];
        }
    }

    void AtRoadEnd(TrafficAgent g, float look)
    {
        int last = g.routeCount > 0 ? g.route[g.routeCount - 1] : g.lane;
        g.atRoadEnd = false;
        if (net.lanes[last].next.Length > 0) return;
        float d = net.lanes[g.lane].length - g.s - g.nose - 1f;
        for (int i = 0; i < g.routeCount; i++) d += net.lanes[g.route[i]].length;
        if (d > look) return;
        Limit(StopIn(g, d), HoldReason.RoadEnd);
        g.atRoadEnd = d < 6f;
    }

    // ------------------------------------------------------------------------ lane changes
    void LaneChange(TrafficAgent g, float dt)
    {
        if (g.kerb != KerbMove.None) return;
        if (g.oldLane >= 0)
        {
            // The tail leaves the old lane last.
            net.lanes[g.lane].Sample(g.s, out _, out var along);
            float tailX = g.offset - Vector3.Dot(g.dir, Right(along)) * g.tail;
            if (Mathf.Abs(tailX - g.bias) < 0.75f && Mathf.Abs(g.offset - g.bias) < 0.75f) g.oldLane = -1;
            return;
        }
        g.changeCheck -= dt;
        if (g.changeCheck > 0f || g.physical || g.Length > 6.5f) return;
        g.changeCheck = Rnd(0.7f, 1.6f);
        var l = net.lanes[g.lane];
        if (l.IsConnector || (l.left < 0 && l.right < 0)) return;
        float rest = roads.stopLine[g.lane] - g.s;
        if (g.Detour || g.back > 0f) return;
        bool stuck = g.why == HoldReason.Obstacle && g.v < 2f;
        if (g.blockGap < 9f + g.v * 1.2f) return;                                        // too close: drives around it, see StartDetour
        if (rest < 22f + g.v * 2.6f + g.Length || (g.v < 4f && !stuck) || g.s < 6f) return;
        for (int e = laneHead[g.lane]; e >= 0; e = places[e].next)                        // too close to pull out
        {
            float gap = places[e].rear - g.s - g.nose;
            if (places[e].front > g.s + g.nose && places[e].agent != g.index && gap < 5f + 1.6f * Mathf.Max(0f, g.v - places[e].v) + g.Length * 0.35f) return;
        }

        float now = g.wantA, best = stuck ? -1f : now + 0.45f;
        int to = -1;
        if (l.left >= 0) { float a = Try(g, l.left); if (a > best) { best = a; to = l.left; } }
        if (l.right >= 0) { float a = Try(g, l.right) - 0.1f; if (a > best) { best = a; to = l.right; } }
        if (to < 0) return;

        net.lanes[to].Project(g.front, out float s);
        net.lanes[to].Sample(s, out var c, out var dir);
        g.oldLane = g.lane; g.lane = to; g.s = s; g.from = -1; g.routeCount = 0;
        g.offset = Vector3.Dot(g.front - c, Right(dir)); g.offsetSpeed = 0f; g.swerve = 0f;
        g.connector = -1; g.committed = -1;
        FillRoute(g, 60f);
        g.changeCheck = Rnd(6f, 14f);
    }

    /// Acceleration I would have on that lane, or -Far when there is no safe gap.
    float Try(TrafficAgent g, int lane)
    {
        var l = net.lanes[lane];
        if (l.IsConnector || l.next.Length == 0) return -Far;
        l.Project(g.front, out float s);
        if (roads.stopLine[lane] - s < 20f + g.v * 2.5f || s < 5f) return -Far;
        float ahead = Far, aheadV = 0f;
        for (int e = laneHead[lane]; e >= 0; e = places[e].next)
        {
            if (places[e].agent == g.index) continue;
            float gap = places[e].rear - (s + g.nose);
            float behind = (s - g.tail) - places[e].front;
            if (places[e].front > s) { if (gap < 3f + g.v * 0.5f) return -Far; if (gap < ahead) { ahead = gap; aheadV = places[e].v; } }
            else if (behind < 3f + places[e].v * 0.7f + Mathf.Max(0f, places[e].v - g.v) * 2.2f) return -Far;
        }
        for (int i = 0; i < obstacles.Count; i++)
        {
            var o = obstacles[i];
            if (l.Project(o.pos, out float os) > 4f || os < s - g.tail - 6f || os > s + 45f) continue;
            float gap = os - o.halfLength - s - g.nose;
            if (gap < 6f || (o.vel.sqrMagnitude < 1.2f && gap < 14f + g.v * 2.5f)) return -Far;
            if (gap < ahead) { ahead = gap; aheadV = Mathf.Max(0f, Vector3.Dot(o.vel, g.dir)); }
        }
        float vmax = roads.SafeSpeed(lane, s) * g.speedFactor, r = g.v / Mathf.Max(1f, vmax);
        float free = g.accel * (1f - r * r * r * r);
        return ahead < Far ? Mathf.Min(free, Idm(g, ahead, aheadV)) : free;
    }

    void Indicate(TrafficAgent g)
    {
        g.turn = 0;
        if (g.AtKerbLane) { g.turn = g.kerb == KerbMove.In ? 1 : -1; return; }
        if (g.oldLane >= 0) { g.turn = g.offset > g.bias ? -1 : 1; return; }             // still right of the new lane: going left
        if (g.connector < 0 || g.u < -45f) return;
        var t = net.lanes[g.connector].turn;
        g.turn = t == TurnType.Right ? 1 : t == TurnType.Straight ? 0 : -1;
    }

    // ======================================================================== the kerb
    const float KerbIn = 11.5f, KerbOut = 10.5f;      // metres of road for the way in and the way out

    /// Free road that Park needs in front of the car: braking and the way in.
    public static float ParkDistance(float v) => v * v / 4.2f + KerbIn + 4f;

    /// Metres a car still has to drive to a place of a lane on its present way, or a big number when it does not come past.
    public float WayTo(TrafficAgent g, int lane, float s) => g.oldLane >= 0 ? Far : Ahead(g, lane, s);

    /// The car turns out of its lane and stops with its front axle at s, x metres right of the lane centre. The lane is the one
    /// it is on, or one it is about to take (WayTo). kerb = Done when it stands.
    public void Park(TrafficAgent g, int lane, float s, float x) { g.kerb = KerbMove.In; g.kerbLane = lane; g.kerbS = s; g.kerbX = x; g.kerbTime = 0f; }

    /// Adds a car that stands beside a lane. It waits for a gap and drives off.
    public TrafficAgent AddAtKerb(int lane, float s, float x, Vector3 front, Vector3 dir, float halfWidth, float wheelbase, float nose, float tail)
    {
        var g = Add(lane, s, halfWidth, wheelbase, nose, tail, 0f);
        g.kerb = KerbMove.Wait; g.kerbLane = lane; g.kerbS = g.s; g.kerbX = x; g.offset = x; g.front = front;
        dir.y = 0f; g.dir = dir.normalized;
        return g;
    }

    /// Metres right of the lane centre on the way in or out: a soft S.
    static float KerbOffset(TrafficAgent g, float s)
    {
        float k = g.kerb == KerbMove.In || g.kerb == KerbMove.Done ? (s - (g.kerbS - KerbIn)) / (KerbIn - 2f) : 1f - (s - g.kerbS - 0.4f) / (KerbOut - 0.4f);
        k = Mathf.Clamp01(k); k = k * k * k * (k * (k * 6f - 15f) + 10f);
        return Mathf.Lerp(g.kerb == KerbMove.In ? g.kerbFrom : g.bias, g.kerbX, k);
    }

    void ToKerb(TrafficAgent g)
    {
        float rest = Ahead(g, g.kerbLane, g.kerbS);
        if (rest > 1e5f) { g.kerb = KerbMove.None; return; }                           // took another way
        if (!g.AtKerbLane || rest > KerbIn) g.kerbFrom = g.offset;
        float turnIn = Mathf.Sqrt(15f + 3.2f * Mathf.Max(0f, rest - KerbIn));           // about 14 km/h when it turns in
        if (g.v > turnIn) Limit(-Mathf.Min(4f, (g.v - turnIn) * 1.8f + 0.4f), HoldReason.None);
        Limit(StopIn(g, rest), HoldReason.None);
        if (g.v < 0.12f && rest < 0.7f) { g.kerb = KerbMove.Done; g.wantA = -4f; }
    }

    /// Is there a gap in the traffic for a car that wants to leave the kerb?
    bool LaneIsFree(TrafficAgent g)
    {
        float calm = g.kerbTime > 14f ? 2.6f : 4.2f;
        for (int i = 0; i < agents.Count; i++)
        {
            var o = agents[i];
            if (o == g || !o.active || o.kerb == KerbMove.Wait || o.kerb == KerbMove.Done) continue;
            if ((o.front - g.front).sqrMagnitude > 90f * 90f) continue;
            float d = Ahead(o, g.lane, g.s);
            if (d > -10f && d < 6f + o.v * calm) return false;
        }
        var l = net.lanes[g.lane];
        for (int i = 0; i < obstacles.Count; i++)
        {
            var o = obstacles[i];
            if (o.owner == g.index + 1 || (o.pos - g.front).sqrMagnitude > 70f * 70f) continue;
            float reach = l.width * 0.5f + o.halfWidth;
            if (l.Project(o.pos, out float s) > reach * reach) continue;
            float d = g.s - s;
            if (d > -13f && d < 6f + o.halfLength + Mathf.Max(0f, Vector3.Dot(o.vel, g.dir)) * calm) return false;
        }
        return true;
    }

    /// Metres a car still has to drive to that place of a lane, negative when it is already past it, or a big number.
    float Ahead(TrafficAgent g, int lane, float s)
    {
        float d = -g.s; int l = g.lane;
        for (int k = 0; ; k++)
        {
            if (l == lane) return d + s;
            d += net.lanes[l].length;
            if (k >= g.routeCount || d > 90f) return Far;
            l = g.route[k];
        }
    }

    // ======================================================================== movement
    void Move(TrafficAgent g, float dt)
    {
        float jerk = g.wantA < g.a ? (g.wantA < -3.5f ? 40f : 9f) : (g.a < 0f ? 9f : 3.2f);
        g.a = Mathf.MoveTowards(g.a, g.wantA, jerk * dt);
        float before = g.v;
        if (g.back > 0f) { BackUp(g, dt); return; }
        g.v = Mathf.Max(0f, g.v + g.a * dt);
        if (g.v < 0.04f && g.wantA <= 0.05f) { g.v = 0f; g.a = Mathf.Min(0f, g.a); }
        float step = (before + g.v) * 0.5f * dt;
        g.s += step;
        if (g.aroundLeft > 0f) g.aroundLeft -= step;
        while (g.s > net.lanes[g.lane].length) if (!NextLane(g)) { g.s = net.lanes[g.lane].length; g.v = 0f; break; }

        // Sideways: a soft spring, only as fast as the car rolls.
        float goal = g.swerve != 0f ? g.swerve : g.bias + 0.1f * Mathf.Sin(time * 0.23f + g.phase);
        // In a bend the nose swings out and the tail cuts in: share the lane between both.
        goal -= 0.5f * (g.wheelbase * 0.5f - g.nose) * Mathf.Tan(Mathf.Clamp(g.steer, -30f, 30f) * Mathf.Deg2Rad);
        bool tight = g.Detour || Mathf.Abs(g.offset) > 1.1f;                               // slow and with a lot of steering
        if (g.Detour) goal = g.around;
        float pull = tight ? (goal - g.offset) * 5f - g.offsetSpeed * 4f : (goal - g.offset) * 1.5f - g.offsetSpeed * 2.3f, slope = tight ? 0.72f : 0.32f;
        g.offsetSpeed = Mathf.Clamp(g.offsetSpeed + pull * dt, -slope * g.v, slope * g.v);
        g.offset += g.offsetSpeed * dt;
        if (g.AtKerbLane && (g.kerb != KerbMove.In || g.s > g.kerbS - KerbIn))
        {
            g.offset = KerbOffset(g, g.s); g.offsetSpeed = 0f;
            if (g.kerb == KerbMove.Out && g.s > g.kerbS + KerbOut + 0.6f) g.kerb = KerbMove.None;
        }

        var l = net.lanes[g.lane];
        l.Sample(g.s, out var p, out var d);
        Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
        Vector3 at = p + Right(flat) * g.offset;
        // The rear axle is towed by the front axle, like on a real car.
        Vector3 rear = g.front - g.dir * g.wheelbase;
        Vector3 body = at - rear; body.y = 0f;
        g.front = at;
        if (body.sqrMagnitude > 0.01f) g.dir = body.normalized;
        if (g.AtKerbLane && g.kerb == KerbMove.In && g.s > g.kerbS - 2.4f) g.dir = Vector3.Slerp(g.dir, flat, step * 0.9f).normalized;      // ends parallel to the kerb
        if (g.s >= g.wheelbase || g.from < 0) l.Sample(g.s - g.wheelbase, out rear, out _);
        else net.lanes[g.from].Sample(net.lanes[g.from].length + g.s - g.wheelbase, out rear, out _);
        g.rearY = rear.y;

        // Front wheels point where the front axle goes.
        PathPoint(g, 0.6f + g.v * 0.12f, out var p2, out _);
        Vector3 way = p2 + Right(flat) * (g.AtKerbLane && (g.kerb != KerbMove.In || g.s > g.kerbS - KerbIn - 1f) ? KerbOffset(g, g.s + 0.6f + g.v * 0.12f) : g.offset) - at; way.y = 0f;
        if (way.sqrMagnitude > 0.04f)
        {
            way.Normalize();
            float angle = Mathf.Atan2(Vector3.Dot(way, Right(g.dir)), Vector3.Dot(way, g.dir)) * Mathf.Rad2Deg;
            if (g.v > 0.2f) g.steer = Mathf.MoveTowards(g.steer, Mathf.Clamp(angle, -38f, 38f), dt * 80f);
        }
    }

    // ======================================================================== around something that stands there
    const float Beside = 0.45f;            // free air between both

    /// Stuck for a few seconds: looks for a free way past on the left or right. Backs up first when it stands too close.
    void StartDetour(TrafficAgent g)
    {
        g.blocked = 4f;                                                                // looks again in 2.5 s
        var l = net.lanes[g.lane];
        if (g.blockGap > 12f || g.back > 0f || g.Detour || g.kerb != KerbMove.None || g.oldLane >= 0 || l.IsConnector || g.Length > 6.5f) return;
        float past = g.blockGap + g.nose + 2f * g.blockLong + g.tail + 0.8f;             // metres until the tail is past it
        float side = g.halfWidth + g.blockHalf + Beside;
        float best = 0f, bestTurn = Far;
        for (int k = 0; k < 2; k++)
        {
            float x = g.blockLat + (k == 0 ? -side : side), turn = Mathf.Abs(x - g.offset) + (k == 0 ? 0f : 0.6f);
            if (turn > 6f || turn >= bestTurn) continue;
            if (roads.stopLine[g.lane] - g.s < past + turn * 0.8f + 3f && !MayEnter(g)) continue;       // would come out in the junction
            bool there = Mathf.Abs(x) < Mathf.Abs(g.offset) + 1f && x * g.offset > 0f;  // has been pushed there: no new ground
            if ((!there && !RoadBeside(g, x, g.blockGap + g.nose, past)) || !FreeWay(g, x, past + 4f) || Walled(g, x, past)) continue;
            best = x; bestTurn = turn;
        }
        if (bestTurn == Far) return;
        float need = Mathf.Abs(best - g.offset) < 1f ? 0f : Mathf.Abs(best - g.offset) * 1.75f + 0.6f - g.blockGap;             // room to turn out
        if (need > 0.3f) { if (MakeRoom(g, Mathf.Min(need, 7f), 0)) { g.back = Mathf.Min(need, 7f); g.ready = 14f; } return; }
        g.ready = 0f; g.around = best; g.aroundLeft = past; g.blocked = 0f; g.swerve = 0f; g.offsetSpeed = 0f;
    }

    /// The light is green for a while, or there is none.
    bool MayEnter(TrafficAgent g)
    {
        int c = g.connector >= 0 ? g.connector : g.routeCount > 0 ? g.route[0] : -1;
        if (c < 0) return false;
        var l = net.lanes[c];
        if (!l.IsConnector || l.junction < 0 || !lights.HasLights(l.junction)) return true;
        return lights.Color(l.junction, l.group) == SignalColor.Green && lights.Left(l.junction) > 8f;
    }

    /// Walls, poles and trees on the strip?
    bool Walled(TrafficAgent g, float x, float metres)
    {
        if (Built == null) return false;
        const int Pieces = 3;
        for (int i = 0; i < Pieces; i++)
        {
            float from = i == 0 ? 0f : metres * i / Pieces;
            PathPoint(g, from + metres * 0.5f / Pieces, out var p, out var d); d.y = 0f; d.Normalize();
            if (Built(p + Right(d) * (i == 0 ? (x + g.offset) * 0.5f : x), d, g.halfWidth, metres * 0.5f / Pieces)) return true;
        }
        return false;
    }

    /// Is there street at this place beside my lane, next to the thing in the way? No driving over pavements and islands.
    bool RoadBeside(TrafficAgent g, float x, float from, float to)
    {
        for (int i = 0; i < 3; i++)
        {
            PathPoint(g, Mathf.Lerp(from, to, i * 0.5f), out var p, out var d);
            Vector3 r = Right(new Vector3(d.x, 0f, d.z).normalized);
            p += r * (x + Mathf.Sign(x) * (g.halfWidth - 0.35f));                         // the outer wheels
            if (Mathf.Abs(x) + g.halfWidth < net.lanes[g.lane].width * 0.5f + 0.2f) continue;
            int lane = net.NearestLane(p, 3f, out float s);
            if (lane < 0) return false;
            net.lanes[lane].Sample(s, out var c, out _); c.y = p.y;
            if ((p - c).magnitude > net.lanes[lane].width * 0.5f + 0.25f) return false;
        }
        return true;
    }

    /// Nobody there and nobody coming on the strip x metres right of my lane, for the next metres?
    bool FreeWay(TrafficAgent g, float x, float metres)
    {
        float mine = metres / 2.4f + 1f;                                                  // seconds I need
        foreach (var o in agents)
        {
            if (!o.active || o == g || (o.front - g.front).sqrMagnitude > 160f * 160f) continue;
            Along(g, o.front, out float ahead, out float across, out var d);
            if (Mathf.Abs(o.front.y - g.front.y) > 5f) continue;
            float same = Vector3.Dot(o.dir, d);
            if (Mathf.Abs(across - x) > g.halfWidth + o.halfWidth + (Mathf.Abs(same) > 0.7f ? 0.35f : 2.5f)) continue;
            if (ahead > -g.tail - o.nose - 1f && ahead < metres + o.Length) return false;            // is there
            if (same < 0f && ahead > 0f && ahead - metres < Mathf.Max(o.v + 1.5f, 6f) * mine + 6f) return false;       // comes towards me
            if (same > 0f && ahead < 0f && !(o.lane == g.lane && Mathf.Abs(o.offset) < 1.1f) && -ahead - g.tail < o.v * 3.5f + 5f) return false;           // comes from behind
        }
        for (int i = 0; i < obstacles.Count; i++)
        {
            var o = obstacles[i];
            if (o.owner > 0 || (o.pos - g.blockPos).sqrMagnitude < 0.1f) continue;         // one of the cars above, or the thing itself
            if (Mathf.Abs(o.pos.y - g.front.y) > 3f || (o.pos - g.front).sqrMagnitude > 60f * 60f) continue;
            Along(g, o.pos, out float ahead, out float across, out var d);
            float ca = Mathf.Abs(Vector3.Dot(o.dir, d)), sa = Mathf.Sqrt(Mathf.Max(0f, 1f - ca * ca)), wide = o.halfWidth * ca + o.halfLength * sa, deep = o.halfLength * ca + o.halfWidth * sa;
            float v = Vector3.Dot(o.vel, d);
            if (Mathf.Abs(across - x) > g.halfWidth + wide + 0.2f) continue;
            if (ahead + deep > -g.tail && ahead - deep < metres + Mathf.Max(0f, -v) * mine) return false;
        }
        return true;
    }

    /// Where is p, seen along my lane? Metres in front of my front axle and right of the lane centre. Streets bend.
    void Along(TrafficAgent g, Vector3 p, out float ahead, out float across, out Vector3 dir)
    {
        var l = net.lanes[g.lane];
        l.Project(p, out float s); l.Sample(s, out var c, out dir); dir.y = 0f; dir.Normalize();
        Vector3 to = p - c;
        ahead = s - g.s + (s < 0.05f || s > l.length - 0.05f ? Vector3.Dot(to, dir) : 0f);              // beyond the ends: straight on
        across = Vector3.Dot(to, Right(dir));
    }

    /// The cars behind back up as well, when they have to. False when there is no room.
    bool MakeRoom(TrafficAgent g, float metres, int depth)
    {
        if (depth > 5 || g.physical || g.kerb != KerbMove.None || g.oldLane >= 0) return false;
        float free = g.s - g.tail - 1f; TrafficAgent next = null;                           // not back into the junction
        for (int e = laneHead[g.lane]; e >= 0; e = places[e].next)
        {
            if (places[e].agent == g.index || places[e].front > g.s) continue;
            float gap = g.s - g.tail - places[e].front;
            if (gap < free + 1f) { free = gap; next = agents[places[e].agent]; }
        }
        Vector3 back = g.front - g.dir * g.tail;
        for (int i = 0; i < obstacles.Count; i++)
        {
            var o = obstacles[i];
            if (o.owner == g.index + 1) continue;
            Vector3 to = o.pos - back; float behind = -Vector3.Dot(to, g.dir) - (o.person ? 0.3f : o.halfLength);
            if (behind > -1f && behind < metres + 1.5f && Mathf.Abs(Vector3.Dot(to, Right(g.dir))) < g.halfWidth + o.halfWidth + 0.3f && Mathf.Abs(to.y) < 2f) return false;
        }
        if (free > metres + 1f) return true;
        if (next == null || next.v > 0.3f || next.back > 0f || !MakeRoom(next, metres + 1f - Mathf.Min(free, metres), depth + 1)) return false;
        next.back = metres + 1.2f - free;
        return true;
    }

    void BackUp(TrafficAgent g, float dt)
    {
        float step = Mathf.Min(g.back, 1.25f * dt);
        for (int e = laneHead[g.lane]; e >= 0; e = places[e].next)                          // never into the car behind
            if (places[e].agent != g.index && places[e].front < g.s && g.s - g.tail - places[e].front < 0.7f) { step = 0f; g.back -= dt * 0.8f; break; }
        g.v = 0f; g.a = 0f; g.wantA = 0f; g.offsetSpeed = 0f;
        if (g.s - g.tail < 0.8f) { g.back = 0f; return; }
        g.back -= step; g.s -= step;
        net.lanes[g.lane].Sample(g.s, out var p, out var d);
        Vector3 flat = new Vector3(d.x, 0f, d.z).normalized;
        g.front = p + Right(flat) * g.offset;
        g.dir = Vector3.Slerp(g.dir, flat, step * 0.6f).normalized;
        net.lanes[g.lane].Sample(g.s - g.wheelbase, out var rear, out _);
        g.rearY = rear.y;
        g.steer = Mathf.MoveTowards(g.steer, 0f, dt * 40f);
        if (g.back <= 0.01f) { g.back = 0f; g.blocked = 5f; }
    }

    bool NextLane(TrafficAgent g)
    {
        if (g.routeCount == 0) FillRoute(g, 40f);
        if (g.routeCount == 0) return false;
        g.s -= net.lanes[g.lane].length;
        g.from = g.lane;
        g.lane = g.route[0];
        for (int i = 1; i < g.routeCount; i++) g.route[i - 1] = g.route[i];
        g.routeCount--;
        g.oldLane = -1;
        if (g.committed == g.from) g.committed = -1;
        return true;
    }

    // ======================================================================== real physics
    /// For cars moved by physics: tells the simulation where the car really is.
    /// Returns how far it is from its lane, in metres.
    public float Follow(TrafficAgent g, Vector3 frontAxle, Vector3 heading, float speed)
    {
        g.front = frontAxle; heading.y = 0f; g.dir = heading.normalized; g.v = Mathf.Max(0f, speed); g.a = 0f;
        var l = net.lanes[g.lane];
        float d2 = l.Project(frontAxle, out float s);
        if (s > l.length - 0.4f && g.routeCount > 0 && net.lanes[g.route[0]].Project(frontAxle, out float s2) <= d2 + 0.5f)
        {
            NextLane(g); l = net.lanes[g.lane]; s = s2;
        }
        g.s = s;
        l.Sample(s, out var c, out var dir);
        g.offset = Vector3.Dot(frontAxle - c, Right(dir)); g.offsetSpeed = 0f;
        g.oldLane = -1;
        Vector3 off = frontAxle - c; off.y = 0f;
        return off.magnitude;
    }

    /// After a crash the old route may be useless: takes the closest lane going roughly this way.
    public bool Rejoin(TrafficAgent g, float maxDistance = 6f)
    {
        int lane = net.NearestLane(g.front, maxDistance, out float s, g.dir);
        if (lane < 0) return false;
        net.lanes[lane].Sample(s, out _, out var dir);
        if (Vector3.Dot(dir, g.dir) < 0.35f) return false;
        if (lane != g.lane) { g.lane = lane; g.from = -1; g.routeCount = 0; g.connector = g.committed = -1; }
        g.s = s; g.oldLane = -1;
        FillRoute(g, 60f);
        return true;
    }

    /// Where to steer when physics drives: a point on the way, d metres ahead.
    public Vector3 AimPoint(TrafficAgent g, float d)
    {
        PathPoint(g, d, out var p, out var dir);
        return p + Right(new Vector3(dir.x, 0f, dir.z).normalized) * (g.swerve != 0f ? g.swerve : g.bias);
    }
}
