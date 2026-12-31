using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The yard and the ways of a new gas station, and the posts of a charging place: cars roll in without a step, nothing is inside out.
public class StationShapeTests
{
    const float Street = -0.15f, KerbAt = 13.4f;

    /// Pavement at height 0 with a tree hole in one way, a kerb, and the street behind it.
    static float City(Vector2 p) => p.y > KerbAt ? Street : p.x > 5.4f && p.x < 6.6f && p.y > 11.9f && p.y < 13f ? -0.12f : 0f;

    static StationShape Shape(float level, float yaw = 0f)
    {
        var s = new StationShape(new Vector3(0f, level, 0f), yaw, yaw == 0f ? City : (Func<Vector2, float>)(p => { var q = Quaternion.Euler(0f, -yaw, 0f) * new Vector3(p.x, 0f, p.y); return City(new Vector2(q.x, q.z)); }));
        s.Build(); return s;
    }

    static float Height(StationShape s, Vector2 p, float ground)
    {
        float best = ground;
        foreach (var m in s.mesh.single.solid.Values) for (int i = 0; i < m.tri.Count; i += 3)
        {
            Vector3 a = m.v[m.tri[i]], b = m.v[m.tri[i + 1]], c = m.v[m.tri[i + 2]];
            double d = (double)(b.x - a.x) * (c.z - a.z) - (double)(c.x - a.x) * (b.z - a.z); if (Math.Abs(d) < 1e-9) continue;
            double u = ((double)(p.x - a.x) * (c.z - a.z) - (double)(c.x - a.x) * (p.y - a.z)) / d, v = ((double)(b.x - a.x) * (p.y - a.z) - (double)(p.x - a.x) * (b.z - a.z)) / d;
            if (u >= -1e-6 && v >= -1e-6 && u + v <= 1 + 1e-6) best = Mathf.Max(best, (float)(a.y + u * (b.y - a.y) + v * (c.y - a.y)));
        }
        return best;
    }

    /// From the street over the pavement to the pumps, on every line a wheel can take, for a yard as high as the pavement or higher.
    [Test]
    public void CarsRollInWithoutAStep([Values(0f, 0.05f, 0.12f)] float level)
    {
        var s = Shape(level);
        foreach (float way in new[] { -StationShape.WayX, StationShape.WayX }) for (float a = way - 3.6f; a <= way + 3.6f; a += 0.6f)
        {
            float before = Height(s, new Vector2(a, 16f), City(new Vector2(a, 16f)));
            for (float b = 16f; b > 4f; b -= 0.05f)
            {
                var p = new Vector2(a, b); float h = Height(s, p, City(p));
                Assert.Less(Mathf.Abs(h - before), 0.03f, $"a step at x {a:F1}, {b:F2} m in front of the pumps"); before = h;
            }
            Assert.AreEqual(level + StationShape.Top, before, 0.001f, "the yard");
        }
    }

    [Test]
    public void TheKerbIsNotATreeHole()
    {
        var s = Shape(0f);
        for (float a = -10f; a <= 10f; a += 0.5f) Assert.AreEqual(KerbAt, s.Kerb(a), 0.25f, $"at {a}");
        Assert.IsTrue(s.InWay(new Vector3(6f, 0f, 12f)), "the tree in the way goes"); Assert.IsTrue(s.InWay(new Vector3(0f, 0f, -5f))); Assert.IsFalse(s.InWay(new Vector3(0f, 0f, 12.6f)), "between the two ways things stay"); Assert.IsFalse(s.InWay(new Vector3(6f, 0f, 15f)));
    }

    [Test]
    public void EverythingLooksOutwards()
    {
        void Check(Vector3 a, Vector3 b, Vector3 c, Vector3 n, string what) { var f = Vector3.Cross(b - a, c - a); if (f.magnitude > 1e-7f) Assert.Greater(Vector3.Dot(f.normalized, n), 0.3f, what); }
        foreach (float yaw in new[] { 0f, 118f })
        {
            var g = Shape(0.05f, yaw).mesh.single; Assert.Greater(g.tri.Count, 300);
            for (int i = 0; i < g.tri.Count; i += 3) Check(g.v[g.tri[i]].p, g.v[g.tri[i + 1]].p, g.v[g.tri[i + 2]].p, g.v[g.tri[i]].n, "yard");
            foreach (var m in g.solid.Values) for (int i = 0; i < m.tri.Count; i += 3) Assert.GreaterOrEqual(Vector3.Cross(m.v[m.tri[i + 1]] - m.v[m.tri[i]], m.v[m.tri[i + 2]] - m.v[m.tri[i]]).y, -1e-6f, "wheels stand on it");
        }
        var c = new ChargerShape(); c.Post(new Vector3(3f, 1f, -2f), Quaternion.Euler(0f, 77f, 0f)); c.Totem(new Vector3(5f, 1f, -2f), Quaternion.Euler(0f, 77f, 0f));
        Assert.AreEqual(c.v.Count, c.n.Count); Assert.AreEqual(c.v.Count, c.uv.Count); Assert.Less(c.tri.Count / 3, 450);
        for (int i = 0; i < c.tri.Count; i += 3) Check(c.v[c.tri[i]], c.v[c.tri[i + 1]], c.v[c.tri[i + 2]], c.n[c.tri[i]], "post");
        foreach (var n in c.n) Assert.AreEqual(1f, n.magnitude, 0.01f);
        foreach (var t in c.uv) Assert.IsTrue(t.x >= 0f && t.x <= 1f && t.y >= 0f && t.y <= 1f);
    }
}
