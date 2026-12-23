using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

/// Ground inside the blocks, canal, railway and the land around the city.
public class BlockMesher
{
    readonly CityLayout L;
    readonly GroundBuilder m;
    readonly RoadMesher roads;
    readonly StreetFurniture street;
    readonly BlockPlan plan;
    /// Water surfaces: canal strip and ponds. Own mesh, own shader.
    public readonly List<Vector3> waterV = new List<Vector3>();
    public readonly List<Vector2> waterUV = new List<Vector2>();
    public readonly List<int> waterT = new List<int>();
    static readonly Vector3 Up = Vector3.up;
    const float Cell = 16f;

    public BlockMesher(CityLayout layout, GroundBuilder builder, RoadMesher roadMesher, StreetFurniture furniture, BlockPlan blocks) { L = layout; m = builder; roads = roadMesher; street = furniture; plan = blocks; }

    public void Build()
    {
        foreach (var b in L.land.blocks) Block(b);
        foreach (var q in L.pieces) if (q.building) Apron(q);
        Canal();
        Bridges();
        Railway();
        Cables();
    }

    static float Noise(Vector2 p, float size) => Mathf.PerlinNoise(p.x / size + 300f, p.y / size + 300f);

    // ---------------------------------------------------------------- blocks
    float green = 0.5f;                  // how well the grass of the current block is watered
    static bool Park(string n) => n == "square" || n == "majlis" || n == "maydon" || n == "minor" || n == "tv_tower" || n == "theatre" || n == "sayilgoh" || n == "furqat" || n == "zokirov" || n == "tashkent_city" || n == "hotel" || n == "circus";
    void Block(CityBlock b)
    {
        green = Park(b.name) ? 0.95f : b.name == "mahalla" || b.name == "northwest" || b.name == "interchange" ? 0.3f : Mathf.Lerp(0.8f, 0.4f, Plan2.Smooth(300f, 900f, b.centre.magnitude));
        var all = Poly.Grow(b.area, 0.08f);
        var used = new Paths64();
        var list = L.areas[b];
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var a = list[i];
            var own = Poly.And(a.area, all);
            var region = used.Count > 0 ? Poly.Sub(own, a.kerb || a.water ? used : Poly.Grow(used, -0.05f)) : own;
            used = Poly.Add(used, own);
            if (region.Count == 0) continue;
            if (a.water) { Pond(region, a.lift); continue; }
            if (a.raised) { Kerb(region, a.lift, true); Fill(Poly.Grow(region, -0.17f), a.layer, a.surface, a.lift + BedHeight, a.shade); continue; }
            Fill(region, a.layer, a.surface, a.lift, a.shade);
            if (a.kerb) Kerb(region, a.lift);
        }
        var layer = L.baseLayer[b];
        var rest = used.Count > 0 ? Poly.Sub(all, Poly.Grow(used, -0.05f)) : all;
        Fill(rest, layer, CityLayout.Kind(layer), 0.16f, 1f);
    }

    void Fill(Paths64 region, GroundLayer layer, SurfaceKind kind, float lift, float shade)
    {
        m.surface = kind;
        bool soft = kind == SurfaceKind.Grass || kind == SurfaceKind.Dirt, grass = layer == GroundLayer.Grass;
        GV V(Vector2 q)
        {
            float n = soft ? 0.84f + 0.32f * Noise(q, 23f) : 0.94f + 0.12f * Noise(q, 31f), dry = soft ? Noise(q + new Vector2(900f, 0f), 41f) : 0.5f;
            Color32 c = GroundBuilder.Tint(n * shade * (0.94f + 0.14f * dry), n * shade, n * shade * (1.02f - 0.08f * dry));
            if (grass)
            {
                // watered lawns in the parks and the centre, dry and yellowish towards the edge of the city
                float k = Mathf.Clamp01(green + 1.1f * (Noise(q + new Vector2(0f, 700f), 34f) - 0.5f) + 0.5f * (Noise(q, 11f) - 0.5f));
                c = GroundBuilder.Tint(n * shade * Mathf.Lerp(1.34f, 0.92f, k), n * shade * Mathf.Lerp(1.12f, 1.04f, k), n * shade * Mathf.Lerp(1.12f, 0.88f, k));
            }
            return GroundBuilder.Flat(CityHeight.On(q, lift), layer, c, CityHeight.Normal(q));
        }
        Poly.Fill(region, Cell, (a, b, c) => m.Tri(V(a), V(b), V(c)));
    }

    public const float BedHeight = 0.13f;
    /// Concrete edge around yard roads and car parks, left out where they meet the street.
    /// inward: edge of a raised bed, seen from outside.
    void Kerb(Paths64 region, float lift, bool inward = false)
    {
        foreach (var path in region)
        {
            var p = Poly.From(path);                 // the area is on the left when walking along it
            if (inward) p.Reverse();
            // short steps so the edge follows the ground
            var q = new List<Vector2>();
            for (int i = 0; i < p.Count; i++)
            {
                Vector2 a = p[i], b = p[(i + 1) % p.Count]; int k = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 9f));
                for (int j = 0; j < k; j++) q.Add(Vector2.Lerp(a, b, (float)j / k));
            }
            int n = q.Count;
            var skip = new bool[n]; bool any = false;
            for (int i = 0; i < n; i++)
            {
                Vector2 a = q[i], b = q[(i + 1) % n], o = Plan2.Right((b - a).normalized), mid = (a + b) * 0.5f + o * 0.7f;
                skip[i] = !inward && (L.What(mid) & CityLayout.Street) != 0; any |= skip[i];
            }
            int start = 0; if (any) while (!skip[start]) start++;
            for (int i = 0; i < n;)
            {
                int at = (start + i) % n;
                if (skip[at]) { i++; continue; }
                var foot = new List<Vector3>(); var away = new List<Vector2>(); var h = new List<float>(); var along = new List<float>();
                float run = 0f; int k = 0;
                while (i + k <= n && (k == 0 || !skip[(start + i + k - 1) % n]))
                {
                    int c = (start + i + k) % n; Vector2 cur = q[c], prev = q[(c - 1 + n) % n], next = q[(c + 1) % n];
                    bool first = k == 0 && any, end = (i + k == n && any) || (any && skip[c]);
                    Vector2 d0 = (cur - prev).normalized, d1 = (next - cur).normalized;
                    Vector2 r0 = Plan2.Right(d0), r1 = Plan2.Right(d1), o = first ? r1 : end ? r0 : (r0 + r1).normalized;
                    float mit = first || end ? 1f : 1f / Mathf.Max(0.6f, Vector2.Dot(o, r1));
                    if (k > 0) run += (cur - q[(c - 1 + n) % n]).magnitude;
                    foot.Add(CityHeight.On(cur, lift)); away.Add(o * mit); h.Add(inward ? BedHeight : 0.11f); along.Add(run);
                    k++;
                    if (k > n) break;
                }
                if (foot.Count > 1) roads.KerbStrip(foot, away, h, along, x => 0f, 0.05f);
                i += Mathf.Max(1, k - 1);
                if (!any) break;
            }
        }
    }

    void Pond(Paths64 region, float lift)
    {
        foreach (var path in region)
        {
            var p = Poly.From(path); Vector2 c = Vector2.zero; foreach (var q in p) c += q; c /= p.Count;
            float level = CityHeight.At(c) + lift;
            int k = p.Count, mid = waterV.Count;
            waterV.Add(new Vector3(c.x, level, c.y)); waterUV.Add(c * 0.12f);
            foreach (var q in p) { waterV.Add(new Vector3(q.x, level, q.y)); waterUV.Add(q * 0.12f); }
            for (int i = 0; i < k; i++) { waterT.Add(mid); waterT.Add(mid + 1 + (i + 1) % k); waterT.Add(mid + 1 + i); }
            // stone rim, falling to the bed
            var foot = new List<Vector3>(); var away = new List<Vector2>(); var h = new List<float>(); var along = new List<float>(); float run = 0f;
            for (int i = 0; i <= k; i++)
            {
                Vector2 q = p[i % k], a = p[(i - 1 + k) % k], b = p[(i + 1) % k];
                if (i > 0) run += (q - a).magnitude;
                foot.Add(new Vector3(q.x, level - 0.75f, q.y)); away.Add(Plan2.Right((b - a).normalized)); h.Add(CityHeight.At(q) + 0.24f - level + 0.75f); along.Add(run);
            }
            roads.KerbStrip(foot, away, h, along, x => 0f, 0.1f);
            for (int i = 0; i < k; i++) roads.SolidQuad(new Vector3(c.x, level - 0.7f, c.y), new Vector3(p[i].x, level - 0.7f, p[i].y), new Vector3(p[(i + 1) % k].x, level - 0.7f, p[(i + 1) % k].y), new Vector3(c.x, level - 0.7f, c.y), SurfaceKind.Water);
        }
    }

    /// Concrete skirt that ties a building to the sloping ground.
    void Apron(Piece q)
    {
        var k = L.kit[q.kit];
        bool low = k.category == "mahalla";
        float w = k.w * 0.5f - 0.05f, d = k.d * 0.5f - 0.05f, out_ = low ? 0.7f : 1.25f;
        m.surface = SurfaceKind.Concrete;
        Vector2 f = Plan2.FromYaw(q.yaw), r = Plan2.Right(f);
        Color32 dark = GroundBuilder.Tint(0.82f, 0.79f, 0.74f, 0.5f), light = GroundBuilder.Tint(0.98f, 0.95f, 0.9f, 0.95f);
        GV In(float x, float y) { Vector2 p = q.p + r * x + f * y; return new GV { p = new Vector3(p.x, q.y + 0.02f, p.y), n = Up, c = dark, layer = (byte)GroundLayer.Concrete, uv = p / 3f }; }
        GV Out(float x, float y)
        {
            Vector2 p = q.p + r * x + f * y; Vector3 g = CityHeight.On(p, 0.13f);
            return new GV { p = g, n = Up, c = light, layer = (byte)GroundLayer.Concrete, uv = p / 3f };
        }
        float W = w + out_, D = d + out_;
        m.Quad(In(-w, d), In(w, d), Out(W, D), Out(-W, D)); m.Quad(In(w, d), In(w, -d), Out(W, -D), Out(W, D));
        m.Quad(In(w, -d), In(-w, -d), Out(-W, -D), Out(W, -D)); m.Quad(In(-w, -d), In(-w, d), Out(-W, D), Out(-W, -D));
        if (q.kit == "brick3u" || q.kit == "oldsoviet5" || q.kit == "school" || q.kit == "choyxona") m.Quad(In(-w, -d), In(w, -d), In(w, d), In(-w, d));
    }

    // ---------------------------------------------------------------- canal
    void Canal()
    {
        var c = CityHeight.canal;
        const float step = 8f, top = 0.21f, buried = -0.5f;
        // Where a street crosses, the banks end below it: its edge must never reach into the road.
        bool Street(float s, float sg) => (L.What(c.Off(Mathf.Clamp(s, 0f, c.Length), sg * (CityHeight.CanalHalf + 1f))) & CityLayout.Street) != 0 && Mathf.Abs(c.At(s).y) < 880f;
        foreach (float sg in new[] { 1f, -1f })
        {
            var rows = new List<float>(); var low = new List<bool>();
            bool was = Street(0f, sg);
            for (int i = 0; i <= Mathf.CeilToInt(c.Length / 0.5f); i++)
            {
                float s = Mathf.Min(c.Length, i * 0.5f); bool now = false;
                for (float d = -1f; d <= 1f; d += 0.5f) now |= Street(s + d, sg);
                if (now != was) { rows.Add(s - 0.02f); low.Add(was); rows.Add(s); low.Add(now); was = now; }
                else if (i % 16 == 0 || s >= c.Length) { rows.Add(s); low.Add(now); }
            }
            for (int i = 0; i + 1 < rows.Count; i++)
            {
                float s0 = rows[i], s1 = rows[i + 1]; if (s1 - s0 < 0.001f) continue;
                float w0 = CityHeight.Water(s0), w1 = CityHeight.Water(s1);
                Vector2 r = Plan2.Right(c.Dir((s0 + s1) * 0.5f)) * sg; Vector3 inn = new Vector3(-r.x, 0.9f, -r.y).normalized;
                GV P(float s, float x, float y, Vector3 nr, Color32 col, float v, GroundLayer l = GroundLayer.Concrete) { Vector2 q = c.Off(s, sg * x); float t = GroundBuilder.Tile[(int)l]; return new GV { p = new Vector3(q.x, y, q.y), n = nr, c = col, layer = (byte)l, uv = new Vector2(s / t, v / t) }; }
                float h0 = CityHeight.At(c.Off(s0, sg * CityHeight.CanalHalf)) + (low[i] ? buried : top), h1 = CityHeight.At(c.Off(s1, sg * CityHeight.CanalHalf)) + (low[i + 1] ? buried : top);
                Color32 lit = GroundBuilder.Tint(1.06f, 1.04f, 1f), wall = GroundBuilder.Tint(0.92f, 0.9f, 0.84f, 0.95f), wet = GroundBuilder.Tint(0.5f, 0.52f, 0.4f, 0.8f), deep = GroundBuilder.Tint(0.3f, 0.36f, 0.28f, 0.6f);
                m.surface = SurfaceKind.Concrete;
                bool under = low[i] || low[i + 1];
                if (!under)
                {
                    m.Quad(P(s0, CityHeight.CanalHalf + 0.6f, h0, Up, lit, 0f), P(s0, CityHeight.CanalHalf - 0.04f, h0, Up, lit, 0.6f), P(s1, CityHeight.CanalHalf - 0.04f, h1, Up, lit, 0.6f), P(s1, CityHeight.CanalHalf + 0.6f, h1, Up, lit, 0f));
                    m.Quad(P(s0, CityHeight.CanalHalf + 0.6f, h0, new Vector3(r.x, 0f, r.y), lit, 0f), P(s1, CityHeight.CanalHalf + 0.6f, h1, new Vector3(r.x, 0f, r.y), lit, 0f), P(s1, CityHeight.CanalHalf + 0.6f, h1 - 0.3f, new Vector3(r.x, 0f, r.y), wall, 0.3f), P(s0, CityHeight.CanalHalf + 0.6f, h0 - 0.3f, new Vector3(r.x, 0f, r.y), wall, 0.3f));
                }
                float x1 = Mathf.Lerp(CityHeight.WaterHalf, CityHeight.CanalHalf, 0.16f);
                // slabs, lighter at the top, stained and mossy towards the water
                float r0 = RoadMesher.Rnd((int)(s0 / step), sg > 0f ? 11 : 23), r1 = RoadMesher.Rnd((int)(s1 / step), sg > 0f ? 11 : 23); const GroundLayer slab = GroundLayer.Granite;
                Color32 T(float k) => GroundBuilder.Tint(0.72f + 0.08f * k, 0.73f + 0.08f * k, 0.72f + 0.08f * k); Color32 M(float k) => GroundBuilder.Tint(0.50f + 0.10f * k, 0.55f + 0.08f * k, 0.46f + 0.10f * k, 0.9f);
                float xm = Mathf.Lerp(x1, CityHeight.CanalHalf - 0.04f, 0.42f), y0 = Mathf.Lerp(w0 + 0.35f, h0, 0.42f), y1 = Mathf.Lerp(w1 + 0.35f, h1, 0.42f);
                m.Quad(P(s0, CityHeight.CanalHalf - 0.04f, h0, inn, T(r0), 0f, slab), P(s0, xm, y0, inn, T(r0 * 0.4f), 2f, slab), P(s1, xm, y1, inn, T(r1 * 0.4f), 2f, slab), P(s1, CityHeight.CanalHalf - 0.04f, h1, inn, T(r1), 0f, slab));
                m.Quad(P(s0, xm, y0, inn, T(r0 * 0.4f), 2f, slab), P(s0, x1, w0 + 0.35f, inn, M(r0), 3.4f, slab), P(s1, x1, w1 + 0.35f, inn, M(r1), 3.4f, slab), P(s1, xm, y1, inn, T(r1 * 0.4f), 2f, slab));
                m.Quad(P(s0, x1, w0 + 0.35f, inn, wet, 3f), P(s0, CityHeight.WaterHalf - 0.6f, w0 - 0.5f, inn, deep, 4f), P(s1, CityHeight.WaterHalf - 0.6f, w1 - 0.5f, inn, deep, 4f), P(s1, x1, w1 + 0.35f, inn, wet, 3f));
            }
        }
        // water and what lies under it
        int n = Mathf.CeilToInt(c.Length / step);
        for (int i = 0; i < n; i++)
        {
            float s0 = i * step, s1 = Mathf.Min(c.Length, s0 + step), w0 = CityHeight.Water(s0), w1 = CityHeight.Water(s1);
            Vector3 B(float s, float x, float y) { Vector2 q = c.Off(s, x); return new Vector3(q.x, y, q.y); }
            const float bw = CityHeight.WaterHalf - 0.5f;
            roads.SolidQuad(B(s0, -bw, w0 - 0.55f), B(s0, bw, w0 - 0.55f), B(s1, bw, w1 - 0.55f), B(s1, -bw, w1 - 0.55f), SurfaceKind.Water);
            int k = waterV.Count; const float ww = CityHeight.WaterHalf + 0.35f;
            waterV.Add(B(s0, -ww, w0)); waterV.Add(B(s0, ww, w0)); waterV.Add(B(s1, ww, w1)); waterV.Add(B(s1, -ww, w1));
            waterUV.Add(new Vector2(-ww, s0) * 0.12f); waterUV.Add(new Vector2(ww, s0) * 0.12f); waterUV.Add(new Vector2(ww, s1) * 0.12f); waterUV.Add(new Vector2(-ww, s1) * 0.12f);
            Face(k, k + 3, k + 2); Face(k, k + 2, k + 1);
        }
    }
    void Face(int a, int b, int c)
    {
        bool up = Vector3.Cross(waterV[b] - waterV[a], waterV[c] - waterV[a]).y > 0f;
        waterT.Add(a); waterT.Add(up ? b : c); waterT.Add(up ? c : b);
    }

    /// Side beams and undersides of the road bridges.
    void Bridges()
    {
        m.surface = SurfaceKind.Concrete;
        foreach (var o in street.bridges)
        {
            var e = o.e; float sg = o.right ? 1f : -1f, x = (e.c.Half + SideProfile.Of(e, o.right).Total) * sg;
            int n = Mathf.Max(2, Mathf.CeilToInt((o.s1 - o.s0) / 3f));
            for (int i = 0; i < n; i++)
            {
                float a = Mathf.Lerp(o.s0 - 0.6f, o.s1 + 0.6f, (float)i / n), b = Mathf.Lerp(o.s0 - 0.6f, o.s1 + 0.6f, (i + 1f) / n);
                Vector2 r = Plan2.Right(e.path.Dir((a + b) * 0.5f)) * sg; Vector3 nr = new Vector3(r.x, 0f, r.y);
                float Arch(float s) { float t = Mathf.InverseLerp(o.s0 - 0.6f, o.s1 + 0.6f, s) * 2f - 1f; return 0.55f + 0.75f * t * t; }
                GV P(float s, float y, Color32 c) { Vector2 q = e.At(s, x); return new GV { p = CityHeight.On(q, y), n = nr, c = c, layer = (byte)GroundLayer.Concrete, uv = new Vector2(s / 3f, y / 3f) }; }
                Color32 lit = GroundBuilder.Tint(1.05f, 1.03f, 0.98f), low = GroundBuilder.Tint(0.75f, 0.73f, 0.68f, 0.7f);
                m.Quad(P(a, 0.21f, lit), P(b, 0.21f, lit), P(b, -Arch(b), low), P(a, -Arch(a), low));
                if (!o.right) continue;
                float left = e.c.Half + SideProfile.Of(e, false).Total;
                GV U(float s, float w) { Vector2 q = e.At(s, w); return new GV { p = CityHeight.On(q, -Arch(s)), n = -Up, c = GroundBuilder.Tint(0.42f, 0.42f, 0.4f, 0.4f), layer = (byte)GroundLayer.Concrete, uv = q / 3f }; }
                m.Quad(U(a, -left), U(b, -left), U(b, x), U(a, x));
            }
        }
    }

    // ---------------------------------------------------------------- cables on the poles of the old streets
    void Cables()
    {
        var home = HomeSite.Find(L.g);
        m.surface = SurfaceKind.None;
        Vector3 On(Piece q, float x, float y) { Vector2 p = q.p + Plan2.Right(Plan2.FromYaw(q.yaw)) * x; return new Vector3(p.x, q.y + y, p.y); }
        foreach (var row in street.poles)
        {
            for (int i = 0; i + 1 < row.Count; i++)
            {
                float d = (row[i + 1].p - row[i].p).magnitude; if (d > 44f || (home != null && ((row[i].p + row[i + 1].p) * 0.5f - home.centre).magnitude < 27f)) continue;       // free sky over the player's yard
                foreach (float x in new[] { -0.87f, 0.87f }) Cable(On(row[i], x, 8.6f), On(row[i + 1], x, 8.6f), d * 0.022f);
                foreach (float x in new[] { -0.65f, 0.65f }) Cable(On(row[i], x, 7.9f), On(row[i + 1], x, 7.9f), d * 0.026f);
            }
            // thin lines to the closest houses
            foreach (var q in row)
            {
                Piece best = null; Vector2 at = Vector2.zero; float near = 15f;
                foreach (var h in L.pieces)
                {
                    if (!h.building || Mathf.Abs(h.p.x - q.p.x) > 34f || Mathf.Abs(h.p.y - q.p.y) > 34f) continue;
                    var k = L.kit[h.kit]; if (k.h > 10f) continue;
                    Vector2 f = Plan2.FromYaw(h.yaw), r = Plan2.Right(f), o = q.p - h.p;
                    Vector2 e = h.p + r * Mathf.Clamp(Vector2.Dot(o, r), -k.w * 0.5f + 0.8f, k.w * 0.5f - 0.8f) + f * Mathf.Clamp(Vector2.Dot(o, f), -k.d * 0.5f + 0.8f, k.d * 0.5f - 0.8f);
                    float d = (e - q.p).magnitude; if (d < near && d > 2.5f) { near = d; best = h; at = e; }
                }
                if (best != null && (home == null || (q.p - home.centre).magnitude > 24f)) Cable(On(q, -0.32f, 7.9f), new Vector3(at.x, best.y + Mathf.Min(3.1f, L.kit[best.kit].h * 0.55f), at.y), 0.35f);
            }
        }
    }

    void Cable(Vector3 a, Vector3 b, float sag)
    {
        const int n = 5; const float r = GroundBuilder.CableR;
        Vector3 d = (b - a).normalized, side = Vector3.Cross(Up, d).normalized, up = Vector3.Cross(d, side);
        GV W(int i, int k)
        {
            float t = (float)i / n, an = k * 2.0944f; Vector3 o = side * Mathf.Cos(an) + up * Mathf.Sin(an);
            return new GV { p = Vector3.Lerp(a, b, t) - Up * (sag * 4f * t * (1f - t)) + o * r, n = o, c = GroundBuilder.Tint(0.2f, 0.2f, 0.21f), layer = (byte)GroundLayer.AsphaltOld, mode = 2, extra = 1, uv = new Vector2(a.x, a.z) * 0.25f };
        }
        for (int i = 0; i < n; i++) for (int k = 0; k < 3; k++) m.Quad(W(i, k), W(i, k + 1), W(i + 1, k + 1), W(i + 1, k));
    }

    // ---------------------------------------------------------------- railway behind the station
    void Railway()
    {
        foreach (var t in plan.rails)
        {
            float z = t[2];
            for (float x = t[0]; x < t[1] - 0.1f; x += 24f)
            {
                float x1 = Mathf.Min(t[1], x + 24f);
                // darker bed with sleepers, two rails
                m.surface = SurfaceKind.None;
                GV G(float px, float dz, float y, GroundLayer l, Color32 c, Vector3 n) { Vector2 q = new Vector2(px, z + dz); return new GV { p = CityHeight.On(q, y), n = n, c = c, layer = (byte)l, uv = q / 3f }; }
                Color32 bed = GroundBuilder.Tint(0.72f, 0.64f, 0.56f), steel = GroundBuilder.Tint(0.95f, 0.8f, 0.68f), side = GroundBuilder.Tint(0.5f, 0.38f, 0.3f);
                m.Quad(G(x, -1.4f, 0.15f, GroundLayer.Gravel, bed, Up), G(x, 1.4f, 0.15f, GroundLayer.Gravel, bed, Up), G(x1, 1.4f, 0.15f, GroundLayer.Gravel, bed, Up), G(x1, -1.4f, 0.15f, GroundLayer.Gravel, bed, Up));
                foreach (float r in new[] { -0.76f, 0.76f })
                {
                    m.Quad(G(x, r - 0.035f, 0.31f, GroundLayer.Concrete, steel, Up), G(x, r + 0.035f, 0.31f, GroundLayer.Concrete, steel, Up), G(x1, r + 0.035f, 0.31f, GroundLayer.Concrete, steel, Up), G(x1, r - 0.035f, 0.31f, GroundLayer.Concrete, steel, Up));
                    foreach (float sg in new[] { 1f, -1f }) m.Quad(G(x, r + sg * 0.035f, 0.31f, GroundLayer.Concrete, side, Vector3.forward * sg), G(x1, r + sg * 0.035f, 0.31f, GroundLayer.Concrete, side, Vector3.forward * sg), G(x1, r + sg * 0.06f, 0.14f, GroundLayer.Concrete, side, Vector3.forward * sg), G(x, r + sg * 0.06f, 0.14f, GroundLayer.Concrete, side, Vector3.forward * sg));
                }
            }
        }
        m.surface = SurfaceKind.Concrete;
        foreach (var p in plan.platforms)
        {
            const float h = 1.05f;
            for (float x = p.xMin; x < p.xMax - 0.1f; x += 12.5f)
            {
                float x1 = Mathf.Min(p.xMax, x + 12.5f);
                GV G(float px, float pz, float y, Vector3 n, GroundLayer l, Color32 c) { Vector2 q = new Vector2(px, pz); return new GV { p = CityHeight.On(q, y), n = n, c = c, layer = (byte)l, uv = new Vector2(px / 2.4f, (pz + y) / 2.4f) }; }
                Color32 t = GroundBuilder.Tint(1f), e = GroundBuilder.Tint(1.5f, 1.45f, 1.3f), w = GroundBuilder.Tint(0.85f, 0.82f, 0.78f, 0.8f);
                m.Quad(G(x, p.yMin + 0.4f, h, Up, GroundLayer.Paving, t), G(x, p.yMax - 0.4f, h, Up, GroundLayer.Paving, t), G(x1, p.yMax - 0.4f, h, Up, GroundLayer.Paving, t), G(x1, p.yMin + 0.4f, h, Up, GroundLayer.Paving, t));
                foreach (float sg in new[] { 1f, -1f })
                {
                    float z = sg > 0f ? p.yMax : p.yMin;
                    m.Quad(G(x, z - sg * 0.4f, h, Up, GroundLayer.Concrete, e), G(x, z, h, Up, GroundLayer.Concrete, e), G(x1, z, h, Up, GroundLayer.Concrete, e), G(x1, z - sg * 0.4f, h, Up, GroundLayer.Concrete, e));
                    m.Quad(G(x, z, h, Vector3.forward * sg, GroundLayer.Concrete, w), G(x1, z, h, Vector3.forward * sg, GroundLayer.Concrete, w), G(x1, z, -0.1f, Vector3.forward * sg, GroundLayer.Concrete, w), G(x, z, -0.1f, Vector3.forward * sg, GroundLayer.Concrete, w));
                }
            }
            foreach (float sg in new[] { 1f, -1f })
            {
                float x = sg > 0f ? p.xMax : p.xMin; GV G(float z, float y) => new GV { p = CityHeight.On(new Vector2(x, z), y), n = Vector3.right * sg, c = GroundBuilder.Tint(0.85f), layer = (byte)GroundLayer.Concrete, uv = new Vector2(z / 3f, y / 3f) };
                m.Quad(G(p.yMin, h), G(p.yMax, h), G(p.yMax, -0.1f), G(p.yMin, -0.1f));
            }
        }
    }

    // ---------------------------------------------------------------- land around the city
    /// Fields up to the haze, an earth bank that stops cars, and an invisible wall behind it.
    public static void Outside(BlockFinder land, GroundBuilder m, List<Vector3> wallV, List<int> wallT, List<Vector2> bankLine)
    {
        m.single = new GroundChunk();
        m.surface = SurfaceKind.Grass;
        GV V(Vector2 q, GroundLayer l, Color32 c) { var v = GroundBuilder.Flat(CityHeight.On(q, 0.1f), l, c, CityHeight.Normal(q)); return v; }
        Poly.Fill(land.outside, 64f, (a, b, c) =>
        {
            Vector2 mid = (a + b + c) / 3f; int i = Mathf.FloorToInt(mid.x / 128f), j = Mathf.FloorToInt(mid.y / 64f);
            float r = RoadMesher.Rnd(i * 7 + 3, j * 13 + 5), t = 0.85f + 0.3f * RoadMesher.Rnd(i + 91, j - 17);
            float edge = Mathf.Max(Mathf.Abs(mid.x), Mathf.Abs(mid.y));
            var l = edge < 925f ? GroundLayer.Grass : r < 0.55f ? GroundLayer.Field : r < 0.8f ? GroundLayer.Grass : GroundLayer.Dirt;
            Color32 col = l == GroundLayer.Field ? GroundBuilder.Tint(t, t * (0.95f + 0.15f * r), t * 0.9f) : GroundBuilder.Tint(t);
            m.surface = edge < 1090f ? SurfaceKind.Grass : SurfaceKind.None;
            m.Tri(V(a, l, col), V(b, l, col), V(c, l, col));
        });
        m.surface = SurfaceKind.None;
        // rough land to the horizon
        float[] rim = { 1300f, 1700f, 2300f, 3200f };
        for (int k = 0; k + 1 < rim.Length; k++)
            for (int i = 0; i < 48; i++)
            {
                Vector2 P(float r, int n) { float u = n / 12f * 2f - 1f; int side = (n / 12) % 4; u = (n % 12) / 12f * 2f - 1f; return side == 0 ? new Vector2(u * r, r) : side == 1 ? new Vector2(r, -u * r) : side == 2 ? new Vector2(-u * r, -r) : new Vector2(-r, u * r); }
                Vector2 a = P(rim[k], i), b = P(rim[k], i + 1), c = P(rim[k + 1], i + 1), d = P(rim[k + 1], i);
                float t = 0.85f + 0.3f * RoadMesher.Rnd(i, k * 7); Color32 col = GroundBuilder.Tint(t, t, t * 0.93f);
                m.Quad(V(a, GroundLayer.Field, col), V(b, GroundLayer.Field, col), V(c, GroundLayer.Field, col), V(d, GroundLayer.Field, col));
            }
        // earth bank
        var city = Poly.Grow(Poly.Union(land.corridors), 1f, true);
        Path64 big = null; foreach (var p in Poly.Grow(city, 44f, true)) if (big == null || Math.Abs(Clipper.Area(p)) > Math.Abs(Clipper.Area(big))) big = p;
        var raw = Poly.From(big); var line = new List<Vector2>();
        for (int i = 0; i < raw.Count; i++) { Vector2 a = raw[i], b = raw[(i + 1) % raw.Count]; int k = Mathf.Max(1, Mathf.RoundToInt((b - a).magnitude / 14f)); for (int j = 0; j < k; j++) { Vector2 q = Vector2.Lerp(a, b, (float)j / k); if (line.Count == 0 || (line[line.Count - 1] - q).magnitude > 5f) line.Add(q); } }
        bankLine.AddRange(line);
        m.surface = SurfaceKind.Dirt;
        int N = line.Count;
        float[] off = { -4.5f, -1.1f, 1.1f, 4.5f }, up = { 0f, 1.9f, 1.9f, 0f };
        for (int i = 0; i < N; i++)
        {
            GV P(int n, int j)
            {
                Vector2 c = line[n % N], o = Plan2.Right((line[(n + 1) % N] - line[(n - 1 + N) % N]).normalized), q = c + o * off[j];
                float h = up[j] * (0.85f + 0.3f * RoadMesher.Rnd(n % N, 5));
                return new GV { p = CityHeight.On(q, h + (j == 0 || j == 3 ? 0f : 0.1f)), n = (Up + new Vector3(o.x, 0f, o.y) * (j == 0 ? -0.5f : j == 3 ? 0.5f : 0f)).normalized, c = GroundBuilder.Tint(0.95f), layer = (byte)GroundLayer.Grass, uv = q / 4f };
            }
            for (int j = 0; j < 3; j++) m.Quad(P(i, j), P(i, j + 1), P(i + 1, j + 1), P(i + 1, j));
            Vector3 a0 = CityHeight.On(line[i], -1f), b0 = CityHeight.On(line[(i + 1) % N], -1f);
            int v = wallV.Count; wallV.Add(a0); wallV.Add(b0); wallV.Add(b0 + Up * 14f); wallV.Add(a0 + Up * 14f);
            wallT.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3, v, v + 2, v + 1, v, v + 3, v + 2 });
        }
    }
}
