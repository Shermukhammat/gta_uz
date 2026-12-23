using System;
using System.Collections.Generic;
using UnityEngine;

/// Plan-view maths for the city generator. x = east, y = north (world z).
/// "Right" is the driver's right hand when looking along a direction.
public static class Plan2
{
    public static Vector2 Right(Vector2 d) => new Vector2(d.y, -d.x);
    public static Vector2 Left(Vector2 d) => new Vector2(-d.y, d.x);
    public static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    public static Vector2 Rot(Vector2 v, float deg)
    {
        float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a);
        return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c);
    }
    public static Vector2 XZ(Vector3 v) => new Vector2(v.x, v.z);
    /// Compass yaw in degrees as Unity uses it (0 = +z, 90 = +x).
    public static float Yaw(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;
    public static Vector2 FromYaw(float yaw) => new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
    /// Mathematical angle in degrees, 0..360, anticlockwise from east.
    public static float Angle(Vector2 d) { float a = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; return a < 0f ? a + 360f : a; }
    public static float Smooth(float a, float b, float x)
    {
        float t = Mathf.Clamp01((x - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    /// p + d t = q + e u
    public static bool LineHit(Vector2 p, Vector2 d, Vector2 q, Vector2 e, out float t, out float u)
    {
        float c = Cross(d, e);
        t = u = 0f;
        if (Mathf.Abs(c) < 1e-6f) return false;
        Vector2 w = q - p;
        t = Cross(w, e) / c; u = Cross(w, d) / c;
        return true;
    }

    public static bool SegmentsCross(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        if (!LineHit(a, b - a, c, d - c, out float t, out float u)) return false;
        return t >= 0f && t <= 1f && u >= 0f && u <= 1f;
    }

    public static float DistToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float l2 = ab.sqrMagnitude;
        float t = l2 > 1e-9f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / l2) : 0f;
        return (a + ab * t - p).magnitude;
    }

    public static float SegmentDistance(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        if (SegmentsCross(a, b, c, d)) return 0f;
        return Mathf.Min(Mathf.Min(DistToSegment(a, c, d), DistToSegment(b, c, d)), Mathf.Min(DistToSegment(c, a, b), DistToSegment(d, a, b)));
    }

    public static bool Inside(IList<Vector2> poly, Vector2 p)
    {
        bool inside = false;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++)
        {
            Vector2 a = poly[i], b = poly[j];
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside;
    }

    public static float DistToPoly(IList<Vector2> poly, Vector2 p)
    {
        float best = float.MaxValue;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++) best = Mathf.Min(best, DistToSegment(p, poly[j], poly[i]));
        return best;
    }

    public static float Area(IList<Vector2> poly)
    {
        double a = 0;
        for (int i = 0, j = poly.Count - 1; i < poly.Count; j = i++) a += (double)poly[j].x * poly[i].y - (double)poly[i].x * poly[j].y;
        return (float)(a * 0.5);
    }

    /// Corners of a rectangle: centre, half sizes, yaw (its +y side looks along yaw). Anticlockwise.
    public static Vector2[] Box(Vector2 c, float halfW, float halfD, float yaw)
    {
        Vector2 f = FromYaw(yaw), r = Right(f);
        return new[] { c - r * halfW - f * halfD, c + r * halfW - f * halfD, c + r * halfW + f * halfD, c - r * halfW + f * halfD };
    }

    public static bool BoxesOverlap(Vector2[] a, Vector2[] b)
    {
        return !Separated(a, b) && !Separated(b, a);
    }

    static bool Separated(Vector2[] a, Vector2[] b)
    {
        for (int i = 0; i < a.Length; i++)
        {
            Vector2 n = Right(a[(i + 1) % a.Length] - a[i]);          // outwards for anticlockwise boxes
            bool all = true;
            foreach (var p in b) if (Vector2.Dot(p - a[i], n) <= 0f) { all = false; break; }
            if (all) return true;
        }
        return false;
    }

    /// Cubic from p0 (direction d0) to p1 (direction d1).
    public static List<Vector2> Curve(Vector2 p0, Vector2 d0, Vector2 p1, Vector2 d1, float handle, int n)
    {
        float h = (p1 - p0).magnitude * handle;
        Vector2 a = p0 + d0 * h, b = p1 - d1 * h;
        var r = new List<Vector2>(n + 1);
        for (int i = 0; i <= n; i++)
        {
            float t = (float)i / n, u = 1f - t;
            r.Add(p0 * (u * u * u) + a * (3f * u * u * t) + b * (3f * u * t * t) + p1 * (t * t * t));
        }
        return r;
    }
}

/// A smooth line in plan view with distance along it: straights joined by circular arcs, like a real road axis.
public class PathLine
{
    public readonly List<Vector2> p = new List<Vector2>();
    public readonly List<Vector2> d = new List<Vector2>();      // exact tangent at each point
    public float[] s;
    public float Length;

    public static PathLine Build(IList<Vector2> pts, IList<float> radii = null, float maxStep = 10f, float maxAngle = 2.5f)
    {
        var l = new PathLine();
        int n = pts.Count;
        Vector2 cur = pts[0];
        Vector2 dir = (pts[1] - pts[0]).normalized;
        l.Add(cur, dir);
        for (int i = 1; i < n - 1; i++)
        {
            Vector2 d0 = (pts[i] - pts[i - 1]).normalized, d1 = (pts[i + 1] - pts[i]).normalized;
            float delta = Vector2.SignedAngle(d0, d1);
            if (Mathf.Abs(delta) < 0.05f) continue;
            float half = Mathf.Abs(delta) * 0.5f * Mathf.Deg2Rad;
            float r = radii != null ? radii[i] : 60f;
            float room = 0.48f * Mathf.Min((pts[i] - pts[i - 1]).magnitude, (pts[i + 1] - pts[i]).magnitude);
            float t = Mathf.Min(r * Mathf.Tan(half), room);
            r = t / Mathf.Tan(half);
            Vector2 a = pts[i] - d0 * t;
            l.Straight(cur, a, d0, maxStep);
            Vector2 side = delta > 0f ? Plan2.Left(d0) : Plan2.Right(d0);
            Vector2 c = a + side * r;
            int k = Mathf.Max(2, Mathf.CeilToInt(Mathf.Max(Mathf.Abs(delta) / maxAngle, Mathf.Abs(delta) * Mathf.Deg2Rad * r / maxStep)));
            for (int j = 1; j <= k; j++)
            {
                float ang = delta * j / k;
                l.Add(c + Plan2.Rot(a - c, ang), Plan2.Rot(d0, ang));
            }
            cur = l.p[l.p.Count - 1];
            dir = d1;
        }
        l.Straight(cur, pts[n - 1], (pts[n - 1] - cur).normalized, maxStep);
        l.Measure();
        return l;
    }

    /// Arc around c from angle a0 to a1 (degrees, anticlockwise when a1 > a0).
    public static PathLine Arc(Vector2 c, float r, float a0, float a1, float maxAngle = 2.5f)
    {
        var l = new PathLine();
        int k = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(a1 - a0) / maxAngle));
        for (int j = 0; j <= k; j++)
        {
            float a = Mathf.Lerp(a0, a1, (float)j / k) * Mathf.Deg2Rad;
            var rad = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            l.Add(c + rad * r, a1 > a0 ? Plan2.Left(rad) : Plan2.Right(rad));
        }
        l.Measure();
        return l;
    }

    void Add(Vector2 q, Vector2 dir) { p.Add(q); d.Add(dir); }

    void Straight(Vector2 a, Vector2 b, Vector2 dir, float maxStep)
    {
        float len = (b - a).magnitude;
        if (len < 0.02f) return;
        int k = Mathf.Max(1, Mathf.CeilToInt(len / maxStep));
        for (int j = 1; j <= k; j++) Add(Vector2.Lerp(a, b, (float)j / k), dir);
    }

    void Measure()
    {
        s = new float[p.Count];
        for (int i = 1; i < p.Count; i++) s[i] = s[i - 1] + (p[i] - p[i - 1]).magnitude;
        Length = s[p.Count - 1];
    }

    int Segment(float x)
    {
        int lo = 0, hi = p.Count - 1;
        while (hi - lo > 1) { int m = (lo + hi) >> 1; if (s[m] <= x) lo = m; else hi = m; }
        return lo;
    }

    /// Also works a little outside 0..Length: goes straight on.
    public void Sample(float x, out Vector2 pos, out Vector2 dir)
    {
        if (x <= 0f) { dir = d[0]; pos = p[0] + dir * x; return; }
        if (x >= Length) { dir = d[d.Count - 1]; pos = p[p.Count - 1] + dir * (x - Length); return; }
        int i = Segment(x);
        float t = (x - s[i]) / Mathf.Max(1e-5f, s[i + 1] - s[i]);
        dir = Vector2.LerpUnclamped(d[i], d[i + 1], t).normalized;
        pos = Vector2.LerpUnclamped(p[i], p[i + 1], t);
    }

    public Vector2 At(float x) { Sample(x, out var q, out _); return q; }
    public Vector2 Dir(float x) { Sample(x, out _, out var e); return e; }
    /// Point w metres to the right of the line.
    public Vector2 Off(float x, float w) { Sample(x, out var q, out var e); return q + Plan2.Right(e) * w; }

    /// Distance along the line of the closest point; w = how far right of the line.
    public float Project(Vector2 q, out float w)
    {
        float best = float.MaxValue, bs = 0f; w = 0f;
        for (int i = 0; i + 1 < p.Count; i++)
        {
            Vector2 ab = p[i + 1] - p[i];
            float l2 = ab.sqrMagnitude;
            float t = l2 > 1e-9f ? Mathf.Clamp01(Vector2.Dot(q - p[i], ab) / l2) : 0f;
            Vector2 c = p[i] + ab * t;
            float d2 = (q - c).sqrMagnitude;
            if (d2 < best)
            {
                best = d2; bs = Mathf.Lerp(s[i], s[i + 1], t);
                w = Mathf.Sqrt(d2) * (Plan2.Cross(ab, q - c) > 0f ? -1f : 1f);
            }
        }
        return bs;
    }

    public float Distance(Vector2 q) { Project(q, out float w); return Mathf.Abs(w); }

    /// Own points strictly between a and b, so curves keep their shape when a part is cut out.
    public void Between(float a, float b, List<float> into)
    {
        for (int i = 0; i < s.Length; i++) if (s[i] > a + 0.01f && s[i] < b - 0.01f) into.Add(s[i]);
    }
}
