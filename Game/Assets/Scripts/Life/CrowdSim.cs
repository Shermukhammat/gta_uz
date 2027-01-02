using System.Collections.Generic;
using UnityEngine;

/// The brain of all NPC people, without scene objects: they follow the walk graph, wait for the light or a gap,
/// stop to chat or phone, step out of each other's way, jump back from fast cars, fall when hit and get up again.
public class CrowdSim
{
    /// Something people must not be hit by: the player's car, a car in a crash.
    public struct Threat { public Vector3 pos, dir, vel; public float halfLength, halfWidth; }
    public struct Hit { public Walker who; public int threat; public float speed; }

    public readonly RoadNetwork net;
    public readonly TrafficSim traffic;                    // may be null
    public readonly List<Walker> people = new List<Walker>();
    public readonly List<Threat> threats = new List<Threat>(8);
    public readonly List<Hit> hits = new List<Hit>(8);     // filled by Step, read and cleared by the owner
    public Vector3 focus; public bool useFocus;
    public Vector3 player; public bool playerOnFoot;       // people walk around the player

    struct Way { public int node, crosswalk; }
    struct LaneAtZebra { public int lane; public float s, at; }
    readonly Way[][] ways;
    readonly List<LaneAtZebra>[] zebraLanes;
    readonly System.Random rnd;
    const float BodyRadius = 0.28f;

    public CrowdSim(RoadNetwork net, TrafficSim traffic, int seed = 1)
    {
        this.net = net; this.traffic = traffic;
        rnd = new System.Random(seed);
        int n = net.walk.Length;
        var list = new List<Way>[n];
        for (int i = 0; i < n; i++)
        {
            list[i] = new List<Way>(4);
            foreach (int k in net.walk[i].links) if (k >= 0 && k < n && k != i) list[i].Add(new Way { node = k, crosswalk = -1 });
        }
        for (int c = 0; c < net.crosswalks.Length; c++)
        {
            var w = net.crosswalks[c];
            if (w.a < 0 || w.b < 0 || w.a >= n || w.b >= n) continue;
            SetCross(list[w.a], w.b, c); SetCross(list[w.b], w.a, c);
        }
        ways = new Way[n][];
        for (int i = 0; i < n; i++) ways[i] = list[i].ToArray();

        zebraLanes = new List<LaneAtZebra>[net.crosswalks.Length];
        for (int i = 0; i < zebraLanes.Length; i++) zebraLanes[i] = new List<LaneAtZebra>(4);
        if (traffic != null)
            foreach (var l in net.lanes)
                foreach (var z in traffic.roads.ZebrasOn(l.id)) zebraLanes[z.crosswalk].Add(new LaneAtZebra { lane = l.id, s = z.s, at = z.at });
    }

    static void SetCross(List<Way> list, int node, int crosswalk)
    {
        list.RemoveAll(w => w.node == node);
        list.Add(new Way { node = node, crosswalk = crosswalk });
    }

    float Rnd(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
    static Vector3 Right(Vector3 d) => new Vector3(d.z, 0f, -d.x);
    static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // ======================================================================== people in and out
    Walker New(float pace)
    {
        Walker w = null;
        foreach (var x in people) if (!x.active) { w = x; break; }
        if (w == null) { w = new Walker { index = people.Count }; people.Add(w); }
        w.Clear();
        w.active = true;
        w.pace = pace; w.phase = Rnd(0f, 100f); w.keepRight = Rnd(0.15f, 0.9f);
        w.careful = rnd.NextDouble() < 0.75; w.nextStop = Rnd(15f, 90f);
        return w;
    }

    /// Puts a person on the pavement between two linked nodes. t = 0..1.
    public Walker Add(int from, int to, float t, float pace)
    {
        var w = New(pace);
        w.from = from; w.to = to;
        Vector3 a = net.walk[from].pos, b = net.walk[to].pos, d = Flat(b - a);
        w.at = d.magnitude * t;
        w.dir = d.sqrMagnitude > 0.01f ? d.normalized : Vector3.forward;
        w.pos = Vector3.Lerp(a, b, t) + Right(w.dir) * Mathf.Min(w.keepRight, net.walk[from].width * 0.35f);
        w.speed = pace;
        return w;
    }

    /// A person that stands somewhere for a while (bus stop, shop, a chat), then walks on.
    public Walker AddStanding(Vector3 pos, Vector3 lookAt, StandStyle style, float seconds, float pace)
    {
        int n = NearestNode(pos, 30f);
        if (n < 0) return null;
        var w = New(pace);
        w.from = n; w.to = ways[n][0].node;
        w.pos = pos; w.look = lookAt; w.stand = style; w.state = WalkerState.Stand; w.timer = seconds;
        Vector3 d = Flat(lookAt - pos); if (d.sqrMagnitude > 0.01f) w.dir = d.normalized;
        return w;
    }

    /// Somebody who appears at a place off the graph, for example a driver who was pulled out of a car.
    public Walker AddAt(Vector3 pos, Vector3 dir, float pace, float hurry)
    {
        int n = Closest(pos);
        if (n < 0) return null;
        var w = New(pace);
        w.from = n; w.to = n; w.pos = pos; w.dir = Flat(dir).normalized; w.hurry = hurry;
        return w;
    }

    public void Remove(Walker w) => w.Clear();

    public bool IsCrossing(int from, int to)
    {
        foreach (var w in ways[from]) if (w.node == to) return w.crosswalk >= 0;
        return false;
    }

    readonly List<int> near = new List<int>(64);
    public int NearestNode(Vector3 p, float radius)
    {
        net.WalkNodesNear(p, radius, near);
        int best = -1; float bestD = radius * radius;
        foreach (int i in near)
        {
            float d = (net.walk[i].pos - p).sqrMagnitude;
            if (d < bestD && ways[i].Length > 0) { bestD = d; best = i; }
        }
        return best;
    }

    /// The closest one, however far it is: somebody may work outside the city (the man with the fuel truck at the hangar, 300 m from the last pavement).
    int Closest(Vector3 p)
    {
        int best = NearestNode(p, 60f); if (best >= 0) return best;
        float bestD = float.MaxValue;
        for (int i = 0; i < ways.Length; i++) { float d = (net.walk[i].pos - p).sqrMagnitude; if (d < bestD && ways[i].Length > 0) { bestD = d; best = i; } }
        return best;
    }

    /// The closest place on a pavement: not a corner of the net, but the next point of the way between two. False = none within radius.
    public bool NearestPavement(Vector3 p, float radius, out Vector3 at)
    {
        net.WalkNodesNear(p, radius + 20f, near); float best = radius * radius; at = p; bool any = false;
        foreach (int i in near) foreach (int j in net.walk[i].links)
        {
            if (j < i || IsCrossing(i, j)) continue;
            Vector3 a = net.walk[i].pos, d = net.walk[j].pos - a; float l = d.sqrMagnitude;
            Vector3 q = a + d * (l > 0.01f ? Mathf.Clamp01(Vector3.Dot(p - a, d) / l) : 0f);
            float m = Flat(q - p).sqrMagnitude; if (m < best) { best = m; at = q; any = true; }
        }
        return any;
    }

    // ======================================================================== one step
    /// Moves one person by dt. The owner decides how often: every frame when close, less often far away.
    public void Step(Walker w, float dt)
    {
        w.hurry = Mathf.Max(0f, w.hurry - dt);
        if (w.stagger > 0f && w.state < WalkerState.Fallen)
        {
            w.stagger -= dt; w.push = Vector3.MoveTowards(w.push, Vector3.zero, 6f * dt); w.pos += w.push * dt; w.speed = 0f;
            return;
        }
        if (w.state < WalkerState.Fallen && Danger(w, dt)) return;
        switch (w.state)
        {
            case WalkerState.Walk:
            case WalkerState.Cross: Walk(w, dt); break;
            case WalkerState.WaitToCross: Wait(w, dt); break;
            case WalkerState.Stand: Stand(w, dt); break;
            case WalkerState.Errand: Errand(w, dt); break;
            case WalkerState.Dodge: Dodge(w, dt); break;
            case WalkerState.Fallen:
                w.push = Vector3.MoveTowards(w.push, Vector3.zero, 7f * dt);
                w.pos += w.push * dt; w.speed = w.push.magnitude;
                w.timer -= dt;
                if (w.timer <= 0f && !w.down) { w.state = WalkerState.GetUp; w.timer = 2.2f; w.speed = 0f; }
                break;
            case WalkerState.GetUp:
                w.timer -= dt;
                if (w.timer <= 0f) { w.hurry = Rnd(3f, 7f); Resume(w); }
                break;
        }
    }

    /// Back to the walk graph after something unusual.
    void Resume(Walker w)
    {
        w.side = 0f; w.speed = 0.3f;
        if (w.path.Count > 0) { w.state = WalkerState.Errand; return; }
        w.state = w.crosswalk >= 0 ? WalkerState.Cross : WalkerState.Walk;
        if (w.crosswalk >= 0) w.hurry = Mathf.Max(w.hurry, 4f);
    }

    // The stretch of pavement or zebra a person is on
    Vector3 a, b, along, right; float len;
    void Edge(Walker w)
    {
        a = net.walk[w.from].pos; b = net.walk[w.to].pos;
        Vector3 d = Flat(b - a);
        len = d.magnitude;
        along = len > 0.05f ? d / len : w.dir; right = Right(along);
        w.at = len > 0.05f ? Vector3.Dot(w.pos - a, along) : len;
    }

    void Walk(Walker w, float dt)
    {
        Edge(w);
        bool there = w.from == w.to ? Flat(b - w.pos).sqrMagnitude < 0.8f : w.at > len - 0.7f;
        if (there)
        {
            Arrive(w);
            if (w.state == WalkerState.WaitToCross) return;
            Edge(w);
        }
        bool cross = w.state == WalkerState.Cross;

        // Speed: relaxed, faster on the road, running when frightened or when the light is about to change.
        float want = w.pace * (cross ? 1.12f : 1f);
        if (cross)
        {
            var c = net.crosswalks[w.crosswalk];
            if (Lit(c) && traffic.lights.WalkTime(c.junction, c.walkGroup) - 1f < (len - w.at) / Mathf.Max(0.5f, want)) want = Mathf.Max(want, 2.7f);
        }
        if (w.hurry > 0f) want = Mathf.Max(want, 3.1f);
        Avoid(w, dt, ref want);

        float width = Mathf.Lerp(net.walk[w.from].width, net.walk[w.to].width, len > 0.1f ? w.at / len : 0f);
        float x = Mathf.Min(w.keepRight, width * 0.36f) + 0.12f * Mathf.Sin(w.phase + w.at * 0.13f) + w.side;
        x = Mathf.Clamp(x, 0.25f - width * 0.5f, width * 0.5f - 0.15f);
        Vector3 aim = w.from == w.to ? b : a + along * Mathf.Min(len, w.at + 1.4f) + right * x;
        Vector3 go = Flat(aim - w.pos);
        if (go.sqrMagnitude > 1e-4f)
        {
            go = go.normalized;
            Turn(w, go, dt, 300f);
            want *= Mathf.Clamp(0.35f + 0.65f * Vector3.Dot(w.dir, go), 0.2f, 1f);     // slower in sharp turns, no sliding sideways
        }
        w.speed = Mathf.MoveTowards(w.speed, want, dt * (want > w.speed ? 2.2f : 3.5f));
        w.pos += w.dir * (w.speed * dt);
        float y = Mathf.Lerp(a.y, b.y, len > 0.1f ? w.at / len : 0f);
        w.pos.y = cross && w.at > 0.8f && w.at < len - 0.8f ? y - 0.15f : y;           // the road is lower than the pavement

        if (cross || w.hurry > 0f || w.from == w.to) return;
        w.nextStop -= dt;
        if (w.nextStop > 0f || w.at < 1.5f || w.at > len - 1.5f) return;
        w.nextStop = Rnd(50f, 160f);
        w.state = WalkerState.Stand; w.timer = Rnd(6f, 16f);
        w.stand = rnd.NextDouble() < 0.55 ? StandStyle.Phone : StandStyle.LookAround;
        w.look = w.pos + w.dir * 3f - right * (w.stand == StandStyle.LookAround ? 4f : 0f);
    }

    void Turn(Walker w, Vector3 to, float dt, float degreesPerSecond)
    {
        float now = Mathf.Atan2(w.dir.x, w.dir.z) * Mathf.Rad2Deg, goal = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
        float d = Mathf.DeltaAngle(now, goal);
        float step = Mathf.Min(Mathf.Abs(d), Mathf.Min(degreesPerSecond, 60f + Mathf.Abs(d) * 6f) * dt);
        float yaw = (now + Mathf.Sign(d) * step) * Mathf.Deg2Rad;
        w.dir = new Vector3(Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
    }

    void Arrive(Walker w)
    {
        if (w.state == WalkerState.Cross) { w.state = WalkerState.Walk; w.crosswalk = -1; w.hurry = Mathf.Min(w.hurry, 1f); }
        int here = w.to, back = w.from;
        var options = ways[here];
        if (options.Length == 0) { w.to = back; w.from = here; return; }
        float sum = 0f;
        for (int i = 0; i < options.Length; i++) sum += Weight(here, back, options[i]);
        float r = (float)rnd.NextDouble() * sum; int pick = 0;
        for (int i = 0; i < options.Length; i++) { pick = i; r -= Weight(here, back, options[i]); if (r <= 0f) break; }
        w.from = here; w.to = options[pick].node;
        w.crosswalk = options[pick].crosswalk;
        if (w.crosswalk >= 0) { w.state = WalkerState.WaitToCross; w.timer = 0f; }
    }

    float Weight(int here, int back, Way o)
    {
        float w = o.node == back ? 0.02f : 1f;
        if (o.crosswalk >= 0) w *= 0.55f;
        if (!useFocus) return w;
        Vector3 to = Flat(focus - net.walk[here].pos); float far = to.magnitude;
        if (far > 30f) w *= 1f + 0.8f * Vector3.Dot(Flat(net.walk[o.node].pos - net.walk[here].pos).normalized, to / far);
        return w;
    }

    // ------------------------------------------------------------------------ crossing
    bool Lit(RoadNetwork.Crosswalk c) => c.walkGroup >= 0 && traffic != null && traffic.lights.HasLights(c.junction);

    void Wait(Walker w, float dt)
    {
        Edge(w);
        // Side by side at the kerb, not all on the same spot.
        Vector3 spot = a + right * (((w.index * 7) % 5 - 2) * 0.55f) - along * (0.15f + 0.45f * ((w.index * 3) % 3));
        Vector3 go = Flat(spot - w.pos);
        float d = go.magnitude;
        w.speed = Mathf.MoveTowards(w.speed, d > 0.25f ? Mathf.Min(w.pace, d * 2f) : 0f, dt * 4f);
        if (d > 0.25f) { Turn(w, go / d, dt, 300f); w.pos += w.dir * (w.speed * dt); }
        else Turn(w, along, dt, 180f);
        w.pos.y = a.y;
        w.timer += dt;
        if (w.timer < 0.5f + (w.index % 4) * 0.25f || !MayCross(w)) return;
        w.state = WalkerState.Cross; w.speed = Mathf.Max(w.speed, 0.4f);
    }

    bool MayCross(Walker w)
    {
        var c = net.crosswalks[w.crosswalk];
        float pace = w.pace * 1.12f;
        if (PlayerComes(pace)) return false;
        if (Lit(c)) return traffic.lights.WalkTime(c.junction, c.walkGroup) > len / pace * 0.8f + 1f;
        if (traffic == null) return true;

        bool fromA = w.from == c.a;
        float calm = w.careful ? 1.6f : 0.9f;
        foreach (var z in zebraLanes[w.crosswalk])
        {
            float walk = fromA ? z.at : len - z.at;                                    // to the middle of that lane
            float inAt = Mathf.Max(0f, walk - 1.6f) / pace, outAt = (walk + 1.6f) / pace;
            foreach (var g in traffic.agents)
            {
                if (!g.active || g.v < 0.4f) continue;
                float d = DistanceTo(g, z.lane, z.s) - RoadIndex.ZebraHalf - g.nose;
                if (d > 90f || d < -g.Length - 4f) continue;
                if (g.why == HoldReason.Zebra && g.v * g.v / (2f * Mathf.Max(0.5f, d)) < 3f) continue;   // it is stopping for us
                float carIn = Mathf.Max(0f, d) / g.v, carOut = (d + 4f + g.Length) / g.v;
                if (carIn < outAt + calm && carOut > inAt - 0.4f) return false;
            }
        }
        return true;
    }

    /// Metres along the route of a car to a place on a lane, or a big number.
    float DistanceTo(TrafficAgent g, int lane, float s)
    {
        float d = -g.s; int l = g.lane;
        for (int k = 0; ; k++)
        {
            if (l == lane) return d + s;
            d += net.lanes[l].length;
            if (k >= g.routeCount || d > 100f) return 1e6f;
            l = g.route[k];
        }
    }

    /// Would the player's car arrive while somebody is on this road?
    bool PlayerComes(float pace)
    {
        for (int i = 0; i < threats.Count; i++)
        {
            var t = threats[i];
            float v = t.vel.magnitude;
            Vector3 to = Flat((a + b) * 0.5f - t.pos);
            float d = to.magnitude;
            if (d < len * 0.5f + 1f) return true;                                      // stands on the zebra
            if (v < 1.5f || d > 70f || Vector3.Dot(to / d, t.vel / v) < 0.75f) continue;
            if ((d - len * 0.5f) / v < len / pace + 1f) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------------ standing
    void Stand(Walker w, float dt)
    {
        w.speed = Mathf.MoveTowards(w.speed, 0f, 4f * dt);
        w.pos += w.dir * (w.speed * dt);
        Vector3 d = Flat(w.look - w.pos);
        if (d.sqrMagnitude > 0.05f && w.speed < 0.2f) Turn(w, d.normalized, dt, 140f);
        w.timer -= dt;
        if (w.timer > 0f && w.hurry <= 0f) return;
        w.state = WalkerState.Walk; w.crosswalk = -1;
        Edge(w);
        if (w.from != w.to && Mathf.Abs(Vector3.Dot(w.pos - a, right)) > 3f) w.to = w.from;   // back to the pavement first
    }

    // ------------------------------------------------------------------------ errands
    /// Sends somebody along points of his own, off the pavement graph. At the end he stands and arrived = true.
    public void Send(Walker w, List<Vector3> way)
    {
        w.path.Clear(); w.path.AddRange(way); w.step = 0; w.arrived = false;
        w.crosswalk = -1; w.side = w.hurry = w.sprint = 0f; w.state = WalkerState.Errand;
    }

    /// The errand is over: back to the nearest pavement and on with the walk.
    public void Release(Walker w)
    {
        w.path.Clear(); w.arrived = false; w.crosswalk = -1; w.side = 0f;
        int n = Closest(w.pos);
        if (n >= 0) { w.from = w.to = n; }
        w.state = WalkerState.Walk;
    }

    void Errand(Walker w, float dt)
    {
        if (w.arrived || w.path.Count == 0) { w.speed = Mathf.MoveTowards(w.speed, 0f, 5f * dt); return; }
        Vector3 to = Flat(w.path[w.step] - w.pos);
        float d = to.magnitude; bool last = w.step == w.path.Count - 1;
        if (d < (last ? 0.10f : 0.35f)) { if (last) { w.arrived = true; w.speed = 0f; } else w.step++; return; }
        to /= d;
        Turn(w, to, dt, 420f);
        float straight = Mathf.Clamp(Vector3.Dot(w.dir, to), 0.12f, 1f), want = Mathf.Max(w.hurry > 0f ? Mathf.Max(3f, w.sprint) : w.pace, 1.1f) * straight;
        if (last) want = Mathf.Min(want, 0.35f + d * 2.2f);
        w.speed = Mathf.MoveTowards(w.speed, want, dt * 4f);
        // Close to a point he goes straight to it, so that nobody runs in circles.
        Vector3 go = d < 0.6f ? Vector3.Slerp(w.dir, to, 0.75f) : w.dir;
        w.pos += Vector3.ClampMagnitude(go * (w.speed * dt), d);
        float y = w.path[w.step].y; w.pos.y = Mathf.MoveTowards(w.pos.y, y, dt * 1.2f);
    }

    // ------------------------------------------------------------------------ others in the way
    void Avoid(Walker w, float dt, ref float want)
    {
        float goal = 0f;
        for (int i = 0; i <= people.Count; i++)
        {
            Vector3 o; float ov = 0f;
            if (i == people.Count) { if (!playerOnFoot) break; o = player; }
            else
            {
                var p = people[i];
                if (p == w || !p.active) continue;
                o = p.pos; ov = p.speed * Vector3.Dot(p.dir, along);
            }
            Vector3 r = o - w.pos;
            if (r.x * r.x + r.z * r.z > 12f || Mathf.Abs(r.y) > 1.5f) continue;
            float ahead = Vector3.Dot(r, along), x = Vector3.Dot(r, right);
            if (ahead < 0.05f || Mathf.Abs(x) > 0.75f) continue;
            if (w.speed - ov < 0.05f && ahead > 1f) continue;                          // walks on in front of me, just as fast
            float push = (0.8f - Mathf.Abs(x)) * (x > 0f || (x == 0f && w.index % 2 == 0) ? -1f : 1f);
            if (ov < -0.2f) push = 0.8f - x;                                           // comes towards me: both keep right
            if (Mathf.Abs(push) > Mathf.Abs(goal)) goal = push;
            if (ahead < 0.75f && Mathf.Abs(x) < 0.4f) want = Mathf.Min(want, Mathf.Max(0.15f, ov));
        }
        w.side = Mathf.MoveTowards(w.side, Mathf.Clamp(goal, -1.1f, 1.1f), dt * 1.3f);
    }

    // ------------------------------------------------------------------------ cars
    /// Jump back, get pushed or fall. Returns true when the state was changed.
    bool Danger(Walker w, float dt)
    {
        for (int i = 0; i < threats.Count; i++)
        {
            var t = threats[i];
            Vector3 r = w.pos - t.pos;
            if (Mathf.Abs(r.y) > 2f) continue;
            r.y = 0f;
            Vector3 vel = Flat(t.vel);
            float v = vel.magnitude, reach = t.halfLength + 2f + v * 1.6f;
            if (r.sqrMagnitude > reach * reach) continue;
            Vector3 side = Right(t.dir);
            float x = Vector3.Dot(r, side), z = Vector3.Dot(r, t.dir);
            float inX = t.halfWidth + BodyRadius - Mathf.Abs(x), inZ = t.halfLength + BodyRadius - Mathf.Abs(z);
            if (inX > 0f && inZ > 0f)
            {
                if (v > 2.2f) { Fall(w, i, vel, v, side * Mathf.Sign(x)); return true; }
                // A slow car shoves people out of its way.
                w.pos += inX < inZ ? side * (Mathf.Sign(x) * Mathf.Min(inX, 3f * dt)) : t.dir * (Mathf.Sign(z) * Mathf.Min(inZ, 3f * dt));
            }
            if (v < 3f || w.state == WalkerState.Dodge) continue;
            float when = Vector3.Dot(r, vel) / (v * v);                                // seconds until it is next to me
            if (when < 0f || when > 1.25f) continue;
            float miss = Vector3.Dot(r - vel * when, side);
            if (Mathf.Abs(miss) > t.halfWidth + 0.85f) continue;
            float way = Mathf.Abs(miss) < 0.15f ? (w.index % 2 == 0 ? 1f : -1f) : Mathf.Sign(miss);
            w.push = side * (way * 4.2f);
            w.state = WalkerState.Dodge; w.timer = 0.62f; w.speed = 4.2f; w.look = t.pos;
            return true;
        }
        return false;
    }

    void Fall(Walker w, int threat, Vector3 vel, float v, Vector3 away)
    {
        w.push = vel * 0.85f + away * (Mathf.Min(v, 9f) * 0.25f);
        w.push *= Mathf.Min(1f, 14f / Mathf.Max(0.1f, w.push.magnitude));
        w.fellForward = Vector3.Dot(w.dir, vel) > 0f;
        w.dir = w.push.normalized * (w.fellForward ? 1f : -1f);                        // falls along the push, on the face or on the back
        w.state = WalkerState.Fallen; w.timer = Rnd(2.6f, 4.2f) + v * 0.08f; w.speed = w.push.magnitude;
        hits.Add(new Hit { who = w, threat = threat, speed = v });
    }

    /// Somebody is knocked over by a shot and stays where he falls.
    public void Down(Walker w, Vector3 dir, float push)
    {
        dir = Flat(dir); dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : -w.dir;
        w.fellForward = Vector3.Dot(w.dir, dir) > 0f;
        w.dir = w.fellForward ? dir : -dir; w.push = dir * push;
        w.state = WalkerState.Fallen; w.timer = 0f; w.down = true; w.speed = push;
    }

    /// Runs away from this place for some seconds: turns round when the way leads towards it.
    public void Flee(Walker w, Vector3 from, float seconds)
    {
        if (w.state > WalkerState.Stand) return;
        w.hurry = Mathf.Max(w.hurry, seconds);
        if (w.state == WalkerState.WaitToCross) { w.state = WalkerState.Walk; w.crosswalk = -1; w.to = w.from; }
        Vector3 to = Flat(from - w.pos);
        if (w.state == WalkerState.Walk && w.from != w.to && to.sqrMagnitude > 1f && Vector3.Dot(Flat(net.walk[w.to].pos - w.pos), to) > 0f) (w.from, w.to) = (w.to, w.from);
    }

    void Dodge(Walker w, float dt)
    {
        Vector3 look = Flat(w.look - w.pos);
        if (look.sqrMagnitude > 0.01f) Turn(w, look.normalized, dt, 500f);             // keeps looking at the car
        float k = Mathf.Clamp01(w.timer / 0.62f);
        w.pos += w.push * (k * dt);
        w.speed = w.push.magnitude * k;
        w.timer -= dt;
        if (w.timer > -0.5f) return;                                                   // stands still for a moment
        Resume(w);
    }

    // ======================================================================== for the traffic
    /// Tells the cars who is on or at a crosswalk.
    public void Report(List<TrafficSim.Crosser> to)
    {
        foreach (var w in people)
        {
            if (!w.active || w.crosswalk < 0) continue;
            bool waits = w.state == WalkerState.WaitToCross;
            if (!waits && !w.OnRoad) continue;
            var c = net.crosswalks[w.crosswalk];
            Vector3 start = net.walk[c.a].pos, d = Flat(net.walk[c.b].pos - start);
            float length = d.magnitude;
            bool toB = w.to == c.b;
            to.Add(new TrafficSim.Crosser
            {
                crosswalk = w.crosswalk, waiting = waits, way = toB ? 1f : -1f, speed = waits ? 0f : Mathf.Max(0.4f, w.speed),
                at = waits ? (toB ? 0f : length) : Vector3.Dot(w.pos - start, d / Mathf.Max(0.1f, length))
            });
        }
    }
}
