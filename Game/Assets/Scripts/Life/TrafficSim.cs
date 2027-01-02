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

    public const float Far = 1e6f;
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
            int n = Onward(g, last);
            if (n < 0) n = PickNext(last, g.Length > 6.5f);
            if (n < 0) return;
            g.route[g.routeCount++] = n;
            d += net.lanes[n].length;
        }
    }

    // ------------------------------------------------------------------------ a driver who knows where he is going
    /// This car drives along these lanes (LaneRoute.Find) and then wherever it likes. Each of them follows the lane before it or a lane beside
    /// that one: the car changes lanes in time. When it could not, it is off its way (OnWay) and somebody has to find it another one.
    public void Send(TrafficAgent g, List<int> to)
    {
        g.way.Clear(); g.way.AddRange(to); g.wayAt = 0; g.changeCheck = 0f;
        // What it does at the next junction is settled already when it can't stop any more.
        int keep = 0;
        for (int i = 0; i < g.routeCount; i++) if (g.route[i] == g.committed || g.route[i] == g.connector && g.entered) keep = Mathf.Min(i + 2, g.routeCount);
        if (net.lanes[g.lane].IsConnector) keep = Mathf.Max(keep, Mathf.Min(1, g.routeCount));
        g.routeCount = keep;
        FillRoute(g, 60f);
    }

    /// Is it on the way it was given, and not yet at its end?
    public bool OnWay(TrafficAgent g) { int i = WayIndex(g, g.lane); return i >= 0 && i < g.way.Count - 1; }

    /// Metres to drive until the end of its way, or a big number when it is not on it.
    public float WayLeft(TrafficAgent g)
    {
        int i = WayIndex(g, g.lane); if (i < 0) return Far;
        float d = -g.s; for (; i < g.way.Count; i++) d += net.lanes[g.way[i]].length;
        return d;
    }

    int WayIndex(TrafficAgent g, int lane) { for (int i = g.wayAt; i < g.way.Count && i < g.wayAt + 8; i++) if (Fits(g, lane, i)) return i; return -1; }

    /// This lane, one beside it, or another way across the same junction into the same street.
    bool Fits(TrafficAgent g, int lane, int i)
    {
        int w = g.way[i]; if (lane == w) return true;
        var l = net.lanes[lane]; var m = net.lanes[w];
        if (l.IsConnector != m.IsConnector) return false;
        if (!l.IsConnector) return net.SideBySide(lane, w);
        return l.junction == m.junction && i + 1 < g.way.Count && l.next.Length > 0 && net.SideBySide(l.next[0], g.way[i + 1]);
    }

    /// Does this lane lead to the next part of its way, and from there to the junction where it turns off, without another change of lanes?
    bool Leads(TrafficAgent g, int lane, int i, int far = 3)
    {
        foreach (int n in net.lanes[lane].next) if (Fits(g, n, i + 1) && (far <= 0 || i + 2 >= g.way.Count || net.lanes[n].IsConnector || Leads(g, n, i + 1, far - 1))) return true;
        return false;
    }

    /// What comes after this lane on its way, -1 = it may choose.
    int Onward(TrafficAgent g, int lane)
    {
        if (g.way.Count == 0) return -1;
        int i = WayIndex(g, lane); if (i < 0 || i + 1 >= g.way.Count) return -1;
        var next = net.lanes[lane].next;
        foreach (int n in next) if (n == g.way[i + 1]) return n;
        if (i + 2 < g.way.Count) foreach (int n in next) if (Fits(g, n, i + 1) && Ends(n, g.way[i + 2])) return n;
        foreach (int n in next) if (Fits(g, n, i + 1)) return n;
        return -1;
    }

    /// Is this the way across a junction that ends in exactly that lane?
    bool Ends(int connector, int lane) { var l = net.lanes[connector]; return l.IsConnector && l.next.Length > 0 && l.next[0] == lane; }

    /// Its way leaves from another lane of the street: the lane beside this one that is nearer to it. -1 = it is right here.
    int Wish(TrafficAgent g)
    {
        if (g.way.Count == 0) return -1;
        int i = WayIndex(g, g.lane), end = g.way.Count - 1; if (i < 0) return -1;
        var l = net.lanes[g.lane];
        // It stops at the end of its way, at the kerb: then it has to be exactly that lane.
        if (g.endS >= 0f && i >= end - 2 && g.lane != g.way[i] && !l.IsConnector && System.Array.FindIndex(l.next, n => Ends(n, g.way[end])) < 0)
        {
            for (int m = l.right, k = 0; m >= 0 && k < 8; m = net.lanes[m].right, k++) if (m == g.way[i]) return l.right;
            return l.left;
        }
        if (i >= end || Leads(g, g.lane, i)) return -1;
        for (int m = l.left, k = 0; m >= 0 && k < 8; m = net.lanes[m].left, k++) if (Leads(g, m, i)) return l.left;
        for (int m = l.right, k = 0; m >= 0 && k < 8; m = net.lanes[m].right, k++) if (Leads(g, m, i)) return l.right;
        return -1;
    }

    /// Another lane is under its wheels.
    void OnLane(TrafficAgent g) { if (g.way.Count == 0) return; int i = WayIndex(g, g.lane); if (i >= 0) g.wayAt = i; }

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
        float want = g.gap + Mathf.Max(0f, g.v * g.headway + g.v * (g.v - leaderV) / (2f * Mathf.Sqrt(g.Push * g.brake)));
        float q = want / gap, a = g.Push * (1f - q * q);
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
        limitA = r <= 1f ? g.Push * (1f - r * r * r * r) : -Mathf.Min(3f, (g.v - vmax) * 1.1f);
        reason = HoldReason.None;

        if (g.kerb == KerbMove.In) ToKerb(g);
        if (g.kerb != KerbMove.In || g.offset < g.halfWidth + 1.15f) FollowTraffic(g, look);
        bool wasHeld = g.held;
        g.held = false;
        AtJunction(g, look, dt);
        AtZebras(g, look);
        AtObstacles(g, look, dt);
        AtRoadEnd(g, look);
        AtGoal(g, look);
        g.free = limitA > 0.5f; if (g.rush > 0f) g.rush -= dt;
        if (g.hold > 0f) { g.hold -= dt; Limit(-6f, HoldReason.Obstacle); }

        // The first car needs a moment after the light turns green.
        if (g.held && reason == HoldReason.Light) g.goDelay = g.reaction;
        else if (wasHeld && !g.held && g.v < 0.3f && g.goDelay > 0f) { g.goDelay -= dt; g.held = true; Limit(-1f, HoldReason.Light); }

        g.wantA = Mathf.Clamp(limitA, -HardBrake, g.Push);
        g.why = g.wantA < 0.2f ? reason : HoldReason.None;
        g.stopped = g.v < 0.25f ? g.stopped + dt : 0f;
        if (g.held && g.v < 1f && g.arrive == 0f) g.arrive = time;
        if (g.why == HoldReason.Obstacle && g.v < 1.5f) g.blocked += dt; else g.blocked = Mathf.Max(0f, g.blocked - dt * 2f);
        if (g.blocked > g.patience && time > g.nextHonk) { g.nextHonk = time + Rnd(2.5f, 7f); honks.Add(g); }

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
                // Too fast to stop: go through. Otherwise stop, even if it had already decided to go.
                g.entered = g.v * g.v / (2f * Mathf.Max(0.5f, toLine)) > 3f;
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
                float myStart = Arrival(z.from - bumper, g.v, g.Push), myEnd = Arrival(z.to - myRear, Mathf.Max(g.v, 0.3f), g.Push * 0.8f);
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

            bool still = o.vel.sqrMagnitude < 1.2f;
            float keep = o.person ? 1.2f : still ? 3.5f : 0f;                             // distance to things that do not move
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
                float offsetThere = g.bias + (g.offset - g.bias) * Mathf.Exp(-Mathf.Max(0f, dist) / 9f);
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

    /// The place on its way where it was told to stop.
    void AtGoal(TrafficAgent g, float look)
    {
        if (g.endS < 0f) return;
        float d = ToGoal(g); if (d < look) Limit(StopIn(g, d), HoldReason.RoadEnd);
    }

    /// Metres that the front bumper still has to go to the place where this car was told to stop (TrafficAgent.endS). A big number when it is not on its way.
    public float ToGoal(TrafficAgent g)
    {
        float d = WayLeft(g); if (g.endS < 0f || d >= Far) return Far;
        int last = g.way[g.way.Count - 1];
        if (g.lane == last || !net.SideBySide(g.lane, last)) return d - (net.lanes[last].length - g.endS) - g.nose;
        net.lanes[last].Sample(g.endS, out var p, out _); net.lanes[g.lane].Project(p, out float s);              // beside it: in a bend the lanes are not equally long
        return s - g.s - g.nose;
    }

    // ------------------------------------------------------------------------ lane changes
    const float Across = 2.9f;                    // s, a car with physics moves over to the next lane

    void LaneChange(TrafficAgent g, float dt)
    {
        if (g.kerb != KerbMove.None) return;
        if (g.oldLane >= 0)
        {
            if (g.physical)
            {
                g.slid = Mathf.Min(1f, g.slid + dt / Across * Mathf.Clamp01(g.v / 5f));
                g.slide = Mathf.Lerp(g.slideFrom, g.bias, g.slid * g.slid * g.slid * (g.slid * (g.slid * 6f - 15f) + 10f));
                if (g.slid < 1f) return;
            }
            // The tail leaves the old lane last.
            net.lanes[g.lane].Sample(g.s, out _, out var along);
            float tailX = g.offset - Vector3.Dot(g.dir, Right(along)) * g.tail;
            if (Mathf.Abs(tailX - g.bias) < 0.75f && Mathf.Abs(g.offset - g.bias) < 0.75f) g.oldLane = -1;
            return;
        }
        g.changeCheck -= dt;
        if (g.changeCheck > 0f || g.physical && g.way.Count == 0 || g.Length > 6.5f) return;         // after a push it only wants its own lane back
        var l = net.lanes[g.lane];
        int wish = l.IsConnector ? -1 : Wish(g);
        g.changeCheck = wish >= 0 ? 0.3f : Rnd(0.7f, 1.6f);
        if (l.IsConnector || (l.left < 0 && l.right < 0)) return;
        float rest = roads.stopLine[g.lane] - g.s;
        bool stuck = g.why == HoldReason.Obstacle && g.v < 2f;
        if (rest < 22f + g.v * 2.6f + g.Length || (g.v < (wish >= 0 ? 1.5f : 4f) && !stuck) || g.s < 6f) return;
        for (int e = laneHead[g.lane]; e >= 0; e = places[e].next)                        // too close to pull out
        {
            float gap = places[e].rear - g.s - g.nose;
            if (places[e].front > g.s + g.nose && places[e].agent != g.index && gap < 5f + 1.6f * Mathf.Max(0f, g.v - places[e].v) + g.Length * 0.35f) return;
        }

        float now = g.wantA, best = stuck ? -1f : now + 0.45f;
        int to = -1, on = WayIndex(g, g.lane); if (on + 1 >= g.way.Count) on = -1;
        if (wish >= 0) { if (Try(g, wish) > -2.5f) to = wish; }
        else if (g.endS >= 0f && on < 0 && ToGoal(g) < Far) return;                       // it brakes for the place where it stops: no reason to pass anybody
        else
        {
            if (l.left >= 0 && (on < 0 || Leads(g, l.left, on))) { float a = Try(g, l.left); if (a > best) { best = a; to = l.left; } }
            if (l.right >= 0 && (on < 0 || Leads(g, l.right, on))) { float a = Try(g, l.right) - 0.1f; if (a > best) { best = a; to = l.right; } }
        }
        if (to < 0) return;

        net.lanes[to].Project(g.front, out float s);
        net.lanes[to].Sample(s, out var c, out var dir);
        g.oldLane = g.lane; g.lane = to; g.s = s; g.from = -1; g.routeCount = 0;
        g.offset = Vector3.Dot(g.front - c, Right(dir)); g.offsetSpeed = 0f; g.swerve = 0f;
        g.slide = g.slideFrom = g.offset; g.slid = 0f;
        g.connector = -1; g.committed = -1;
        OnLane(g); FillRoute(g, 60f);
        g.changeCheck = wish >= 0 ? 0.3f : Rnd(6f, 14f);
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
            if (gap < 6f) return -Far;
            if (gap < ahead) { ahead = gap; aheadV = Mathf.Max(0f, Vector3.Dot(o.vel, g.dir)); }
        }
        float vmax = roads.SafeSpeed(lane, s) * g.speedFactor, r = g.v / Mathf.Max(1f, vmax);
        float free = g.Push * (1f - r * r * r * r);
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
        g.v = Mathf.Max(0f, g.v + g.a * dt);
        if (g.v < 0.04f && g.wantA <= 0.05f) { g.v = 0f; g.a = Mathf.Min(0f, g.a); }
        float step = (before + g.v) * 0.5f * dt;
        g.s += step;
        while (g.s > net.lanes[g.lane].length) if (!NextLane(g)) { g.s = net.lanes[g.lane].length; g.v = 0f; break; }

        // Sideways: a soft spring, only as fast as the car rolls.
        float goal = g.swerve != 0f ? g.swerve : g.bias + 0.1f * Mathf.Sin(time * 0.23f + g.phase);
        // In a bend the nose swings out and the tail cuts in: share the lane between both.
        goal -= 0.5f * (g.wheelbase * 0.5f - g.nose) * Mathf.Tan(Mathf.Clamp(g.steer, -30f, 30f) * Mathf.Deg2Rad);
        float pull = (goal - g.offset) * 1.5f - g.offsetSpeed * 2.3f;
        g.offsetSpeed = Mathf.Clamp(g.offsetSpeed + pull * dt, -0.32f * g.v, 0.32f * g.v);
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

    bool NextLane(TrafficAgent g)
    {
        if (g.routeCount == 0) FillRoute(g, 40f);
        if (g.routeCount == 0) return false;
        g.s -= net.lanes[g.lane].length;
        g.from = g.lane;
        g.lane = g.route[0];
        for (int i = 1; i < g.routeCount; i++) g.route[i - 1] = g.route[i];
        g.routeCount--;
        g.oldLane = -1; OnLane(g);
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
        Vector3 off = frontAxle - c; off.y = 0f;
        if (g.oldLane >= 0) off -= Right(dir) * g.slide;                                     // on its way over to this lane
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
        g.s = s; g.oldLane = -1; OnLane(g);
        FillRoute(g, 60f);
        return true;
    }

    /// Where to steer when physics drives: a point on the way, d metres ahead.
    public Vector3 AimPoint(TrafficAgent g, float d)
    {
        PathPoint(g, d, out var p, out var dir);
        return p + Right(new Vector3(dir.x, 0f, dir.z).normalized) * (g.oldLane >= 0 ? g.slide : g.swerve != 0f ? g.swerve : g.bias);
    }
}
