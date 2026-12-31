#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// Long runs of the traffic and crowd logic without a scene. Used by the tests, on the test town and on the city.
public static class LifeChecks
{
    public struct Result
    {
        public int cars, people, overlaps, red, crossings, crossedRed, touched; public float worstStop, meanKmh; public string first;
        public override string ToString() => $"{cars} cars, {people} people: overlaps {overlaps}, red lights ignored {red}, longest stop {worstStop:F1} s, mean {meanKmh:F1} km/h, crossings {crossings}, on red {crossedRed}, people touched {touched}{(first != null ? ", first: " + first : "")}";
    }

    public static bool Overlap(TrafficAgent a, TrafficAgent b, float shrink = 0.03f)
    {
        Vector3 d = b.front + b.dir * ((b.nose - b.tail) * 0.5f) - a.front - a.dir * ((a.nose - a.tail) * 0.5f);
        if (Mathf.Abs(d.y) > 2f) return false;
        Vector3 ra = new Vector3(a.dir.z, 0f, -a.dir.x), rb = new Vector3(b.dir.z, 0f, -b.dir.x);
        float la = a.Length * 0.5f - shrink, lb = b.Length * 0.5f - shrink, wa = a.halfWidth - shrink, wb = b.halfWidth - shrink;
        for (int i = 0; i < 4; i++)
        {
            Vector3 x = i == 0 ? a.dir : i == 1 ? ra : i == 2 ? b.dir : rb;
            float ea = la * Mathf.Abs(Vector3.Dot(a.dir, x)) + wa * Mathf.Abs(Vector3.Dot(ra, x)), eb = lb * Mathf.Abs(Vector3.Dot(b.dir, x)) + wb * Mathf.Abs(Vector3.Dot(rb, x));
            if (Mathf.Abs(d.x * x.x + d.z * x.z) > ea + eb) return false;
        }
        return true;
    }

    /// block = something that stands in the way until blockUntil seconds, for example the player's car in a junction.
    public static Result Run(RoadNetwork net, int cars, int people, float seconds, int seed, Vector3? centre = null, float radius = 1e6f, TrafficSim.Obstacle? block = null, float blockUntil = 0f, float countFrom = 0f)
    {
        net.Prepare();
        var clock = new SignalClock(net); var sim = new TrafficSim(net, clock, seed); var crowd = new CrowdSim(net, sim, seed); var rnd = new System.Random(seed);
        var r = new Result();
        for (int t = 0; t < 40000 && r.cars < cars; t++)
        {
            var l = net.lanes[rnd.Next(net.lanes.Length)];
            if (l.IsConnector || l.length < 20f || l.next.Length == 0) continue;
            float s = 6f + (float)rnd.NextDouble() * (l.length - 16f);
            l.Sample(s, out var p, out _);
            if (centre.HasValue && (p - centre.Value).magnitude > radius) continue;
            if (block.HasValue && (p - block.Value.pos).magnitude < 25f) continue;
            if (!sim.IsFree(l.id, s, 0.85f, 3.6f, 5f)) continue;
            sim.Add(l.id, s, 0.83f, 2.5f, 0.85f, 3.6f); r.cars++;
        }
        for (int t = 0; t < 20000 && r.people < people && net.walk.Length > 1; t++)
        {
            int a = rnd.Next(net.walk.Length); var links = net.walk[a].links;
            if (links.Length == 0 || (centre.HasValue && (net.walk[a].pos - centre.Value).magnitude > radius)) continue;
            int b = links[rnd.Next(links.Length)];
            if (crowd.IsCrossing(a, b)) continue;
            crowd.Add(a, b, (float)rnd.NextDouble(), 1.05f + 0.5f * (float)rnd.NextDouble()); r.people++;
        }
        if (centre.HasValue) { sim.focus = crowd.focus = centre.Value; sim.useFocus = crowd.useFocus = true; }
        const float dt = 0.02f;
        int steps = Mathf.RoundToInt(seconds / dt); double way = 0; int counted = 0;
        var pairs = new HashSet<long>(); var last = new int[sim.agents.Count]; var waited = new float[sim.agents.Count]; var before = new WalkerState[crowd.people.Count];
        for (int i = 0; i < last.Length; i++) last[i] = sim.agents[i].lane;
        for (int k = 0; k < steps; k++)
        {
            float time = k * dt;
            clock.Step(dt);
            sim.crossers.Clear(); sim.obstacles.Clear(); crowd.Report(sim.crossers);
            foreach (var w in crowd.people) if (w.OnRoad) sim.obstacles.Add(new TrafficSim.Obstacle { pos = w.pos, dir = w.dir, vel = w.dir * w.speed, halfLength = 0.3f, halfWidth = 0.3f, person = true });
            if (block.HasValue && time < blockUntil) sim.obstacles.Add(block.Value);
            foreach (var w in crowd.people)
            {
                crowd.Step(w, dt);
                if (w.state == WalkerState.Cross && before[w.index] == WalkerState.WaitToCross)
                {
                    r.crossings++; var c = net.crosswalks[w.crosswalk];
                    if (clock.WalkTime(c.junction, c.walkGroup) <= 0f) r.crossedRed++;
                }
                before[w.index] = w.state;
            }
            sim.Step(dt, 2);
            if (time < countFrom) { for (int i = 0; i < last.Length; i++) last[i] = sim.agents[i].lane; continue; }
            counted++;
            foreach (var g in sim.agents)
            {
                way += g.v * dt;
                waited[g.index] = g.v < 0.25f && g.why != HoldReason.Light && g.why != HoldReason.RoadEnd ? waited[g.index] + dt : 0f;
                if (waited[g.index] > r.worstStop) r.worstStop = waited[g.index];
                if (g.lane != last[g.index])
                {
                    var l = net.lanes[g.lane];
                    if (l.IsConnector && time > 3f && g.v > 0.3f && clock.Color(l.junction, l.group) == SignalColor.Red) { r.red++; r.first ??= $"red light t={time:F1} car {g.index}"; }
                    last[g.index] = g.lane;
                }
            }
            if (k % 5 != 0) continue;
            for (int i = 0; i < sim.agents.Count; i++)
            {
                var g = sim.agents[i];
                for (int j = i + 1; j < sim.agents.Count; j++)
                    if ((g.front - sim.agents[j].front).sqrMagnitude < 400f && Overlap(g, sim.agents[j]) && pairs.Add(i * 100000L + j)) { r.overlaps++; r.first ??= $"overlap t={time:F1} {g.front}"; }
                foreach (var w in crowd.people)
                {
                    Vector3 q = w.pos - g.front - g.dir * ((g.nose - g.tail) * 0.5f);
                    if (Mathf.Abs(q.y) < 2f && Mathf.Abs(q.x * g.dir.z - q.z * g.dir.x) < g.halfWidth + 0.1f && Mathf.Abs(q.x * g.dir.x + q.z * g.dir.z) < g.Length * 0.5f + 0.1f && pairs.Add(1000000000L + i * 100000L + w.index)) { r.touched++; r.first ??= $"person touched t={time:F1} {w.pos} {w.state}"; }
                }
            }
        }
        r.meanKmh = r.cars > 0 && counted > 0 ? (float)(way / r.cars / (counted * dt) * 3.6) : 0f;
        return r;
    }

    /// Finds two ways across a junction that are green together although they come from crossing streets. Null = all fine.
    public static string CrossingGreen(RoadNetwork net)
    {
        net.Prepare();
        var roads = new RoadIndex(net);
        for (int j = 0; j < net.junctions.Length; j++)
        {
            var phases = net.junctions[j].phases;
            foreach (int a in roads.ConnectorsOf(j))
                foreach (var c in roads.ConflictsOf(a))
                {
                    var la = net.lanes[a]; var lb = net.lanes[c.lane];
                    if (a > c.lane || la.group < 0 || lb.group < 0) continue;
                    la.Sample(0f, out _, out var da); lb.Sample(0f, out _, out var db);
                    if (Mathf.Abs(Vector3.Dot(da, db)) > 0.75f) continue;                   // same or opposite direction: turning cars give way
                    if (Nearest(la, lb) > 2.3f) continue;                                   // they pass each other side by side (NetworkBuilder.Signals)
                    foreach (var p in phases)
                        if (System.Array.IndexOf(p.green, la.group) >= 0 && System.Array.IndexOf(p.green, lb.group) >= 0) return $"junction {j}: groups {la.group} and {lb.group} are green together";
                }
            for (int k = 0; k < net.crosswalks.Length; k++)
            {
                var cw = net.crosswalks[k];
                if (cw.junction != j || cw.walkGroup < 0) continue;
                foreach (int a in roads.ConnectorsOf(j))
                {
                    var l = net.lanes[a];
                    if (l.group < 0 || l.turn != TurnType.Straight) continue;
                    foreach (var z in roads.ZebrasOn(a))
                        if (z.crosswalk == k)
                            foreach (var p in phases)
                                if (System.Array.IndexOf(p.green, l.group) >= 0 && System.Array.IndexOf(p.walk, cw.walkGroup) >= 0) return $"junction {j}: walk group {cw.walkGroup} crosses the straight lane {a} of group {l.group}";
                }
            }
        }
        return null;
    }

    /// Metres between two ways where they are closest to each other.
    static float Nearest(RoadNetwork.Lane a, RoadNetwork.Lane b)
    {
        float least = float.MaxValue;
        for (float s = 0f; s <= a.length; s += 0.25f) { a.Sample(s, out var p, out _); least = Mathf.Min(least, b.Project(p, out _)); }
        return Mathf.Sqrt(least);
    }
}
#endif
