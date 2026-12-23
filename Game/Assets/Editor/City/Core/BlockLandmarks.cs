using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

/// Hand-made blocks: the places everybody in Tashkent knows.
public partial class BlockPlan
{
    static CityPlan.Place Spot(string kit) { foreach (var p in CityPlan.places) if (p.kit == kit) return p; return null; }

    /// Puts the landmark exactly on its place in the plan.
    Piece Landmark(string name, float lift = 0.18f)
    {
        var p = Spot(name);
        var b = L.Building_(name, p.p, p.yaw, 0f, true);
        if (b != null)
        {
            b.y = CityHeight.At(p.p) + lift; b.building = false; b.own = true;
            // nothing grows in front of a famous front: it should be seen from the street
            var k = kit[name];
            if (name != "tv_tower" && name != "temur_statue" && name != "nest_one") L.Mark(p.p + Plan2.FromYaw(p.yaw) * (k.d * 0.5f + 45f), Mathf.Min(k.w * 0.55f, 40f), 90f, p.yaw, CityLayout.NoTree);
        }
        return b;
    }

    // ---------------------------------------------------------------- Amir Temur xiyoboni
    void Square(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        L.Ground(b, Disk(V(0, 0), 21f, 48), GroundLayer.Granite, 0.2f);
        Landmark("temur_statue", 0.2f);
        var ring = Poly.Sub(Disk(V(0, 0), 46.5f, 56), Disk(V(0, 0), 42.5f, 56));
        L.Ground(b, ring, GroundLayer.Paving, 0.185f);
        L.Walk(Closed(44.5f, 24), 3.4f);
        L.Walk(Closed(18f, 14), 3f);
        for (int i = 0; i < 8; i++)
        {
            Vector2 d = Plan2.FromYaw(i * 45f + 22.5f * 0f), r = Plan2.Right(d);
            Path(b, i % 2 == 0 ? 7f : 4.5f, i % 2 == 0 ? GroundLayer.Granite : GroundLayer.Paving, d * 17f, d * 44.5f, d * 68.4f);
            float hw = i % 2 == 0 ? 4.4f : 3.1f;
            foreach (float sg in new[] { 1f, -1f })
            {
                Hedge(d * 24f + r * sg * hw, d * 41f + r * sg * hw); Hedge(d * 49f + r * sg * hw, d * 64f + r * sg * hw);
                if (i % 2 == 0) { Vector2 q = d * 31f + r * sg * (hw + 1.3f); L.Thing_("flower_bed", q, Plan2.Yaw(r), 0.16f, 1f, 1f); }
            }
            Vector2 m = Plan2.FromYaw(i * 45f + 22.5f);
            foreach (float a in new[] { -7f, 7f }) { Vector2 q = Plan2.FromYaw(i * 45f + 22.5f + a) * 40.7f; Bench(q, Plan2.Yaw(q)); }
            Lamp(m * 47.6f, Plan2.Yaw(-m)); Lamp(m * 22.6f, Plan2.Yaw(-m));
            L.Thing_("bin", Plan2.FromYaw(i * 45f + 12f) * 41.2f, i * 45f, 0.16f);
            for (int k = 0; k < 2; k++) L.Thing_("flower_bed", Plan2.FromYaw(i * 45f + 13f + k * 19f) * 23.3f, i * 45f + 13f + k * 19f, 0.16f, 1f, 1f);
        }
        // big plane trees in two rings
        for (int i = 0; i < 16; i++) { Vector2 d = Plan2.FromYaw(i * 22.5f + 11.25f); L.Tree("chinar_a", d * R(54f, 57f), R(0, 360), R(0.95f, 1.15f), 0.16f, 1.2f); }
        for (int i = 0; i < 8; i++) { Vector2 d = Plan2.FromYaw(i * 45f + 22.5f); L.Tree("chinar_b", d * R(32f, 34f), R(0, 360), R(0.95f, 1.1f), 0.16f, 1.2f); }
        for (int i = 0; i < 24; i++) { Vector2 d = Plan2.FromYaw(i * 15f + 7.5f); L.Tree(i % 3 == 0 ? "poplar" : "chinar_b", d * R(61.5f, 63.5f), R(0, 360), R(0.8f, 1f), 0.16f, 1.2f); }
        Bushes(b, 26);
    }
    static List<Vector2> Closed(float r, int n) { var l = Poly.Circle(Vector2.zero, r, n); l.Add(l[0]); return l; }

    // ---------------------------------------------------------------- Mehmonxona O'zbekiston
    void Hotel(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        var s = Spot("hotel_uzbekistan");
        Landmark("hotel_uzbekistan", 0.3f);
        float x = s.p.x, z = s.p.y, front = x - kit["hotel_uzbekistan"].d * 0.5f;
        L.Ground(b, Poly.And(Rect(V((front + 60f) * 0.5f, z), front - 60f + 4f, 92f), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.2f);
        foreach (float dz in new[] { -26f, 26f })
        {
            L.Thing_("fountain", V(front - 14f, z + dz), 0f, 0.2f, 0.8f, 7f);
            L.pois.Capacity = Mathf.Max(L.pois.Capacity, 64);
        }
        for (float dz = -42f; dz <= 42f; dz += 7f) { L.Thing_("flower_bed", V(front - 27f, z + dz), 90f, 0.2f, 1f, 1f); if (Mathf.Abs(dz) > 8f) L.Tree("poplar", V(front - 31f, z + dz + 3f), R(0, 360), R(0.55f, 0.65f), 0.2f, 1f, 1f, true); }
        L.Walk(new List<Vector2> { V(88f, 0f), V(front - 4f, 0f), V(front - 4f, z + 40f) }, 4f);
        // car park behind
        var back = L.Front(b, "Shahrisabz");
        if (back != null)
        {
            float s0 = Near(back, V(236f, -46f)), s1 = Near(back, V(236f, 58f));
            float bx = x + kit["hotel_uzbekistan"].d * 0.5f;
            L.Ground(b, Poly.And(Rect(V((bx + 12f + 240f) * 0.5f, 6f), 240f - bx - 12f, 120f), Poly.Grow(b.area, 0.06f)), GroundLayer.AsphaltOld, CityPlan.HomeLift, true);
            L.Open(back, s0, 7f); L.Open(back, s1, 7f);
            for (float zz = -46f; zz < 60f; zz += 2.6f) foreach (float xx in new[] { bx + 17f, bx + 33f, bx + 38.5f }) if (b.Contains(V(xx, zz)) && L.Free(V(xx, zz), 5f, 2.4f, 0f, CityLayout.Street)) L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(V(xx, zz), CityPlan.HomeLift + 0.01f), yaw = xx < bx + 35f ? 90f : 270f });
        }
        foreach (var f in L.Of(b)) if (f.e.street.StartsWith("Mustaqillik") || f.e.street.StartsWith("Movaro")) Line(f, new[] { "office_c", "stalin3", "office_a" }, 4f, 7f, 12f, 3f);
        L.Close("metro_entrance", V(96f, -56f), 300f);
        Trees(b, Park, 6f, 60); Bushes(b, 24);
    }
    static float Near(Frontage f, Vector2 p) => Mathf.Clamp(f.e.path.Project(p, out _), f.s0 + 6f, f.s1 - 6f);

    // ---------------------------------------------------------------- Sayilgoh ("Broadway"), street for walking
    void Broadway(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        Vector2 e0 = V(-78f, 46f), m = V(-140f, 80f), w0 = V(-231f, 92f);
        var line = PathLine.Build(new[] { e0 + (e0 - m).normalized * 4f, m, w0 + (w0 - m).normalized * 4f }, new[] { 0f, 60f, 0f });
        L.Ground(b, Poly.And(Poly.Band(line.p, 15f), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.19f);
        var walk = new List<Vector2>(); for (float s = 3f; s < line.Length - 2f; s += 12f) walk.Add(line.At(s));
        L.Walk(walk, 9f);
        int i = 0;
        for (float s = 9f; s < line.Length - 8f; s += 8.5f, i++)
            foreach (float sg in new[] { 1f, -1f })
            {
                Vector2 q = line.Off(s, sg * 5.6f), d = line.Dir(s); float inn = Plan2.Yaw(Plan2.Right(d) * -sg);
                if (i % 2 == 0) L.Tree(i % 4 == 0 ? "chinar_a" : "chinar_b", q, R(0, 360), R(0.8f, 1f), 0.19f, 1f, 2f, true);
                else if (i % 4 == 1) { Bench(q, inn); L.Thing_("bin", line.Off(s + 1.8f, sg * 5.7f), inn, 0.19f); }
                else Lamp(line.Off(s, sg * 6.4f), inn, 0.6f);
                if (i % 4 == 3) L.Building_("kiosk", line.Off(s, sg * 9.6f), inn, 0.4f, false, true);
            }
        for (float s = 20f; s < line.Length - 16f; s += 17f) L.Thing_("flower_bed", line.At(s), Plan2.Yaw(Plan2.Right(line.Dir(s))), 0.19f, 1f, 1f);
        L.Close("metro_entrance", V(-96f, 38f), 118f);
        var a = L.Front(b, "Matbuotchilar"); var c = L.Front(b, "Navoiy");
        if (a != null && c != null) Drive(b, a, Near(a, V(-228f, 150f)), c, Near(c, V(-128f, 200f)), 32f, 32f, 5.2f, 2);
        foreach (var f in L.Of(b))
        {
            if (f.e.c == CityPlan.Round) continue;
            Line(f, f.e.c.rank >= 4 ? OldOffice : Old, 4.5f, 6f, 10f, 2.4f);
        }
        Rows(b, new[] { "stalin3", "office_c" }, 0f, 36f, 14f, 20f, 9f);
        Trees(b, Park, 6f, 55); Bushes(b, 20);
    }

    // ---------------------------------------------------------------- Mustaqillik maydoni
    void Maydon(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        Bank(b);
        const float ax = -276f, cz = 86f;
        // colonnade with the storks at the entrance from the city side
        var arch = L.Building_("ezgulik_arch", V(ax, cz), 90f, 0f, true); arch.y = CityHeight.At(V(ax, cz)) + 0.2f; arch.building = false; arch.own = true;
        L.Mark(V(ax + 40f, cz), 46f, 74f, 90f, CityLayout.NoTree);           // free view through the columns from the street
        L.Ground(b, Poly.And(Poly.Add(Rect(V(-318f, cz), 160f, 92f), Rect(V(-318f, cz), 60f, 200f)), Poly.Sub(Poly.Grow(b.area, 0.06f), Poly.Band(new List<Vector2>(CityHeight.canal.p), 2f * (CityHeight.CanalHalf + 9f)))), GroundLayer.Granite, 0.2f);
        Path(b, 9f, GroundLayer.Granite, V(-262f, cz), V(-244f, cz)); Path(b, 8f, GroundLayer.Granite, V(-390f, cz), V(-416f, cz));
        L.Walk(new List<Vector2> { V(-300f, cz), V(-340f, cz), V(-390f, cz) }, 8f); L.Walk(new List<Vector2> { V(-318f, cz - 88f), V(-318f, cz - 20f), V(-318f, cz + 20f), V(-318f, cz + 96f) }, 6f);
        foreach (float dz in new[] { -29f, 29f }) foreach (float x in new[] { -300f, -336f, -372f }) L.Thing_("fountain", V(x, cz + dz), 0f, 0.2f, 1f, 9f);
        foreach (float sg in new[] { 1f, -1f })
        {
            for (float x = -388f; x <= -292f; x += 6f) L.Thing_("flower_bed", V(x, cz + sg * 14f), 0f, 0.2f, 1f, 1f);
            for (float x = -390f; x <= -290f; x += 12f) { Lamp(V(x, cz + sg * 44f), sg > 0f ? 180f : 0f, 0.7f); Bench(V(x + 5f, cz + sg * 43f), sg > 0f ? 180f : 0f); }
        }
        // lawns with pines and planes
        for (float x = -396f; x <= -258f; x += 9f) foreach (float sg in new[] { 1f, -1f }) for (int r = 0; r < 3; r++) { Vector2 q = V(x + (r % 2) * 4.5f, cz + sg * (52f + r * 11f)); if (b.Contains(q)) L.Tree(r == 0 ? "poplar" : r == 1 ? "chinar_b" : "chinar_a", q, R(0, 360), R(0.85f, 1.1f), 0.16f, 1.4f); }
        foreach (var f in L.Of(b)) { if (f.e.street.StartsWith("Matbuot")) for (float s = f.s0 + 10f; s < f.s1 - 6f; s += 4f) { Vector2 q = f.At(s, 2.2f); if (Mathf.Abs(q.y - cz) > 34f) Hedge(f.At(s - 2f, 1.6f), f.At(s + 2f, 1.6f)); } }
        L.Close("metro_entrance", V(-262f, 20f), 90f);
        Trees(b, Park, 6f, 40); Bushes(b, 30);
        L.pois.Add(new RoadNetwork.Poi { name = "Mustaqillik maydoni", type = PoiType.Metro, pos = CityHeight.On(V(-256f, 20f), 0.2f), yaw = 90f });
    }

    // ---------------------------------------------------------------- Alisher Navoiy teatri
    void Theatre(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        var t = Spot("navoi_theatre"); var k = kit["navoi_theatre"];
        Landmark("navoi_theatre", 0.3f);
        float front = t.p.x + k.d * 0.5f;                       // looks east
        L.Ground(b, Poly.And(Poly.Add(Rect(V((front - 17f) * 0.5f - 4f, t.p.y), -front + 17f - 6f + 24f, 78f), Rect(t.p, k.d + 12f, k.w + 12f)), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.2f);
        L.Thing_("fountain", V(front * 0.5f - 12f, t.p.y), 0f, 0.2f, 1.25f, 11f);
        foreach (float sg in new[] { 1f, -1f })
        {
            for (float x = front + 4f; x < -24f; x += 6f) L.Thing_("flower_bed", V(x, t.p.y + sg * 21f), 0f, 0.2f, 1f, 1f);
            for (float x = front + 2f; x < -22f; x += 9f) L.Tree("chinar_b", V(x, t.p.y + sg * 33f), R(0, 360), R(0.85f, 1f), 0.2f, 1f, 2f, true);
            for (float x = front + 6f; x < -24f; x += 12f) { Bench(V(x, t.p.y + sg * 27f), sg > 0f ? 180f : 0f); Lamp(V(x + 6f, t.p.y + sg * 26f), sg > 0f ? 180f : 0f, 0.6f); }
        }
        L.Walk(new List<Vector2> { V(-19f, t.p.y + 16f), V(-45f, t.p.y + 16f), V(front + 5f, t.p.y + 14f), V(front + 5f, t.p.y - 14f), V(-45f, t.p.y - 16f), V(-19f, t.p.y - 16f) }, 5f);
        var a = L.Front(b, "Buyuk Turon"); var c = L.Front(b, "Bunyodkor");
        if (a != null && c != null) Drive(b, a, Near(a, V(-212f, -198f)), c, Near(c, V(-104f, -240f)), 26f, 24f, 5.2f, 2);
        foreach (var f in L.Of(b)) if (f.e.c != CityPlan.Round && !(f.e.street.StartsWith("Amir") )) Line(f, f.e.c.rank >= 4 ? Old : new[] { "stalin3", "oldsoviet5", "office_c" }, 4.5f, 7f, 12f, 3f);
        Trees(b, Park, 6f, 70); Bushes(b, 26);
    }

    // ---------------------------------------------------------------- Tashkent City
    void TashkentCity(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        Landmark("nest_one", 0.2f);
        L.Building_("city_tower_a", V(-655f, -86f), 0f, 1f); L.Building_("city_tower_b", V(-512f, -166f), 90f, 1f);
        L.Building_("city_tower_a", V(-648f, -158f), 90f, 1f); L.Building_("mall", V(-580f, -197f), 180f, 1f);
        foreach (var q in L.pieces) if (b.Contains(q.p)) { q.y = CityHeight.At(q.p) + 0.2f; q.building = false; }
        // everything is one paved deck with lawns cut into it
        var deck = Poly.Grow(b.area, 0.06f);
        var lawns = new Paths64();
        foreach (var r in new[] { new Rect(-634f, -72f, 34f, 18f), new Rect(-540f, -72f, 38f, 18f), new Rect(-622f, -150f, 26f, 20f), new Rect(-538f, -152f, 12f, 34f), new Rect(-680f, -130f, 12f, 24f), new Rect(-634f, -128f, 14f, 30f) })
            lawns.AddRange(Rect(V(r.x + r.width * 0.5f, r.y + r.height * 0.5f), r.width, r.height));
        L.Ground(b, Poly.Sub(deck, lawns), GroundLayer.Granite, 0.2f);
        foreach (var r in lawns) { var c = Poly.From(r); Vector2 m = (c[0] + c[2]) * 0.5f; float w = Mathf.Abs(c[0].x - c[2].x), d = Mathf.Abs(c[0].y - c[2].y); for (float x = -w * 0.5f + 4f; x < w * 0.5f - 2f; x += 7.5f) for (float y = -d * 0.5f + 4f; y < d * 0.5f - 2f; y += 8f) L.Tree(Chance(0.35f) ? "pine" : "chinar_b", m + V(x, y), R(0, 360), R(0.85f, 1.05f), 0.17f, 1f, 1.5f, false); }
        L.Thing_("fountain", V(-606f, -96f), 0f, 0.2f, 1f, 9f); L.Thing_("fountain", V(-536f, -96f), 0f, 0.2f, 0.8f, 7f);
        for (float x = -676f; x < -500f; x += 14f) { Lamp(V(x, -80f), 0f, 0.7f); if (L.FreeRound(V(x + 6f, -76f), 1f, CityLayout.Thing)) Bench(V(x + 6f, -76f), 180f); }
        for (float x = -672f; x < -506f; x += 7f) L.Thing_("flower_bed", V(x, -53f), 0f, 0.2f, 1f, 1.1f);
        L.Walk(new List<Vector2> { V(-690f, -78f), V(-640f, -62f - 14f), V(-600f, -78f), V(-540f, -78f), V(-496f, -78f) }, 5f);
        L.Walk(new List<Vector2> { V(-600f, -78f), V(-618f, -120f), V(-612f, -160f), V(-540f, -160f), V(-536f, -100f), V(-540f, -78f) }, 4f);
        L.pois.Add(new RoadNetwork.Poi { name = "Tashkent City Mall", type = PoiType.Shop, pos = CityHeight.On(V(-580f, -226f), 0.2f), yaw = 180f });
    }

    // ---------------------------------------------------------------- Oliy Majlis and its park
    void Majlis(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        var s = Spot("oliy_majlis"); var k = kit["oliy_majlis"];
        Landmark("oliy_majlis", 0.4f);
        Vector2 f = Plan2.FromYaw(s.yaw), r = Plan2.Right(f);
        L.Ground(b, Rect(s.p, k.w + 26f, k.d + 26f, s.yaw), GroundLayer.Granite, 0.2f);
        // grand walk to the avenue
        float reach = 0f; while (b.Contains(s.p + f * reach)) reach += 1f;
        Path(b, 16f, GroundLayer.Granite, s.p + f * (k.d * 0.5f), s.p + f * (reach + 1f));
        for (float d = k.d * 0.5f + 14f; d < reach - 8f; d += 7f)
            foreach (float sg in new[] { 1f, -1f }) { Vector2 q = s.p + f * d + r * sg * 12f; L.Tree("pine", q, R(0, 360), R(0.9f, 1.05f), 0.16f, 1f, 1f); Hedge(q - f * 3f - r * sg * 3f, q + f * 3f - r * sg * 3f); }
        for (float d = k.d * 0.5f + 10f; d < reach - 12f; d += 24f) L.Thing_("fountain", s.p + f * d, 0f, 0.2f, 0.7f, 6.5f);
        // pond
        Vector2 pond = V(-800f, -400f);
        var water = new List<Vector2>(); for (int i = 0; i < 30; i++) { float an = i * 12f; Vector2 u = Plan2.Rot(V(1f, 0f), an); float rr = 1f + 0.16f * Mathf.Sin(an * Mathf.Deg2Rad * 3f + 0.6f); water.Add(pond + V(u.x * 50f * rr, u.y * 27f * rr)); }
        var lake = new Paths64 { Poly.To(water) };
        L.Ground(b, Poly.Sub(Poly.Grow(lake, 4.2f, true), lake), GroundLayer.Paving, 0.185f);
        var wa = L.Ground(b, lake, GroundLayer.Concrete, -0.35f); wa.water = true; L.MarkPoly(lake, CityLayout.Water);
        var shore = Poly.From(Poly.Grow(lake, 2.2f, true)[0]); var loop = new List<Vector2>(); for (int i = 0; i < shore.Count; i += Mathf.Max(1, shore.Count / 18)) loop.Add(shore[i]); loop.Add(loop[0]); L.Walk(loop, 3f);
        for (int i = 0; i < loop.Count - 1; i += 2) { Vector2 o = (loop[i] - pond).normalized; Bench(loop[i] + o * 3.4f, Plan2.Yaw(-o)); }
        // park paths
        Path(b, 4f, GroundLayer.Paving, V(-868f, -200f), V(-800f, -240f), V(-770f, -300f), V(-776f, -352f));
        Path(b, 4f, GroundLayer.Paving, V(-770f, -300f), V(-740f, -210f), V(-660f, -190f), V(-600f, -262f), V(-560f, -262f));
        Path(b, 4f, GroundLayer.Paving, V(-862f, -430f), V(-846f, -410f)); Path(b, 4f, GroundLayer.Paving, V(-752f, -400f), V(-700f, -440f));
        Path(b, 4f, GroundLayer.Paving, V(-660f, -190f), V(-700f, -150f), V(-712f, -150f));
        // houses along Karimov street and the ring road
        foreach (var x in L.Of(b)) if (x.e.street.StartsWith("Islom")) Line(x, OldOffice, 5f, 9f, 15f, 4f);
        var a = L.Front(b, "Islom"); var c = L.Front(b, "Kichik");
        for (int i = 0; i < 7; i++) if (c != null) { float at = Mathf.Lerp(c.s0, c.s1, 0.08f + i * 0.055f); L.Building_(Pick(HighA), c.At(at, 14f), c.FaceYaw(at), 9f); }
        Trees(b, Park, 7f, 330, null, 0.8f, 1.2f); Bushes(b, 60);
        foreach (var q in new[] { V(-770f, -300f), V(-660f, -190f), V(-800f, -240f) }) { Lamp(q + V(3f, 0f), 270f, 0.6f); Bench(q + V(-4f, 2f), 90f); }
    }

    // ---------------------------------------------------------------- Toshkent sirki
    void Circus(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        var s = Spot("circus");
        Landmark("circus", 0.25f);
        L.Ground(b, Poly.And(Poly.Add(Disk(s.p, 47f, 48), Rect(s.p + V(0f, 46f), 46f, 60f)), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.2f);
        L.Walk(new List<Vector2> { s.p + V(0f, 62f), s.p + V(0f, 44f), s.p + V(30f, 32f), s.p + V(43f, 0f) }, 5f);
        foreach (float sg in new[] { 1f, -1f }) { for (int i = 0; i < 5; i++) L.Tree("chinar_b", s.p + V(sg * (27f + i * 1.5f), 38f + i * 6f - 6f), R(0, 360), 0.9f, 0.2f, 1f, 3f); for (int i = 0; i < 3; i++) L.Thing_("flower_bed", s.p + V(sg * 14f, 45f + i * 6f), 90f, 0.2f, 1f, 1f); Lamp(s.p + V(sg * 18f, 50f), sg > 0f ? 270f : 90f, 0.7f); }
        var w = L.Front(b, "Olmazor"); var e = L.Front(b, "Furqat");
        if (w != null && e != null) Drive(b, w, Near(w, V(-700f, 120f)), e, Near(e, V(-508f, 105f)), 40f, 40f, 5.6f, 4);
        foreach (var f in L.Of(b)) Line(f, f.e.c.rank >= 4 ? OldOffice : f.e.c.rank == 3 ? new[] { "stalin3", "oldsoviet5" } : MidHigh, 4.5f, 10f, 17f, 4f);
        Rows(b, Mid, 0f, 34f, 12f, 20f, 7f);
        foreach (var f in L.Of(b)) if (f.e.c.rank < 4) ShopsIn(f, 30f, 0.4f);
        Playground(b, 0f);
        L.Close("metro_entrance", s.p + V(-62f, 48f), 20f);
        Trees(b, Yard, 6f, 90); Bushes(b, 30);
    }

    // ---------------------------------------------------------------- Chorsu bazaar and the old town behind it
    void Chorsu(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        L.baseLayer[b] = GroundLayer.Clay;
        var s = Spot("chorsu_dome");
        Landmark("chorsu_dome", 0.35f);
        var south = L.Front(b, "Navoiy"); if (south != null) Line(south, new[] { "shop_a", "shop_c", "choyxona", "shop_b", "shop_a" }, 2.2f, 4f, 9f, 1f);

        // ---- the square: large light slabs, darker rings around the dome and rays between them
        var inside = Poly.Grow(b.area, 0.06f);
        L.Ground(b, Poly.And(Rect(V(-822f, 336f), 260f, 152f), inside), GroundLayer.Granite, 0.2f, false, true, 1.1f);
        var lines = new Paths64();
        foreach (float r in new[] { 42.6f, 58.4f, 80f, 102f }) lines.AddRange(Poly.Sub(Disk(s.p, r + 1.1f, 72), Disk(s.p, r, 72)));
        for (int i = 0; i < 24; i++) { Vector2 d = Plan2.FromYaw(i * 15f + 7.5f); lines.AddRange(Rect(s.p + d * 80f, 0.9f, 73f, i * 15f + 7.5f)); }
        L.Ground(b, Poly.And(Poly.Union(lines), Poly.And(Rect(V(-822f, 336f), 259f, 151f), inside)), GroundLayer.Paving, 0.206f, false, true, 0.8f);

        // ---- raised lawns on both sides of the wide way from the home to the dome, trees at their far ends
        var plots = Poly.Grow(b.area, -3.4f);
        foreach (float sg in new[] { 1f, -1f })
            foreach (var span in new[] { new Vector2(10.5f, 27f), new Vector2(33f, 47f) })
            {
                var ring = new List<Vector2>(); const int n = 8;
                for (int i = 0; i <= n; i++) ring.Add(s.p + Plan2.FromYaw(90f + sg * Mathf.Lerp(span.x, span.y, (float)i / n)) * 63.5f);
                for (int i = n; i >= 0; i--) ring.Add(s.p + Plan2.FromYaw(90f + sg * Mathf.Lerp(span.x, span.y, (float)i / n)) * 78f);
                var bed = Poly.And(Poly.Many(new[] { ring }), plots); if (bed.Count == 0 || !L.FreeRound(s.p + Plan2.FromYaw(90f + sg * (span.x + span.y) * 0.5f) * 71f, 11f, CityLayout.Building)) continue;
                L.Ground(b, bed, GroundLayer.Grass, 0.2f).raised = true;
                L.MarkPoly(bed, CityLayout.Hard, true);
                bool first = span.x < 20f;
                for (float a = span.x + 1.4f; a < span.y - 0.9f; a += 1.66f)
                {
                    // low hedge along the edge towards the dome
                    Vector2 d = Plan2.FromYaw(90f + sg * a), q = s.p + d * 65.6f;
                    if (Poly.Inside(bed, q + d * 0.8f)) L.Thing_("hedge_2m", s.p + d * 64.9f, 90f + sg * a, 0.33f, 1f, 0f, true);
                }
                if (first) for (float r = 67f; r < 77f; r += 3.3f) { Vector2 q = s.p + Plan2.FromYaw(90f + sg * (span.x + 1.6f)) * r; if (Poly.Inside(bed, q)) L.Thing_("flower_bed", q, 90f + sg * (span.x + 1.6f) + 90f, 0.32f, 1f, 0.6f, true); }
                foreach (float a in first ? new[] { 21f, 25.4f } : new[] { 35.4f, 40f, 44.8f })
                {
                    Vector2 q = s.p + Plan2.FromYaw(90f + sg * a) * (a == 21f ? 74.5f : a == 40f ? 69f : 72f);
                    if (Poly.Inside(bed, q)) L.Tree(a == 40f ? "mulberry" : "chinar_b", q, R(0, 360), a == 40f ? 0.95f : R(1f, 1.1f), 0.32f, 1.2f, 2f, true);
                }
                // benches in the shade, looking at the dome, bins and lamps between them
                for (float a = span.x + 3f; a < span.y - 1.5f; a += 5.4f) { Vector2 d = Plan2.FromYaw(90f + sg * a); L.Thing_("bench", s.p + d * 62.3f, Plan2.Yaw(-d), 0.2f, 1f, 0.6f); }
                { Vector2 d = Plan2.FromYaw(90f + sg * (span.y + 1.4f)); L.Thing_("bin", s.p + d * 63.4f, Plan2.Yaw(-d), 0.2f, 1f, 0.4f); }
            }
        // lamps and flowers along the way itself
        foreach (float sg in new[] { 1f, -1f })
            for (float r = 62f; r < 82f; r += 9.5f) { Vector2 q = s.p + V(r, sg * 8.8f); if (Poly.Inside(plots, q)) Lamp(q, sg > 0f ? 180f : 0f, 0.62f); }

        // car park at the ring road
        var w = L.Front(b, "Kichik"); Paths64 lot = null;
        if (w != null)
        {
            float at = Near(w, V(-900f, 390f)); Vector2 c = w.At(at, 14f);
            lot = Poly.And(Rect(c, 62f, 29f, w.FaceYaw(at)), Poly.Grow(b.area, 0.06f)); L.Ground(b, lot, GroundLayer.AsphaltOld, CityPlan.HomeLift, true); lot = Poly.Grow(lot, 2.6f);
            L.Open(w, at, 8f);
            for (float k = -27f; k <= 27f; k += 2.7f) { L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(w.At(at + k, 25.4f), CityPlan.HomeLift + 0.01f), yaw = w.FaceYaw(at) + 180f }); if (Mathf.Abs(k) > 6f) L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(w.At(at + k, 3.4f), CityPlan.HomeLift + 0.01f), yaw = w.FaceYaw(at) }); }
        }
        // stalls in rows around the dome, an open view to the home on the east side
        for (int ring = 0; ring < 2; ring++)
            for (float a = 0f; a < 360f; a += ring == 0 ? 5.2f : 4.7f)
            {
                float rr = 46f + ring * 7.5f; Vector2 d = Plan2.FromYaw(a);
                if (Mathf.Abs(Mathf.DeltaAngle(a, 90f)) < 13f || Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 9f || Mathf.Abs(Mathf.DeltaAngle(a, 0f)) < 6f || Mathf.Abs(Mathf.DeltaAngle(a, 270f)) < 6f) continue;
                Vector2 q = s.p + d * rr;
                if (b.Contains(q + d * 2.5f) && Chance(0.88f) && (lot == null || !Poly.Inside(lot, q))) L.Building_("market_stall", q, a + (ring == 0 ? 0f : 180f), 0.05f, false, true);
            }
        for (float x = -884f; x < -752f; x += 3.7f) foreach (float z in new[] { 283f, 292f }) { if (Mathf.Abs(x + 822f) < 6f) continue; Vector2 q = V(x, z); if (b.Contains(q - V(0f, 4f))) L.Building_("market_stall", q, z < 288f ? 180f : 0f, 0.05f, false, true); }
        L.Close("metro_entrance", V(-748f, 288f), 90f);
        // low fence of trees that leaves the dome in sight from the home
        var east = L.Front(b, "Sag‘bon");
        if (east != null) for (float t = east.s0 + 6f; t < east.s1 - 4f; t += 10f) { Vector2 q = east.At(t, 5f); if (Mathf.Abs(q.y - CityPlan.HomeNorth) > 62f) L.Tree("mulberry", q, R(0, 360), R(0.85f, 1.05f)); }
        // old town to the north
        string[] houses = { "house_a", "house_b", "house_c", "house_d" };
        foreach (var f in L.Of(b)) if (f.e.c.rank <= 1 && f.At((f.s0 + f.s1) * 0.5f, 0f).y > 415f) HouseRow(f, houses);
        Rows(b, houses, 4f, 17f, 5f, 12f, 1.6f, 9f, q => q.y > 420f);
        L.Walk(new List<Vector2> { V(-822f, 268f), V(-822f, 303f), V(-786f, 306f), V(-768f, 330f), V(-766f, 352f), V(-744f, 352f) }, 5f);
        L.Walk(new List<Vector2> { V(-822f, 303f), V(-858f, 308f), V(-878f, 330f), V(-880f, 352f), V(-866f, 392f), V(-822f, 410f), V(-778f, 392f), V(-766f, 352f) }, 4f);
        Trees(b, OldTown, 5f, 120, q => q.y > 405f || q.x < -880f); Bushes(b, 20, q => q.y > 415f);
    }
    void HouseRow(Frontage f, string[] houses)
    {
        for (float s = f.s0 + 0.6f; s < f.s1 - 3f;)
        {
            string n = Pick(houses); var k = kit[n]; float mid = s + k.w * 0.5f;
            if (s + k.w < f.s1 - 0.5f && L.Building_(n, f.At(mid, 0.3f + k.d * 0.5f), f.FaceYaw(mid), 0.1f) != null) s += k.w + 0.1f; else s = WallRun(f, s, 3f);
            s = WallRun(f, s, 3f * (1 + rnd.Next(3)) + (Chance(0.8f) ? 4.4f : 0f));
        }
    }

    // ---------------------------------------------------------------- the player's home and its neighbours
    void HomeBlock(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        L.baseLayer[b] = GroundLayer.Clay;
        var h = L.Building_("home_garage", home.centre, home.Yaw, 0.2f, true);
        if (h != null) { h.y = CityHeight.At(home.centre) + CityPlan.HomeLift; h.building = false; h.own = true; }
        L.openings.Add(new Opening { e = home.e, right = home.right, s0 = home.s - CityPlan.HomeWidth * 0.5f, s1 = home.s + CityPlan.HomeWidth * 0.5f, asphalt = false });
        L.Ground(b, Rect(home.centre, CityPlan.HomeWidth + 1f, CityPlan.HomeDepth + 0.8f, home.Yaw), GroundLayer.Concrete, CityPlan.HomeLift - 0.02f);
        // shops and tea house on Navoiy street, old houses everywhere else
        var s = L.Front(b, "Navoiy");
        if (s != null) Line(s, new[] { "shop_b", "shop_c", "choyxona", "shop_a", "stalin3", "shop_d" }, 2.4f, 3f, 8f, 1f);
        string[] houses = { "house_a", "house_b", "house_c", "house_d" };
        foreach (var f in L.Of(b)) if (f.e.c.rank <= 2) HouseRow(f, houses);
        Rows(b, houses, AxisYaw(b), 17f, 5f, 12f, 1.6f, 9f);
        // a few trees behind the house make the first picture
        Vector2 back = -home.front, side = Plan2.Right(back);
        foreach (float x in new[] { -9f, 1f, 10f }) L.Tree(x == 1f ? "chinar_a" : "mulberry", home.centre + back * (CityPlan.HomeDepth * 0.5f + 5.5f + (x == 1f ? 2f : 0f)) + side * x, R(0, 360), 1f, 0.16f, 0.8f, 1.5f);
        Trees(b, OldTown, 5f, 85); Bushes(b, 30);
    }

    /// North-west corner: old houses, a few panel blocks at the ring road.
    void Outskirts(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        L.baseLayer[b] = GroundLayer.Clay;
        string[] houses = { "house_a", "house_b", "house_c", "house_d" };
        foreach (var f in L.Of(b)) { if (f.e.c.rank >= 2) Line(f, f.e.c.rank >= 5 ? MidHigh : Mid, 7f, 12f, 20f, 4f); }
        foreach (var f in L.Of(b)) if (f.e.c.rank < 2) HouseRow(f, houses);
        Rows(b, houses, 0f, 18f, 5f, 13f, 1.6f, 9f);
        Trees(b, OldTown, 5f, 190); Bushes(b, 50);
    }

    // ---------------------------------------------------------------- railway station
    void Station(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        var s = Spot("station"); var k = kit["station"];
        Landmark("station", 0.3f);
        var f = L.Front(b, "Turkiston"); var n = f;
        foreach (var x in L.Of(b)) if (x.e.street.StartsWith("Turkiston") && x.At((x.s0 + x.s1) * 0.5f, 0f).x < 240f) f = x;
        // square in front
        float z0 = s.p.y + k.d * 0.5f, cx = s.p.x;
        L.Ground(b, Poly.And(Rect(V(cx, z0 + 20f), 150f, 48f), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.2f);
        L.Ground(b, Poly.And(Rect(V(cx, z0 + 30.5f), 122f, 21f), Poly.Grow(b.area, 0.06f)), GroundLayer.AsphaltOld, CityPlan.HomeLift, true);
        if (f != null)
        {
            foreach (float dx in new[] { -46f, 46f }) L.Open(f, Near(f, V(cx + dx, -574f)), 7f);
            for (float x = -56f; x <= 56f; x += 2.7f) L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(V(cx + x, z0 + 23f), CityPlan.HomeLift + 0.01f), yaw = 180f });
        }
        foreach (float dx in new[] { -62f, 62f }) L.Thing_("fountain", V(cx + dx * 0.8f, z0 + 9.5f), 0f, 0.2f, 0.7f, 6.4f);
        for (float x = -66f; x <= 66f; x += 11f) { L.Thing_("flower_bed", V(cx + x, z0 + 16.5f), 0f, 0.2f, 1f, 1f); }
        L.Close("metro_entrance", V(cx + 82f, z0 + 24f), 0f);
        L.Walk(new List<Vector2> { V(cx - 72f, -580f), V(cx - 72f, z0 + 8f), V(cx, z0 + 6f), V(cx + 72f, z0 + 8f), V(cx + 72f, -580f) }, 5f);
        // tracks and platforms behind
        const float r0 = -666f; float x0 = 34f, x1 = 852f;
        L.Ground(b, Poly.And(Poly.Many(new[] { new[] { V(x0, r0 - 34f), V(x1, r0 - 34f), V(x1, r0 + 3f), V(x0, r0 + 3f) } }), b.area), GroundLayer.Gravel, 0.12f);
        rails = new List<float[]>(); foreach (float z in new[] { 0f, -4.8f, -14.6f, -19.4f, -29.2f }) rails.Add(new[] { x0 + 3f, x1 - 3f, r0 + z });
        platforms = new List<Rect> { new Rect(44f, r0 - 11.9f, 250f, 4.6f), new Rect(44f, r0 - 26.6f, 250f, 4.6f) };
        // storage houses and flats east of the station
        foreach (var x in L.Of(b)) if (x.e.street.StartsWith("Turkiston")) { Line(x, new[] { "khrush5", "office_c", "panel5", "stalin3" }, 5f, 14f, 24f, 4f); ShopsIn(x, 30f, 0.4f); }
        for (float x = x0; x < x1; x += 3f) { Vector2 q = V(x, r0 + 6.4f); if (L.Free(q, 3f, 0.6f, 0f, (byte)(CityLayout.Building | CityLayout.Street))) L.Thing_("wall_3m", q, 0f, 0.1f, 1f, 0f, true); }
        Trees(b, Yard, 6f, 170, q => q.y > r0 + 8f || q.y < r0 - 38f); Bushes(b, 60, q => q.y > r0 + 8f || q.y < r0 - 38f);
    }
    public List<float[]> rails = new List<float[]>();          // x0, x1, z
    public List<Rect> platforms = new List<Rect>();

    // ---------------------------------------------------------------- Teleminora
    void Tower(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        var s = Spot("tv_tower");
        Landmark("tv_tower", 0.25f);
        L.Ground(b, Disk(s.p, 37f, 40), GroundLayer.Granite, 0.2f);
        Path(b, 8f, GroundLayer.Granite, s.p + V(0f, -34f), V(122f, 640f), V(122f, 574f)); Path(b, 5f, GroundLayer.Paving, s.p + V(-34f, 0f), V(18f, 700f));
        for (float y = 588f; y < 662f; y += 10f) foreach (float sg in new[] { 1f, -1f }) { L.Tree("poplar", V(122f + sg * 8.5f, y), R(0, 360), 0.8f, 0.16f, 1f); if ((int)y % 20 < 10) L.Thing_("flower_bed", V(122f + sg * 5.4f, y + 5f), 90f, 0.16f, 1f, 1f); }
        var west = L.Front(b, "Amir"); var south = L.Front(b, "Bog‘ishamol");
        if (west != null) { float at = Near(west, V(18f, 622f)); L.Ground(b, Poly.And(Rect(west.At(at, 21f), 44f, 42.6f, west.FaceYaw(at)), Poly.Grow(b.area, 0.06f)), GroundLayer.AsphaltOld, CityPlan.HomeLift, true); L.Open(west, at, 7f); for (float k = -19f; k <= 19f; k += 2.7f) foreach (float d in new[] { 11f, 26f, 39f }) if (Mathf.Abs(k) > 4f || d > 38f) L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(west.At(at + k, d), CityPlan.HomeLift + 0.01f), yaw = west.FaceYaw(at) }); }
        // flats on the east half
        var d0 = L.Front(b, "Ahmad");
        if (d0 != null && south != null) Drive(b, d0, Mathf.Lerp(d0.s0, d0.s1, 0.5f), south, Near(south, V(300f, 566f)), 44f, 40f, 5.6f, 4);
        foreach (var f in L.Of(b)) { if (f.e.street.StartsWith("Amir")) continue; var g2 = new Frontage { e = f.e, right = f.right, s0 = f.s0, s1 = f.s1, block = b }; TrimWest(g2, 205f); if (g2.Len > 30f) Line(g2, HighB, 7f, 14f, 22f, 5f); }
        RowsEast(b, Mid, 215f);
        foreach (var f in L.Of(b)) if (f.e.c.rank <= 3) ShopsIn(f, 30f, 0.4f);
        Trees(b, Park, 7f, 90, q => q.x < 210f); Trees(b, Yard, 6f, 80, q => q.x >= 210f); Bushes(b, 50);
    }
    static void TrimWest(Frontage f, float x) { while (f.Len > 10f && f.At(f.s0, 0f).x < x) f.s0 += 2f; while (f.Len > 10f && f.At(f.s1, 0f).x < x) f.s1 -= 2f; }
    void RowsEast(CityBlock b, string[] kinds, float x0)
    {
        var half = new CityBlock { id = b.id, area = b.area, centre = b.centre, size = b.size, line = new List<Vector2>() };
        foreach (var q in b.line) half.line.Add(V(Mathf.Max(q.x, x0), q.y));
        Rows(half, kinds, 0f, 34f, 12f, 20f, 7f);
    }

    // ---------------------------------------------------------------- Minor masjidi
    void Minor(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        Bank(b);
        var s = Spot("minor_mosque");
        Landmark("minor_mosque", 0.35f);
        L.Ground(b, Poly.And(Poly.Add(Rect(s.p, 88f, 92f), Rect(V(-60f, s.p.y), 96f, 24f)), Poly.Grow(b.area, 0.06f)), GroundLayer.Granite, 0.2f);
        L.Walk(new List<Vector2> { V(-18f, s.p.y), V(-60f, s.p.y), V(s.p.x + 38f, s.p.y), V(s.p.x + 38f, s.p.y - 40f), V(s.p.x - 38f, s.p.y - 40f), V(s.p.x - 52f, s.p.y - 40f) }, 5f);
        for (float x = -100f; x < -24f; x += 9f) foreach (float sg in new[] { 1f, -1f }) { L.Tree("poplar", V(x, s.p.y + sg * 10f), R(0, 360), 0.7f, 0.2f, 1f, 1f, true); L.Thing_("flower_bed", V(x + 4.5f, s.p.y + sg * 7f), 0f, 0.2f, 1f, 1f); }
        L.Thing_("fountain", V(-88f, s.p.y), 0f, 0.2f, 0.75f, 6.8f);
        var f = L.Front(b, "Amir");
        if (f != null)
        {
            float at = Near(f, V(-18f, 628f));
            L.Ground(b, Poly.And(Rect(f.At(at, 16f), 58f, 32.6f, f.FaceYaw(at)), Poly.Grow(b.area, 0.06f)), GroundLayer.AsphaltOld, CityPlan.HomeLift, true); L.Open(f, at, 7f);
            for (float k = -26f; k <= 26f; k += 2.7f) { if (Mathf.Abs(k) > 4f) L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(f.At(at + k, 6f), CityPlan.HomeLift + 0.01f), yaw = f.FaceYaw(at) }); L.parking.Add(new RoadNetwork.ParkingSpot { pos = CityHeight.On(f.At(at + k, 28f), CityPlan.HomeLift + 0.01f), yaw = f.FaceYaw(at) + 180f }); }
            var south = new Frontage { e = f.e, right = f.right, s0 = f.s0, s1 = f.s1, block = b };
        }
        foreach (var x in L.Of(b)) Line(x, x.e.c.rank >= 4 ? OldOffice : Mid, 5.5f, 9f, 15f, 4f);
        Rows(b, Mid, 0f, 36f, 14f, 22f, 7f, 14f);
        L.Close("metro_entrance", V(-30f, 512f), 90f);
        Trees(b, Park, 7f, 190); Bushes(b, 60);
    }

    // ---------------------------------------------------------------- strips and leftovers
    /// Narrow green strip between a street and the canal.
    void CanalStrip(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        Bank(b);
        foreach (var f in L.Of(b)) if (f.e.c.rank <= 2 && f.Len > 60f)
        {
            for (float s = f.s0 + 22f; s < f.s1 - 20f; s += R(46f, 60f)) { string n = Chance(0.35f) ? "choyxona" : Pick(new[] { "shop_c", "shop_b", "shop_a" }); var k = kit[n]; if (k != null) L.Building_(n, f.At(s, 3f + k.d * 0.5f), f.FaceYaw(s), 2f); }
            Path(b, 3f, GroundLayer.Paving, f.At(Mathf.Lerp(f.s0, f.s1, 0.3f), -0.2f), CityHeight.canal.Off(CityHeight.canal.Project(f.At(Mathf.Lerp(f.s0, f.s1, 0.3f), 10f), out float w), Mathf.Sign(w) * (CityHeight.CanalHalf + 3f)));
        }
        foreach (var f in L.Of(b)) if (f.e.c.rank >= 4 && f.Len > 30f) Line(f, new[] { "office_a", "stalin3" }, 5f, 9f, 14f, 3f);
        Trees(b, Park, 6f, Mathf.RoundToInt(b.size / 260f)); Bushes(b, 24);
    }

    /// Grass between the slip roads and the overpass.
    void Interchange(CityBlock b)
    {
        if (b == null) return;
        cur = b;
        Trees(b, new[] { "poplar", "pine" }, 5f, 14, q => Mathf.Abs(q.x) > 60f, 0.5f, 0.7f);
        Bushes(b, 40);
    }
}
