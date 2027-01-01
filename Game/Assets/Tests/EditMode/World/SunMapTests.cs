using NUnit.Framework;
using UnityEngine;

/// Where the map of the sun's shadows looks from, and the hour that the menu shows.
public class SunMapTests
{
    static readonly Vector3[] Suns = { new Vector3(-0.791f, 0.5f, -0.352f), new Vector3(0.02f, 0.79f, -0.61f), new Vector3(0.99f, 0.06f, 0.1f), new Vector3(0f, 1f, 0f) };

    static Vector3 On(Matrix4x4 m, Vector3 p) => m.MultiplyPoint3x4(p);

    [Test]
    public void ThePlayerStandsInTheMiddle()
    {
        foreach (var s in Suns) foreach (bool reversed in new[] { false, true })
        {
            var at = new Vector3(-713.3f, 8f, 352.1f); SunMap.Fit(s, at, 2048, out var view, out var projection, out _);
            var p = On(SunMap.Read(view, projection, reversed), at);
            Assert.AreEqual(0.5f, p.x, 0.0006f, $"{s}"); Assert.AreEqual(0.5f, p.y, 0.0006f, $"{s}"); Assert.AreEqual(0.5f, p.z, 0.001f, $"{s}");
        }
    }

    /// What lies on one ray of the sun falls on the same dot, and whatever is nearer to the sun wins.
    [Test]
    public void ThingsOnOneRayFallOnOneDot()
    {
        foreach (var s in Suns)
        {
            var at = new Vector3(120f, 8f, -40f); SunMap.Fit(s, at, 2048, out var view, out var projection, out _);
            Vector3 ground = new Vector3(160f, 1f, 15f), roof = ground + s.normalized * 37f;
            foreach (bool reversed in new[] { false, true })
            {
                var m = SunMap.Read(view, projection, reversed); Vector3 a = On(m, ground), b = On(m, roof);
                Assert.AreEqual(a.x, b.x, 0.00005f); Assert.AreEqual(a.y, b.y, 0.0002f);
                if (reversed) Assert.Greater(b.z, a.z + 0.01f); else Assert.Less(b.z, a.z - 0.01f);
            }
        }
    }

    /// The whole neighbourhood fits, with towers and far corners.
    [Test]
    public void TheNeighbourhoodFits()
    {
        foreach (var s in Suns)
        {
            var at = new Vector3(0f, 8f, 0f); SunMap.Fit(s, at, 2048, out var view, out var projection, out _); var m = SunMap.Read(view, projection, true);
            for (float a = 0f; a < 360f; a += 15f)
            {
                var p = On(m, new Vector3(Mathf.Sin(a * Mathf.Deg2Rad) * 480f, 2f, Mathf.Cos(a * Mathf.Deg2Rad) * 480f));
                Assert.Greater(p.x, 0f, $"{s} {a}"); Assert.Less(p.x, 1f, $"{s} {a}"); Assert.Greater(p.y, 0f, $"{s} {a}"); Assert.Less(p.y, 1f, $"{s} {a}"); Assert.Greater(p.z, 0f, $"{s} {a}"); Assert.Less(p.z, 1f, $"{s} {a}");
            }
            var top = On(m, new Vector3(60f, 230f, 30f)); Assert.Greater(top.z, 0f); Assert.Less(top.z, 1f);
        }
    }

    /// While only the player moves, the map moves by whole dots: otherwise the edges of all shadows would crawl.
    [Test]
    public void TheMapMovesByWholeDots()
    {
        var s = Suns[0]; SunMap.Fit(s, new Vector3(10f, 8f, 20f), 2048, out var v1, out var p1, out _); SunMap.Fit(s, new Vector3(57.3f, 8f, -11.9f), 2048, out var v2, out var p2, out _);
        Vector3 q = new Vector3(33f, 4f, 9f), a = On(SunMap.Read(v1, p1, false), q) * 2048f, b = On(SunMap.Read(v2, p2, false), q) * 2048f;
        Assert.AreEqual(0f, Mathf.DeltaAngle((a.x - b.x) * 360f, 0f) / 360f, 0.02f); Assert.AreEqual(0f, Mathf.DeltaAngle((a.y - b.y) * 360f, 0f) / 360f, 0.02f);
    }

    /// Cars for sale never stand in the dark.
    [TestCase(23f, true, 18.3f)] [TestCase(3f, true, 18.3f)] [TestCase(12f, true, 12f)] [TestCase(23f, false, 23f)]
    public void TheMenuShowsTheEvening(float hour, bool menu, float shown) => Assert.AreEqual(shown, DayLight.Shown(hour, menu), 0.001f);
}
