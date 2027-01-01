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
    public void AStreetRaceIsTwoStars() => Assert.AreEqual(2, PoliceForce.StarsFor(PoliceForce.Weight(CrimeKind.StreetRace)));

    [Test]
    public void RoutesAreConnected()
    {
        var net = Roads; var finder = new LaneRoute(net); var way = new List<int>();
        var rnd = new System.Random(5); var streets = new List<int>();
        for (int i = 0; i < net.lanes.Length; i++) if (!net.lanes[i].IsConnector) streets.Add(i);
        for (int i = 0; i < 150; i++)
        {
            int a = streets[rnd.Next(streets.Count)], b = streets[rnd.Next(streets.Count)];
            float m = finder.Find(a, 1f, b, 1f, way);
            Assert.GreaterOrEqual(m, 0f, $"no way from lane {a} ({net.lanes[a].street}) to lane {b} ({net.lanes[b].street})");
            Assert.AreEqual(a, way[0]); Assert.AreEqual(b, way[way.Count - 1]);
            for (int k = 1; k < way.Count; k++) Assert.IsTrue(Follows(net, way[k - 1], way[k]), $"lane {way[k]} does not follow lane {way[k - 1]}");
        }
    }

    /// Straight on, or after a change to a lane beside it.
    static bool Follows(RoadNetwork net, int a, int b)
    {
        for (int m = 0; m < net.lanes.Length; m++) if (net.SideBySide(a, m)) foreach (int n in net.lanes[m].next) if (net.SideBySide(n, b)) return true;
        return a == b;
    }

    [Test]
    public void NobodyOnTheStreetIsAChild()
    {
        var life = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/LifeSystems.prefab").GetComponentInChildren<PedestrianManager>(true);
        Assert.Greater(life.prefabs.Length, 5);
        foreach (var p in life.prefabs) { Assert.NotNull(p); Assert.False(p.child, p.name); Assert.Greater(p.height, 1.5f, p.name); }
    }
}
