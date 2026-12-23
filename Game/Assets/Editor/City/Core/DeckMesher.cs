using System.Collections.Generic;
using UnityEngine;

/// The ring road overpass: elevated road, parapets, retaining walls, pillars and the open span over the avenue.
public class DeckMesher
{
    public const float OpenHalf = 29f;           // half length of the open part
    public const float Thick = 1.3f, Parapet = 0.85f, Wall = 0.45f;
    readonly GroundBuilder m;
    readonly SEdge e;
    readonly float H, outer, mid;
    static readonly Vector3 Up = Vector3.up;

    public DeckMesher(GroundBuilder builder, SEdge edge)
    {
        m = builder; e = edge; H = e.c.Half; outer = H + Wall; mid = e.L * 0.5f;
    }

    /// From this height on the light map of the ground below does not count any more.
    public static bool Raised(SEdge e, float s) => e.Deck && e.Rise(s) > 0.55f;
    GV Up_(GV v) { if (v.p.y > CityHeight.At(v.p.x, v.p.z) + 0.6f) v.mode = 2; return v; }

    GV C(Vector3 p, Vector3 n, float u, float v, float tint = 1f, float ao = 1f) =>
        new GV { p = p, n = n, c = GroundBuilder.Tint(tint, tint * 0.985f, tint * 0.95f, ao), layer = (byte)GroundLayer.Concrete, uv = new Vector2(u / 3f, v / 3f) };

    public void Build()
    {
        float s0 = e.CutA, s1 = e.L - e.CutB;
        var rows = RoadMesher.Rows(e, s0, s1, 7f, mid - OpenHalf, mid + OpenHalf, s0 + SEdge.CrownIn, s1 - SEdge.CrownIn);
        int n = rows.Count;
        var cols = RoadMesher.Columns(e);

        // road
        m.surface = SurfaceKind.Asphalt;
        var road = new GV[n][];
        for (int i = 0; i < n; i++)
        {
            road[i] = new GV[cols.Length];
            Vector3 slope = Slope(rows[i]);
            for (int j = 0; j < cols.Length; j++)
            {
                float w = cols[j]; bool kerb = j == 0 || j == cols.Length - 1;
                var v = GroundBuilder.Flat(e.On(rows[i], w), GroundLayer.Asphalt, GroundBuilder.Tint(kerb ? 1.02f : 0.98f, 0.98f, kerb ? 0.92f : 0.98f, kerb ? 0.8f : 1f), slope);
                v.uv2.x = Mathf.Max(0f, (Mathf.Abs(w) - e.c.median * 0.5f) / e.c.lane);
                v.wear = kerb ? (byte)0 : (byte)215;
                if (Raised(e, rows[i])) v.mode = 2;
                road[i][j] = v;
            }
        }
        m.Grid(road);

        m.surface = SurfaceKind.Concrete;
        for (int i = 0; i + 1 < n; i++)
        {
            float a = rows[i], b = rows[i + 1];
            bool open = a >= mid - OpenHalf - 0.01f && b <= mid + OpenHalf + 0.01f;
            foreach (float sg in new[] { 1f, -1f })
            {
                Vector2 r2 = Plan2.Right(e.path.Dir((a + b) * 0.5f)) * sg;
                Vector3 o = new Vector3(r2.x, 0f, r2.y);
                Vector3 P(float s, float w, float y) { var q = e.At(s, sg * w); return new Vector3(q.x, y, q.y); }
                float ya = e.Y(a, sg * H), yb = e.Y(b, sg * H);
                // parapet: inside, top, outside
                m.Quad(Up_(C(P(a, H, ya - 0.05f), -o, a, 0f, 0.8f, 0.7f)), Up_(C(P(b, H, yb - 0.05f), -o, b, 0f, 0.8f, 0.7f)), Up_(C(P(b, H + 0.08f, yb + Parapet), -o, b, 0.9f, 1.05f)), Up_(C(P(a, H + 0.08f, ya + Parapet), -o, a, 0.9f, 1.05f)));
                m.Quad(Up_(C(P(a, H + 0.08f, ya + Parapet), Up, a, 0.9f, 1.1f)), Up_(C(P(b, H + 0.08f, yb + Parapet), Up, b, 0.9f, 1.1f)), Up_(C(P(b, outer, yb + Parapet), Up, b, 1.3f, 1.1f)), Up_(C(P(a, outer, ya + Parapet), Up, a, 1.3f, 1.1f)));
                float la = open ? ya - Thick : CityHeight.At(e.At(a, sg * outer)) - 0.4f, lb = open ? yb - Thick : CityHeight.At(e.At(b, sg * outer)) - 0.4f;
                // light edge beam that stands out a little, grey stone panels below it
                const float beam = 0.42f, step = 0.12f; float w1 = outer + step;
                GV L(Vector3 p, Vector3 nr, float u, float v, float t) => new GV { p = p, n = nr, c = GroundBuilder.Tint(t, t, t * 0.97f), layer = (byte)GroundLayer.Concrete, uv = new Vector2(u / 3f, v / 3f) };
                GV S(float s, float y, float t, float ao) => new GV { p = P(s, outer, y), n = o, c = GroundBuilder.Tint(t * 0.98f, t, t * 1.03f, ao), layer = (byte)GroundLayer.Granite, uv = new Vector2(s / 8.4f, y / 8.4f) };
                m.Quad(L(P(a, outer, ya + Parapet), Up, a, 0f, 1.12f), L(P(b, outer, yb + Parapet), Up, b, 0f, 1.12f), L(P(b, w1, yb + Parapet), Up, b, 0.1f, 1.12f), L(P(a, w1, ya + Parapet), Up, a, 0.1f, 1.12f));
                m.Quad(L(P(a, w1, ya + Parapet), o, a, 0f, 1.16f), L(P(b, w1, yb + Parapet), o, b, 0f, 1.16f), L(P(b, w1, yb - beam), o, b, Parapet + beam, 1.02f), L(P(a, w1, ya - beam), o, a, Parapet + beam, 1.02f));
                m.Quad(L(P(a, w1, ya - beam), -Up, a, 0f, 0.5f), L(P(b, w1, yb - beam), -Up, b, 0f, 0.5f), L(P(b, outer, yb - beam), -Up, b, 0.1f, 0.5f), L(P(a, outer, ya - beam), -Up, a, 0.1f, 0.5f));
                if (ya - beam > la && yb - beam > lb) m.Quad(S(a, ya - beam, 0.80f, 0.72f), S(b, yb - beam, 0.80f, 0.72f), S(b, lb, 0.62f, 0.8f), S(a, la, 0.62f, 0.8f));
            }
            // concrete barrier in the middle
            foreach (float sg in new[] { 1f, -1f })
            {
                Vector2 r2 = Plan2.Right(e.path.Dir((a + b) * 0.5f)) * sg; Vector3 o = new Vector3(r2.x, 0.25f, r2.y).normalized;
                Vector3 P(float s, float w, float y) { var q = e.At(s, sg * w); return new Vector3(q.x, e.Y(s, sg * 0.5f) + y, q.y); }
                m.Quad(Up_(C(P(a, 0.34f, -0.05f), o, a, 0f, 0.85f, 0.7f)), Up_(C(P(b, 0.34f, -0.05f), o, b, 0f, 0.85f, 0.7f)), Up_(C(P(b, 0.13f, 0.86f), o, b, 0.9f, 1.05f)), Up_(C(P(a, 0.13f, 0.86f), o, a, 0.9f, 1.05f)));
                m.Quad(Up_(C(P(a, 0.13f, 0.86f), Up, a, 0.9f, 1.1f)), Up_(C(P(b, 0.13f, 0.86f), Up, b, 0.9f, 1.1f)), Up_(C(P(b, 0f, 0.86f), Up, b, 1f, 1.1f)), Up_(C(P(a, 0f, 0.86f), Up, a, 1f, 1.1f)));
            }
            if (open)
            {
                Vector3 Under(float s, float w) { var q = e.At(s, w); return new Vector3(q.x, e.Y(s, H) - Thick, q.y); }
                m.Quad(C(Under(a, -outer), -Up, a, 0f, 0.6f, 0.55f), C(Under(a, outer), -Up, a, 2f * outer, 0.6f, 0.55f), C(Under(b, outer), -Up, b, 2f * outer, 0.6f, 0.55f), C(Under(b, -outer), -Up, b, 0f, 0.6f, 0.55f));
            }
        }

        // walls that close the banks towards the avenue
        foreach (float sg in new[] { 1f, -1f })
        {
            float s = mid + sg * OpenHalf;
            Vector2 d2 = e.path.Dir(s) * -sg; Vector3 d = new Vector3(d2.x, 0f, d2.y);
            Vector2 l = e.At(s, -outer), r = e.At(s, outer);
            float top = e.Y(s, H) - Thick + 0.02f, lo = Mathf.Min(CityHeight.At(l), CityHeight.At(r)) - 0.4f;
            m.Quad(C(new Vector3(l.x, top, l.y), d, 0f, 0f, 0.8f, 0.6f), C(new Vector3(r.x, top, r.y), d, 2f * outer, 0f, 0.8f, 0.6f), C(new Vector3(r.x, lo, r.y), d, 2f * outer, top - lo, 0.75f, 0.6f), C(new Vector3(l.x, lo, l.y), d, 0f, top - lo, 0.75f, 0.6f));
        }

        // two rows of pillars beside the avenue
        foreach (float ds in new[] { -13.2f, 13.2f })
        {
            float s = mid + ds;
            foreach (float w in new[] { -6.2f, 0f, 6.2f }) Pillar(e.At(s, w), 0.62f, e.Y(s, H) - Thick - 0.95f);
            Beam(s, 0.75f, 0.95f);
        }
    }

    Vector3 Slope(float s)
    {
        const float h = 1.5f;
        Vector3 f = (e.On(s + h, 0f) - e.On(s - h, 0f)).normalized;
        Vector2 r = Plan2.Right(e.path.Dir(s));
        return Vector3.Cross(f, new Vector3(r.x, 0f, r.y)).normalized;
    }

    void Pillar(Vector2 c, float r, float top)
    {
        const int k = 10;
        float lo = CityHeight.At(c) - 0.3f;
        for (int i = 0; i < k; i++)
        {
            Vector2 a = Plan2.Rot(Vector2.right, 360f * i / k), b = Plan2.Rot(Vector2.right, 360f * (i + 1) / k);
            Vector3 P(Vector2 d, float y) => new Vector3(c.x + d.x * r, y, c.y + d.y * r);
            Vector3 N(Vector2 d) => new Vector3(d.x, 0f, d.y);
            float ua = i * 0.4f, ub = (i + 1) * 0.4f;
            m.Quad(C(P(a, lo), N(a), ua, 0f, 0.8f, 0.6f), C(P(b, lo), N(b), ub, 0f, 0.8f, 0.6f), C(P(b, top), N(b), ub, top - lo, 0.92f, 0.7f), C(P(a, top), N(a), ua, top - lo, 0.92f, 0.7f));
        }
    }

    void Beam(float s, float half, float h)
    {
        Vector2 d2 = e.path.Dir(s), r2 = Plan2.Right(d2), c = e.At(s, 0f);
        Vector3 d = new Vector3(d2.x, 0f, d2.y), r = new Vector3(r2.x, 0f, r2.y);
        float top = e.Y(s, H) - Thick + 0.01f, w = H - 0.6f;
        Vector3 o = new Vector3(c.x, top - h, c.y);
        void Face(Vector3 a, Vector3 u, Vector3 v, Vector3 n, float lu, float lv) => m.Quad(C(a, n, 0f, 0f, 0.8f, 0.6f), C(a + u, n, lu, 0f, 0.8f, 0.6f), C(a + u + v, n, lu, lv, 0.85f, 0.6f), C(a + v, n, 0f, lv, 0.85f, 0.6f));
        Face(o - r * w + d * half, r * 2f * w, Up * h, d, 2f * w, h);
        Face(o - r * w - d * half, r * 2f * w, Up * h, -d, 2f * w, h);
        Face(o + r * w - d * half, d * 2f * half, Up * h, r, 2f * half, h);
        Face(o - r * w - d * half, d * 2f * half, Up * h, -r, 2f * half, h);
        Face(o - r * w - d * half, r * 2f * w, d * 2f * half, -Up, 2f * w, 2f * half);
    }

    /// Ground covered by the banks on both sides of the open span.
    public static List<Vector2[]> Footprint(SEdge e)
    {
        var res = new List<Vector2[]>();
        float o = e.c.Half + Wall, mid = e.L * 0.5f;
        foreach (var span in new[] { new Vector2(e.CutA, mid - OpenHalf), new Vector2(mid + OpenHalf, e.L - e.CutB) })
        {
            var l = new List<Vector2>(); var r = new List<Vector2>();
            foreach (float s in RoadMesher.Rows(e, span.x, span.y, 20f)) { l.Add(e.At(s, -o)); r.Add(e.At(s, o)); }
            l.Reverse(); r.AddRange(l);
            res.Add(r.ToArray());
        }
        return res;
    }
}
