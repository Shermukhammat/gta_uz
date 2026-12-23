using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

/// What stands in every block. General recipes (panel houses, centre, old town, park) and hand-made ones for landmarks.
public partial class BlockPlan
{
    readonly CityLayout L;
    readonly StreetGraph g;
    readonly BlockFinder land;
    readonly KitTable kit;
    readonly HomeSite home;
    System.Random rnd;

    static readonly string[] Chinar = { "chinar_a", "chinar_b", "chinar_b" };
    static readonly string[] Yard = { "chinar_b", "mulberry", "chinar_b", "poplar", "mulberry", "chinar_a" };
    static readonly string[] Park = { "chinar_a", "chinar_b", "chinar_b", "chinar_a", "chinar_b", "poplar", "pine" };
    static readonly string[] OldTown = { "mulberry", "mulberry", "poplar", "chinar_b" };

    public BlockPlan(CityLayout layout) { L = layout; g = layout.g; land = layout.land; kit = layout.kit; home = HomeSite.Find(g); }

    float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
    bool Chance(float p) => rnd.NextDouble() < p;
    static Vector2 V(float x, float y) => new Vector2(x, y);
    string last = "";
    string Pick(string[] list)
    {
        float sum = 0f; foreach (var n in list) sum += Weight(n);
        for (int k = 0; k < 4; k++)
        {
            float x = R(0f, sum);
            foreach (var n in list) { x -= Weight(n); if (x <= 0f) { if (n == last && list.Length > 1 && k < 3) break; last = n; return n; } }
        }
        return list[0];
    }
    float Weight(string n) => kit[n] == null ? 0f : Mathf.Max(0.3f, kit.Weight(n));

    CityBlock B(float x, float y, string name)
    {
        var b = land.At(V(x, y));
        if (b == null) { Debug.LogError($"[City] no block at {x},{y} for {name}"); return null; }
        b.name = name;
        rnd = new System.Random(CityPlan.Seed * 31 + b.id * 7919);
        return b;
    }

    static readonly string[] HighA = { "panel9a", "panel9b", "panel7", "panel9a" };
    static readonly string[] HighB = { "panel9a", "panel7", "tower16", "panel9b", "panel9a" };
    static readonly string[] Mid = { "panel5", "panel4", "khrush5", "panel4" };
    static readonly string[] MidHigh = { "panel7", "panel5", "panel4", "panel9b" };
    static readonly string[] Old = { "stalin3", "stalin3", "brick3u", "oldsoviet5" };
    static readonly string[] OldOffice = { "stalin3", "office_c", "oldsoviet5", "office_a", "brick3u" };
    static readonly string[] Office = { "office_a", "office_b", "office_c", "stalin3" };
    static readonly string[] Shops = { "shop_a", "shop_b", "shop_c", "shop_d" };

    public void Build()
    {
        // metro entrances at the big junctions, named like the real stations
        rnd = new System.Random(CityPlan.Seed + 9);
        Metro("Abdulla Qodiriy", -22f, 320f, 90f); Metro("Yunusobod", 24f, 590f, 270f); Metro("Bodomzor", 24f, 530f, 270f); Metro("O‘zbekiston", -224f, -52f, 90f);
        Metro("Paxtakor", -480f, 215f, 90f); Metro("Bunyodkor", -500f, -290f, 45f); Metro("Chilonzor", -625f, -470f, 270f); Metro("Oybek", 455f, 150f, 90f); Metro("Toshkent", 24f, -610f, 270f);
        Metro("Milliy bog‘", -640f, -404f, 135f); Metro("Buyuk Ipak Yo‘li", 688f, 145f, 90f);

        // ---- landmarks first, they need their exact place
        Square(B(0, 0, "square"));
        Hotel(B(200, 0, "hotel"));
        Broadway(B(-120, 120, "sayilgoh"));
        Maydon(B(-332, 104, "maydon"));
        Theatre(B(-122, -140, "theatre"));
        TashkentCity(B(-566, -112, "tashkent_city"));
        Majlis(B(-716, -318, "majlis"));
        Circus(B(-612, 222, "circus"));
        Chorsu(B(-822, 352, "chorsu"));
        Station(B(120, -636, "station"));
        Tower(B(122, 706, "tv_tower"));
        Minor(B(-148, 566, "minor"));
        foreach (var x in new[] { -120f, 120f }) Interchange(B(x, 789, "interchange"));

        // ---- old town
        HomeBlock(B(-620, 350, "home"));
        foreach (var q in new[] { V(-770, 590), V(-665, 575), V(-760, 505), V(-660, 495) }) Mahalla(B(q.x, q.y, "mahalla"), true);
        Mahalla(B(-545, 510, "mahalla"), true);
        Outskirts(B(-700, 720, "northwest"));

        // ---- centre
        Centre(B(100, 200, "centre_ne"), Office, OldOffice);
        Centre(B(120, -160, "centre_se"), OldOffice, Old);
        Centre(B(-200, 285, "navoi_n"), OldOffice, Old);
        Centre(B(-320, -140, "karimov_s"), Old, Old);
        Centre(B(355, 265, "osiyo_1"), OldOffice, Mid);
        Centre(B(-90, -350, "rustaveli"), Old, Mid);
        Centre(B(120, -350, "mirobod_1"), OldOffice, Old);
        CanalStrip(B(-455, 80, "furqat"));
        CanalStrip(B(-435, -150, "zokirov"));
        Residential(B(-400, 310, "navoi_w"), new[] { "khrush5", "brick3u", "stalin3" }, Mid, false);

        // ---- panel districts
        Residential(B(-370, 560, "shayxontohur"), MidHigh, Mid, true);
        Residential(B(-800, 130, "olmazor"), MidHigh, Mid, true);
        Residential(B(355, 25, "shahrisabz"), new[] { "office_b", "stalin3", "brick3u", "panel7" }, Mid, true);
        Residential(B(580, 30, "oybek"), MidHigh, Mid, true, "school");
        Residential(B(800, 0, "parkent"), HighA, MidHigh, true, "supermarket");
        Residential(B(580, 265, "osiyo_2"), MidHigh, Mid, true);
        Residential(B(800, 350, "yunusobod_e"), HighB, MidHigh, true, "mall");
        Residential(B(130, 450, "yunusobod_1"), HighA, Mid, true, "school");
        Residential(B(350, 450, "yunusobod_2"), HighB, Mid, true);
        Residential(B(580, 450, "yunusobod_3"), HighA, MidHigh, true, "hospital");
        Residential(B(700, 680, "yunusobod_n"), HighB, HighA, true, "fuel_n");
        Residential(B(355, -185, "shevchenko"), Old, Mid, true);
        Residential(B(590, -185, "fidokor"), MidHigh, Mid, true);
        Residential(B(350, -360, "nukus_1"), new[] { "khrush5", "stalin3", "panel5" }, Mid, true);
        Residential(B(600, -360, "nukus_2"), Mid, Mid, true, "supermarket");
        Residential(B(810, -410, "east_ring"), HighA, Mid, true, "fuel_e");
        Residential(B(110, -515, "vokzal_w"), new[] { "stalin3", "office_c", "khrush5" }, Mid, true);
        Residential(B(360, -515, "vokzal_1"), Mid, Mid, true);
        Residential(B(600, -510, "vokzal_2"), Mid, Mid, true);
        Residential(B(-260, -350, "muqimiy_n"), Old, Mid, false);
        Residential(B(-90, -520, "afrosiyob"), new[] { "stalin3", "brick3u", "khrush5" }, Mid, true);
        Residential(B(-240, -530, "qatortol_e"), Mid, Mid, true);
        Residential(B(-420, -350, "bunyodkor_e"), HighA, Mid, true);
        Residential(B(-180, -690, "janubiy"), MidHigh, Mid, true, "supermarket");
        // Chilonzor
        Residential(B(-530, -500, "chilonzor_1"), HighA, Mid, true, "school");
        Residential(B(-780, -650, "chilonzor_2"), HighA, Mid, true, "mall");
        Residential(B(-500, -720, "chilonzor_3"), HighA, Mid, true, "hospital");
        Residential(B(-390, -530, "chilonzor_4"), Mid, Mid, true);
        foreach (var b in land.blocks) if (b.name == "" && b.size > 300f) Debug.LogWarning($"[City] block {b.id} at {b.centre} has no recipe");
    }

    void Metro(string name, float x, float y, float yaw)
    {
        var q = L.Close("metro_entrance", V(x, y), yaw, 24f);
        if (q == null) return;
        var b = land.At(q.p); Vector2 f = Plan2.FromYaw(q.yaw);
        if (b != null) L.Ground(b, Poly.And(Rect(q.p + f * 1.5f, 11f, 18f, q.yaw), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.19f);
        L.pois.Add(new RoadNetwork.Poi { name = name, type = PoiType.Metro, pos = CityHeight.On(q.p + f * 7f, 0.2f), yaw = q.yaw });
    }

    // ==================================================================== pieces of recipes
    CityBlock cur;

    /// Row of buildings along a street side.
    void Line(Frontage f, string[] kinds, float setback, float gap0, float gap1, float margin = 3f)
    {
        float s = f.s0 + 1f;
        int miss = 0;
        while (s < f.s1 - 9f && miss < 60)
        {
            string n = Pick(kinds); var k = kit[n];
            if (k == null) break;
            if (s + k.w > f.s1) { n = Smallest(kinds); k = kit[n]; if (s + k.w > f.s1) break; }
            float mid = s + k.w * 0.5f;
            // On a bend the facade steps back so its ends stay off the pavement.
            float sag = 0f;
            for (int i = 0; i <= 4; i++) { Vector2 q = f.At(s + k.w * i / 4f, 0f) - f.At(mid, 0f); sag = Mathf.Max(sag, Vector2.Dot(q, f.In(mid))); }
            var b = L.Building_(n, f.At(mid, setback + sag + k.d * 0.5f), f.FaceYaw(mid), margin);
            if (b != null) { s += k.w + R(gap0, gap1); miss = 0; } else { s += 2.5f; miss++; }
        }
    }
    string Smallest(string[] l) { string b = l[0]; foreach (var n in l) if (kit[n] != null && kit[n].w < kit[b].w) b = n; return b; }

    /// Small shops in the holes that are left beside the pavement.
    void ShopsIn(Frontage f, float every, float chance)
    {
        for (float s = f.s0 + 8f; s < f.s1 - 8f; s += 3f)
        {
            if (!Chance(chance)) { s += every * 0.4f; continue; }
            string n = Pick(Shops); var k = kit[n];
            Vector2 p = f.At(s, 1.4f + k.d * 0.5f);
            if (L.Building_(n, p, f.FaceYaw(s), 1.6f) == null) continue;
            var pave = Poly.Many(new[] { Plan2.Box(f.At(s, 1.6f), k.w * 0.5f + 1.5f, 2.2f, f.FaceYaw(s)) });
            L.Ground(cur, Poly.And(pave, cur.area), GroundLayer.Paving, 0.185f);
            if (Chance(0.5f)) L.pois.Add(new RoadNetwork.Poi { name = n == "shop_a" ? "Non" : n == "shop_b" ? "Oziq-ovqat" : n == "shop_c" ? "Dorixona" : "Avto ehtiyot qismlar", type = n == "shop_a" ? PoiType.Food : n == "shop_d" ? PoiType.Service : PoiType.Shop, pos = CityHeight.On(f.At(s, 0.5f), 0.2f), yaw = f.FaceYaw(s) });
            s += k.w + every;
        }
    }

    /// Parallel rows of houses inside a block.
    void Rows(CityBlock b, string[] kinds, float yaw, float row, float gap0, float gap1, float margin, float inset = 5f, Func<Vector2, bool> where = null)
    {
        Vector2 f = Plan2.FromYaw(yaw), r = Plan2.Right(f);
        float u0 = float.MaxValue, u1 = float.MinValue, v0 = float.MaxValue, v1 = float.MinValue;
        foreach (var q in b.line) { float u = Vector2.Dot(q, r), v = Vector2.Dot(q, f); u0 = Mathf.Min(u0, u); u1 = Mathf.Max(u1, u); v0 = Mathf.Min(v0, v); v1 = Mathf.Max(v1, v); }
        bool turn = false;
        for (float v = v0 + inset + 7f; v < v1 - inset; v += turn ? row : 3f)
        {
            turn = false;
            for (float u = u0 + inset; u < u1 - inset;)
            {
                string n = Pick(kinds); var k = kit[n];
                Vector2 p = r * (u + k.w * 0.5f) + f * v;
                if (b.Contains(p) && (where == null || where(p)) && L.Building_(n, p, yaw + (Chance(0.5f) ? 0f : 180f), margin) != null) { u += k.w + R(gap0, gap1); turn = true; }
                else u += 3f;
            }
        }
    }

    /// Asphalt road through the yard from one street to another, with parking bays.
    void Drive(CityBlock b, Frontage a, float sa, Frontage c, float sc, float depthA, float depthC, float width = 5.6f, int bays = 3)
    {
        Vector2 p0 = a.At(sa, -0.3f), p1 = a.At(sa, depthA), q1 = c.At(sc, depthC), q0 = c.At(sc, -0.3f);
        var pts = new List<Vector2> { p0, p1 }; var rad = new List<float> { 0f, 7f };
        Vector2 na = a.In(sa), nc = c.In(sc);
        if (Mathf.Abs(Vector2.Dot(na, nc)) > 0.5f)
        {
            // opposite sides: jog sideways half way
            Vector2 side = Plan2.Right(na); float d = Vector2.Dot(q1 - p1, side);
            if (Mathf.Abs(d) > 6f) { Vector2 m = p1 + side * d; pts.Add(m); rad.Add(7f); }
        }
        pts.Add(q1); rad.Add(7f); pts.Add(q0); rad.Add(0f);
        Road(b, pts, rad, width, bays);
        L.Open(a, sa, width + 1.2f); L.Open(c, sc, width + 1.2f);
    }

    void Road(CityBlock b, List<Vector2> pts, List<float> rad, float width, int bays)
    {
        var line = PathLine.Build(pts, rad, 8f, 12f);
        var area = Poly.Band(line.p, width);
        // parking bays at right angles to the road
        for (int tries = 0, done = 0; tries < 40 && done < bays; tries++)
        {
            int n = 4 + rnd.Next(5); float len = n * 2.6f, s = R(10f + len * 0.5f, line.Length - 10f - len * 0.5f), sg = Chance(0.5f) ? 1f : -1f;
            if (line.Length < len + 24f) break;
            Vector2 d0 = line.Dir(s - len * 0.5f), d1 = line.Dir(s + len * 0.5f);
            if (Vector2.Dot(d0, d1) < 0.999f) continue;
            Vector2 c = line.Off(s, sg * (width * 0.5f + 2.55f)); float yaw = Plan2.Yaw(line.Dir(s));
            if (!L.Free(c, 5.6f, len + 2f, yaw, (byte)(CityLayout.Street | CityLayout.Building | CityLayout.Hard | CityLayout.Water))) continue;
            area = Poly.Add(area, Poly.Many(new[] { Plan2.Box(c - Plan2.Right(line.Dir(s)) * sg * 0.2f, 2.7f, len * 0.5f, yaw) }));
            L.Mark(c, 5.4f, len, yaw, CityLayout.Hard);
            for (int i = 0; i < n; i++)
            {
                Vector2 q = line.Off(s - len * 0.5f + (i + 0.5f) * 2.6f, sg * (width * 0.5f + 2.5f));
                L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(q, CityPlan.HomeLift + 0.01f), yaw = Plan2.Yaw(Plan2.Right(line.Dir(s)) * (Chance(0.8f) ? sg : -sg)) });
            }
            done++;
        }
        L.Ground(b, Poly.And(Poly.Union(area), Poly.Grow(b.area, 0.06f)), GroundLayer.AsphaltOld, CityPlan.HomeLift, true);
    }

    Paths64 Rect(Vector2 c, float w, float d, float yaw = 0f) => Poly.Many(new[] { Plan2.Box(c, w * 0.5f, d * 0.5f, yaw) });
    Paths64 Disk(Vector2 c, float r, int n = 40) => Poly.Many(new[] { Poly.Circle(c, r, n) });

    GroundArea Path(CityBlock b, float width, GroundLayer layer, params Vector2[] pts)
    {
        var a = Poly.Band(pts, width, true);
        var clip = Poly.And(a, Poly.Grow(b.area, 0.06f));
        L.Walk(new List<Vector2>(pts), Mathf.Max(1.5f, width - 0.8f));
        return L.Ground(b, clip, layer, 0.185f);
    }

    /// Trees at random with a minimum distance.
    void Trees(CityBlock b, string[] kinds, float spacing, int most, Func<Vector2, bool> where = null, float s0 = 0.75f, float s1 = 1.15f)
    {
        Vector2 lo = V(float.MaxValue, float.MaxValue), hi = -lo;
        foreach (var q in b.line) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
        int n = 0;
        for (int t = 0; t < most * 14 && n < most; t++)
        {
            Vector2 p = V(R(lo.x, hi.x), R(lo.y, hi.y));
            if (where != null && !where(p)) continue;
            string k = kinds[rnd.Next(kinds.Length)];
            if (!L.FreeRound(p, 1.6f, CityLayout.Street) || !b.Contains(p)) continue;
            if (L.Tree(k, p, R(0f, 360f), R(s0, s1), 0.16f, spacing * 0.3f) != null) n++;
        }
    }
    void Bushes(CityBlock b, int count, Func<Vector2, bool> where = null)
    {
        Vector2 lo = V(float.MaxValue, float.MaxValue), hi = -lo;
        foreach (var q in b.line) { lo = Vector2.Min(lo, q); hi = Vector2.Max(hi, q); }
        for (int t = 0, n = 0; t < count * 12 && n < count; t++)
        {
            Vector2 p = V(R(lo.x, hi.x), R(lo.y, hi.y));
            if (where != null && !where(p)) continue;
            if (!L.FreeRound(p, 0.9f, (byte)(CityLayout.Street | CityLayout.Building | CityLayout.Hard | CityLayout.Thing | CityLayout.Water)) || !b.Contains(p)) continue;
            L.Thing_("bush", p, R(0f, 360f), 0.16f, R(0.7f, 1.25f), 0.5f); n++;
        }
    }
    /// Straight hedge, broken where something is in the way.
    void Hedge(Vector2 a, Vector2 b)
    {
        float len = (b - a).magnitude; Vector2 d = (b - a) / len; float yaw = Plan2.Yaw(Plan2.Left(d));
        for (float s = 1f; s < len - 0.9f; s += 1.87f)         // ends overlap, so no gap shows
            if (L.Free(a + d * s, 1.8f, 0.9f, yaw, (byte)(CityLayout.Street | CityLayout.Building | CityLayout.Hard | CityLayout.Thing | CityLayout.Water))) { L.Thing_("hedge_2m", a + d * s, yaw, 0.15f, 1f, 0f, true); L.Mark(a + d * s, 1.4f, 0.9f, yaw, CityLayout.Thing); }
    }
    void Bench(Vector2 p, float yaw) => L.Thing_("bench", p, yaw, 0.185f, 1f, 0.7f);
    void Lamp(Vector2 p, float yaw, float scale = 0.55f) => L.Thing_("lamp_single", p, yaw, 0.18f, scale, 0.3f);

    /// Paved strip with railing, trees and benches along the canal.
    void Bank(CityBlock b)
    {
        var c = CityHeight.canal;
        foreach (float sg in new[] { 1f, -1f })
        {
            float off = CityHeight.CanalHalf + 2.7f;
            var run = new List<Vector2>();
            void Flush() { if (run.Count > 4) { var a = Poly.Band(run, 3.2f); L.Ground(b, Poly.And(a, Poly.Grow(b.area, 0.05f)), GroundLayer.Paving, 0.185f); L.Walk(new List<Vector2>(run), 2.6f); } run.Clear(); }
            for (float s = 0f; s < c.Length; s += 4f) { Vector2 p = c.Off(s, sg * off); if (b.Contains(p)) run.Add(p); else Flush(); }
            Flush();
            int i = 0;
            for (float s = 0f; s < c.Length; s += 11f, i++)
            {
                Vector2 p = c.Off(s, sg * (CityHeight.CanalHalf + 6.6f)); if (!b.Contains(p)) continue;
                L.Tree(i % 3 == 0 ? "chinar_a" : "chinar_b", p, R(0, 360), R(0.8f, 1.05f));
                Vector2 q = c.Off(s + 5.5f, sg * (CityHeight.CanalHalf + 4.7f)), dir = c.Dir(s + 5.5f); float toWater = Plan2.Yaw(Plan2.Right(dir) * -sg);
                if (!b.Contains(q)) continue;
                if (i % 3 == 0) Bench(q, toWater); else if (i % 3 == 1) Lamp(q, toWater);
            }
        }
    }

    /// Longest street side: its direction rules the rows inside.
    float AxisYaw(CityBlock b) { Frontage best = null; foreach (var f in L.Of(b)) if (best == null || f.Len > best.Len) best = f; return best == null ? 0f : best.FaceYaw((best.s0 + best.s1) * 0.5f); }
    bool ByCanal(CityBlock b) { foreach (var q in b.line) if (CityHeight.canal.Distance(q) < 12f) return true; return false; }

    // ==================================================================== general recipes
    /// Soviet micro-district: houses along the streets, rows inside, yard road, shops, trees.
    void Residential(CityBlock b, string[] front, string[] inner, bool shops, string special = "")
    {
        if (b == null) return;
        cur = b;
        var fs = L.Of(b);
        fs.Sort((x, y) => x.e.c.rank != y.e.c.rank ? x.e.c.rank.CompareTo(y.e.c.rank) : y.Len.CompareTo(x.Len));
        if (ByCanal(b)) Bank(b);
        if (special.StartsWith("fuel")) Fuel(b, fs);
        // yard road between two quiet streets
        Frontage a = null, c = null;
        foreach (var f in fs) { if (f.e.c.rank >= 5 || f.Len < 70f) continue; if (a == null) a = f; else if (c == null || Better(a, f, c)) c = f; }
        if (a != null && c == null) c = a;
        if (a != null)
        {
            float sa = Mathf.Lerp(a.s0, a.s1, a == c ? 0.24f : R(0.36f, 0.64f)), sc = Mathf.Lerp(c.s0, c.s1, a == c ? 0.76f : R(0.36f, 0.64f));
            float deep = Mathf.Clamp(Mathf.Sqrt(b.size) * 0.27f, 32f, 58f);
            Drive(b, a, sa, c, sc, deep, deep, 5.6f, b.size > 30000f ? 5 : 3);
        }
        float axis = AxisYaw(b);
        if (special == "school" || special == "hospital" || special == "mall" || special == "supermarket") Public(b, special, axis, fs);
        foreach (var f in fs)
        {
            bool big = f.e.c.rank >= 3;
            Line(f, big ? front : f.e.c.rank == 2 ? front : inner, big ? 7f : 5f, 11f, 19f, 4.5f);
        }
        Rows(b, inner, axis, 34f, 12f, 20f, 7f);
        if (shops) foreach (var f in fs) if (f.e.c.rank <= 4) ShopsIn(f, 26f, 0.55f);
        Playground(b, axis);
        Trees(b, Yard, 6f, Mathf.RoundToInt(b.size / 420f));
        Bushes(b, Mathf.RoundToInt(b.size / 1300f));
    }
    static bool Better(Frontage a, Frontage f, Frontage c) => Vector2.Dot(a.In((a.s0 + a.s1) * 0.5f), f.In((f.s0 + f.s1) * 0.5f)) < Vector2.Dot(a.In((a.s0 + a.s1) * 0.5f), c.In((c.s0 + c.s1) * 0.5f)) - 0.4f;

    void Playground(CityBlock b, float yaw)
    {
        for (int t = 0; t < 60; t++)
        {
            Vector2 p = b.line[rnd.Next(b.line.Count)]; p = Vector2.Lerp(p, b.centre, R(0.35f, 1f));
            if (!L.Free(p, 22f, 18f, yaw, (byte)(CityLayout.Street | CityLayout.Building | CityLayout.Hard | CityLayout.Water))) continue;
            L.Ground(b, Rect(p, 18f, 14f, yaw), GroundLayer.Dirt, 0.18f);
            Vector2 f = Plan2.FromYaw(yaw), r = Plan2.Right(f);
            foreach (float sg in new[] { 1f, -1f }) { Bench(p + f * sg * 8.2f + r * 3f, yaw + (sg > 0 ? 180f : 0f)); Bench(p + f * sg * 8.2f - r * 3f, yaw + (sg > 0 ? 180f : 0f)); }
            L.Thing_("bin", p + r * 10f, yaw, 0.17f);
            Lamp(p - r * 10f, yaw + 90f);
            // low fence around the ball court, open at two corners
            for (int i = 0; i < 6; i++) foreach (float sg in new[] { 1f, -1f }) if (i != (sg > 0f ? 0 : 5)) L.Thing_("fence_3m", p + r * (i * 3f - 7.5f) + f * sg * 7.1f, yaw, 0.17f, 1f, 0f, true);
            for (int i = 0; i < 4; i++) foreach (float sg in new[] { 1f, -1f }) L.Thing_("fence_3m", p + r * sg * 9.05f + f * (i * 3f - 4.5f), yaw + 90f, 0.17f, 1f, 0f, true);
            break;
        }
        for (int t = 0; t < 80; t++)
        {
            Vector2 p = Vector2.Lerp(b.line[rnd.Next(b.line.Count)], b.centre, R(0.2f, 0.9f));
            if (!L.Free(p, 6f, 4f, yaw, (byte)(CityLayout.Street | CityLayout.Building | CityLayout.Hard | CityLayout.Water | CityLayout.Thing))) continue;
            if (L.FreeRound(p, 6f, CityLayout.Hard)) continue;      // the lorry must reach it
            L.Thing_("container_bins", p, yaw, 0.17f, 1f, 2.3f); break;
        }
    }

    /// School, hospital, mall or supermarket facing the busiest street that has room.
    void Public(CityBlock b, string what, float axis, List<Frontage> fs)
    {
        var order = new List<Frontage>(fs); order.Sort((x, y) => y.e.c.rank.CompareTo(x.e.c.rank));
        var k = kit[what];
        if (k == null) return;
        foreach (var f in order)
        {
            if (f.Len < k.w + 24f || f.e.c.rank >= 5) continue;
            for (float u = 0.5f; u > 0.12f; u -= 0.06f)
                foreach (float side in new[] { u, 1f - u })
                {
                    float s = Mathf.Lerp(f.s0, f.s1, side), back = what == "school" ? 22f : what == "hospital" ? 20f : 17f;
                    var p = L.Building_(what, f.At(s, back + k.d * 0.5f), f.FaceYaw(s), 5f);
                    if (p == null) continue;
                    // forecourt with parking or trees
                    var court = Poly.And(Rect(f.At(s, back * 0.5f), k.w * 0.92f, back + 0.4f, f.FaceYaw(s)), Poly.Grow(b.area, 0.06f));
                    if (what == "school") { Path(b, 4f, GroundLayer.Paving, f.At(s, -0.2f), f.At(s, back + 1f)); L.Mark(f.At(s, back * 0.5f), k.w, back, f.FaceYaw(s), CityLayout.NoTree); FenceLine(f, s - k.w * 0.5f - 3f, s + k.w * 0.5f + 3f, 0.6f, s); }
                    else
                    {
                        L.Ground(b, court, GroundLayer.AsphaltOld, CityPlan.HomeLift, true);
                        L.Open(f, s - k.w * 0.3f, 6.4f); L.Open(f, s + k.w * 0.3f, 6.4f);
                        for (float x = -k.w * 0.40f; x < k.w * 0.40f; x += 2.6f) { Vector2 q = f.At(s + x, back - 3.2f); L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(q, CityPlan.HomeLift + 0.01f), yaw = f.FaceYaw(s) + 180f }); }
                    }
                    L.pois.Add(new RoadNetwork.Poi { name = what == "school" ? "Maktab" : what == "hospital" ? "Shifoxona" : what == "mall" ? "Savdo markazi" : "Supermarket", type = what == "school" || what == "hospital" ? PoiType.Service : PoiType.Shop, pos = CityHeight.On(f.At(s, 1f), 0.2f), yaw = f.FaceYaw(s) });
                    return;
                }
        }
    }

    void FenceLine(Frontage f, float s0, float s1, float inside, float gateAt)
    {
        for (float s = s0 + 1.5f; s < s1; s += 3f)
        {
            if (Mathf.Abs(s - gateAt) < 4f || s < f.s0 || s > f.s1 || L.Opened(f.e, f.right, s, 2f)) continue;
            Vector2 p = f.At(s, inside);
            if ((L.What(p) & (CityLayout.Building | CityLayout.Hard)) != 0) continue;
            L.Thing_("fence_3m", p, f.FaceYaw(s), 0.18f, 1f, 0f, true);
        }
    }

    /// Fuel station with two entrances from the ring road.
    void Fuel(CityBlock b, List<Frontage> fs)
    {
        Frontage f = null; foreach (var x in fs) if (x.e.c == CityPlan.Ring && (f == null || x.Len > f.Len)) f = x;
        if (f == null || kit["fuel_station"] == null) return;
        var k = kit["fuel_station"];
        float s = Mathf.Lerp(f.s0, f.s1, 0.46f), depth = k.d + 18f;
        for (int i = 0; i < 30; i++)
        {
            float t = s + (i % 2 == 0 ? 1 : -1) * i * 4f;
            if (t < f.s0 + 30f || t > f.s1 - 30f || Vector2.Dot(f.In(t - 24f), f.In(t + 24f)) < 0.999f) continue;
            var p = L.Building_("fuel_station", f.At(t, 9f + k.d * 0.5f), f.FaceYaw(t), 6f);
            if (p == null) continue;
            var apron = Poly.And(Rect(f.At(t, depth * 0.5f - 0.3f), 52f, depth, f.FaceYaw(t)), Poly.Grow(b.area, 0.06f));
            L.Ground(b, apron, GroundLayer.AsphaltOld, CityPlan.HomeLift, true);
            p.y = CityHeight.At(p.p) + CityPlan.HomeLift + 0.02f; p.building = false;
            L.Open(f, t - 20f, 8.5f); L.Open(f, t + 20f, 8.5f);
            L.pois.Add(new RoadNetwork.Poi { name = "Yoqilg‘i quyish shoxobchasi", type = PoiType.Fuel, pos = CityHeight.On(f.At(t, 6f), 0.12f), yaw = f.FaceYaw(t) });
            return;
        }
        Debug.LogWarning("[City] no room for a fuel station in " + b.name);
    }

    /// Dense older streets: long facades close to the pavement, courtyards behind.
    void Centre(CityBlock b, string[] main, string[] side)
    {
        if (b == null) return;
        cur = b;
        if (ByCanal(b)) Bank(b);
        var fs = L.Of(b); fs.Sort((x, y) => y.e.c.rank.CompareTo(x.e.c.rank));
        Frontage a = null, c = null;
        for (int i = fs.Count - 1; i >= 0; i--) { var f = fs[i]; if (f.Len < 60f || f.e.c == CityPlan.Round) continue; if (a == null) a = f; else if (c == null) c = f; }
        if (a != null && c != null) Drive(b, a, Mathf.Lerp(a.s0, a.s1, R(0.4f, 0.6f)), c, Mathf.Lerp(c.s0, c.s1, R(0.4f, 0.6f)), 34f, 34f, 5.2f, 3);
        foreach (var f in fs) Line(f, f.e.c.rank >= 4 ? main : side, f.e.c.rank >= 3 ? 4.5f : 3.2f, 5f, 9f, 2.2f);
        Rows(b, new[] { "stalin3", "khrush5", "office_c" }, AxisYaw(b), 36f, 12f, 18f, 8f);
        foreach (var f in fs) ShopsIn(f, 40f, 0.3f);
        Trees(b, Yard, 6f, Mathf.RoundToInt(b.size / 380f));
        Bushes(b, Mathf.RoundToInt(b.size / 1100f));
    }

    /// Low houses with yards behind clay and brick walls.
    void Mahalla(CityBlock b, bool deep)
    {
        if (b == null) return;
        cur = b;
        L.baseLayer[b] = GroundLayer.Clay;
        string[] houses = { "house_a", "house_b", "house_c", "house_d" };
        foreach (var f in L.Of(b))
        {
            float s = f.s0 + 0.6f;
            while (s < f.s1 - 3f)
            {
                string n = Pick(houses); var k = kit[n];
                bool first = Chance(0.5f);
                float wall = 3f * (1 + rnd.Next(3)) + (Chance(0.75f) ? 4.4f : 0f);
                if (first) s = WallRun(f, s, wall);
                float set = Chance(0.6f) ? 0.25f : R(2.5f, 5f), mid = s + k.w * 0.5f;
                if (s + k.w < f.s1 - 0.5f && L.Building_(n, f.At(mid, set + k.d * 0.5f), f.FaceYaw(mid), 0.1f) != null)
                {
                    if (set > 1f) WallRun(f, s, k.w);
                    s += k.w + 0.1f;
                }
                else s = WallRun(f, s, 3f);
                if (!first) s = WallRun(f, s, wall);
            }
        }
        if (deep) Rows(b, houses, AxisYaw(b) + R(-4f, 4f), 17f, 6f, 13f, 1.6f, 9f);
        Trees(b, OldTown, 5f, Mathf.RoundToInt(b.size / 210f), null, 0.75f, 1.15f);
        Bushes(b, Mathf.RoundToInt(b.size / 700f));
    }

    /// Wall panels with a gate now and then. Returns the new position.
    float WallRun(Frontage f, float s, float len)
    {
        float end = Mathf.Min(s + len, f.s1 - 0.3f); bool gate = len > 5f;
        // one owner, one paint: wall and gate of a run match
        int owner = rnd.Next(60); string panel = kit.Variant("wall_3m", owner), door = kit.Variant("wall_gate", owner);
        while (s < end - 1.2f)
        {
            bool g1 = gate && end - s >= 4.4f && kit["wall_gate"] != null; float w = g1 ? kit["wall_gate"].w : 3f;
            Vector2 p = f.At(s + w * 0.5f, 0.35f);
            if (L.Free(p, w - 0.3f, 0.4f, f.FaceYaw(s), CityLayout.Building)) { L.Thing_(g1 ? door : panel, p, f.FaceYaw(s + w * 0.5f), 0.1f, 1f, 0f, true); L.Mark(p, w, 0.6f, f.FaceYaw(s), CityLayout.Building); }
            if (g1) gate = false;
            s += w;
        }
        return Mathf.Max(s, end);
    }
}
