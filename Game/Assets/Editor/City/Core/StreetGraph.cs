using System;
using System.Collections.Generic;
using UnityEngine;

/// One street between two junctions.
public class SEdge
{
    public int id;
    public PlanEdge plan;
    public StreetClass c;
    public SNode a, b;
    public SLeg legA, legB;
    public PathLine path;
    public float L => path.Length;
    public string street => plan.street;
    public bool Deck => plan.deck;

    public Vector2 At(float s, float w) => path.Off(s, w);           // w = metres right of the axis
    public float CutA => legA.cut;                                    // the junction area ends here (distance from node a)
    public float CutB => legB.cut;

    /// Extra height above the ground of the ring road where it climbs over the avenue.
    public float Rise(float s)
    {
        if (!plan.deck) return 0f;
        float from = Mathf.Min(s, L - s);
        return DeckHeight * Plan2.Smooth(legA.cut + 4f, L * 0.5f - 34f, from);
    }
    public const float DeckHeight = 6.3f;

    /// Road surface above the ground: water runs off to the kerbs. Zero in junctions so all legs meet flat.
    public float Crown(float s, float w)
    {
        float t = Mathf.Min((s - legA.cut) / CrownIn, (L - legB.cut - s) / CrownIn);
        t = Mathf.Clamp01(t);
        float edge = c.Half - Mathf.Abs(w);
        return 0.016f * Mathf.Clamp(edge, 0f, c.Half - c.median * 0.5f) * t;
    }
    public const float CrownIn = 24f;

    public float Y(float s, float w)
    {
        Vector2 q = At(s, w);
        return CityHeight.At(q) + Crown(s, w) + Rise(s);
    }
    public Vector3 On(float s, float w, float lift = 0f)
    {
        Vector2 q = At(s, w);
        return new Vector3(q.x, CityHeight.At(q) + Crown(s, w) + Rise(s) + lift, q.y);
    }
}

/// One end of a street, seen from the junction outwards. t = metres from the node, side = metres to the right.
public class SLeg
{
    public SEdge e;
    public bool atB;
    public SNode node;
    public float angle;                 // direction near the node, degrees anticlockwise from east
    public float cut;                   // where the junction ends
    public SCorner left, right;         // corner on each side, looking outwards
    public bool zebra;
    public float zebraT;                // start of the crossing
    public float laneT;                 // lanes end (stop line) and begin here
    public bool pocket;                 // left-turn lane cut out of the median for cars driving to the node
    public StreetClass c => e.c;
    public SNode Other => atB ? e.a : e.b;

    public float S(float t) => atB ? e.L - t : t;
    public Vector2 P(float t, float side) => e.At(S(t), atB ? -side : side);
    public Vector2 Dir(float t) => atB ? -e.path.Dir(S(t)) : e.path.Dir(S(t));
    public Vector3 On(float t, float side, float lift = 0f) => e.On(S(t), atB ? -side : side, lift);
    public int LanesIn => atB ? c.fwd : c.back;       // driving towards the node
    public int LanesOut => atB ? c.back : c.fwd;

    /// Sideways position (right positive, looking outwards) of lane k. Lane 0 is the driver's leftmost lane.
    public float InSide(int k) => c.OneWay ? -c.lane * (k + 0.5f - c.fwd * 0.5f) : -(c.median * 0.5f + c.lane * (k + 0.5f));
    public float OutSide(int k) => c.OneWay ? c.lane * (k + 0.5f - c.fwd * 0.5f) : c.median * 0.5f + c.lane * (k + 0.5f);
}

/// The kerb line between two neighbouring legs (b follows a anticlockwise).
public class SCorner
{
    public SNode node;
    public SLeg a, b;
    public float ta, tb;                // where the corner starts on each leg
    public float radius;
    public bool through;                // legs in line: no real corner
    public float theta;                 // angle between the legs
    public List<Vector2> kerb = new List<Vector2>();     // from leg a to leg b, only the curved part
}

public class SNode
{
    public int id;
    public PlanNode plan;
    public Vector2 p;
    public readonly List<SLeg> legs = new List<SLeg>();   // anticlockwise
    public readonly List<SCorner> corners = new List<SCorner>();
    public readonly List<Vector2> outline = new List<Vector2>();   // asphalt of the junction, anticlockwise
    public bool signal;
    public bool interchange;            // slip road node of the ring: lanes split and join, no stopping
    public float radius;
    public int Rank { get { int r = 0; foreach (var l in legs) r = Mathf.Max(r, l.c.rank); return r; } }
}

/// Turns the plan into road axes, corner curves and junction shapes.
public class StreetGraph
{
    public readonly List<SNode> nodes = new List<SNode>();
    public readonly List<SEdge> edges = new List<SEdge>();
    readonly Dictionary<string, SNode> byName = new Dictionary<string, SNode>();
    public SNode this[string id] => byName[id];

    public const float ZebraGap = 2f, ZebraLen = 4f, StopGap = 1f;
    public const float PocketWidth = 3.25f, PocketLen = 34f, PocketTaper = 22f;

    public static StreetGraph Build()
    {
        CityPlan.Load();
        CityHeight.Reset();
        CityHeight.canal = PathLine.Build(CityPlan.canalPoints, CityPlan.canalRadius, 8f, 3f);
        var g = new StreetGraph();
        foreach (var n in CityPlan.nodes)
        {
            var s = new SNode { id = g.nodes.Count, plan = n, p = n.p };
            g.nodes.Add(s); g.byName[n.id] = s;
        }
        foreach (var e in CityPlan.edges) g.AddEdge(e);
        foreach (var n in g.nodes) g.Shape(n);
        return g;
    }

    void AddEdge(PlanEdge pe)
    {
        var e = new SEdge { id = edges.Count, plan = pe, c = pe.type, a = byName[pe.a], b = byName[pe.b] };
        if (pe.arc)
        {
            float a0 = Plan2.Angle(e.a.p), a1 = Plan2.Angle(e.b.p);
            if (a1 < a0) a1 += 360f;
            e.path = PathLine.Arc(CityPlan.Square, e.a.p.magnitude, a0, a1);
        }
        else
        {
            var pts = new List<Vector2> { e.a.p }; var rad = new List<float> { 0f };
            pts.AddRange(pe.via); rad.AddRange(pe.radius);
            pts.Add(e.b.p); rad.Add(0f);
            e.path = PathLine.Build(pts, rad);
        }
        e.legA = new SLeg { e = e, atB = false, node = e.a };
        e.legB = new SLeg { e = e, atB = true, node = e.b };
        e.a.legs.Add(e.legA); e.b.legs.Add(e.legB);
        edges.Add(e);
    }

    // ---------------------------------------------------------------- junction shape
    void Shape(SNode n)
    {
        foreach (var l in n.legs) l.angle = Plan2.Angle(l.Dir(4f));
        n.legs.Sort((x, y) => x.angle.CompareTo(y.angle));
        n.interchange = n.legs.Exists(l => l.c == CityPlan.Deck);
        n.signal = !n.plan.noSignal && !n.interchange && n.legs.Count >= 3 && n.Rank >= 2;

        int k = n.legs.Count;
        for (int i = 0; i < k; i++)
        {
            var c = SolveCorner(n, n.legs[i], n.legs[(i + 1) % k]);
            n.corners.Add(c);
            c.a.left = c; c.b.right = c;
        }
        foreach (var l in n.legs)
        {
            l.cut = Mathf.Max(Mathf.Max(l.left.ta, l.right.tb), 1f) + 0.4f;
            n.radius = Mathf.Max(n.radius, l.cut);
            bool ramp = l.c == CityPlan.RampIn || l.c == CityPlan.RampOut || l.e.plan.noWalk;
            bool link = l.node.plan.id.StartsWith("U") && l.Other.plan.id.StartsWith("U");
            bool ringLeg = l.c == CityPlan.Ring;
            bool roundOut = l.c == CityPlan.Round && l.LanesIn == 0;
            l.zebra = !ramp && !link && !ringLeg && !roundOut && !n.interchange && l.c.rank >= 1 && n.legs.Count >= 3;
            l.zebraT = l.cut + (l.c.median > 0f ? ZebraGap : 0.8f);
            l.laneT = l.zebra ? l.zebraT + ZebraLen + StopGap : l.cut + (l.c.rank == 0 ? 0.6f : 1.2f);
        }
        // Outline: right kerb, across the leg, left kerb, corner, next leg ...
        foreach (var l in n.legs)
        {
            n.outline.Add(l.P(l.cut, l.c.Half));
            n.outline.Add(l.P(l.cut, -l.c.Half));
            AddKerb(n.outline, l, l.cut, l.left.ta, -1f);
            foreach (var q in l.left.kerb) Push(n.outline, q);
            var m = l.left.b;
            AddKerb(n.outline, m, l.left.tb, m.cut, 1f);
        }
        for (int i = n.outline.Count - 1; i > 0; i--) if ((n.outline[i] - n.outline[i - 1]).sqrMagnitude < 1e-4f) n.outline.RemoveAt(i);
        if ((n.outline[0] - n.outline[n.outline.Count - 1]).sqrMagnitude < 1e-4f) n.outline.RemoveAt(n.outline.Count - 1);
    }

    static void Push(List<Vector2> l, Vector2 q) { if (l.Count == 0 || (l[l.Count - 1] - q).sqrMagnitude > 1e-4f) l.Add(q); }

    /// Points of a leg's kerb strictly between t0 and t1 (needed when the leg is curved).
    public static void AddKerb(List<Vector2> into, SLeg l, float t0, float t1, float side)
    {
        float len = Mathf.Abs(t1 - t0);
        int k = l.e.plan.arc ? Mathf.CeilToInt(len / 3f) : Mathf.CeilToInt(len / 8f);
        for (int i = 1; i < k; i++) Push(into, l.P(Mathf.Lerp(t0, t1, (float)i / k), side * l.c.Half));
    }

    SCorner SolveCorner(SNode n, SLeg a, SLeg b)
    {
        var c = new SCorner { node = n, a = a, b = b };
        float th = b.angle - a.angle; if (th <= 0f) th += 360f;
        c.theta = th;
        Vector2 K1(float t) => a.P(t, -a.c.Half);
        Vector2 K2(float t) => b.P(t, b.c.Half);

        if (th > 166f)
        {
            // Street goes straight on (or bends): one smooth line, longer when the widths differ.
            c.through = true;
            float t = Mathf.Max(6f, Mathf.Abs(a.c.Half - b.c.Half) * 5f, Mathf.Abs(180f - th) * 0.6f);
            t = Mathf.Min(t, Mathf.Min(a.e.L, b.e.L) * 0.3f);
            c.ta = c.tb = t;
            c.kerb = Plan2.Curve(K1(t), -a.Dir(t), K2(t), b.Dir(t), 0.36f, 8);
            return c;
        }

        float R = (a.c.corner + b.c.corner) * 0.5f;
        if (a.c == CityPlan.Deck || b.c == CityPlan.Deck) R = 1.5f;
        else if (th > 128f) R = Mathf.Min(70f, 13f / Mathf.Tan((180f - th) * 0.5f * Mathf.Deg2Rad));
        else if (th > 105f) R *= 1.35f;
        c.radius = R;

        // Circle that touches both kerbs: its centre is R behind each of them.
        Vector2 F(float u, float v) => K1(u) + Plan2.Left(a.Dir(u)) * R - K2(v) - Plan2.Right(b.Dir(v)) * R;
        Vector2 da = a.Dir(12f), db = b.Dir(12f);
        float t1 = 12f, t2 = 12f;
        if (Plan2.LineHit(K1(12f) + Plan2.Left(da) * R, da, K2(12f) + Plan2.Right(db) * R, db, out float q1, out float q2)) { t1 = 12f + q1; t2 = 12f + q2; }
        for (int i = 0; i < 25; i++)
        {
            Vector2 f = F(t1, t2);
            if (f.sqrMagnitude < 1e-8f) break;
            const float h = 0.05f;
            Vector2 j1 = (F(t1 + h, t2) - f) / h, j2 = (F(t1, t2 + h) - f) / h;
            float det = Plan2.Cross(j1, j2);
            if (Mathf.Abs(det) < 1e-7f) break;
            t1 -= Mathf.Clamp(Plan2.Cross(f, j2) / det, -8f, 8f);
            t2 -= Mathf.Clamp(Plan2.Cross(j1, f) / det, -8f, 8f);
        }
        if (F(t1, t2).magnitude > 0.05f || t1 < -14f || t2 < -14f || t1 > a.e.L * 0.6f || t2 > b.e.L * 0.6f)
            Debug.LogWarning($"[City] corner at {n.plan.id} between '{a.e.street}' and '{b.e.street}' did not close: {t1:F1} {t2:F1} err {F(t1, t2).magnitude:F2}");
        c.ta = t1; c.tb = t2;
        Vector2 centre = K1(t1) + Plan2.Left(a.Dir(t1)) * R;
        Vector2 r0 = K1(t1) - centre, r1 = K2(t2) - centre;
        float sweep = Vector2.SignedAngle(r0, r1);
        int k = Mathf.Max(3, Mathf.CeilToInt(Mathf.Abs(sweep) / (R > 20f ? 5f : 10f)));
        for (int i = 0; i <= k; i++) c.kerb.Add(centre + Plan2.Rot(r0, sweep * i / k));
        return c;
    }

    // ---------------------------------------------------------------- checks
    public string Report()
    {
        var sb = new System.Text.StringBuilder();
        float total = 0f; int sig = 0;
        foreach (var e in edges)
        {
            total += e.L;
            float free = e.L - e.legA.laneT - e.legB.laneT;
            if (free < 12f) sb.AppendLine($"short: {e.a.plan.id}-{e.b.plan.id} {e.street} L={e.L:F0} cuts {e.CutA:F1} {e.CutB:F1} free {free:F1}");
        }
        foreach (var n in nodes) if (n.signal) sig++;
        sb.AppendLine($"{nodes.Count} junctions ({sig} with lights), {edges.Count} streets, {total / 1000f:F1} km");
        return sb.ToString();
    }
}
