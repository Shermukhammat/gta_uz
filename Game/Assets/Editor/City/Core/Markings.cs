using System;
using System.Collections.Generic;
using UnityEngine;

/// Places on the decal sheet (layer Decal of the ground texture array), in 0..1. Columns on the left repeat along v.
/// The painting is done in Tools/textures.py with the same numbers.
public static class DecalSheet
{
    public static readonly Rect Paint = new Rect(0.0625f - 0.055f, 0f, 0.11f, 1f);        // white paint, worn edges
    public static readonly Rect Tyres = new Rect(0.125f, 0f, 0.125f, 1f);                 // dark tyre path, soft edges
    public static readonly Rect Seam = new Rect(0.25f, 0f, 0.0625f, 1f);                  // bitumen line
    public static readonly Rect Dust = new Rect(0.3125f, 0f, 0.1875f, 1f);                // dirt and leaves along the kerb, dense at u = 0
    static Rect Cell(float x, float y, float w, float h) => new Rect(0.5f + x / 1024f, y / 1024f, w / 1024f, h / 1024f);
    public static readonly Rect ArrowS = Cell(0, 640, 102, 384), ArrowL = Cell(102, 640, 102, 384), ArrowR = Cell(204, 640, 102, 384), ArrowSL = Cell(306, 640, 102, 384), ArrowSR = Cell(408, 640, 102, 384);
    public static readonly Rect PatchA = Cell(0, 384, 256, 256), PatchB = Cell(256, 384, 256, 256), Cracks = Cell(0, 128, 256, 256);
    public static readonly Rect Manhole = Cell(256, 256, 128, 128), Drain = Cell(384, 256, 128, 128), OilA = Cell(256, 128, 128, 128), OilB = Cell(384, 128, 128, 128);
    public static readonly Rect GiveWay = Cell(0, 0, 128, 128), Leaves = Cell(128, 0, 256, 128), Digits = Cell(384, 0, 128, 128);
}

/// Road paint and wear as thin quads over the asphalt: lane lines, stop lines, zebras, arrows, stains, patches.
public class Markings
{
    readonly StreetGraph g;
    readonly NetworkBuilder nb;
    readonly RoadNetwork net;
    readonly GroundBuilder m;
    readonly RoadMesher rm;
    // Every mark brings its own asphalt along, so the order matters where marks cross: paint always lies on top.
    const float LiftDust = 0.007f, LiftPatch = 0.010f, LiftTracks = 0.0125f, LiftIron = 0.015f, LiftPaint = 0.018f;
    static float lift = LiftPaint;
    const float White = 1f;
    readonly System.Random rnd = new System.Random(CityPlan.Seed);

    public Markings(StreetGraph graph, NetworkBuilder builder, RoadNetwork network, GroundBuilder ground, RoadMesher roads) { g = graph; nb = builder; net = network; m = ground; rm = roads; }

    float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();

    public void Build()
    {
        m.surface = SurfaceKind.None;
        foreach (var e in g.edges) { lift = LiftPaint; Lines(e); lift = LiftDust; Dirt(e); Wear(e); }
        foreach (var n in g.nodes) { lift = LiftPaint; foreach (var l in n.legs) Leg(l); lift = LiftTracks; Turns(n); }
        lift = LiftPaint;
        foreach (var kv in rm.midZebras) foreach (float s in kv.Value) Zebra(kv.Key, s);
    }

    // ---- quads -------------------------------------------------------------------------------
    /// The asphalt that shows through the paint: a street, or a junction when e is not set.
    struct Under { public GroundLayer layer; public Color32 tint; public SEdge e; }
    static Under Of(SEdge e) => new Under { layer = e.Deck ? GroundLayer.Asphalt : RoadMesher.RoadLayer(e.c), tint = e.Deck ? GroundBuilder.Tint(0.98f) : RoadMesher.Road(e, 1f, 0f, 1f), e = e };
    static Under Of(SNode n) { var m = RoadMesher.MainOf(n); return new Under { layer = RoadMesher.RoadLayer(m.c), tint = RoadMesher.Road(m, 0.99f, 0f, 1f) }; }

    static GV D(Vector3 p, Vector2 uv2, float bright, in Under u, byte strength)
    {
        var c = u.tint; c.a = (byte)Mathf.Clamp(Mathf.RoundToInt(bright * 128f), 0, 255);
        float lane = 0.25f, tracks = 0f; byte mode = 1;
        if (u.e != null) { float s = u.e.path.Project(Plan2.XZ(p), out float w); lane = RoadMesher.LaneX(u.e, w); tracks = RoadMesher.TracksAt(u.e, w); if (DeckMesher.Raised(u.e, s)) mode = 3; }
        return new GV { p = p + Vector3.up * lift, n = Vector3.up, c = c, layer = (byte)GroundLayer.Decal, mode = mode, extra = (byte)u.layer, wear = strength, uv = new Vector2(lane, tracks), uv2 = uv2 };
    }

    /// Band between two rows of points; v runs along it in units of the sheet height (vLen metres).
    void Ribbon(IList<Vector3> left, IList<Vector3> right, IList<float> along, Rect r, float vLen, float c, in Under under, Func<int, float> strength)
    {
        for (int i = 0; i + 1 < left.Count; i++)
        {
            // keep v small so half precision on the phone is enough
            float v0 = along[i] / vLen, whole = Mathf.Floor(v0), v1 = along[i + 1] / vLen - whole; v0 -= whole;
            byte a = B(strength(i)), b = B(strength(i + 1));
            if (a == 0 && b == 0) continue;
            m.Quad(D(left[i], new Vector2(r.xMin, v0), c, under, a), D(right[i], new Vector2(r.xMax, v0), c, under, a), D(right[i + 1], new Vector2(r.xMax, v1), c, under, b), D(left[i + 1], new Vector2(r.xMin, v1), c, under, b));
        }
    }
    static byte B(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);

    /// Straight or bent line of paint at a fixed distance from the axis.
    void Line(SEdge e, float s0, float s1, float w, float width, float c, float strength = 1f)
    {
        if (s1 - s0 < 0.3f) return;
        var rows = RoadMesher.Rows(e, s0, s1, 10f, e.CutA + SEdge.CrownIn, e.L - e.CutB - SEdge.CrownIn);
        var l = new List<Vector3>(); var r = new List<Vector3>();
        foreach (float s in rows) { l.Add(e.On(s, w - width * 0.5f)); r.Add(e.On(s, w + width * 0.5f)); }
        Ribbon(l, r, rows, DecalSheet.Paint, 7f, c, Of(e), i => strength);
    }

    void Dashes(SEdge e, float s0, float s1, float w, float on, float off, float width, float c, float strength = 1f)
    {
        float len = s1 - s0;
        if (len < on) return;
        int n = Mathf.Max(1, Mathf.RoundToInt((len + off) / (on + off)));
        float step = n > 1 ? (len - on) / (n - 1) : 0f;
        for (int i = 0; i < n; i++) Line(e, s0 + i * step, s0 + i * step + on, w, width, c, strength);
    }

    /// Picture from the sheet lying on the road: centre, direction of its top edge, size.
    void Stamp(Func<Vector2, Vector3> on, Vector2 c, Vector2 dir, float w, float h, Rect r, float tint, in Under under, float strength = 1f, bool flip = false)
    {
        Vector2 right = Plan2.Right(dir) * (w * 0.5f), up = dir * (h * 0.5f);
        float u0 = flip ? r.xMax : r.xMin, u1 = flip ? r.xMin : r.xMax;
        byte s = B(strength);
        m.Quad(D(on(c - right - up), new Vector2(u0, r.yMin), tint, under, s), D(on(c + right - up), new Vector2(u1, r.yMin), tint, under, s), D(on(c + right + up), new Vector2(u1, r.yMax), tint, under, s), D(on(c - right + up), new Vector2(u0, r.yMax), tint, under, s));
    }

    static Func<Vector2, Vector3> On(SEdge e) => q => { float s = e.path.Project(q, out float w); return e.On(s, w); };

    // ---- along the streets ---------------------------------------------------------------------
    void Lines(SEdge e)
    {
        var c = e.c;
        float a = e.legA.laneT, b = e.L - e.legB.laneT;
        if (b - a < 6f) return;
        float SolidAt(SLeg l) => l.node.interchange || l.LanesIn == 0 ? 0f : l.pocket ? StreetGraph.PocketLen : l.node.signal ? Mathf.Min(28f, (b - a) * 0.3f) : Mathf.Min(12f, (b - a) * 0.2f);
        bool fast = c.rank >= 5;
        float on = fast ? 4f : 2f, off = fast ? 8f : 4f;

        // lines between lanes of one direction
        foreach (bool fwd in new[] { true, false })
        {
            int n = fwd ? c.fwd : c.back;
            var to = fwd ? e.legB : e.legA;
            float solid = SolidAt(to);
            for (int k = 1; k < n; k++)
            {
                float w = c.OneWay ? c.lane * (k - n * 0.5f) : (c.median * 0.5f + c.lane * k) * (fwd ? 1f : -1f);
                if (fwd) { Dashes(e, a, b - solid - off, w, on, off, 0.13f, White); if (solid > 0f) Line(e, b - solid, b, w, 0.13f, White); }
                else { Dashes(e, a + solid + off, b, w, on, off, 0.13f, White); if (solid > 0f) Line(e, a, a + solid, w, 0.13f, White); }
            }
            // left-turn pocket: line between it and the first lane
            if (to.pocket)
            {
                float w = (c.median * 0.5f) * (fwd ? 1f : -1f);
                if (fwd) { Line(e, b - StreetGraph.PocketLen, b, w, 0.13f, White); Dashes(e, b - StreetGraph.PocketLen - StreetGraph.PocketTaper + 3f, b - StreetGraph.PocketLen - 1f, w, 1f, 1f, 0.13f, White); }
                else { Line(e, a, a + StreetGraph.PocketLen, w, 0.13f, White); Dashes(e, a + StreetGraph.PocketLen + 1f, a + StreetGraph.PocketLen + StreetGraph.PocketTaper - 3f, w, 1f, 1f, 0.13f, White); }
            }
        }

        // middle of the road
        if (!c.OneWay && c.median <= 0f)
        {
            if (c.fwd > 1) { Line(e, a, b, -0.12f, 0.11f, White); Line(e, a, b, 0.12f, 0.11f, White); }
            else if (c.rank > 0)
            {
                float x = Mathf.Min(18f, (b - a) * 0.3f);
                Line(e, a, a + x, 0f, 0.12f, White); Line(e, b - x, b, 0f, 0.12f, White);
                Dashes(e, a + x + 3f, b - x - 3f, 0f, 2f, 4f, 0.12f, White);
            }
        }
        // edges of the fast road, parking places
        if (fast)
        {
            float w0 = c.Half - c.gutter + 0.12f;
            foreach (float sg in new[] { 1f, -1f }) Line(e, e.CutA + 0.5f, e.L - e.CutB - 0.5f, sg * w0, 0.13f, White);
        }
        if (c.parking > 0f)
            foreach (bool right in new[] { true, false })
                for (float s = a + 5.9f; s < b - 5f; s += 6.3f)
                    if (rnd.NextDouble() < 0.72 && !Entrance(e, right, s, 1f)) { float sg = right ? 1f : -1f; Cross(e, s, sg * (c.Half - c.parking), sg * (c.Half - 0.15f), 0.1f, 0.8f); }
    }

    bool Entrance(SEdge e, bool right, float s, float room)
    {
        foreach (var o in rm.openings) if (o.e == e && o.right == right && s > o.s0 - room && s < o.s1 + room) return true;
        return false;
    }

    /// Short line across the street.
    void Cross(SEdge e, float s, float w0, float w1, float width, float strength)
    {
        var l = new List<Vector3> { e.On(s - width * 0.5f, w0), e.On(s - width * 0.5f, w1) };
        var r = new List<Vector3> { e.On(s + width * 0.5f, w0), e.On(s + width * 0.5f, w1) };
        Ribbon(l, r, new List<float> { s, s + Mathf.Abs(w1 - w0) }, DecalSheet.Paint, 7f, White, Of(e), i => strength);
    }

    // ---- at the junctions ----------------------------------------------------------------------
    void Leg(SLeg l)
    {
        var e = l.e; var under = Of(e);
        float half = l.c.Half;
        if (l.zebra) Zebra(e, l.S(l.zebraT + StreetGraph.ZebraLen * 0.5f));
        if (l.LanesIn == 0) return;

        // stop line across the lanes that drive in
        if (l.node.signal || l.zebra)
        {
            float outer = -(half - l.c.gutter);
            float inner = l.c.OneWay ? half - l.c.gutter : l.c.median > 0f ? -(l.c.median * 0.5f - (l.pocket ? StreetGraph.PocketWidth : 0f)) : -0.16f;
            float t = l.laneT + 0.25f;
            var a = new List<Vector3> { l.On(t - 0.2f, inner), l.On(t - 0.2f, outer) }; var b = new List<Vector3> { l.On(t + 0.2f, inner), l.On(t + 0.2f, outer) };
            Ribbon(a, b, new List<float> { 0f, Mathf.Abs(outer - inner) }, DecalSheet.Paint, 7f, White, under, i => 1f);
        }
        else if (l.node.legs.Count >= 3 && l.c.rank < l.node.Rank)
        {
            // give way triangles
            var on = On(e);
            float t = l.cut + 0.7f;
            for (float x = 0.5f; x < half - 0.3f; x += 0.75f)
                Stamp(on, l.P(t, -x), l.Dir(t), 0.55f, 0.7f, DecalSheet.GiveWay, White, under, 0.95f);
        }

        // arrows before the stop line, only where lanes differ
        if (l.node.signal && l.c.rank >= 2 && nb.arrive.TryGetValue(l, out var lanes))
        {
            void Arrow(int id, float t)
            {
                bool s = false, lf = false, r = false;
                foreach (int nx in net.lanes[id].next) { var k = net.lanes[nx]; if (k.turn == TurnType.Straight) s = true; else if (k.turn == TurnType.Left) lf = true; else if (k.turn == TurnType.Right) r = true; }
                Rect cell = s && lf ? DecalSheet.ArrowSL : s && r ? DecalSheet.ArrowSR : lf && !r ? DecalSheet.ArrowL : r && !lf ? DecalSheet.ArrowR : DecalSheet.ArrowS;
                if (lf && r) return;
                var ln = net.lanes[id]; ln.Prepare();
                if (ln.length < t + 6f) return;
                ln.Sample(ln.length - t, out var p, out var d);
                Stamp(On(e), Plan2.XZ(p), new Vector2(d.x, d.z).normalized, 1.35f, 5f, cell, White, under, 0.95f);
            }
            float room = e.L - e.legA.laneT - e.legB.laneT;
            foreach (int id in lanes) { Arrow(id, 6f); if (room > 90f && l.c.rank >= 3) Arrow(id, 27f); }
            if (nb.pocketLane.TryGetValue(l, out int pk)) { Arrow(pk, 6f); Arrow(pk, 24f); }
        }
    }

    /// Stripes along the driving direction. s = middle of the crossing.
    void Zebra(SEdge e, float s)
    {
        float half = e.c.Half - 0.25f, hl = StreetGraph.ZebraLen * 0.5f;
        int n = Mathf.FloorToInt(2f * half + 0.6f);
        float step = 2f * half / n;
        var under = Of(e);
        for (int i = 0; i < n; i++)
        {
            float w = -half + step * (i + 0.5f), v = i * 2.59f;
            var a = new List<Vector3> { e.On(s - hl, w - 0.23f), e.On(s + hl, w - 0.23f) }; var b = new List<Vector3> { e.On(s - hl, w + 0.23f), e.On(s + hl, w + 0.23f) };
            Ribbon(a, b, new List<float> { v, v + 2f * hl }, DecalSheet.Paint, 7f, White, under, k => 1f);
        }
    }

    /// Dark tracks where cars turn, so big junctions do not look empty.
    void Turns(SNode n)
    {
        var under = Of(n);
        foreach (var k in net.lanes)
        {
            if (k.junction != n.id) continue;
            float f = k.turn == TurnType.Straight ? 0.42f : k.turn == TurnType.Left ? 0.30f : 0.40f;
            if (n.Rank == 0) f *= 0.6f;
            var l = new List<Vector3>(); var r = new List<Vector3>(); var al = new List<float>();
            k.Prepare();
            int c = k.points.Length;
            for (int i = 0; i < c; i++)
            {
                if (c > 9 && i % 2 == 1 && i < c - 1) continue;
                Vector3 d3 = i == 0 ? k.points[1] - k.points[0] : i == c - 1 ? k.points[i] - k.points[i - 1] : k.points[i + 1] - k.points[i - 1];
                Vector2 rt = Plan2.Right(new Vector2(d3.x, d3.z).normalized) * 1.25f;
                l.Add(k.points[i] - new Vector3(rt.x, 0f, rt.y)); r.Add(k.points[i] + new Vector3(rt.x, 0f, rt.y)); al.Add(k.dist[i]);
            }
            int last = l.Count - 1;
            Ribbon(l, r, al, DecalSheet.Tyres, 14f, White, under, i => i == 0 || i == last ? 0f : f);
        }
    }

    // ---- age -----------------------------------------------------------------------------------
    /// Dust and leaves in the gutter.
    void Dirt(SEdge e)
    {
        var c = e.c;
        if (e.Deck) return;
        var rows = RoadMesher.Rows(e, e.CutA + 0.3f, e.L - e.CutB - 0.3f, 10f, e.CutA + SEdge.CrownIn, e.L - e.CutB - SEdge.CrownIn);
        foreach (float sg in new[] { 1f, -1f })
        {
            int seed = e.id * 2 + (sg > 0f ? 1 : 0);
            float width = c.rank <= 1 ? 1.1f : 0.85f;
            var l = new List<Vector3>(); var r = new List<Vector3>();
            foreach (float s in rows) { l.Add(e.On(s, sg * (c.Half - 0.01f))); r.Add(e.On(s, sg * (c.Half - width))); }
            Ribbon(l, r, rows, DecalSheet.Dust, 9f, White, Of(e), i => 0.45f + 0.55f * RoadMesher.Rnd(seed, i));
        }
    }

    void Wear(SEdge e)
    {
        var c = e.c; var under = Of(e);
        float a = e.legA.laneT, b = e.L - e.legB.laneT;
        if (b - a < 15f) return;
        var on = On(e);
        float In() => R(a + 3f, b - 3f);
        float LaneW() { int n = Mathf.Max(c.fwd, c.back); return c.OneWay ? R(-c.fwd * c.lane * 0.5f + 1f, c.fwd * c.lane * 0.5f - 1f) : (c.median * 0.5f + c.lane * (rnd.Next(n) + 0.5f)) * (rnd.Next(2) == 0 ? 1f : -1f); }
        // repaired rectangles, trench cuts, cracks, oil where cars wait, manholes
        float km = (b - a) / 100f, old = c.rank <= 1 ? 1.5f : c.rank >= 5 ? 0.45f : 1f;
        lift = LiftPatch;
        for (int i = Count(km * 1.5f * old); i > 0; i--) { float s = In(), w = LaneW() + R(-0.6f, 0.6f); Stamp(on, e.At(s, w), e.path.Dir(s), R(1.6f, 3.2f), R(2.2f, 6.5f), rnd.Next(2) == 0 ? DecalSheet.PatchA : DecalSheet.PatchB, R(0.75f, 1.15f), under, R(0.7f, 1f), rnd.Next(2) == 0); }
        for (int i = Count(km * 1.8f * old); i > 0; i--) { float s = In(), w = LaneW() + R(-1f, 1f); Stamp(on, e.At(s, w), Plan2.Rot(e.path.Dir(s), rnd.Next(4) * 90f), R(2.5f, 4f), R(2.5f, 4f), DecalSheet.Cracks, White, under, R(0.5f, 0.9f), rnd.Next(2) == 0); }
        lift = LiftIron;
        for (int i = e.Deck ? 0 : Count(km * 1.1f); i > 0; i--) { float s = In(), w = LaneW() + R(-1.3f, 1.3f); Stamp(on, e.At(s, w), Plan2.Rot(e.path.Dir(s), R(0f, 90f)), 0.78f, 0.78f, DecalSheet.Manhole, White, under); }
        foreach (var l in new[] { e.legA, e.legB })
        {
            if (l.LanesIn == 0) continue;
            for (int i = l.node.signal ? 1 + rnd.Next(3) : rnd.Next(2); i > 0; i--)
            {
                float t = l.laneT + R(1.5f, 16f), w = l.InSide(rnd.Next(l.LanesIn)) + R(-0.4f, 0.4f), z = R(0.7f, 1.7f);
                Stamp(on, l.P(t, w), l.Dir(t), z, z * R(0.9f, 1.5f), rnd.Next(2) == 0 ? DecalSheet.OilA : DecalSheet.OilB, White, under, R(0.45f, 0.85f), rnd.Next(2) == 0);
            }
        }
        // drains at the kerb
        if (!e.Deck) for (float s = a + 12f; s < b - 8f; s += 38f) foreach (float sg in new[] { 1f, -1f }) Stamp(on, e.At(s, sg * (c.Half - 0.32f)), e.path.Dir(s), 0.5f, 0.62f, DecalSheet.Drain, White, under);
        lift = LiftTracks;
        // joint where the street meets the junction
        foreach (var l in new[] { e.legA, e.legB })
            if (l.c.rank < l.node.Rank || rnd.Next(3) == 0)
            {
                var p = new List<Vector3>(); var q = new List<Vector3>(); var al = new List<float>();
                foreach (float w in RoadMesher.Columns(e)) { p.Add(l.On(l.cut - 0.09f, w)); q.Add(l.On(l.cut + 0.09f, w)); al.Add(w + 40f); }
                Ribbon(p, q, al, DecalSheet.Seam, 6f, White, under, i => 0.8f);
            }
    }
    int Count(float f) { int n = Mathf.FloorToInt(f); return n + (rnd.NextDouble() < f - n ? 1 : 0); }
}
