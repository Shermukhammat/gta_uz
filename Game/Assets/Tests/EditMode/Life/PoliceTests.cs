using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

/// Stars, the way through the streets and the places for guns and police.
public class PoliceTests
{
    static RoadNetwork Roads => AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset");

    [TestCase(0f, 0)] [TestCase(9.9f, 0)] [TestCase(10f, 1)] [TestCase(45f, 2)] [TestCase(95f, 3)] [TestCase(170f, 4)] [TestCase(300f, 5)]
    public void StarsGrowWithTrouble(float trouble, int stars) => Assert.AreEqual(stars, PoliceForce.StarsFor(trouble));

    [Test]
    public void OneWarningShotIsNotAStar() => Assert.AreEqual(0, PoliceForce.StarsFor(PoliceForce.Weight(CrimeKind.ShotsFired)));

    [Test]
    public void RoutesAreConnected()
    {
        var net = Roads; var finder = new LaneRoute(net); var way = new List<int>(); int found = 0, tried = 0;
        var rnd = new System.Random(5);
        for (int i = 0; i < 40; i++)
        {
            int a = rnd.Next(net.lanes.Length), b = rnd.Next(net.lanes.Length);
            if (net.lanes[a].IsConnector || net.lanes[b].IsConnector) continue;
            tried++;
            float m = finder.Find(a, 1f, b, 1f, way);
            if (m < 0f) continue;
            found++;
            Assert.AreEqual(a, way[0]); Assert.AreEqual(b, way[way.Count - 1]);
            for (int k = 1; k < way.Count; k++) CollectionAssert.Contains(net.lanes[way[k - 1]].next, way[k]);
        }
        Assert.Greater(found, tried * 0.8f);
    }

    [Test]
    public void NobodyOnTheStreetIsAChild()
    {
        var life = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/LifeSystems.prefab").GetComponentInChildren<PedestrianManager>(true);
        Assert.Greater(life.prefabs.Length, 5);
        foreach (var p in life.prefabs) { Assert.NotNull(p); Assert.False(p.child, p.name); Assert.Greater(p.height, 1.5f, p.name); }
    }
}
