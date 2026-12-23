using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// Rules for the finished street data in Assets/Data/City/Roads.asset.
public class RoadNetworkTests
{
    RoadNetwork net;

    [OneTimeSetUp]
    public void Load()
    {
        net = AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset");
        Assert.IsNotNull(net, "Roads.asset is missing");
        net.Prepare();
    }

    [Test]
    public void AllRulesHold()
    {
        var bad = NetworkCheck.Run(net);
        Assert.IsEmpty(bad, string.Join("\n", bad.GetRange(0, Mathf.Min(20, bad.Count))));
    }

    [Test]
    public void EveryLaneGoesOn()
    {
        foreach (var l in net.lanes) Assert.IsNotEmpty(l.next, $"lane {l.id} on {l.street} is a dead end");
    }

    [Test]
    public void ConnectorsMeetTheirLanes()
    {
        foreach (var l in net.lanes)
            foreach (int n in l.next)
                Assert.Less(Vector3.Distance(l.points[l.points.Length - 1], net.lanes[n].points[0]), 0.05f, $"lane {l.id} to {n}");
    }

    [Test]
    public void EverySignalGroupGetsGreen()
    {
        int lights = 0;
        foreach (var j in net.junctions)
        {
            var used = new HashSet<int>(); foreach (var l in net.lanes) if (l.junction == j.id && l.group >= 0) used.Add(l.group);
            var green = new HashSet<int>(); foreach (var p in j.phases) foreach (int g in p.green) green.Add(g);
            CollectionAssert.IsSubsetOf(used, green, "junction " + j.id);
            var walk = new HashSet<int>(); foreach (var c in net.crosswalks) if (c.junction == j.id && c.walkGroup >= 0) walk.Add(c.walkGroup);
            var go = new HashSet<int>(); foreach (var p in j.phases) foreach (int g in p.walk) go.Add(g);
            CollectionAssert.IsSubsetOf(walk, go, "walkers at junction " + j.id);
            if (j.phases.Length > 0) lights++;
        }
        Assert.Greater(lights, 30);
    }

    [Test]
    public void SpawnIsOnTheRoadInFrontOfTheHome()
    {
        int lane = net.NearestLane(net.playerSpawn, 2f, out _, Quaternion.Euler(0f, net.playerSpawnYaw, 0f) * Vector3.forward);
        Assert.GreaterOrEqual(lane, 0);
        Assert.IsFalse(net.lanes[lane].IsConnector);
        var home = System.Array.Find(net.pois, p => p.type == PoiType.Garage);
        Assert.IsNotNull(home);
        Assert.AreEqual("Uyim", home.name);
        Assert.Less(Vector3.Distance(home.pos, net.playerSpawn), 20f);
    }

    [Test]
    public void LanesFollowTheGroundGently()
    {
        foreach (var l in net.lanes)
            for (int i = 1; i < l.points.Length; i++)
            {
                Vector3 d = l.points[i] - l.points[i - 1]; float flat = new Vector2(d.x, d.z).magnitude;
                if (flat > 1f) Assert.Less(Mathf.Abs(d.y) / flat, 0.075f, $"lane {l.id} on {l.street} is too steep at {l.points[i]}");
            }
    }
}
