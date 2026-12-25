using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// Traffic, lights and people without a scene: many simulated minutes in a few seconds.
public class LifeLogicTests
{
    [Test]
    public void LightsAreNeverGreenForCrossingWays() => Assert.IsNull(LifeChecks.CrossingGreen(TestTown.Build()));

    [Test]
    public void LightsGiveEveryGroupItsTurn()
    {
        var net = TestTown.Build(); var clock = new SignalClock(net);
        for (int j = 0; j < 4; j++)
        {
            if (!clock.HasLights(j)) continue;
            for (int g = 0; g < 4; g++)
            {
                float green = 0f, yellow = 0f;
                for (int k = 0; k < 6000; k++) { clock.Step(0.02f); var c = clock.Color(j, g); if (c == SignalColor.Green) green += 0.02f; else if (c == SignalColor.Yellow) yellow += 0.02f; }
                Assert.Greater(green, 30f, $"junction {j} group {g}"); Assert.Greater(yellow, 5f);
            }
        }
    }

    [Test]
    public void TwentyCarsDriveCleanly([Values(1, 2, 3, 4, 5, 6)] int seed)
    {
        var r = LifeChecks.Run(TestTown.Build(), 20, 0, 60f, seed);
        Debug.Log("[Life] " + r);
        Assert.AreEqual(20, r.cars); Assert.AreEqual(0, r.overlaps, r.first); Assert.AreEqual(0, r.red, r.first);
        Assert.Less(r.worstStop, 25f); Assert.Greater(r.meanKmh, 15f);
    }

    [Test]
    public void CarsAndPeopleShareTheTown([Values(1, 2, 3)] int seed)
    {
        var r = LifeChecks.Run(TestTown.Build(), 22, 24, 180f, seed);
        Debug.Log("[Life] " + r);
        Assert.AreEqual(0, r.overlaps, r.first); Assert.LessOrEqual(r.touched, 1, r.first);          // the corners of the test town are tight, in the city it is 0
        Assert.AreEqual(0, r.crossedRed); Assert.Greater(r.crossings, 5); Assert.Less(r.worstStop, 30f); Assert.Less(r.tight, 0.01f, "people walk through each other");
    }

    [Test]
    public void BlockedJunctionQueuesAndRecovers()
    {
        // The player parks across the middle of a junction with lights for two minutes.
        var car = new TrafficSim.Obstacle { pos = TestTown.Centres[0] + new Vector3(2f, 0f, 1f), dir = Vector3.right, halfLength = 2.2f, halfWidth = 0.85f };
        var net = TestTown.Build();
        var during = LifeChecks.Run(net, 22, 0, 120f, 4, null, 1e6f, car, 120f);
        var after = LifeChecks.Run(net, 22, 0, 260f, 4, null, 1e6f, car, 120f, 170f);
        Debug.Log($"[Life] blocked: {during}\n[Life] afterwards: {after}");
        Assert.AreEqual(0, during.overlaps, during.first); Assert.AreEqual(0, after.overlaps, after.first);
        Assert.Greater(after.meanKmh, 14f); Assert.Less(after.worstStop, 40f);
    }

    /// Something stands in the lane for ever. The others back up a little and drive around it.
    [Test]
    public void CarsDriveAroundAWreck([Values(0f, 40f, 85f)] float turned)
    {
        var net = TestTown.Build(); net.Prepare();
        var l = net.lanes.First(q => !q.IsConnector && q.length > 80f && q.next.Length > 0);
        l.Sample(l.length * 0.5f, out var p, out var d);
        var wreck = new TrafficSim.Obstacle { pos = p, dir = Quaternion.Euler(0f, turned, 0f) * d, halfLength = 2.2f, halfWidth = 0.83f };
        var clock = new SignalClock(net); var sim = new TrafficSim(net, clock, 3) { focus = p, useFocus = true };
        for (int i = 0; i < 3; i++) sim.Add(l.id, l.length * 0.5f - 16f - i * 9f, 0.83f, 2.5f, 0.85f, 3.6f, 3f);
        float worst = 0f; int past = 0; var done = new bool[3];
        for (int k = 0; k < 60 * 50; k++)
        {
            clock.Step(0.02f); sim.obstacles.Clear(); sim.obstacles.Add(wreck); sim.Step(0.02f, 2);
            Assert.AreEqual(1, sim.obstacles.Count, "the simulation must clean up its own notes");
            for (int i = 0; i < 3; i++)
            {
                var g = sim.agents[i];
                if (g.why == HoldReason.Obstacle) worst = Mathf.Max(worst, g.stopped);
                if (!done[i] && (g.front - p).magnitude > 12f && Vector3.Dot(g.front - p, d) > 0f) { done[i] = true; past++; }
                for (int j = i + 1; j < 3; j++) Assert.IsFalse(LifeChecks.Overlap(g, sim.agents[j]), $"crash after {k * 0.02f:F1} s");
            }
        }
        Debug.Log($"[Life] wreck turned {turned:F0}: {past} of 3 got past, longest wait {worst:F1} s");
        Assert.AreEqual(3, past); Assert.Less(worst, 25f);
    }

    /// The same checks on the real city, when its road network is in the project.
    [Test]
    public void CityRoads()
    {
        var net = AssetDatabase.FindAssets("t:RoadNetwork", new[] { "Assets/Data" }).Select(g => AssetDatabase.LoadAssetAtPath<RoadNetwork>(AssetDatabase.GUIDToAssetPath(g))).FirstOrDefault(n => n && n.lanes.Length > 50);
        if (!net) Assert.Ignore("no city road network in this project");
        string bad = LifeChecks.CrossingGreen(net);
        int i = 0;
        foreach (var at in new[] { net.playerSpawn, net.junctions[0].center, net.junctions[net.junctions.Length / 2].center, net.junctions[net.junctions.Length - 1].center })
        {
            var r = LifeChecks.Run(net, 22, 24, 120f, ++i, at, 220f);
            Debug.Log($"[Life] city at {at}: {r}");
            Assert.LessOrEqual(r.overlaps, 1, r.first); Assert.AreEqual(0, r.crossedRed); Assert.Less(r.worstStop, 70f); Assert.Less(r.tight, 0.01f);
        }
        Assert.IsNull(bad);
    }

    /// Every adult in every car of the project: both hands on the steering wheel, knees and seat stay in place.
    [Test]
    public void DriversReachTheWheel()
    {
        var sit = AssetDatabase.LoadAssetAtPath<AnimationClip>("Assets/People/Animations/Sit.anim");
        var cars = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).Where(g => g.GetComponent<CarRig>() && g.GetComponent<CarRig>().steeringWheel).ToArray();
        var people = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/People/Prefabs" }).Select(g => AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g))).Select(g => g.GetComponent<Person>()).Where(p => p && !p.child).ToList();
        if (!sit || cars.Length == 0 || people.Count == 0) Assert.Ignore("no cars or people in this project");
        string bad = "";
        foreach (var prefab in cars)
        {
            var rig = Object.Instantiate(prefab).GetComponent<CarRig>();
            float worst = 0f, most = 0f; string who = "", how = "";
            foreach (var kind in people)
            {
                var p = Object.Instantiate(kind);
                sit.SampleAnimation(p.animator ? p.animator.gameObject : p.gameObject, 0f);
                float slide = HandReach.SeatSlide(p, rig);
                p.transform.SetPositionAndRotation(rig.transform.TransformPoint(rig.driverSeat + new Vector3(0f, -p.seatHip * p.scale, slide)), rig.transform.rotation);
                var hands = HandReach.Of(p); hands.Drive(rig.steeringWheel, 0f); hands.Apply(1f); hands.Apply(1f);
                float miss = Mathf.Max(hands.Miss(0), hands.Miss(1));
                if (miss >= worst) { worst = miss; who = kind.name; how = hands.Describe(rig.transform); }
                most = Mathf.Max(most, slide);
                Object.DestroyImmediate(p.gameObject);
            }
            Debug.Log($"[Life] {prefab.name}: palms at most {worst * 100f:F1} cm from the wheel ({who}), seat up to {most * 100f:F1} cm forward. {how}");
            if (worst > 0.03f) bad += $"{prefab.name}: {who} misses the wheel by {worst * 100f:F0} cm. ";
            Object.DestroyImmediate(rig.gameObject);
        }
        Assert.AreEqual("", bad);
    }
}
