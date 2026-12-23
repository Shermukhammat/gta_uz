using System;
using System.Collections.Generic;
using UnityEngine;

/// Things along the streets: trees, lamps, traffic lights, signs, bus stops, benches, railings.
public class StreetFurniture
{
    readonly CityLayout L;
    readonly StreetGraph g;
    readonly NetworkBuilder nb;
    readonly HomeSite home;
    readonly System.Random rnd = new System.Random(CityPlan.Seed + 77);

    public StreetFurniture(CityLayout layout, NetworkBuilder net) { L = layout; g = layout.g; nb = net; home = HomeSite.Find(g); }

    float R(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
    const float K = StreetClass.Kerb, Pave = RoadMesher.KerbH + 0.01f;

    public void Build()
    {
        foreach (var e in g.edges) MiddleZebra(e);
        foreach (var n in g.nodes) if (n.signal) Lights(n);
        foreach (var e in g.edges)
        {
            if (e.Deck) continue;
            taken.Clear();
            foreach (bool right in new[] { true, false }) Side(e, right);
            if (e.c.median > 0f) Median(e);
        }
        foreach (var n in g.nodes) Signs(n);
        CanalRails();
    }

    // ---- along one side ------------------------------------------------------------------------
    struct Used { public bool right; public float s, room; }
    readonly List<Used> taken = new List<Used>();
    void Take(bool right, float s, float room) => taken.Add(new Used { right = right, s = s, room = room });
    bool Clear(bool right, float s, float room) { foreach (var u in taken) if (u.right == right && Mathf.Abs(u.s - s) < u.room + room) return false; return true; }

    /// Free place in the strip beside the kerb: not at crossings, entrances or the home.
    bool Open(SEdge e, bool right, float s, float room)
    {
        if (s < RoadMesher.GreenFrom(e.legA) + room || s > e.L - RoadMesher.GreenFrom(e.legB) - room) return false;
        if (L.Opened(e, right, s, room + 0.8f)) return false;
        if (L.midZebras.TryGetValue(e, out var z)) foreach (float m in z) if (Mathf.Abs(m - s) < 3.2f + room) return false;
        if (home != null && home.e == e && Mathf.Abs(s - home.s) < (right == home.right ? CityPlan.HomeWidth * 0.5f + 1.2f : 9f) + room) return false;
        return true;
    }

    Piece Put(string kit, SEdge e, bool right, float s, float x, float yaw, float lift = Pave)
    {
        Vector2 p = e.At(s, (e.c.Half + x) * (right ? 1f : -1f));
        var q = new Piece { kit = kit == "billboard" ? L.kit.Variant(kit, L.pieces.Count) : kit, p = p, yaw = yaw, y = CityHeight.At(p) + lift };
        L.pieces.Add(q); L.MarkRound(p, 0.5f, CityLayout.Thing);
        return q;
    }
    static float ToRoad(SEdge e, bool right, float s) => Plan2.Yaw(Plan2.Right(e.path.Dir(s)) * (right ? -1f : 1f));
    /// Direction cars drive on this side.
    static Vector2 Drive(SEdge e, bool right, float s) => e.path.Dir(s) * (right || e.c.OneWay ? 1f : -1f);

    void Side(SEdge e, bool right)
    {
        var c = e.c; var pr = SideProfile.Of(e, right);
        float a = e.legA.laneT, b = e.L - e.legB.laneT;
        if (!pr.walk) { if (c == CityPlan.Ring) Shoulder(e, right); else if (c != CityPlan.St4) Ramp(e, right); return; }
        bool park = c == CityPlan.Round && !right;

        // bus stop behind the junction
        if (c.rank >= 2 && c.rank <= 4 && !c.OneWay && e.L > 170f)
        {
            float s = right ? a + 27f : b - 27f;
            if (Open(e, right, s, 6f) && Open(e, right, s + 5f, 1f) && Open(e, right, s - 5f, 1f))
            {
                Put("bus_stop", e, right, s, K + pr.verge * 0.5f + 0.35f, ToRoad(e, right, s));
                Take(right, s, 7f);
                L.paved.Add(new Opening { e = e, right = right, s0 = s - 8f, s1 = s + 8f });
                L.pois.Add(new RoadNetwork.Poi { name = Short(e.street) + " bekati", type = PoiType.BusStop, pos = CityHeight.On(e.At(s, (c.Half + 1f) * (right ? 1f : -1f)), Pave), yaw = ToRoad(e, right, s) });
                Put("bin", e, right, s + 3.6f, K + 0.7f, ToRoad(e, right, s));
                if (rnd.NextDouble() < 0.55)
                {
                    float at = s + (right ? 7f : -7f); Vector2 k = e.At(at, (c.Half + pr.Total + 2.1f) * (right ? 1f : -1f));
                    if (L.Building_("kiosk", k, ToRoad(e, right, at), 0.3f, false, true) is Piece kp) { kp.y = CityHeight.At(k) + 0.18f; L.pois.Add(new RoadNetwork.Poi { name = "Kiosk", type = PoiType.Shop, pos = CityHeight.On(k, 0.2f), yaw = ToRoad(e, right, at) }); }
                }
            }
        }
        // big boards on the avenues, turned to the drivers
        if (c.rank >= 3 && e.L > 180f && !c.OneWay && rnd.NextDouble() < 0.7)
        {
            float s = Mathf.Lerp(a, b, R(0.5f, 0.7f));
            if (Open(e, right, s, 4f) && Clear(right, s, 4f)) { Put("billboard", e, right, s, K + pr.verge * 0.55f, Plan2.Yaw(-Drive(e, right, s))); Take(right, s, 4.5f); }
        }
        // lamps
        if (c.median <= 0f && c.rank >= 1)
        {
            float step = c.rank == 1 ? 38f : 34f, s = a + (right ? 9f : 9f + step * 0.5f);
            if (c.rank == 1 && right) s = b + 1f;                      // quiet streets: one side only
            for (; s < b - 4f; s += step)
            {
                float x = park ? K + 0.5f : K + 0.45f, q = s;
                for (int k = 0; k < 4 && !(Open(e, right, q, 0.4f) && Clear(right, q, 0.8f)); k++) q += 2.2f;
                if (!Open(e, right, q, 0.4f) || !Clear(right, q, 0.8f)) continue;
                Put("lamp_single", e, right, q, x, ToRoad(e, right, q)); Take(right, q, 2.6f);
            }
        }
        // cables on poles in the old streets
        if (c.rank <= 1 && right)
        {
            var row = new List<Piece>(); poles.Add(row);
            for (float s = a + 5f; s < b - 3f; s += 29f)
            {
                float q = s; for (int k = 0; k < 4 && !Open(e, right, q, 0.4f); k++) q += 2f;
                if (!Open(e, right, q, 0.4f) || !Clear(right, q, 0.6f)) continue;
                row.Add(Put("utility_pole", e, right, q, c.rank == 0 ? K + 0.35f : K + pr.verge - 0.25f, Plan2.Yaw(e.path.Dir(q)))); Take(right, q, 1.4f);
            }
        }
        // Plane trees in the green strip. Their leaves start above 3.5 m, so no car and no camera drives through them.
        if (pr.verge > 1f)
        {
            float step = c.rank >= 3 ? 12f : c.rank == 2 ? 11.5f : 12.5f, share = c.rank >= 3 ? 0.62f : c.rank == 2 ? 0.4f : 0.2f;
            for (float s = a + 5f; s < b - 3f; s += step * R(0.93f, 1.07f))
            {
                if (!Open(e, right, s, 2.6f) || !Clear(right, s, 1.6f) || rnd.NextDouble() < 0.05) continue;
                Vector2 p = e.At(s, (c.Half + K + pr.verge * 0.52f) * (right ? 1f : -1f));
                if ((L.What(p) & CityLayout.NoTree) != 0) continue;
                string kind = rnd.NextDouble() < share ? "chinar_a" : "chinar_b"; float big = kind == "chinar_a" ? R(0.8f, 1.02f) : R(1f, 1.13f);
                // narrow places get smaller trees, the narrowest none
                bool Wide(string n, float k) { CityLayout.Crown_(n, out float r, out _, out _); return L.FreeRound(p, r * k * 0.8f, CityLayout.Building); }
                if (!Wide(kind, big)) { kind = "chinar_a"; big = 0.74f; if (!Wide(kind, big)) { kind = "chinar_b"; big = 1f; if (!Wide(kind, big)) continue; } }
                var t = new Piece { kit = kind, p = p, yaw = R(0f, 360f), scale = big, y = CityHeight.At(p) + RoadMesher.PathH };
                L.pieces.Add(t); L.MarkRound(p, 1f, CityLayout.Thing); L.MarkRound(p, 3f, CityLayout.Crown); Take(right, s, 1.2f);
            }
        }
        // benches and bins at the inner edge of the footpath
        if (c.rank >= 2 && !park)
            for (float s = a + 16f; s < b - 12f; s += c.rank >= 4 ? 38f : 62f)
            {
                float q = s + R(-4f, 4f), x = pr.Total - 0.55f;
                if (!Open(e, right, q, 1.4f)) continue;
                Put("bench", e, right, q, x, ToRoad(e, right, q), RoadMesher.PathH + 0.01f);
                Put("bin", e, right, q + 1.7f, x + 0.1f, ToRoad(e, right, q), RoadMesher.PathH + 0.01f);
            }
        // speed sign at the start of the big roads
        if (c.rank >= 4 && !c.OneWay && e.L > 150f)
        {
            float s = right ? a + 13f : b - 13f;
            if (Open(e, right, s, 0.4f)) Put("sign_speed60", e, right, s, K + 0.5f, Plan2.Yaw(-Drive(e, right, s)));
        }
    }
    static string Short(string s) { int i = s.IndexOf(" ko‘chasi", StringComparison.Ordinal); if (i < 0) i = s.IndexOf(" shoh", StringComparison.Ordinal); return i > 0 ? s.Substring(0, i) : s; }

    /// Outer side of the ring road: guard rail and two rows of poplars.
    void Shoulder(SEdge e, bool right)
    {
        float a = e.CutA + 1.5f, b = e.L - e.CutB - 1.5f;
        for (float s = a + 2f; s < b - 1.5f; s += 4f) Put("guardrail_4m", e, right, s, K + 1.25f, ToRoad(e, right, s), Pave + 0.01f);
        for (int row = 0; row < 2; row++)
            for (float s = a + 3f + row * 4f; s < b; s += 8.5f)
            {
                if (rnd.NextDouble() < 0.12) continue;
                Vector2 p = e.At(s, (e.c.Half + 6.5f + row * 5.5f + R(-0.5f, 0.5f)) * (right ? 1f : -1f));
                if (CityHeight.canal.Distance(p) < CityHeight.CanalHalf + 3f) continue;
                L.pieces.Add(new Piece { kit = rnd.NextDouble() < 0.85 ? "poplar" : "mulberry", p = p, yaw = R(0f, 360f), scale = R(0.85f, 1.25f), y = CityHeight.At(p) + 0.05f });
            }
    }

    void Ramp(SEdge e, bool right)
    {
        for (float s = e.CutA + 6f; s < e.L - e.CutB - 4f; s += 34f)
            if (right) Put("lamp_single", e, right, s, K + 0.7f, ToRoad(e, right, s));
    }

    // ---- median --------------------------------------------------------------------------------
    void Median(SEdge e)
    {
        var c = e.c;
        float a = RoadMesher.MedianFrom(e.legA) + 2f, b = e.L - RoadMesher.MedianFrom(e.legB) - 2f;
        if (b - a < 8f) return;
        float Mid(float s) => (-c.median * 0.5f + RoadMesher.PocketCut(e.legA, s) + c.median * 0.5f - RoadMesher.PocketCut(e.legB, e.L - s)) * 0.5f;
        float Wide(float s) => c.median - RoadMesher.PocketCut(e.legA, s) - RoadMesher.PocketCut(e.legB, e.L - s);
        Piece At(string kit, float s, float yaw, float scale, float lift, float side = 0f)
        {
            float w = Mid(s) + side; Vector2 p = e.At(s, w);
            var q = new Piece { kit = kit, p = p, yaw = yaw, scale = scale, y = CityHeight.At(p) + e.Crown(s, w) + RoadMesher.KerbH + lift };
            L.pieces.Add(q); return q;
        }
        // lamps with two arms
        int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 33f));
        var lamps = new List<float>();
        for (int i = 0; i < n; i++) { float s = Mathf.Lerp(a, b, (i + 0.5f) / n); lamps.Add(s); At("lamp_double", s, Plan2.Yaw(Plan2.Right(e.path.Dir(s))), 1f, 0.05f); }
        bool ring = c == CityPlan.Ring;
        // Clipped hedges in groups of about 16 m, well away from the lanes, with flowers in the gaps.
        const float piece = 1.86f, group = 16f, gap = 5.4f;
        int groups = Mathf.Max(1, Mathf.RoundToInt((b - a) / (group + gap)));
        float each = (b - a) / groups;
        for (int i = 0; i < groups; i++)
        {
            float g0 = a + i * each + gap * 0.5f, g1 = a + (i + 1) * each - gap * 0.5f; int k = Mathf.Max(3, Mathf.FloorToInt((g1 - g0) / piece));
            for (int j = 0; j < k; j++)
            {
                float s = (g0 + g1) * 0.5f + (j - (k - 1) * 0.5f) * piece, wide = Wide(s), near = float.MaxValue; foreach (float x in lamps) near = Mathf.Min(near, Mathf.Abs(x - s));
                float yaw = Plan2.Yaw(Plan2.Right(e.path.Dir(s))); const float big = 1f;
                if (wide > 4.6f) { At("hedge_2m", s, yaw, big, 0f, wide * 0.5f - 1.25f); At("hedge_2m", s, yaw, big, 0f, -wide * 0.5f + 1.25f); }
                else if (wide > 2.4f && near > 0.9f) At("hedge_2m", s, yaw, big, 0f);
            }
            // flower bed in the gap in front of this group
            float f = a + i * each;
            if (i > 0 && Wide(f) > 2.4f) At("flower_bed", f, Plan2.Yaw(Plan2.Right(e.path.Dir(f))), 1f, 0f);
            float nearF = float.MaxValue; foreach (float x in lamps) nearF = Mathf.Min(nearF, Mathf.Abs(x - f));
            if (i > 0 && Wide(f) > 4.6f && !ring) { At("bush", f + 2.1f, R(0f, 360f), 0.9f, 0f, 0.5f); if (nearF > 3f) At("bush", f - 2.1f, R(0f, 360f), 0.8f, 0f, -0.5f); }
        }
        if (!ring)
        {
            bool large = StableHash.GetHashCodeStable(e.street) % 2 == 0;
            for (float s = a + 5f; s < b - 4f; s += 12f)
            {
                float near = float.MaxValue; foreach (float x in lamps) near = Mathf.Min(near, Mathf.Abs(x - s));
                if (Wide(s) < 4.4f || near < 4f) continue;
                float bed = Mathf.Repeat(s - a + each * 0.5f, each) - each * 0.5f;               // distance to the closest flower bed
                if (Mathf.Abs(bed) < 3.4f) { s += 3.6f - bed; if (s > b - 4f) break; }
                if ((L.What(e.At(s, 0f)) & CityLayout.NoTree) != 0) continue;
                At(large ? "chinar_a" : "chinar_b", s, R(0f, 360f), large ? R(0.74f, 0.86f) : R(1f, 1.1f), 0.04f);
            }
        }
    }

    // ---- traffic lights ------------------------------------------------------------------------
    void Lights(SNode n)
    {
        foreach (var l in n.legs)
        {
            float half = l.c.Half;
            if (l.LanesIn > 0)
            {
                var gr = nb.groupsOf[l]; int main = gr[0] >= 0 ? gr[0] : gr[1] >= 0 ? gr[1] : gr[2];
                float t = l.zebra ? l.zebraT - 0.55f : l.cut + 0.4f, face = Plan2.Yaw(l.Dir(t));
                Light(n, l.P(t, -(half + 0.62f)), face, main, false, false);
                if (l.pocket && gr[1] >= 0) Light(n, l.P(l.cut + 1.1f, l.c.median * 0.5f - (l.c.median - StreetGraph.PocketWidth) * 0.5f), face, gr[1], true, false);
                // second head across the junction for wide roads
                if (l.c.rank >= 3 && gr[0] >= 0)
                {
                    SLeg to = null; float best = 40f;
                    foreach (var m in n.legs) if (m != l && m.LanesOut > 0) { float d = Mathf.Abs(Vector2.SignedAngle(-l.Dir(l.cut), m.Dir(m.cut))); if (d < best) { best = d; to = m; } }
                    if (to != null && !to.e.plan.noWalk) Light(n, to.P(to.cut + 0.5f, to.c.Half + 0.62f), Plan2.Yaw(-to.Dir(to.cut)), gr[0], false, false);
                }
            }
            int wg = nb.walkGroupOf[l];
            if (l.zebra && wg >= 0)
                foreach (float sg in new[] { 1f, -1f })
                {
                    float t = l.zebraT + StreetGraph.ZebraLen + 0.5f; Vector2 r = Plan2.Right(l.Dir(t));
                    Light(n, l.P(t, sg * (half + 0.55f)), Plan2.Yaw(r * -sg), wg, false, true);
                }
        }
    }
    void Light(SNode n, Vector2 p, float yaw, int group, bool flip, bool walker)
    {
        L.pieces.Add(new Piece { kit = walker ? "signal_walk" : "signal_vehicle", p = p, yaw = yaw, y = CityHeight.At(p) + Pave - 0.02f, junction = n.id, group = group, flip = flip, walker = walker });
        L.MarkRound(p, 0.5f, CityLayout.Thing);
    }

    // ---- signs ---------------------------------------------------------------------------------
    void Signs(SNode n)
    {
        foreach (var l in n.legs)
        {
            if (l.e.Deck || l.LanesIn == 0) { if (l.LanesIn == 0 && !l.e.Deck && !n.interchange && l.c != CityPlan.Round) continue; }
            float side = -(l.c.Half + 0.6f);
            if (!n.signal && !n.interchange && n.legs.Count >= 3 && l.LanesIn > 0)
            {
                if (l.zebra) Sign("sign_crosswalk", l, l.zebraT + StreetGraph.ZebraLen + 0.8f, side);
                if (l.c.rank < n.Rank) Sign("sign_give_way", l, l.cut + 1.6f, side);
            }
            // nobody drives into a one-way slip road from the wrong end
            if (l.c.OneWay && l.LanesOut == 0 && l.c != CityPlan.Round && !n.interchange)
                foreach (float sg in new[] { 1f, -1f })
                {
                    Vector2 p = l.P(l.cut + 0.6f, sg * (l.c.Half + 0.5f));
                    L.pieces.Add(new Piece { kit = "sign_no_entry", p = p, yaw = Plan2.Yaw(-l.Dir(l.cut)), y = CityHeight.At(p) + Pave });
                }
        }
    }
    void Sign(string kit, SLeg l, float t, float side)
    {
        Vector2 p = l.P(t, side);
        L.pieces.Add(new Piece { kit = kit, p = p, yaw = Plan2.Yaw(l.Dir(t)), y = CityHeight.At(p) + Pave });
    }

    /// Zebra without lights half way along long quiet streets.
    void MiddleZebra(SEdge e)
    {
        if (e.c.rank < 1 || e.c.rank > 2 || e.c.OneWay || e.plan.noWalk || e.L - e.legA.laneT - e.legB.laneT < 125f) return;
        float mid = e.L * 0.5f;
        for (int i = 0; i < 24; i++)
        {
            float s = mid + (i % 2 == 0 ? 1f : -1f) * i * 2f;
            if (L.Opened(e, true, s, 6f) || L.Opened(e, false, s, 6f)) continue;
            if (home != null && home.e == e && Mathf.Abs(s - home.s) < 24f) continue;
            if (CityHeight.canal.Distance(e.path.At(s)) < 26f) continue;
            if (!nb.AddZebra(e, s)) return;
            if (!L.midZebras.TryGetValue(e, out var l)) L.midZebras[e] = l = new List<float>();
            l.Add(s);
            foreach (bool right in new[] { true, false }) { float at = s + (right ? -3.4f : 3.4f); Put("sign_crosswalk", e, right, at, K + 0.45f, Plan2.Yaw(-Drive(e, right, at))); }
            return;
        }
    }

    // ---- railings along the water ----------------------------------------------------------------
    void CanalRails()
    {
        var c = CityHeight.canal;
        foreach (float sg in new[] { 1f, -1f })
            for (float s = 1.5f; s < c.Length; s += 3f)
            {
                Vector2 p = c.Off(s, sg * (CityHeight.CanalHalf + 0.28f));
                if (Mathf.Abs(p.y) > 860f || (L.What(p) & CityLayout.Street) != 0) continue;
                L.pieces.Add(new Piece { kit = "fence_3m", p = p, yaw = Plan2.Yaw(Plan2.Right(c.Dir(s)) * -sg), y = CityHeight.At(p) + 0.2f });
            }
        // both sides of every bridge
        foreach (var e in g.edges)
        {
            if (e.Deck) continue;
            foreach (bool right in new[] { true, false })
            {
                float x = SideProfile.Of(e, right).Total - 0.14f, s0 = -1f, s1 = -1f;
                for (float s = e.CutA; s < e.L - e.CutB; s += 0.5f)
                    if (c.Distance(e.At(s, (e.c.Half + x) * (right ? 1f : -1f))) < CityHeight.CanalHalf + 0.6f) { if (s0 < 0f) s0 = s; s1 = s; }
                if (s0 < 0f) continue;
                int n = Mathf.RoundToInt((s1 - s0) / 3f);
                for (int i = 0; i < n; i++) { float s = Mathf.Lerp(s0, s1, (i + 0.5f) / n); Put("fence_3m", e, right, s, x, ToRoad(e, right, s), RoadMesher.PathH + 0.01f); }
                bridges.Add(new Opening { e = e, right = right, s0 = s0, s1 = s1 });
            }
        }
    }
    /// Poles of each street in order, for the cables between them.
    public readonly List<List<Piece>> poles = new List<List<Piece>>();
    /// Parts of pavements that hang over the canal.
    public readonly List<Opening> bridges = new List<Opening>();
}
