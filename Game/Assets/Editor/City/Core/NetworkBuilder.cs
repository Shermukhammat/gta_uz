using System;
using System.Collections.Generic;
using UnityEngine;

/// Fills the RoadNetwork asset from the street graph: lanes, junction connectors, traffic light phases,
/// pavement graph and zebra crossings.
public class NetworkBuilder
{
    readonly StreetGraph g;
    readonly RoadNetwork net;
    readonly List<RoadNetwork.Lane> lanes = new List<RoadNetwork.Lane>();
    readonly List<RoadNetwork.WalkNode> walk = new List<RoadNetwork.WalkNode>();
    readonly List<List<int>> links = new List<List<int>>();
    readonly List<RoadNetwork.Crosswalk> crossings = new List<RoadNetwork.Crosswalk>();
    public readonly Dictionary<SLeg, int[]> arrive = new Dictionary<SLeg, int[]>(), depart = new Dictionary<SLeg, int[]>();
    public readonly Dictionary<SLeg, int> pocketLane = new Dictionary<SLeg, int>();
    /// Signal group of each approach and turn, for placing the lamps. -1 = that turn does not exist.
    public readonly Dictionary<SLeg, int[]> groupsOf = new Dictionary<SLeg, int[]>();
    public readonly Dictionary<SLeg, int> walkGroupOf = new Dictionary<SLeg, int>();
    public readonly Dictionary<SLeg, int[]> zebraNodes = new Dictionary<SLeg, int[]>();   // walk nodes on the right and left kerb, looking outwards

    public const float WalkLift = 0.17f;

    public NetworkBuilder(StreetGraph graph, RoadNetwork target) { g = graph; net = target; }

    public void Build()
    {
        foreach (var e in g.edges) StreetLanes(e);
        var junctions = new List<RoadNetwork.Junction>();
        foreach (var n in g.nodes) junctions.Add(Connect(n));
        BuildWalk();
        net.lanes = lanes.ToArray();
        net.junctions = junctions.ToArray();
        StoreWalk();
        var b = new Bounds(Vector3.zero, Vector3.zero);
        foreach (var l in lanes) foreach (var p in l.points) b.Encapsulate(p);
        b.extents += new Vector3(30f, 20f, 30f);
        net.bounds = b;
    }

    /// Called again after the blocks have added their own paths.
    public void StoreWalk()
    {
        for (int i = 0; i < walk.Count; i++) walk[i].links = links[i].ToArray();
        net.walk = walk.ToArray();
        net.crosswalks = crossings.ToArray();
    }

    // ---------------------------------------------------------------- lanes along the streets
    RoadNetwork.Lane NewLane(SEdge e, List<Vector3> pts, float width, float speed)
    {
        var l = new RoadNetwork.Lane { id = lanes.Count, points = pts.ToArray(), width = width, speedKmh = speed, street = e.street };
        lanes.Add(l);
        return l;
    }

    static bool HasTurn(SLeg l, bool left)
    {
        foreach (var m in l.node.legs)
        {
            if (m == l || m.LanesOut == 0) continue;
            float d = Vector2.SignedAngle(-l.Dir(l.cut), m.Dir(m.cut));
            if (left ? d > 35f : d < -35f) return true;
        }
        return false;
    }

    void StreetLanes(SEdge e)
    {
        foreach (var leg in new[] { e.legA, e.legB })
        {
            var other = leg == e.legA ? e.legB : e.legA;
            // leg = the end these cars drive to
            float room = e.L - leg.laneT - other.laneT;
            leg.pocket = e.c.median >= 4.5f && leg.node.signal && HasTurn(leg, true) && room > StreetGraph.PocketLen + StreetGraph.PocketTaper + 14f;
            if (leg.LanesIn > 0) OneDirection(e, leg, other);
            else { arrive[leg] = new int[0]; depart[other] = new int[0]; }
        }
    }

    void OneDirection(SEdge e, SLeg to, SLeg from)
    {
        var c = e.c;
        bool fwd = to.atB;                                    // driving a to b
        int n = to.LanesIn;
        float start = from.laneT, end = e.L - to.laneT;       // metres driven from the start node
        float split = to.pocket ? end - StreetGraph.PocketLen - StreetGraph.PocketTaper : end;
        Vector3 At(float d, float w) => e.On(fwd ? d : e.L - d, fwd ? w : -w);
        float W(int k) => c.OneWay ? c.lane * (k + 0.5f - n * 0.5f) : c.median * 0.5f + c.lane * (k + 0.5f);

        List<Vector3> Line(float d0, float d1, Func<float, float> w)
        {
            var ds = new List<float>();
            e.path.Between(fwd ? d0 : e.L - d1, fwd ? d1 : e.L - d0, ds);
            if (!fwd) { for (int i = 0; i < ds.Count; i++) ds[i] = e.L - ds[i]; ds.Reverse(); }
            ds.Insert(0, d0); ds.Add(d1);
            var pts = new List<Vector3>();
            for (int i = 0; i < ds.Count; i++)
            {
                if (i > 0)
                {
                    int k = Mathf.CeilToInt((ds[i] - ds[i - 1]) / 7f);
                    for (int j = 1; j < k; j++) { float d = Mathf.Lerp(ds[i - 1], ds[i], (float)j / k); pts.Add(At(d, w(d))); }
                }
                if (i > 0 && ds[i] - ds[i - 1] < 0.4f && i < ds.Count - 1) continue;
                pts.Add(At(ds[i], w(ds[i])));
            }
            return pts;
        }

        var first = new int[n];
        for (int k = 0; k < n; k++) { int kk = k; first[k] = NewLane(e, Line(start, split, d => W(kk)), c.lane, c.speed).id; }
        Neighbours(first);
        depart[from] = first;
        if (!to.pocket) { arrive[to] = first; return; }

        var second = new int[n];
        for (int k = 0; k < n; k++)
        {
            int kk = k;
            second[k] = NewLane(e, Line(split, end, d => W(kk)), c.lane, c.speed).id;
            lanes[first[k]].next = new[] { second[k] };
        }
        Neighbours(second);
        float pw = c.median * 0.5f - StreetGraph.PocketWidth * 0.5f;
        var pocketLine = Line(split, split + StreetGraph.PocketTaper, d => Mathf.Lerp(W(0), pw, Plan2.Smooth(0f, 1f, (d - split) / StreetGraph.PocketTaper)));
        var rest = Line(split + StreetGraph.PocketTaper, end, d => pw);
        rest.RemoveAt(0);
        pocketLine.AddRange(rest);
        var pk = NewLane(e, pocketLine, StreetGraph.PocketWidth, Mathf.Min(c.speed, 45f));
        lanes[first[0]].next = new[] { second[0], pk.id };
        pocketLane[to] = pk.id;
        arrive[to] = second;
    }

    void Neighbours(int[] ids)
    {
        for (int k = 0; k < ids.Length; k++)
        {
            lanes[ids[k]].left = k > 0 ? ids[k - 1] : -1;
            lanes[ids[k]].right = k + 1 < ids.Length ? ids[k + 1] : -1;
        }
    }

    // ---------------------------------------------------------------- junctions
    class Link { public int from, to, lane; public SLeg a, b; public TurnType turn; public int group = -1; }

    RoadNetwork.Junction Connect(SNode n)
    {
        var made = new List<Link>();
        if (n.interchange) SlipRoads(n, made);
        else foreach (var l in n.legs) if (l.LanesIn > 0) Approach(n, l, made);

        // Connector lanes
        foreach (var k in made)
        {
            var a = lanes[k.from]; var b = lanes[k.to];
            var lane = new RoadNetwork.Lane
            {
                id = lanes.Count, junction = n.id, turn = k.turn, street = b.street,
                width = Mathf.Min(a.width, b.width),
                speedKmh = n.interchange ? Mathf.Min(a.speedKmh, b.speedKmh) : k.turn == TurnType.Straight ? Mathf.Min(a.speedKmh, b.speedKmh) : k.turn == TurnType.Left ? 28f : 22f,
                points = JunctionPath(n, a.points, b.points, k)
            };
            lane.next = new[] { b.id };
            lanes.Add(lane);
            k.lane = lane.id;
            var nx = new List<int>(a.next); nx.Add(lane.id); a.next = nx.ToArray();
        }

        var j = new RoadNetwork.Junction { id = n.id, radius = n.radius, center = CityHeight.On(n.p) };
        foreach (var l in n.legs) { groupsOf[l] = new[] { -1, -1, -1, -1 }; walkGroupOf[l] = -1; }
        if (n.signal) Signals(n, made, j);
        return j;
    }

    void SlipRoads(SNode n, List<Link> made)
    {
        SLeg ring = null, deck = null, off = null, on = null;
        foreach (var l in n.legs)
            if (l.c == CityPlan.Ring) ring = l;
            else if (l.c == CityPlan.Deck) deck = l;
            else if (l.LanesOut > 0) off = l; else on = l;
        void Add(int from, int to, SLeg a, SLeg b, TurnType t) => made.Add(new Link { from = from, to = to, a = a, b = b, turn = t });
        for (int k = 0; k < 2; k++) { Add(arrive[ring][k], depart[deck][k], ring, deck, TurnType.Straight); Add(arrive[deck][k], depart[ring][k], deck, ring, TurnType.Straight); }
        foreach (int to in depart[off]) Add(arrive[ring][2], to, ring, off, TurnType.Right);
        Add(arrive[on][0], depart[ring][2], on, ring, TurnType.Straight);
    }

    void Approach(SNode n, SLeg l, List<Link> made)
    {
        Vector2 head = -l.Dir(l.laneT);
        SLeg L = null, S = null, R = null;
        foreach (var m in n.legs)
        {
            if (m == l || m.LanesOut == 0) continue;
            float d = Vector2.SignedAngle(head, m.Dir(m.laneT));
            if (Mathf.Abs(d) <= 40f) S = m; else if (d > 0f) L = m; else R = m;
        }
        var main = arrive[l];
        bool pocket = pocketLane.TryGetValue(l, out int pk);
        void Add(int from, SLeg to, int lane, TurnType t) => made.Add(new Link { from = from, to = depart[to][lane], a = l, b = to, turn = t });

        if (S != null)
        {
            int m = depart[S].Length, i0 = 0, i1 = main.Length - 1;
            while (i1 - i0 + 1 > m) { if (R != null) i1--; else if (L != null && !pocket) i0++; else i1--; }
            int ns = i1 - i0 + 1, best = 0; float bestD = float.MaxValue;
            Vector2 right = Plan2.Right(head);
            for (int o = 0; o + ns <= m; o++)
            {
                float d = 0f;
                for (int i = 0; i < ns; i++)
                    d += Mathf.Abs(Vector2.Dot(Plan2.XZ(lanes[depart[S][o + i]].points[0]) - Plan2.XZ(End(main[i0 + i])), right));
                if (d < bestD) { bestD = d; best = o; }
            }
            for (int i = 0; i < ns; i++) Add(main[i0 + i], S, best + i, TurnType.Straight);
            for (int j = 0; j < best; j++) Add(main[i0], S, j, TurnType.Straight);
            for (int j = best + ns; j < m; j++) Add(main[i1], S, j, TurnType.Straight);
            // lanes that lost their way straight on have to turn
            if (R != null) for (int i = main.Length - 1, r = 0; i >= Mathf.Min(i1 + 1, main.Length - 1); i--, r++) Add(main[i], R, Mathf.Max(0, depart[R].Length - 1 - r), TurnType.Right);
            if (L != null) { if (pocket) Add(pk, L, 0, TurnType.Left); else for (int i = 0; i <= Mathf.Max(0, i0 - 1); i++) Add(main[i], L, Mathf.Min(i, depart[L].Length - 1), TurnType.Left); }
            return;
        }

        var all = new List<int>(); if (pocket) all.Add(pk); all.AddRange(main);
        int nR = R == null ? 0 : L == null ? all.Count : Mathf.Max(1, all.Count / 2 - (all.Count == 3 ? 0 : 0));
        if (R != null && L != null && all.Count == 1) { Add(all[0], L, 0, TurnType.Left); Add(all[0], R, depart[R].Length - 1, TurnType.Right); return; }
        if (R != null) nR = Mathf.Min(nR, L == null ? all.Count : depart[R].Length);
        int nL = all.Count - nR;
        for (int i = 0; i < nL; i++) Add(all[i], L, Mathf.Min(i, depart[L].Length - 1), TurnType.Left);
        for (int r = 0; r < nR; r++) Add(all[all.Count - 1 - r], R, Mathf.Max(0, depart[R].Length - 1 - r), TurnType.Right);
    }

    Vector3 End(int lane) { var p = lanes[lane].points; return p[p.Length - 1]; }

    Vector3[] JunctionPath(SNode n, Vector3[] a, Vector3[] b, Link k)
    {
        Vector3 p0 = a[a.Length - 1], p1 = b[0];
        Vector2 q0 = Plan2.XZ(p0), q1 = Plan2.XZ(p1);
        // exact directions of the street axes
        Vector2 d0 = -k.a.Dir(k.a.laneT), d1 = k.b.Dir(k.b.laneT);
        var line = new List<Vector2> { q0 };
        float turn = Mathf.Abs(Vector2.SignedAngle(d0, d1));
        bool done = false;
        if (turn > 25f && turn < 155f && Plan2.LineHit(q0, d0, q1, d1, out float t, out float u) && t > 1f && u < -1f)
        {
            // straight, arc, straight: how people really turn
            float r = Mathf.Min(t, -u);
            if (k.turn == TurnType.Right && k.a.left.b == k.b && !k.a.left.through)
            {
                // Follow the kerb: same centre as the corner, never over the pavement.
                k.a.e.path.Project(q0, out float wa); k.b.e.path.Project(q1, out float wb);
                float gap = Mathf.Min(k.a.c.Half - Mathf.Abs(wa), k.b.c.Half - Mathf.Abs(wb));
                r = Mathf.Min(r, (k.a.left.radius + gap) * Mathf.Tan(turn * 0.5f * Mathf.Deg2Rad));
            }
            Vector2 s0 = q0 + d0 * (t - r), s1 = q1 + d1 * (u + r);
            float half = turn * 0.5f * Mathf.Deg2Rad, rad = r / Mathf.Tan(half);
            Vector2 side = Vector2.SignedAngle(d0, d1) > 0f ? Plan2.Left(d0) : Plan2.Right(d0);
            Vector2 c = s0 + side * rad;
            Lay(line, s0, 5f);
            int m = Mathf.Max(4, Mathf.CeilToInt(rad * turn * Mathf.Deg2Rad / 1.8f));
            float sweep = Vector2.SignedAngle(d0, d1);
            for (int i = 1; i <= m; i++) line.Add(c + Plan2.Rot(s0 - c, sweep * i / m));
            Lay(line, q1, 5f);
            done = true;
        }
        if (!done)
        {
            float len = (q1 - q0).magnitude;
            var cv = Plan2.Curve(q0, d0, q1, d1, 0.36f, Mathf.Max(4, Mathf.CeilToInt(len / 4.5f)));
            for (int i = 1; i < cv.Count; i++) line.Add(cv[i]);
        }
        var r3 = new List<Vector3>();
        for (int i = 0; i < line.Count; i++)
        {
            if (i > 0 && i < line.Count - 1 && (line[i] - Plan2.XZ(r3[r3.Count - 1])).magnitude < 0.6f) continue;
            r3.Add(i == 0 ? p0 : i == line.Count - 1 ? p1 : Surface(n, line[i]));
        }
        if (r3.Count > 2 && (r3[r3.Count - 1] - r3[r3.Count - 2]).magnitude < 0.6f) r3.RemoveAt(r3.Count - 2);
        return r3.ToArray();
    }

    static void Lay(List<Vector2> line, Vector2 to, float step)
    {
        Vector2 from = line[line.Count - 1];
        float len = (to - from).magnitude;
        if (len < 0.3f) return;
        int k = Mathf.CeilToInt(len / step);
        for (int i = 1; i <= k; i++) line.Add(Vector2.Lerp(from, to, (float)i / k));
    }

    /// Road height at a point in or near a junction.
    public static Vector3 Surface(SNode n, Vector2 q)
    {
        foreach (var l in n.legs)
        {
            float s = l.e.path.Project(q, out float w);
            float t = l.atB ? l.e.L - s : s;
            if (t > l.cut && t < l.laneT + 30f && Mathf.Abs(w) < l.c.Half + 0.5f) return l.e.On(s, w);
        }
        return CityHeight.On(q);
    }

    // ---------------------------------------------------------------- traffic lights
    void Signals(SNode n, List<Link> made, RoadNetwork.Junction j)
    {
        // One group for each approach and turn.
        var groups = new List<List<Link>>();
        foreach (var l in n.legs)
            foreach (TurnType t in new[] { TurnType.Straight, TurnType.Left, TurnType.Right })
            {
                var of = made.FindAll(k => k.a == l && k.turn == t);
                if (of.Count == 0) continue;
                foreach (var k in of) { k.group = groups.Count; lanes[k.lane].group = groups.Count; }
                groupsOf[l][(int)t] = groups.Count;
                groups.Add(of);
            }
        int G = groups.Count;
        var walkers = new List<SLeg>();
        foreach (var l in n.legs) if (l.zebra) { walkGroupOf[l] = walkers.Count; walkers.Add(l); }
        int N = G + walkers.Count;

        // Which groups must never be green together?
        var clash = new int[N];
        void Mark(int x, int y) { clash[x] |= 1 << y; clash[y] |= 1 << x; }
        for (int x = 0; x < G; x++)
            for (int y = x + 1; y < G; y++)
            {
                if (groups[x][0].a == groups[y][0].a) continue;
                bool hit = false;
                foreach (var p in groups[x]) foreach (var q in groups[y]) if (!hit && Close(lanes[p.lane].points, lanes[q.lane].points, 2.3f)) hit = true;
                if (hit) Mark(x, y);
            }
        for (int w = 0; w < walkers.Count; w++)
            for (int x = 0; x < G; x++)
                foreach (var p in groups[x]) if (p.a == walkers[w] || p.b == walkers[w]) { Mark(G + w, x); break; }

        // All largest sets that fit together.
        var sets = new List<int>();
        for (int set = 1; set < 1 << N; set++)
        {
            int blocked = 0; bool ok = true;
            for (int i = 0; i < N && ok; i++) if ((set >> i & 1) != 0) { if ((clash[i] & set) != 0) ok = false; blocked |= clash[i]; }
            if (ok && ((~set & ~blocked) & ((1 << N) - 1)) == 0) sets.Add(set);
        }

        // Best mix of 2 to 5 phases that serves everybody.
        float Seconds(int set)
        {
            float s = 8f;
            for (int i = 0; i < G; i++) if ((set >> i & 1) != 0 && groups[i][0].turn == TurnType.Straight) s = Mathf.Max(s, groups[i][0].a.c.rank >= 4 ? 18f : groups[i][0].a.c.rank >= 2 ? 14f : 11f);
            for (int i = 0; i < walkers.Count; i++) if ((set >> (G + i) & 1) != 0) s = Mathf.Max(s, walkers[i].c.Half * 2f / 1.35f + 3f);
            return Mathf.Round(s);
        }
        float Flow(int set)
        {
            float f = 0f;
            foreach (var l in n.legs)
            {
                var seen = new Dictionary<int, int>(); var open = new Dictionary<int, int>();
                foreach (var k in made) if (k.a == l) { seen[k.from] = (seen.TryGetValue(k.from, out int v) ? v : 0) | 1 << k.group; if ((set >> k.group & 1) != 0) open[k.from] = 1; }
                foreach (var kv in seen) if (open.ContainsKey(kv.Key)) f += (kv.Value & ~set) == 0 ? 1f : 0.35f;
            }
            return f;
        }
        int full = (1 << N) - 1;
        var secs = new float[sets.Count]; var flow = new float[sets.Count];
        for (int i = 0; i < sets.Count; i++) { secs[i] = Seconds(sets[i]); flow[i] = Flow(sets[i]); }
        int[] best = null; float bestScore = float.MinValue;
        var pick = new List<int>();
        void Search(int from, int covered, float time, float carried)
        {
            if (covered == full)
            {
                float cycle = time + 5f * pick.Count, score = carried / cycle - 0.03f * cycle;       // short cycles feel better in a game
                if (pick.Count > 1 && score > bestScore) { bestScore = score; best = pick.ToArray(); }
            }
            if (pick.Count == 5 || (covered == full && pick.Count >= 2)) return;
            for (int i = from; i < sets.Count; i++)
            {
                if ((sets[i] & ~covered) == 0) continue;
                pick.Add(i);
                Search(i + 1, covered | sets[i], time + secs[i], carried + flow[i] * secs[i]);
                pick.RemoveAt(pick.Count - 1);
            }
        }
        Search(0, 0, 0f, 0f);
        if (best == null) { Debug.LogError($"[City] no light plan for junction {n.plan.id} ({G} groups, {walkers.Count} crossings, {sets.Count} sets)"); return; }

        // Busy straight-on phases first, turning phases after them.
        Array.Sort(best, (x, y) => flow[y].CompareTo(flow[x]));
        j.phases = new RoadNetwork.SignalPhase[best.Length];
        for (int i = 0; i < best.Length; i++)
        {
            var green = new List<int>(); var go = new List<int>();
            for (int b = 0; b < G; b++) if ((sets[best[i]] >> b & 1) != 0) green.Add(b);
            for (int b = 0; b < walkers.Count; b++) if ((sets[best[i]] >> (G + b) & 1) != 0) go.Add(b);
            j.phases[i] = new RoadNetwork.SignalPhase { green = green.ToArray(), walk = go.ToArray(), seconds = secs[best[i]] };
        }
    }

    public static bool Close(Vector3[] a, Vector3[] b, float gap)
    {
        for (int i = 0; i + 1 < a.Length; i++)
            for (int j = 0; j + 1 < b.Length; j++)
            {
                Vector2 a0 = Plan2.XZ(a[i]), b0 = Plan2.XZ(b[j]);
                float reach = (a[i + 1] - a[i]).magnitude + (b[j + 1] - b[j]).magnitude + gap;
                if ((a0 - b0).sqrMagnitude > reach * reach) continue;
                if (Plan2.SegmentDistance(a0, Plan2.XZ(a[i + 1]), b0, Plan2.XZ(b[j + 1])) < gap) return true;
            }
        return false;
    }

    // ---------------------------------------------------------------- pavements
    public int AddWalk(Vector2 p, float width, float lift = WalkLift) => AddWalk(CityHeight.On(p, lift), width);
    public int AddWalk(Vector3 p, float width)
    {
        walk.Add(new RoadNetwork.WalkNode { pos = p, width = width });
        links.Add(new List<int>());
        return walk.Count - 1;
    }
    public void Join(int a, int b)
    {
        if (a < 0 || b < 0 || a == b) return;
        if (!links[a].Contains(b)) links[a].Add(b);
        if (!links[b].Contains(a)) links[b].Add(a);
    }
    public int NearestWalk(Vector2 p, float max)
    {
        int best = -1; float bd = max * max;
        for (int i = 0; i < walk.Count; i++) { float d = (Plan2.XZ(walk[i].pos) - p).sqrMagnitude; if (d < bd) { bd = d; best = i; } }
        return best;
    }
    /// A footpath through a block, tied to the pavements at both ends when they are close.
    public void AddPath(IList<Vector2> line, float width, float step = 14f, float reach = 12f)
    {
        int prev = NearestWalk(line[0], reach);
        for (int i = 0; i < line.Count; i++)
        {
            if (i > 0)
            {
                int k = Mathf.Max(1, Mathf.CeilToInt((line[i] - line[i - 1]).magnitude / step));
                for (int j = 1; j < k; j++) { int m = AddWalk(Vector2.Lerp(line[i - 1], line[i], (float)j / k), width); Join(prev, m); prev = m; }
            }
            int c = AddWalk(line[i], width); Join(prev, c); prev = c;
        }
        int end = -1; float bd = reach * reach; Vector2 last = line[line.Count - 1];
        for (int i = 0; i < walk.Count - line.Count; i++) { float d = (Plan2.XZ(walk[i].pos) - last).sqrMagnitude; if (d < bd && i != prev) { bd = d; end = i; } }
        Join(prev, end);
    }

    /// True when this side of the street (looking outwards from the leg) has a pavement.
    public static bool HasWalk(SLeg l, bool rightSide)
    {
        var e = l.e;
        if (e.plan.noWalk) return false;
        bool edgeRight = rightSide != l.atB;                 // right of the axis a to b
        if (edgeRight && e.plan.shoulderR || !edgeRight && e.plan.shoulderL) return false;
        return e.c.Walk > 0.5f;
    }
    /// Middle of the footpath, metres from the axis.
    public static float FootLine(StreetClass c) => c.Half + StreetClass.Kerb + c.verge + c.aryk + c.path * 0.5f;

    void BuildWalk()
    {
        var foot = new Dictionary<(SLeg, bool), int>();       // footpath node beside the junction, per leg and side
        foreach (var e in g.edges)
            foreach (bool right in new[] { true, false })
            {
                if (!HasWalk(e.legA, right)) continue;
                float w = FootLine(e.c) * (right ? 1f : -1f);
                float s0 = Station(e.legA), s1 = e.L - Station(e.legB);
                int k = Mathf.Max(1, Mathf.RoundToInt((s1 - s0) / 17f)), prev = -1;
                for (int i = 0; i <= k; i++)
                {
                    float s = Mathf.Lerp(s0, s1, (float)i / k);
                    int id = AddWalk(e.At(s, w), e.c.path);
                    Join(prev, id); prev = id;
                    if (i == 0) foot[(e.legA, right)] = id;
                    if (i == k) foot[(e.legB, !right)] = id;
                }
            }
        foreach (var n in g.nodes)
        {
            foreach (var c in n.corners)
            {
                bool ha = foot.TryGetValue((c.a, false), out int fa), hb = foot.TryGetValue((c.b, true), out int fb);
                if (!ha || !hb) continue;
                Vector2 mid = c.kerb[c.kerb.Count / 2], back = c.kerb[c.kerb.Count / 2 + 1] - c.kerb[c.kerb.Count / 2 - 1];
                float off = StreetClass.Kerb + Mathf.Min(c.a.c.Walk, c.b.c.Walk) - Mathf.Min(c.a.c.path, c.b.c.path) * 0.5f;
                int m = AddWalk(mid + Plan2.Right(back.normalized) * Mathf.Min(off, c.through ? off : c.radius * 0.6f), Mathf.Min(c.a.c.path, c.b.c.path));
                Join(fa, m); Join(m, fb);
            }
            foreach (var l in n.legs)
            {
                if (!l.zebra) continue;
                if (!foot.TryGetValue((l, true), out int fr) || !foot.TryGetValue((l, false), out int fl)) continue;
                float t = l.zebraT + StreetGraph.ZebraLen * 0.5f;
                int a = AddWalk(l.P(t, l.c.Half + 0.8f), StreetGraph.ZebraLen), b = AddWalk(l.P(t, -l.c.Half - 0.8f), StreetGraph.ZebraLen);
                Join(a, fr); Join(b, fl);
                zebraNodes[l] = new[] { a, b };
                crossings.Add(new RoadNetwork.Crosswalk { a = a, b = b, junction = n.id, walkGroup = n.signal ? walkGroupOf[l] : -1 });
            }
        }
    }

    /// Where the first footpath point of a leg sits: level with the zebra, or just past the corner.
    static float Station(SLeg l) => l.zebra ? l.zebraT + StreetGraph.ZebraLen * 0.5f : l.cut + 3f;

    /// Unsignalled zebra across the middle of a street, s metres from node a.
    public bool AddZebra(SEdge e, float s)
    {
        if (!HasWalk(e.legA, true) || !HasWalk(e.legA, false)) return false;
        int a = AddWalk(e.At(s, e.c.Half + 0.8f), StreetGraph.ZebraLen), b = AddWalk(e.At(s, -e.c.Half - 0.8f), StreetGraph.ZebraLen);
        Join(a, NearestFoot(e.At(s, FootLine(e.c)), a)); Join(b, NearestFoot(e.At(s, -FootLine(e.c)), b));
        crossings.Add(new RoadNetwork.Crosswalk { a = a, b = b, junction = -1, walkGroup = -1 });
        return true;
    }
    int NearestFoot(Vector2 p, int not)
    {
        int best = -1; float bd = 400f;
        for (int i = 0; i < walk.Count; i++) { if (i == not) continue; float d = (Plan2.XZ(walk[i].pos) - p).sqrMagnitude; if (d < bd && links[i].Count > 0) { bd = d; best = i; } }
        return best;
    }
}
