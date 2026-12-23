using System;
using System.Collections.Generic;
using UnityEngine;

/// What lies beside the carriageway on one side of a street. Widths in metres, from the kerb outwards.
public struct SideProfile
{
    public float verge, aryk, path;
    public GroundLayer pathLayer;
    public bool walk;            // a real pavement for people
    public float Total => StreetClass.Kerb + verge + aryk + path;

    public static SideProfile Of(SEdge e, bool right)
    {
        var c = e.c;
        if (e.plan.deck) return new SideProfile { path = 0.27f, pathLayer = GroundLayer.Concrete };
        if (e.plan.noWalk) return new SideProfile { path = c == CityPlan.St4 ? 1.6f : 1.12f, pathLayer = GroundLayer.Paving };
        if (right ? e.plan.shoulderR : e.plan.shoulderL) return new SideProfile { path = 2.6f, pathLayer = GroundLayer.Gravel };
        if (c == CityPlan.Lane) return new SideProfile { path = c.path, pathLayer = GroundLayer.Dirt, walk = true };
        return new SideProfile { verge = c.verge, aryk = c.aryk, path = c.path, pathLayer = GroundLayer.Paving, walk = true };
    }
}

/// A place where cars cross the pavement (yard entrance, fuel station). s = metres from node a.
public class Opening { public SEdge e; public bool right; public float s0, s1; public bool asphalt = true; }

/// Road surfaces, junctions, kerbs, pavements, ditches and medians.
public class RoadMesher
{
    readonly StreetGraph g;
    readonly GroundBuilder m;
    public readonly List<Opening> openings = new List<Opening>();
    public readonly List<Opening> paved = new List<Opening>();
    public const float KerbH = 0.15f, PathH = 0.17f, LowKerb = 0.025f, ArykDepth = 0.34f;

    public RoadMesher(StreetGraph graph, GroundBuilder builder) { g = graph; m = builder; }

    public void Build()
    {
        foreach (var e in g.edges) if (!e.Deck) Strip(e);
        foreach (var n in g.nodes) Top(n);
        foreach (var e in g.edges) if (!e.Deck) { Side(e, true); Side(e, false); }
        foreach (var n in g.nodes) foreach (var c in n.corners) Corner(c);
        foreach (var e in g.edges) if (e.c.median > 0f && !e.Deck) Median(e);
        foreach (var n in g.nodes) if (n.interchange) SlipMedian(n);
        foreach (var e in g.edges) if (e.Deck) new DeckMesher(m, e).Build();
    }

    // ---------------------------------------------------------------- shared
    public static List<float> Rows(SEdge e, float s0, float s1, float step, params float[] must)
    {
        var l = new List<float> { s0, s1 };
        foreach (float x in must) if (x > s0 + 0.02f && x < s1 - 0.02f) l.Add(x);
        l.Sort();
        for (int i = l.Count - 1; i > 0; i--) if (l[i] - l[i - 1] < 0.02f) l.RemoveAt(i == l.Count - 1 ? i - 1 : i);
        var own = new List<float>();
        e.path.Between(s0, s1, own);
        foreach (float x in own)
        {
            bool near = false;
            foreach (float y in l) if (Mathf.Abs(x - y) < 0.7f) near = true;
            if (!near) l.Add(x);
        }
        l.Sort();
        var r = new List<float> { l[0] };
        for (int i = 1; i < l.Count; i++)
        {
            int k = Mathf.CeilToInt((l[i] - l[i - 1]) / step - 0.01f);
            for (int j = 1; j < k; j++) r.Add(Mathf.Lerp(l[i - 1], l[i], (float)j / k));
            r.Add(l[i]);
        }
        return r;
    }

    static uint Hash(int a, int b) { unchecked { uint h = (uint)(a * 374761393 + b * 668265263 + 974711); h = (h ^ (h >> 13)) * 1274126177u; return h ^ (h >> 16); } }
    public static float Rnd(int a, int b) => (Hash(a, b) & 0xffff) / 65535f;

    /// Asphalt colour of a street: every street was paved in another year.
    public static Color32 Road(SEdge e, float v, float dust, float ao)
    {
        float r = 0.93f + 0.16f * Rnd(e.street.GetHashCodeStable(), 5);
        return GroundBuilder.Tint(v * r * (1f + 0.16f * dust), v * r * (1f + 0.09f * dust), v * r, ao);
    }

    public static GroundLayer RoadLayer(StreetClass c) => c.rank == 0 ? GroundLayer.AsphaltOld : c.rank == 1 ? GroundLayer.AsphaltOld : GroundLayer.Asphalt;
    /// Position across the lanes and strength of the tyre tracks, the same for asphalt and for paint on it.
    public static float LaneX(SEdge e, float w) => e.c.OneWay ? w / e.c.lane + e.c.fwd * 0.5f : Mathf.Max(0f, (Mathf.Abs(w) - e.c.median * 0.5f) / e.c.lane);
    public static float TracksAt(SEdge e, float w) { float edge = e.c.OneWay ? e.c.fwd * e.c.lane * 0.5f : e.c.Half - e.c.gutter - e.c.parking; return Wear(e.c) / 255f * Mathf.Clamp01((e.c.Half - Mathf.Abs(w)) / Mathf.Max(0.05f, e.c.Half - edge)); }
    static byte Wear(StreetClass c) => (byte)(c.rank >= 5 ? 225 : c.rank >= 2 ? 200 : c.rank == 1 ? 150 : 90);

    /// Cross positions of the road surface; the junction outline uses the same ones so nothing gapes.
    public static float[] Columns(SEdge e)
    {
        var c = e.c;
        if (c.OneWay) { float n = c.fwd * c.lane * 0.5f; return new[] { -c.Half, -n, 0f, n, c.Half }; }
        float edge = c.Half - c.gutter - c.parking;
        if (c.median > 0f) return new[] { -c.Half, -edge, -c.median * 0.5f, c.median * 0.5f, edge, c.Half };
        return new[] { -c.Half, -edge, 0f, edge, c.Half };
    }

    GV RoadVertex(SEdge e, float s, float w)
    {
        var c = e.c;
        Vector2 q = e.At(s, w);
        var layer = RoadLayer(c);
        bool kerb = Mathf.Abs(Mathf.Abs(w) - c.Half) < 0.01f;
        var v = GroundBuilder.Flat(new Vector3(q.x, e.Y(s, w), q.y), layer, Road(e, kerb ? 0.92f : 1f, kerb ? 1f : 0f, kerb ? 0.82f : 1f), Vector3.up);
        float t = Mathf.Clamp01(Mathf.Min((s - e.CutA) / SEdge.CrownIn, (e.L - e.CutB - s) / SEdge.CrownIn));
        Vector2 r = Plan2.Right(e.path.Dir(s)) * (0.016f * t * Mathf.Sign(w) * (Mathf.Abs(w) < 0.01f ? 0f : 1f));
        v.n = (CityHeight.Normal(q) + new Vector3(r.x, 0f, r.y)).normalized;
        v.uv2.x = LaneX(e, w);
        v.wear = kerb ? (byte)0 : Wear(c);
        return v;
    }

    // ---------------------------------------------------------------- carriageway
    void Strip(SEdge e)
    {
        m.surface = SurfaceKind.Asphalt;
        float s0 = e.CutA, s1 = e.L - e.CutB;
        MedianSpan(e, out float full0, out float full1);
        var rows = Rows(e, s0, s1, 10f, s0 + SEdge.CrownIn, s1 - SEdge.CrownIn, full0, full1);
        var cols = Columns(e);
        var grid = new GV[rows.Count][];
        for (int i = 0; i < rows.Count; i++)
        {
            grid[i] = new GV[cols.Length];
            for (int j = 0; j < cols.Length; j++) grid[i][j] = RoadVertex(e, rows[i], cols[j]);
        }
        // no road under the full-width part of the median
        m.Grid(grid, (i, j) => e.c.median > 0f && j == 2 && rows[i] >= full0 - 0.01f && rows[i + 1] <= full1 + 0.01f);
    }

    public static SEdge MainOf(SNode n) { SEdge main = null; StreetClass big = null; foreach (var l in n.legs) if (big == null || l.c.rank > big.rank) { big = l.c; main = l.e; } return main; }

    void Top(SNode n)
    {
        m.surface = SurfaceKind.Asphalt;
        StreetClass big = null; SEdge main = null;
        foreach (var l in n.legs) if (big == null || l.c.rank > big.rank) { big = l.c; main = l.e; }
        var layer = RoadLayer(big);
        GV V(Vector2 q, float ao)
        {
            var v = GroundBuilder.Flat(CityHeight.On(q), layer, Road(main, 0.99f, ao < 0.99f ? 0.7f : 0f, ao), CityHeight.Normal(q));
            v.uv2.x = 0.25f;
            return v;
        }
        var line = new List<Vector2>(); var kerb = new List<bool>();
        foreach (var l in n.legs)
        {
            var cols = Columns(l.e);
            for (int j = cols.Length - 1; j >= 0; j--) { line.Add(l.P(l.cut, l.atB ? -cols[cols.Length - 1 - j] : cols[j])); kerb.Add(j == 0 || j == cols.Length - 1); }
            int from = line.Count;
            StreetGraph.AddKerb(line, l, l.cut, l.left.ta, -1f);
            foreach (var q in l.left.kerb) if ((line[line.Count - 1] - q).sqrMagnitude > 1e-4f) line.Add(q);
            StreetGraph.AddKerb(line, l.left.b, l.left.tb, l.left.b.cut, 1f);
            for (int i = from; i < line.Count; i++) kerb.Add(true);
        }
        Vector2 c = n.p;
        var mid = V(c, 1f);
        int k = line.Count;
        for (int i = 0; i < k; i++)
        {
            Vector2 a = line[i], b = line[(i + 1) % k];
            if ((a - b).sqrMagnitude < 1e-4f) continue;
            if (Plan2.Cross(a - c, b - c) < -0.05f) Debug.LogWarning($"[City] junction {n.plan.id}: outline folds back at {a}");
            GV va = V(a, kerb[i] ? 0.85f : 1f), vb = V(b, kerb[(i + 1) % k] ? 0.85f : 1f), ma = V(Vector2.Lerp(c, a, 0.55f), 1f), mb = V(Vector2.Lerp(c, b, 0.55f), 1f);
            m.Quad(va, vb, mb, ma);
            m.Tri(ma, mb, mid);
        }
    }

    // ---------------------------------------------------------------- pavements along the streets
    /// Kerb height at distance s, lowered at zebras and yard entrances.
    float KerbAt(SEdge e, bool right, float s)
    {
        float h = KerbH;
        void Dip(float a, float b) { float d = s < a ? a - s : s > b ? s - b : 0f; h = Mathf.Min(h, Mathf.Lerp(LowKerb, KerbH, d / 0.9f)); }
        foreach (var l in new[] { e.legA, e.legB })
            if (l.zebra) { float a = l.S(l.zebraT), b = l.S(l.zebraT + StreetGraph.ZebraLen); Dip(Mathf.Min(a, b), Mathf.Max(a, b)); }
        foreach (var o in openings) if (o.e == e && o.right == right) Dip(o.s0, o.s1);
        foreach (float z in midZebras.TryGetValue(e, out var l2) ? l2 : none) Dip(z - 2f, z + 2f);
        return h;
    }
    /// 0 = normal pavement, 1 = lowered so that cars roll over it without a bump.
    float DriveDip(SEdge e, bool right, float s)
    {
        float k = 0f;
        foreach (var o in openings)
        {
            if (o.e != e || o.right != right) continue;
            float d = s < o.s0 ? o.s0 - s : s > o.s1 ? s - o.s1 : 0f;
            k = Mathf.Max(k, 1f - Mathf.Clamp01(d / 0.9f));
        }
        return k;
    }
    static readonly List<float> none = new List<float>();
    public readonly Dictionary<SEdge, List<float>> midZebras = new Dictionary<SEdge, List<float>>();

    static float PaintedTo(SLeg l) => l.node.legs.Count >= 3 ? l.laneT + 9f : 0f;

    static readonly Vector3 Up = Vector3.up;

    /// Kerb stone seen from the road: face and top.
    public void KerbStrip(List<Vector3> foot, List<Vector2> away, List<float> height, List<float> along, Func<int, float> paint, float sink = 0.05f)
    {
        m.surface = SurfaceKind.Concrete;
        var grid = new GV[foot.Count][];
        for (int i = 0; i < foot.Count; i++)
        {
            Vector3 o = new Vector3(away[i].x, 0f, away[i].y);
            float w = paint(i);                                     // 0 = bare concrete, 1 = lime paint
            Color32 low = GroundBuilder.Tint(Mathf.Lerp(0.86f, 1.42f, w), Mathf.Lerp(0.82f, 1.42f, w), Mathf.Lerp(0.76f, 1.4f, w), 0.7f), top = GroundBuilder.Tint(Mathf.Lerp(1.04f, 1.62f, w), Mathf.Lerp(1.02f, 1.62f, w), Mathf.Lerp(0.98f, 1.6f, w), 1f);
            GV K(Vector3 p, Vector3 n, Color32 c, float v) => new GV { p = p, n = n.normalized, c = c, layer = (byte)GroundLayer.Kerb, uv = new Vector2(along[i] * 0.25f, v) };
            grid[i] = new[]
            {
                K(foot[i] - Up * sink, -o + Up * 0.1f, low, 0.02f),
                K(foot[i] + Up * height[i], -o * 0.6f + Up, top, 0.02f + 0.25f + height[i]),
                K(foot[i] + Up * height[i] + o * StreetClass.Kerb, Up, top, 0.02f + 0.25f + height[i] + StreetClass.Kerb),
            };
        }
        m.Grid(grid);
    }

    void Side(SEdge e, bool right)
    {
        var pr = SideProfile.Of(e, right);
        float sg = right ? 1f : -1f, s0 = e.CutA, s1 = e.L - e.CutB;
        var must = new List<float>();
        void Mark(float a, float b) { must.Add(a - 0.9f); must.Add(a); must.Add(b); must.Add(b + 0.9f); }
        foreach (var l in new[] { e.legA, e.legB })
        {
            if (l.zebra) { float a = l.S(l.zebraT), b = l.S(l.zebraT + StreetGraph.ZebraLen); Mark(Mathf.Min(a, b), Mathf.Max(a, b)); }
            must.Add(l.S(GreenFrom(l))); must.Add(l.S(PaintedTo(l))); must.Add(l.S(PaintedTo(l) + 0.3f));
        }
        foreach (var o in openings) if (o.e == e && o.right == right) Mark(o.s0, o.s1);
        foreach (var o in paved) if (o.e == e && o.right == right) { must.Add(o.s0); must.Add(o.s1); }
        if (midZebras.TryGetValue(e, out var mz)) foreach (float z in mz) Mark(z - 2f, z + 2f);
        var rows = Rows(e, s0, s1, 10f, must.ToArray());

        // Is the strip between kerb and footpath paved here (crossings, entrances) or green?
        bool Paved(float s)
        {
            if (s < GreenFrom(e.legA) || s > e.L - GreenFrom(e.legB)) return true;
            foreach (var o in openings) if (o.e == e && o.right == right && s > o.s0 - 0.95f && s < o.s1 + 0.95f) return true;
            foreach (var o in paved) if (o.e == e && o.right == right && s > o.s0 && s < o.s1) return true;
            if (mz != null) foreach (float z in mz) if (Mathf.Abs(s - z) < 2.95f) return true;
            return false;
        }
        bool Drive(float s) { foreach (var o in openings) if (o.e == e && o.right == right && s > o.s0 && s < o.s1) return o.asphalt; return false; }

        int n = rows.Count;
        var foot = new List<Vector3>(); var away = new List<Vector2>(); var height = new List<float>();
        var hIn = new float[n]; var hOut = new float[n];           // footpath: inner and outer edge
        for (int i = 0; i < n; i++)
        {
            float dip = DriveDip(e, right, rows[i]);
            hIn[i] = Mathf.Lerp(PathH, 0.06f, dip); hOut[i] = Mathf.Lerp(PathH + 0.02f, CityPlan.HomeLift, dip);
            foot.Add(e.On(rows[i], sg * e.c.Half));
            away.Add(Plan2.Right(e.path.Dir(rows[i])) * sg);
            height.Add(KerbAt(e, right, rows[i]));
        }
        KerbStrip(foot, away, height, rows, i =>
        {
            if (e.c.rank == 0 || !pr.walk) return 0f;
            return rows[i] <= PaintedTo(e.legA) + 0.05f || rows[i] >= e.L - PaintedTo(e.legB) - 0.05f ? 1f : 0f;
        });

        float x1 = StreetClass.Kerb, x2 = x1 + pr.verge, x3 = x2 + pr.aryk, x4 = x3 + pr.path;
        GV P(int i, float x, float h, GroundLayer layer, Color32 tint)
        {
            Vector2 q = e.At(rows[i], sg * (e.c.Half + x));
            float t = GroundBuilder.Tile[(int)layer];
            bool along = layer == GroundLayer.Paving || layer == GroundLayer.Concrete;
            return new GV { p = CityHeight.On(q, h), n = CityHeight.Normal(q), c = tint, layer = (byte)layer, uv = along ? new Vector2(rows[i] / t, x / t) : new Vector2(q.x / t, q.y / t) };
        }
        for (int i = 0; i + 1 < n; i++)
        {
            float mid = (rows[i] + rows[i + 1]) * 0.5f;
            bool paved = Paved(mid), drive = Drive(mid);
            var hard = drive ? GroundLayer.AsphaltOld : pr.pathLayer;
            float hA = height[i], hB = height[i + 1];
            Color32 tp = GroundBuilder.Tint(1f), edge = GroundBuilder.Tint(0.93f, 0.9f, 0.84f, 0.9f);
            // verge
            if (pr.verge > 0f)
            {
                var l = paved ? hard : GroundLayer.Grass;
                m.surface = paved ? SurfaceKind.Paving : SurfaceKind.Grass;
                float lift = paved ? 0f : 0.015f;
                // trodden and dusty beside the kerb, greener towards the ditch, every few metres a little different
                float w0 = Rnd(e.street.GetHashCodeStable() + (int)(rows[i] / 9f), 3), w1 = Mathf.Lerp(1.02f, 1.26f, Plan2.Smooth(300f, 950f, e.At(mid, 0f).magnitude));
                Color32 near = paved ? edge : GroundBuilder.Tint(1.14f, 0.92f, 0.95f, 0.85f), far = paved ? tp : GroundBuilder.Tint(w1 * (0.94f + 0.16f * w0), 1.04f, 0.98f);
                m.Quad(P(i, x1, hA + lift, l, near), P(i, x2, hIn[i], l, far), P(i + 1, x2, hIn[i + 1], l, far), P(i + 1, x1, hB + lift, l, near));
            }
            // ditch
            if (pr.aryk > 0f)
            {
                if (paved)
                {
                    m.surface = SurfaceKind.Paving;
                    m.Quad(P(i, x2, hIn[i], hard, tp), P(i, x3, hIn[i], hard, tp), P(i + 1, x3, hIn[i + 1], hard, tp), P(i + 1, x2, hIn[i + 1], hard, tp));
                }
                else Ditch(e, rows[i], rows[i + 1], sg, x2, x3, !(i > 0 && !Paved((rows[i - 1] + rows[i]) * 0.5f)), !(i + 2 < n && !Paved((rows[i + 1] + rows[i + 2]) * 0.5f)));
            }
            // footpath
            m.surface = hard == GroundLayer.Gravel ? SurfaceKind.Gravel : hard == GroundLayer.Dirt ? SurfaceKind.Dirt : SurfaceKind.Paving;
            float from = pr.verge > 0f || pr.aryk > 0f ? hIn[i] : hA, to = pr.verge > 0f || pr.aryk > 0f ? hIn[i + 1] : hB;
            m.Quad(P(i, x3, from, hard, pr.verge > 0f ? tp : edge), P(i, x4, hOut[i], hard, edge), P(i + 1, x4, hOut[i + 1], hard, edge), P(i + 1, x3, to, hard, pr.verge > 0f ? tp : edge));
        }
    }

    /// Distance from the junction where grass and trees begin.
    public static float GreenFrom(SLeg l) => l.zebra ? l.laneT + 1.2f : l.cut + 1.5f;

    /// Open concrete ditch (aryk) between trees and footpath. Wheels roll over it: the collider stays flat.
    void Ditch(SEdge e, float s0, float s1, float sg, float x2, float x3, bool capA, bool capB)
    {
        const float rim = 0.09f;
        Vector3 At(float s, float x, float h) => CityHeight.On(e.At(s, sg * (e.c.Half + x)), h);
        m.surface = SurfaceKind.Concrete;
        SolidQuad(At(s0, x2, PathH), At(s0, x3, PathH), At(s1, x3, PathH), At(s1, x2, PathH), SurfaceKind.Concrete);
        m.surface = SurfaceKind.None;
        Vector2 r = Plan2.Right(e.path.Dir((s0 + s1) * 0.5f)) * sg;
        Vector3 o = new Vector3(r.x, 0f, r.y);
        Color32 top = GroundBuilder.Tint(1.02f, 1f, 0.95f, 1f), low = GroundBuilder.Tint(0.5f, 0.46f, 0.38f, 0.45f), bed = GroundBuilder.Tint(0.42f, 0.38f, 0.3f, 0.5f);
        GV C(float s, float x, float h, Vector3 n, Color32 c, GroundLayer l, float v) => new GV { p = At(s, x, h), n = n, c = c, layer = (byte)l, uv = new Vector2(s / 3f, v / 3f) };
        void Band(float xa, float ha, float xb, float hb, Vector3 n, Color32 ca, Color32 cb, GroundLayer l) =>
            m.Quad(C(s0, xa, ha, n, ca, l, xa + ha), C(s0, xb, hb, n, cb, l, xb + hb), C(s1, xb, hb, n, cb, l, xb + hb), C(s1, xa, ha, n, ca, l, xa + ha));
        Band(x2, PathH + 0.012f, x2 + rim, PathH + 0.012f, Up, top, top, GroundLayer.Concrete);
        Band(x3 - rim, PathH + 0.012f, x3, PathH + 0.012f, Up, top, top, GroundLayer.Concrete);
        Band(x2 + rim, PathH + 0.012f, x2 + rim, PathH - ArykDepth, o, top, low, GroundLayer.Concrete);
        Band(x3 - rim, PathH + 0.012f, x3 - rim, PathH - ArykDepth, -o, top, low, GroundLayer.Concrete);
        Band(x2 + rim, PathH - ArykDepth, x3 - rim, PathH - ArykDepth, Up, bed, bed, GroundLayer.Dirt);
        Vector2 d2 = e.path.Dir(s0); Vector3 d = new Vector3(d2.x, 0f, d2.y);
        if (capA) m.Quad(C(s0, x2 + rim, PathH, d, top, GroundLayer.Concrete, 0f), C(s0, x3 - rim, PathH, d, top, GroundLayer.Concrete, 0.5f), C(s0, x3 - rim, PathH - ArykDepth, d, low, GroundLayer.Concrete, 0.5f), C(s0, x2 + rim, PathH - ArykDepth, d, low, GroundLayer.Concrete, 0f));
        if (capB) m.Quad(C(s1, x2 + rim, PathH, -d, top, GroundLayer.Concrete, 0f), C(s1, x3 - rim, PathH, -d, top, GroundLayer.Concrete, 0.5f), C(s1, x3 - rim, PathH - ArykDepth, -d, low, GroundLayer.Concrete, 0.5f), C(s1, x2 + rim, PathH - ArykDepth, -d, low, GroundLayer.Concrete, 0f));
    }

    /// Collider only.
    public void SolidQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, SurfaceKind kind)
    {
        SolidTri(a, b, c, kind); SolidTri(a, c, d, kind);
    }
    void SolidTri(Vector3 a, Vector3 b, Vector3 c, SurfaceKind kind)
    {
        Vector3 g = Vector3.Cross(b - a, c - a);
        if (g.sqrMagnitude < 1e-9f) return;
        var ch = m.At((a.x + b.x + c.x) / 3f, (a.z + b.z + c.z) / 3f);
        if (!ch.solid.TryGetValue(kind, out var s)) ch.solid[kind] = s = new SolidMesh();
        int i = s.Add(a), j = s.Add(b), k = s.Add(c);
        if (i == j || j == k || i == k) return;
        bool flip = g.y < 0f;
        s.tri.Add(i); s.tri.Add(flip ? k : j); s.tri.Add(flip ? j : k);
    }

    // ---------------------------------------------------------------- corners
    /// Kerb line of a corner from cut to cut, with the direction away from the road and how far we are from leg a to leg b.
    public static void CornerLine(SCorner c, List<Vector2> line, List<Vector2> away, List<float> f)
    {
        var pre = new List<Vector2> { c.a.P(c.a.cut, -c.a.c.Half) };
        StreetGraph.AddKerb(pre, c.a, c.a.cut, c.ta, -1f);
        var post = new List<Vector2>();
        StreetGraph.AddKerb(post, c.b, c.tb, c.b.cut, 1f);
        post.Add(c.b.P(c.b.cut, c.b.c.Half));
        foreach (var q in pre) { line.Add(q); f.Add(0f); }
        float len = 0f; for (int i = 1; i < c.kerb.Count; i++) len += (c.kerb[i] - c.kerb[i - 1]).magnitude;
        float run = 0f;
        for (int i = 0; i < c.kerb.Count; i++)
        {
            if (i > 0) run += (c.kerb[i] - c.kerb[i - 1]).magnitude;
            if ((line[line.Count - 1] - c.kerb[i]).sqrMagnitude < 1e-3f) continue;
            line.Add(c.kerb[i]); f.Add(len > 0f ? run / len : 0f);
        }
        foreach (var q in post) { if ((line[line.Count - 1] - q).sqrMagnitude < 1e-3f) continue; line.Add(q); f.Add(1f); }
        int k = line.Count;
        for (int i = 0; i < k; i++)
        {
            Vector2 d;
            if (i == 0) d = -c.a.Dir(c.a.cut);
            else if (i == k - 1) d = c.b.Dir(c.b.cut);
            else d = ((line[i] - line[i - 1]).normalized + (line[i + 1] - line[i]).normalized).normalized;
            away.Add(Plan2.Right(d));           // walking from a to b the block is on the right
        }
    }

    public static SideProfile LegProfile(SLeg l, bool rightLookingOut) => SideProfile.Of(l.e, rightLookingOut != l.atB);

    void Corner(SCorner c)
    {
        var line = new List<Vector2>(); var away = new List<Vector2>(); var f = new List<float>();
        CornerLine(c, line, away, f);
        SideProfile pa = LegProfile(c.a, false), pb = LegProfile(c.b, true);
        int n = line.Count;
        var along = new List<float> { 0f };
        for (int i = 1; i < n; i++) along.Add(along[i - 1] + (line[i] - line[i - 1]).magnitude);
        var foot = new List<Vector3>(); var height = new List<float>();
        for (int i = 0; i < n; i++) { foot.Add(CityHeight.On(line[i])); height.Add(KerbH); }
        bool painted = (pa.walk || pb.walk) && c.node.legs.Count >= 3 && c.a.c.rank + c.b.c.rank > 0;
        KerbStrip(foot, away, height, along, i => painted ? 1f : 0f);

        float[] A = { StreetClass.Kerb, StreetClass.Kerb + pa.verge, StreetClass.Kerb + pa.verge + pa.aryk, pa.Total }, B = { StreetClass.Kerb, StreetClass.Kerb + pb.verge, StreetClass.Kerb + pb.verge + pb.aryk, pb.Total };
        float[] H = { KerbH, PathH, PathH, PathH + 0.02f };
        Color32 tp = GroundBuilder.Tint(1f), edge = GroundBuilder.Tint(0.93f, 0.9f, 0.84f, 0.9f);
        GV P(int i, int j, GroundLayer l)
        {
            float x = Mathf.Lerp(A[j], B[j], Mathf.SmoothStep(0f, 1f, f[i]));
            Vector2 q = line[i] + away[i] * x;
            float t = GroundBuilder.Tile[(int)l];
            bool lay = l == GroundLayer.Paving || l == GroundLayer.Concrete;
            float h = pa.verge + pb.verge + pa.aryk + pb.aryk > 0f ? H[j] : j == 3 ? H[3] : KerbH;
            return new GV { p = CityHeight.On(q, h), n = CityHeight.Normal(q), c = j == 0 || j == 3 ? edge : tp, layer = (byte)l, uv = lay ? new Vector2(along[i] / t, x / t) : new Vector2(q.x / t, q.y / t) };
        }
        for (int i = 0; i + 1 < n; i++)
        {
            var l = (f[i] + f[i + 1]) * 0.5f < 0.5f ? pa.pathLayer : pb.pathLayer;
            m.surface = l == GroundLayer.Gravel ? SurfaceKind.Gravel : l == GroundLayer.Dirt ? SurfaceKind.Dirt : SurfaceKind.Paving;
            for (int j = 0; j < 3; j++) m.Quad(P(i, j, l), P(i, j + 1, l), P(i + 1, j + 1, l), P(i + 1, j, l));
        }
    }

    /// Outer edge of the pavement around a corner, from leg a to leg b.
    public static List<Vector2> CornerOuter(SCorner c)
    {
        var line = new List<Vector2>(); var away = new List<Vector2>(); var f = new List<float>();
        CornerLine(c, line, away, f);
        SideProfile pa = LegProfile(c.a, false), pb = LegProfile(c.b, true);
        var r = new List<Vector2>();
        for (int i = 0; i < line.Count; i++) r.Add(line[i] + away[i] * Mathf.Lerp(pa.Total, pb.Total, Mathf.SmoothStep(0f, 1f, f[i])));
        return r;
    }

    // ---------------------------------------------------------------- medians
    /// Where the median starts (distance from the node), leaving room for the zebra.
    public static float MedianFrom(SLeg l) => l.node.interchange ? l.cut : l.zebra ? l.zebraT + StreetGraph.ZebraLen + 0.35f : l.cut + 0.8f;

    /// How much the left-turn pocket takes from the median t metres from the node.
    public static float PocketCut(SLeg l, float t) => !l.pocket ? 0f : StreetGraph.PocketWidth * (1f - Plan2.Smooth(l.laneT + StreetGraph.PocketLen, l.laneT + StreetGraph.PocketLen + StreetGraph.PocketTaper, t));

    /// Part of the median with parallel kerbs at full width.
    static void MedianSpan(SEdge e, out float s0, out float s1)
    {
        float a = MedianFrom(e.legA) + (e.legA.node.interchange ? 0f : 3f), b = MedianFrom(e.legB) + (e.legB.node.interchange ? 0f : 3f);
        if (e.legA.pocket) a = e.legA.laneT + StreetGraph.PocketLen + StreetGraph.PocketTaper;
        if (e.legB.pocket) b = e.legB.laneT + StreetGraph.PocketLen + StreetGraph.PocketTaper;
        s0 = a; s1 = e.L - b;
    }

    public class MRow { public Vector2 l, r; public float yl, yr, along; public bool hard; }

    void Median(SEdge e)
    {
        float a = MedianFrom(e.legA), b = e.L - MedianFrom(e.legB), half = e.c.median * 0.5f;
        float WL(float s) => -half + PocketCut(e.legA, s);              // left kerb: cars there drive to node a
        float WR(float s) => half - PocketCut(e.legB, e.L - s);
        MedianSpan(e, out float f0, out float f1);
        var must = new List<float> { f0, f1 };
        foreach (var l in new[] { e.legA, e.legB }) if (l.pocket) for (int i = 0; i <= 4; i++) must.Add(l.S(l.laneT + StreetGraph.PocketLen + StreetGraph.PocketTaper * i / 4f));
        must.Add(a + 5f); must.Add(b - 5f);
        Body(e, a, b, WL, WR, must, e.legA.node.interchange, e.legB.node.interchange);
        // little islands in front of the zebras protect people half way
        foreach (var l in new[] { e.legA, e.legB })
        {
            if (!l.zebra) continue;
            float t0 = l.cut + 0.25f, t1 = l.zebraT - 0.25f, x0 = Mathf.Min(l.S(t0), l.S(t1)), x1 = Mathf.Max(l.S(t0), l.S(t1));
            Body(e, x0, x1, WL, WR, new List<float>(), false, false, true);
        }
    }

    void Body(SEdge e, float a, float b, Func<float, float> WL, Func<float, float> WR, List<float> must, bool openA, bool openB, bool hard = false)
    {
        // round noses: extra rows close to the ends
        float Nose(float s, float w) => w;
        float ra = Mathf.Min((WR(a) - WL(a)) * 0.5f, (b - a) * 0.45f), rb = Mathf.Min((WR(b) - WL(b)) * 0.5f, (b - a) * 0.45f);
        float[] ang = { 12f, 32f, 58f, 90f };
        if (!openA) foreach (float d in ang) must.Add(a + ra * (1f - Mathf.Cos(d * Mathf.Deg2Rad)));
        if (!openB) foreach (float d in ang) must.Add(b - rb * (1f - Mathf.Cos(d * Mathf.Deg2Rad)));
        var rows = Rows(e, a, b, 10f, must.ToArray());
        var list = new List<MRow>();
        foreach (float s in rows)
        {
            float l = WL(s), r = WR(s), k = 1f;
            if (!openA && s < a + ra) { float x = 1f - (s - a) / ra; k = Mathf.Min(k, Mathf.Sqrt(Mathf.Max(0f, 1f - x * x))); }
            if (!openB && s > b - rb) { float x = 1f - (b - s) / rb; k = Mathf.Min(k, Mathf.Sqrt(Mathf.Max(0f, 1f - x * x))); }
            float mid = (l + r) * 0.5f, h = (r - l) * 0.5f * k;
            list.Add(new MRow { l = e.At(s, mid - h), r = e.At(s, mid + h), yl = e.Y(s, mid - h), yr = e.Y(s, mid + h), along = s, hard = hard || (!openA && s < a + 4.9f) || (!openB && s > b - 4.9f) });
        }
        Island(list, e.c == CityPlan.Ring);
    }

    /// Raised strip between two kerb lines.
    void Island(List<MRow> rows, bool dry)
    {
        int n = rows.Count;
        foreach (bool right in new[] { true, false })
        {
            var foot = new List<Vector3>(); var away = new List<Vector2>(); var h = new List<float>(); var al = new List<float>();
            for (int i = 0; i < n; i++)
            {
                Vector2 q = right ? rows[i].r : rows[i].l, p0 = i > 0 ? (right ? rows[i - 1].r : rows[i - 1].l) : q, p1 = i + 1 < n ? (right ? rows[i + 1].r : rows[i + 1].l) : q;
                Vector2 d = (p1 - p0).normalized;
                Vector2 inn = right ? Plan2.Left(d) : Plan2.Right(d);
                float w = (rows[i].r - rows[i].l).magnitude;
                if (w < 0.36f) inn = inn * (w / 0.36f);
                foot.Add(new Vector3(q.x, right ? rows[i].yr : rows[i].yl, q.y)); away.Add(inn); h.Add(KerbH); al.Add(rows[i].along);
            }
            KerbStrip(foot, away, h, al, i => rows[i].hard ? 1f : 0f, 0.06f);
        }
        for (int i = 0; i + 1 < n; i++)
        {
            bool hard = rows[i].hard && rows[i + 1].hard;
            var l = hard ? GroundLayer.Paving : GroundLayer.Grass;
            m.surface = hard ? SurfaceKind.Paving : SurfaceKind.Grass;
            // dusty at the edges, watered in the middle; dry and patchy along the ring road
            float sun = dry ? 0.75f + 0.25f * Rnd((int)rows[i].l.x, (int)rows[i].l.y) : 0.25f * Rnd((int)rows[i].l.x, (int)rows[i].l.y);
            GV P(MRow r, bool right)
            {
                Vector2 d = r.r - r.l; float w = d.magnitude; d = w > 0.01f ? d / w : Vector2.zero;
                float inset = Mathf.Min(StreetClass.Kerb, w * 0.5f);
                Vector2 q = right ? r.r - d * inset : r.l + d * inset;
                return GroundBuilder.Flat(new Vector3(q.x, (right ? r.yr : r.yl) + KerbH + (hard ? 0f : 0.01f), q.y), l, hard ? GroundBuilder.Tint(0.9f, 0.88f, 0.82f, 0.9f) : GroundBuilder.Tint(Mathf.Lerp(1.12f, 1.34f, sun), Mathf.Lerp(0.98f, 1f, sun), Mathf.Lerp(0.95f, 1.1f, sun), 0.9f), Up);
            }
            if (hard) m.Quad(P(rows[i], false), P(rows[i], true), P(rows[i + 1], true), P(rows[i + 1], false));
            else
            {
                // a soft mound in the middle
                GV Mid(MRow r) { var a = P(r, false); var b = P(r, true); a.p = (a.p + b.p) * 0.5f + Up * (rows[i].hard && r == rows[i] || rows[i + 1].hard && r == rows[i + 1] ? 0f : 0.10f); a.uv = (a.uv + b.uv) * 0.5f; a.c = GroundBuilder.Tint(Mathf.Lerp(0.95f, 1.22f, sun), 1.04f, Mathf.Lerp(0.88f, 1.02f, sun)); return a; }
                GV m0 = Mid(rows[i]), m1 = Mid(rows[i + 1]);
                m.Quad(P(rows[i], false), m0, m1, P(rows[i + 1], false));
                m.Quad(m0, P(rows[i], true), P(rows[i + 1], true), m1);
            }
        }
    }

    /// The median runs through the slip road junctions without a gap.
    void SlipMedian(SNode n)
    {
        SLeg ring = null, deck = null;
        foreach (var l in n.legs) if (l.c == CityPlan.Ring) ring = l; else if (l.c == CityPlan.Deck) deck = l;
        var rows = new List<MRow>();
        const int k = 6;
        for (int i = 0; i <= k; i++)
        {
            float f = (float)i / k;
            Vector2 c = Vector2.Lerp(ring.P(ring.cut, 0f), deck.P(deck.cut, 0f), f), d = (deck.P(deck.cut, 0f) - ring.P(ring.cut, 0f)).normalized, r = Plan2.Right(d);
            float h = Mathf.Lerp(ring.c.median, deck.c.median, Plan2.Smooth(0f, 1f, f)) * 0.5f;
            Vector2 a = c - r * h, b = c + r * h;
            rows.Add(new MRow { l = a, r = b, yl = CityHeight.At(a), yr = CityHeight.At(b), along = f * 40f, hard = false });
        }
        Island(rows, true);
    }
}

public static class StableHash
{
    /// string.GetHashCode changes between runs; this one never does.
    public static int GetHashCodeStable(this string s) { unchecked { int h = 23; foreach (char c in s) h = h * 31 + c; return h; } }
}
