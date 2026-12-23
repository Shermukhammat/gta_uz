using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

/// Polygon sums and differences on the ground plan (Clipper2, millimetre grid) and filling them with triangles.
public static class Poly
{
    const double K = 1000.0;
    public static Path64 To(IEnumerable<Vector2> p)
    {
        var r = new Path64();
        foreach (var q in p) r.Add(new Point64((long)Math.Round(q.x * K), (long)Math.Round(q.y * K)));
        if (Clipper.Area(r) < 0) r.Reverse();
        return r;
    }
    public static Paths64 Many(IEnumerable<IEnumerable<Vector2>> ps) { var r = new Paths64(); foreach (var p in ps) r.Add(To(p)); return r; }
    public static List<Vector2> From(Path64 p) { var r = new List<Vector2>(p.Count); foreach (var q in p) r.Add(new Vector2((float)(q.X / K), (float)(q.Y / K))); return r; }

    public static Paths64 Union(Paths64 a) => Clipper.Union(a, FillRule.NonZero);
    public static Paths64 Add(Paths64 a, Paths64 b) => Clipper.Union(a, b, FillRule.NonZero);
    public static Paths64 Sub(Paths64 a, Paths64 b) => Clipper.Difference(a, b, FillRule.NonZero);
    public static Paths64 And(Paths64 a, Paths64 b) => Clipper.Intersect(a, b, FillRule.NonZero);
    public static Paths64 Grow(Paths64 a, float metres, bool round = false) => Clipper.InflatePaths(a, metres * K, round ? JoinType.Round : JoinType.Miter, EndType.Polygon, 2.5, round ? 20.0 : 0.0);
    public static float Area(Paths64 a) => (float)(Clipper.Area(a) / (K * K));
    public static Paths64 Rect(float x0, float y0, float x1, float y1) => new Paths64 { To(new[] { new Vector2(x0, y0), new Vector2(x1, y0), new Vector2(x1, y1), new Vector2(x0, y1) }) };

    /// Round line with a constant width.
    public static Paths64 Band(IList<Vector2> line, float width, bool roundEnds = false)
    {
        var p = new Path64(); foreach (var q in line) p.Add(new Point64((long)Math.Round(q.x * K), (long)Math.Round(q.y * K)));
        return Clipper.InflatePaths(new Paths64 { p }, width * 0.5 * K, JoinType.Round, roundEnds ? EndType.Round : EndType.Butt, 2.0, 20.0);
    }
    public static List<Vector2> Circle(Vector2 c, float r, int n) { var l = new List<Vector2>(); for (int i = 0; i < n; i++) l.Add(c + Plan2.Rot(Vector2.right, 360f * i / n) * r); return l; }

    public static bool Inside(Paths64 a, Vector2 p)
    {
        int w = 0; var q = new Point64((long)Math.Round(p.x * K), (long)Math.Round(p.y * K));
        foreach (var path in a) if (Clipper.PointInPolygon(q, path) != PointInPolygonResult.IsOutside) w += Clipper.IsPositive(path) ? 1 : -1;
        return w > 0;
    }

    /// Splits a region into separate areas, each an outer line with its holes.
    public static List<Paths64> Parts(Paths64 a)
    {
        var tree = new PolyTree64();
        Clipper.BooleanOp(ClipType.Union, a, null, tree, FillRule.NonZero);
        var res = new List<Paths64>();
        void Walk(PolyPath64 node)
        {
            for (int i = 0; i < node.Count; i++)
            {
                var outer = node[i]; var part = new Paths64 { outer.Polygon };
                for (int j = 0; j < outer.Count; j++) { part.Add(outer[j].Polygon); Walk(outer[j]); }
                res.Add(part);
            }
        }
        Walk(tree);
        return res;
    }

    /// Triangles of a region, cut along a square grid so that they follow the ground and stay inside one chunk.
    public static void Fill(Paths64 region, float cell, Action<Vector2, Vector2, Vector2> tri)
    {
        if (region.Count == 0) return;
        var b = Clipper.GetBounds(region);
        double c = cell * K;
        long i0 = (long)Math.Floor(b.left / c), i1 = (long)Math.Floor((b.right - 1) / c), j0 = (long)Math.Floor(b.top / c), j1 = (long)Math.Floor((b.bottom - 1) / c);
        for (long i = i0; i <= i1; i++)
            for (long j = j0; j <= j1; j++)
            {
                var r = new Rect64((long)(i * c), (long)(j * c), (long)((i + 1) * c), (long)((j + 1) * c));
                var cut = Clipper.RectClip(r, region);
                if (cut.Count == 0) continue;
                if (region.Count > 1) cut = Union(cut);
                double area = Math.Abs(Clipper.Area(cut));
                if (area < 2000) continue;                              // under 20 square centimetres
                if (cut.Count == 1 && cut[0].Count == 4 && Math.Abs(area - c * c) < 1)
                {
                    var q = From(cut[0]);
                    tri(q[0], q[1], q[2]); tri(q[0], q[2], q[3]);
                    continue;
                }
                var res = Clipper.Triangulate(cut, out var t);
                if (res != TriangulateResult.success)
                {
                    cut = Clipper.SimplifyPaths(Union(cut), 2.0);
                    if (Clipper.Triangulate(cut, out t) != TriangulateResult.success) { Ears(cut, tri); continue; }
                }
                foreach (var p in t) if (p.Count == 3) { var q = From(p); tri(q[0], q[1], q[2]); }
            }
    }

    /// Simple fallback: fan over each outer ring (only reached for slivers).
    static void Ears(Paths64 cut, Action<Vector2, Vector2, Vector2> tri)
    {
        foreach (var p in cut) { if (!Clipper.IsPositive(p)) continue; var q = From(p); for (int i = 1; i + 1 < q.Count; i++) tri(q[0], q[i], q[i + 1]); }
    }
}
