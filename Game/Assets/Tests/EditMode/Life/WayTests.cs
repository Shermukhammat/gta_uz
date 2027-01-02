using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// A car of the traffic that knows where it is going: a police patrol, or a car that drives by itself.
public class WayTests
{
    struct Trip { public bool there, left; public float seconds, metres, wanted; public int touched, changes; public string first; }

    /// One car drives from lane a to lane b among others. left = it took a wrong turn and another way had to be found.
    static Trip Drive(RoadNetwork net, int others, int a, int b, int seed, float limit, Vector3? around = null)
    {
        net.Prepare();
        var clock = new SignalClock(net); var sim = new TrafficSim(net, clock, seed); var rnd = new System.Random(seed); var finder = new LaneRoute(net) { room = 45f }; var way = new List<int>();
        var r = new Trip { wanted = finder.Find(a, 8f, b, 8f, way) };
        Assert.Greater(r.wanted, 0f, $"no way from {a} to {b}");
        var me = sim.Add(a, 8f, 0.83f, 2.5f, 0.85f, 3.6f); sim.Send(me, way);
        Vector3 mid = around ?? Vector3.zero;
        for (int t = 0, n = 0; t < 30000 && n < others; t++)
        {
            var l = net.lanes[rnd.Next(net.lanes.Length)]; if (l.IsConnector || l.length < 20f || l.next.Length == 0) continue;
            float s = 6f + (float)rnd.NextDouble() * (l.length - 16f); l.Sample(s, out var p, out _);
            if (around.HasValue && (p - mid).magnitude > 260f || !sim.IsFree(l.id, s, 0.85f, 3.6f, 5f)) continue;
            sim.Add(l.id, s, 0.83f, 2.5f, 0.85f, 3.6f); n++;
        }
        if (around.HasValue) { sim.focus = mid; sim.useFocus = true; }
        const float dt = 0.02f; int lane = me.lane; var history = new List<string>();
        for (int k = 0; k * dt < limit; k++)
        {
            clock.Step(dt); sim.Step(dt, 2); r.seconds = k * dt; r.metres += me.v * dt;
            if (k % 25 == 0) { string h = $"{me.lane}:{me.s:F0}/{net.lanes[me.lane].length:F0} v{me.v:F0} {me.why}"; if (history.Count == 0 || history[history.Count - 1] != h) history.Add(h); if (history.Count > 40) history.RemoveAt(0); }
            if (me.lane != lane) { if (me.oldLane == lane) r.changes++; lane = me.lane; }
            if (net.SideBySide(me.lane, b)) { r.there = true; break; }
            if (!sim.OnWay(me) && !net.lanes[me.lane].IsConnector)
            {
                r.left = true; r.first ??= $"wrong at {k * dt:F0} s: {string.Join(" ", history)} way {string.Join(" ", way.Select(w => $"{w}({net.lanes[w].length:F0}{(net.lanes[w].IsConnector ? net.lanes[w].turn.ToString()[0] : ' ')})"))}"; if (finder.Find(me.lane, me.s, b, 8f, way) < 0f) break;
                sim.Send(me, way);
            }
            if (k % 5 == 0) foreach (var g in sim.agents) if (g != me && g.active && (g.front - me.front).sqrMagnitude < 400f && LifeChecks.Overlap(g, me)) { r.touched++; r.first ??= $"t={r.seconds:F1} {me.front}"; }
        }
        return r;
    }

    static IEnumerable<int> Streets(RoadNetwork net) => net.lanes.Where(l => !l.IsConnector && l.length > 20f && l.next.Length > 0).Select(l => l.id);
    static bool Enters(RoadNetwork net, int lane) => net.lanes.Any(l => l.IsConnector && System.Array.IndexOf(l.next, lane) >= 0);

    [Test]
    public void ItTakesTheLaneItsWayLeavesFrom([Values(1, 2, 3)] int seed)
    {
        // In the test town only the left lane turns left and only the right one turns right.
        var net = TestTown.Build(); net.Prepare(); var all = Streets(net).ToList(); var rnd = new System.Random(seed); int trips = 0, changes = 0;
        while (trips < 12)
        {
            int a = all[rnd.Next(all.Count)], b = all[rnd.Next(all.Count)]; if (net.SideBySide(a, b) || !Enters(net, b)) continue;
            var r = Drive(net, 0, a, b, seed * 100 + trips, 150f); trips++; changes += r.changes;
            Assert.IsTrue(r.there, $"{a} to {b}: not there after {r.seconds:F0} s"); Assert.IsFalse(r.left, $"{a} to {b}: a wrong turn on an empty street"); Assert.Less(r.metres, r.wanted + 25f);
        }
        Assert.Greater(changes, 2, "some ways leave from the other lane");
    }

    [Test]
    public void ItArrivesThroughTraffic([Values(1, 2, 3, 4)] int seed)
    {
        var net = TestTown.Build(); net.Prepare(); var all = Streets(net).ToList(); var rnd = new System.Random(seed); int trips = 0, wrong = 0;
        while (trips < 8)
        {
            int a = all[rnd.Next(all.Count)], b = all[rnd.Next(all.Count)]; if (net.SideBySide(a, b) || !Enters(net, b)) continue;
            var r = Drive(net, 18, a, b, seed * 100 + trips, 240f); trips++; if (r.left) wrong++;
            Assert.IsTrue(r.there, $"{a} to {b}: not there after {r.seconds:F0} s"); Assert.AreEqual(0, r.touched, r.first);
        }
        Assert.LessOrEqual(wrong, 2, "wrong turns");
    }

    [Test]
    public void ItArrivesInTheCity()
    {
        var net = AssetDatabase.FindAssets("t:RoadNetwork", new[] { "Assets/Data" }).Select(g => AssetDatabase.LoadAssetAtPath<RoadNetwork>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(n => n && n.lanes.Length > 300);
        if (!net) Assert.Ignore("no city road network in this project");
        net.Prepare();
        var all = Streets(net).ToList(); var rnd = new System.Random(5); var finder = new LaneRoute(net) { room = 45f }; var way = new List<int>(); int trips = 0, wrong = 0, there = 0; string log = "";
        for (int t = 0; t < 400 && trips < 10; t++)
        {
            int a = all[rnd.Next(all.Count)], b = all[rnd.Next(all.Count)]; float m = finder.Find(a, 8f, b, 8f, way); if (m < 250f || m > 900f) continue;
            net.lanes[a].Sample(8f, out var p, out _);
            var r = Drive(net, 20, a, b, 40 + trips, 260f, p); trips++; if (r.left) wrong++; if (r.there) there++;
            log += $"{a}-{b}: {r.wanted:F0} m wanted, {r.metres:F0} m in {r.seconds:F0} s, {r.changes} lane changes{(r.left ? ", wrong turn" : "")}{(r.there ? "" : ", NOT THERE")} {r.first}\n"; Assert.AreEqual(0, r.touched, r.first);
        }
        Debug.Log("[Way] " + log);
        Assert.AreEqual(10, trips); Assert.GreaterOrEqual(there, 9, log); Assert.LessOrEqual(wrong, 2, log);
    }

    [Test]
    public void AfterItsWayItDrivesOnLikeEverybody()
    {
        var net = TestTown.Build(); net.Prepare(); var clock = new SignalClock(net); var sim = new TrafficSim(net, clock, 3); var all = Streets(net).ToList(); var way = new List<int>();
        int a = all[0], b = all.First(x => !net.SideBySide(x, a) && Enters(net, x) && new LaneRoute(net).Find(a, 8f, x, 8f, way) > 0f);
        var me = sim.Add(a, 8f, 0.83f, 2.5f, 0.85f, 3.6f); sim.Send(me, way); float driven = 0f; bool passed = false;
        for (int k = 0; k < 9000; k++) { clock.Step(0.02f); sim.Step(0.02f, 2); driven += me.v * 0.02f; passed |= net.SideBySide(me.lane, b); if (me.atRoadEnd) break; }
        Assert.IsTrue(passed); Assert.Greater(driven, 300f); Assert.IsFalse(sim.OnWay(me), "its way is over");
        sim.Remove(me); var next = sim.Add(a, 8f, 0.83f, 2.5f, 0.85f, 3.6f); Assert.AreSame(me, next); Assert.IsFalse(sim.OnWay(next), "the next car does not inherit it");
    }

    // ------------------------------------------------------------------------ a car with real physics that drives itself
    struct Ride { public bool there, left; public float worst, missed, seconds, side; public int changes, lane; }

    /// From lane a to a place on lane b, where its front bumper is to stop.
    static Ride Self(RoadNetwork net, string id, int a, int b, float place, int seed, float limit)
    {
        net.Prepare(); var clock = new SignalClock(net); var sim = new TrafficSim(net, clock, seed); var finder = new LaneRoute(net) { room = 45f }; var way = new List<int>(); var r = new Ride();
        Assert.Greater(finder.Find(a, 8f, b, place, way), 0f, $"no way from {a} to {b}");
        net.lanes[a].Sample(8f, out var p, out var d); const float dt = 0.02f; var bench = new DriveBench(id);
        try
        {
            var me = new TrafficCar(bench.car, bench.spec) { use = TrafficCar.Use.Physics }; var t = bench.car.transform;
            bench.Place(p - d * me.frontZ, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg); bench.SetSpeed(20f);
            var g = sim.Add(a, 8f, me.halfWidth, me.frontZ - me.rearZ, me.nose, me.tail, 5.5f); g.physical = true; g.speedFactor = 1.2f; g.accel = 2.6f; g.brake = 2.7f;
            me.agent = g; me.sim = sim; bench.car.Driver = me; sim.Send(g, way); g.endS = place; int lane = a; float still = 0f;
            for (int k = 0; k * dt < limit && still < 1f; k++)
            {
                clock.Step(dt); r.seconds = k * dt; r.worst = Mathf.Max(r.worst, sim.Follow(g, t.TransformPoint(new Vector3(0f, 0f, me.frontZ)), t.forward, bench.car.ForwardSpeed));
                sim.Step(dt, 2); bench.car.Tick(dt); Physics.Simulate(dt); r.side = Mathf.Max(r.side, Mathf.Abs(bench.YawRate * bench.Forward));
                if (g.lane != lane) { if (g.oldLane == lane) r.changes++; lane = g.lane; }
                if (!sim.OnWay(g) && sim.ToGoal(g) >= TrafficSim.Far && !net.lanes[g.lane].IsConnector) { r.left = true; break; }
                still = sim.ToGoal(g) < 3f && Mathf.Abs(bench.Forward) < 0.1f ? still + dt : 0f;
            }
            r.there = still >= 1f; net.lanes[b].Project(t.TransformPoint(new Vector3(0f, 0f, me.frontZ + me.nose)), out float s); r.missed = s - place; r.lane = g.lane;
        }
        finally { bench.Dispose(); }
        return r;
    }

    [Test]
    public void ARealCarChangesLanesAndStopsAtItsPlace([Values("tesla", "damas", "malibu2")] string id)
    {
        var net = TestTown.Build(); net.Prepare(); var all = Streets(net).ToList(); var rnd = new System.Random(id.Length); int trips = 0, changes = 0; string log = "";
        while (trips < 6)
        {
            int a = all[rnd.Next(all.Count)], b = all[rnd.Next(all.Count)]; if (net.SideBySide(a, b) || !Enters(net, b)) continue;
            var r = Self(net, id, a, b, net.lanes[b].length * 0.5f, 7 * trips + 3, 140f); trips++; changes += r.changes;
            log += $"{a}-{b}: {r.seconds:F0} s, {r.changes} lane changes, at most {r.worst:F2} m beside its line, sideways {r.side:F1} m/s2, stops {r.missed:F2} m too far on lane {r.lane}\n";
            Assert.IsFalse(r.left, $"{a} to {b}: a wrong turn\n{log}"); Assert.IsTrue(r.there, $"{a} to {b}: does not stand at its place\n{log}");
            Assert.Less(r.worst, 2.2f, log); Assert.Less(r.side, 6.5f, log); Assert.Less(Mathf.Abs(r.missed), 1.2f, log); Assert.AreEqual(b, r.lane, log);
        }
        Debug.Log("[Self] " + id + "\n" + log); Assert.Greater(changes, 1, "some ways leave from the other lane");
    }
}
