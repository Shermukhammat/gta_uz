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
        Assert.AreEqual(0, r.overlaps, r.first); Assert.AreEqual(0, r.touched, r.first); Assert.AreEqual(0, r.crossedRed); Assert.Greater(r.crossings, 5); Assert.Less(r.worstStop, 30f);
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
            Assert.LessOrEqual(r.overlaps, 1, r.first); Assert.AreEqual(0, r.crossedRed); Assert.Less(r.worstStop, 60f);
        }
        Assert.IsNull(bad);
    }

    /// The man of the fuel truck works at the hangar, 300 m from the last pavement of the city: he was never there.
    [Test]
    public void SomebodyMayWorkFarFromEveryPavement()
    {
        var net = TestTown.Build(); net.Prepare(); var crowd = new CrowdSim(net, null, 3); Vector3 far = new Vector3(-900f, 1f, 420f);
        var w = crowd.AddAt(far, Vector3.forward, 1.3f, 0f); Assert.IsNotNull(w, "nobody comes"); Assert.AreEqual(far, w.pos);
        w.state = WalkerState.Errand; w.arrived = true; for (int i = 0; i < 90; i++) crowd.Step(w, 1f / 30f); Assert.Less((w.pos - far).magnitude, 0.01f, "he stays where he works");
        crowd.Release(w); for (int i = 0; i < 300; i++) crowd.Step(w, 1f / 30f); Assert.Less(w.pos.magnitude, far.magnitude - 5f, "then he walks back to the town");
    }
}
