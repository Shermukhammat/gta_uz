using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The way through the streets that a police car takes.
public class LaneRouteTests
{
    /// Of the two lanes of a street in the test town only the left one turns left and only the right one turns right.
    [Test]
    public void EveryPlaceCanBeReachedFromEveryLane()
    {
        var net = TestTown.Build(); var finder = new LaneRoute(net); var way = new List<int>(); int pairs = 0;
        for (int a = 0; a < net.lanes.Length; a++)
            for (int b = 0; b < net.lanes.Length; b++)
            {
                if (net.lanes[a].IsConnector || net.lanes[b].IsConnector || net.lanes[a].next.Length == 0) continue;       // or it leads out of the town
                if (!Enters(net, b)) continue;
                pairs++;
                float m = finder.Find(a, 1f, b, 2f, way);
                Assert.Greater(m, 0f, $"no way from lane {a} to lane {b}");
                Assert.AreEqual(a, way[0]); Assert.AreEqual(b, way[way.Count - 1]);
            }
        Assert.Greater(pairs, 100);
    }

    [Test]
    public void StaysInItsLaneWhenThatIsJustAsGood()
    {
        var net = TestTown.Build(); var finder = new LaneRoute(net); var way = new List<int>();
        for (int a = 0; a < net.lanes.Length; a++)
        {
            var l = net.lanes[a];
            if (l.IsConnector || l.next.Length == 0) continue;
            foreach (int c in l.next)
            {
                if (net.lanes[c].turn != TurnType.Straight) continue;
                int b = net.lanes[c].next[0];
                Assert.Greater(finder.Find(a, 1f, b, 1f, way), 0f);
                CollectionAssert.AreEqual(new[] { a, c, b }, way, "straight on without changing lanes");
            }
        }
    }

    [Test]
    public void LanesBesideEachOther()
    {
        var net = TestTown.Build(); int two = 0;
        for (int a = 0; a < net.lanes.Length; a++)
        {
            Assert.IsTrue(net.SideBySide(a, a));
            if (net.lanes[a].right < 0) continue;
            two++;
            int r = net.lanes[a].right;
            Assert.IsTrue(net.SideBySide(a, r)); Assert.IsTrue(net.SideBySide(r, a));
            net.lanes[a].Sample(3f, out _, out var da); net.lanes[r].Sample(3f, out _, out var dr); Assert.Greater(Vector3.Dot(da, dr), 0.9f, "the same direction");
        }
        Assert.Greater(two, 4);
    }

    static bool Enters(RoadNetwork net, int lane)
    {
        foreach (var l in net.lanes) foreach (int n in l.next) if (net.SideBySide(n, lane)) return true;
        return false;
    }
}
