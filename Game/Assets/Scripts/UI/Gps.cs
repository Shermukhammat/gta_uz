using System.Collections.Generic;
using UnityEngine;

/// Finds the shortest way along the real lanes from the player to a chosen place, and keeps it up to date. He may turn round and stop on the other side
/// of a street if no strip divides it. Off the street the line begins at him and leads to the next street, in the air it is straight.
public class Gps
{
    public readonly List<Vector3> path = new List<Vector3>(256);
    public bool Active { get; private set; }
    public Vector3 Target { get; private set; }
    public float Remaining { get; private set; }        // metres
    public int Version { get; private set; }            // changes when the line must be redrawn

    public float arrive = 22f;                          // metres from the target that count as arrived
    float near;                                         // the same for this target alone, below 0 = arrive

    float nextCheck;
    float[] cost, run; int[] from; bool[] closed;       // of each lane: what it counts to come to its beginning, how many metres that are, the lane before
    readonly List<int> heap = new List<int>(512);
    readonly List<float> heapKey = new List<float>(512);

    bool led;                                           // somebody else keeps the line up to date: a race

    public void SetTarget(Vector3 p, float arrives = -1f) { Target = p; near = arrives; Active = true; led = false; nextCheck = 0f; path.Clear(); Remaining = 0f; Version++; }
    /// The line is already in path and leads to p. It stays until the next one, no way is looked for.
    public void Follow(Vector3 p, float metres) { Target = p; near = -1f; Remaining = metres; Active = led = true; Version++; }
    public void Clear() { Active = led = false; path.Clear(); Remaining = 0f; Version++; }

    /// Call every frame. Returns true once when the player arrives.
    public bool Tick(RoadNetwork net, Vector3 me, Vector3 heading)
    {
        if (!Active || led || !net || Time.unscaledTime < nextCheck) return false;
        nextCheck = Time.unscaledTime + 0.4f;
        float here = near < 0f ? arrive : near;
        if ((me - Target).sqrMagnitude < here * here) { Clear(); return true; }
        if (Game.Mode == PlayerMode.Flying) { path.Clear(); path.Add(me); path.Add(Target); Remaining = Vector3.Distance(me, Target); Version++; return false; }
        // Cut off what is already behind; search again when the player leaves the line.
        int at = -1; float best = 45f * 45f;
        for (int i = 0; i < Mathf.Min(path.Count, 60); i++)
        {
            float d = (path[i] - me).sqrMagnitude;
            if (d < best) { best = d; at = i; }
        }
        if (at < 0) Find(net, me, heading);
        else if (at > 0) { path.RemoveRange(0, at); Version++; }
        Remaining = 0f;
        for (int i = 1; i < path.Count; i++) Remaining += Vector3.Distance(path[i - 1], path[i]);
        return false;
    }

    // ------------------------------------------------------------------ the search
    const float OnRoad = 60f, FromRoad = 420f;          // the gates of the airfields are 300 m from the next street
    const float Change = 12f, Crossing = 6f;            // metres that a change of the lane and a junction count
    const float Turn = 45f, Across = 10f;               // and turning round on the street, and stopping on its other side

    /// A place on a lane, and how many metres more it counts to use it.
    struct Spot { public int lane; public float s, more; }
    readonly List<Spot> mine = new List<Spot>(2), theirs = new List<Spot>(2);
    readonly List<int> around = new List<int>(32);

    /// The place on this lane and, if no strip lies between the two directions, the one across the street. On his feet he walks over the strip too.
    void Sides(RoadNetwork net, int lane, float s, float more, List<Spot> into)
    {
        into.Clear(); into.Add(new Spot { lane = lane, s = s });
        int inner = lane; for (int k = 0; net.lanes[inner].left >= 0 && k < 8; k++) inner = net.lanes[inner].left;
        var l = net.lanes[inner]; if (l.IsConnector) return;
        bool walks = Game.Mode == PlayerMode.OnFoot; float strip = walks ? 8f : 0.6f;
        net.lanes[lane].Sample(s, out var p, out _); l.Project(p, out float at); l.Sample(at, out p, out var dir);
        Vector3 left = Vector3.Cross(dir, Vector3.up).normalized; around.Clear(); net.LanesNear(p, 16f, around);
        foreach (int i in around)
        {
            var o = net.lanes[i]; if (o.IsConnector || o.left >= 0) continue;
            o.Project(p, out float t); o.Sample(t, out var q, out var there); if (Vector3.Dot(dir, there) > -0.9f) continue;
            float w = Vector3.Dot(q - p, left); if (w < 1f || w > (l.width + o.width) * 0.5f + strip) continue;
            into.Add(new Spot { lane = i, s = t, more = walks ? 0f : more });      // near a junction there may be two: the lane for turning is one of its own
        }
    }

    /// Where he is on the streets. on = that point.
    bool Here(RoadNetwork net, Vector3 me, Vector3 heading, out Vector3 on)
    {
        on = me; int l = net.NearestLane(me, OnRoad, out float s, heading); if (l < 0) l = net.NearestLane(me, FromRoad, out s);
        if (l < 0) return false;
        net.lanes[l].Sample(s, out on, out _); Sides(net, l, s, Turn, mine); return true;
    }

    bool There(RoadNetwork net, Vector3 to)
    {
        int l = net.NearestLane(to, FromRoad, out float s); if (l < 0) return false;
        Sides(net, l, s, Across, theirs); return true;
    }

    /// From a to b on one and the same street, without a junction. False = b is behind him. from = where he is on the lane of b.
    static bool Ahead(RoadNetwork net, Spot a, Spot b, out float metres, out float from)
    {
        metres = 0f; from = a.s; if (!net.SideBySide(a.lane, b.lane)) return false;
        if (a.lane != b.lane) { net.lanes[a.lane].Sample(a.s, out var on, out _); net.lanes[b.lane].Project(on, out from); }
        metres = b.s - from; return b.s >= from;
    }

    /// The best way from mine to theirs when cost is filled, in metres. b = which of theirs, -1 = there is no way. a = which of mine when it goes
    /// straight along the street, -1 = it goes over junctions.
    float Best(RoadNetwork net, out int a, out int b)
    {
        float best = float.MaxValue, metres = 0f; a = b = -1;
        for (int j = 0; j < theirs.Count; j++)
        {
            var t = theirs[j];
            for (int i = 0; i < mine.Count; i++) if (Ahead(net, mine[i], t, out float m, out _) && m + mine[i].more + t.more < best) { best = m + mine[i].more + t.more; metres = m; a = i; b = j; }
            float c = cost[t.lane]; if (c < float.MaxValue && c + t.s + t.more < best) { best = c + t.s + t.more; metres = run[t.lane] + t.s; a = -1; b = j; }
        }
        return metres;
    }

    void Find(RoadNetwork net, Vector3 me, Vector3 heading)
    {
        path.Clear(); Version++;
        if (!Here(net, me, heading, out var on) || !There(net, Target)) return;
        Search(net, on); Best(net, out int a, out int b); if (b < 0) return;
        if (Flat(me, on) < 12f) path.Add(on); else Straight(me, on);
        var end = theirs[b];
        if (a >= 0) { Ahead(net, mine[a], end, out _, out float from); Along(net.lanes[end.lane], from + Aside(net, end.lane), end.s); ToTheDoor(); return; }
        var chain = new List<int>();
        int l = end.lane; for (; l >= 0; l = this.from[l]) chain.Add(l);
        int first = -2 - l;                             // the lane on which he leaves the street he is on
        chain.Reverse();
        net.lanes[first].Project(on, out float leave); Along(net.lanes[first], leave + Aside(net, first), float.MaxValue);
        for (int k = 0; k < chain.Count; k++)
        {
            var lane = net.lanes[chain[k]];
            if (k + 1 < chain.Count && (chain[k + 1] == lane.left || chain[k + 1] == lane.right)) continue;      // he changes the lane: only the one that is used in the end is drawn
            Along(lane, 0f, chain[k] == end.lane ? end.s : float.MaxValue);
        }
        ToTheDoor();
    }

    /// The line goes over to another lane of his street in some metres, and it turns round on the spot.
    float Aside(RoadNetwork net, int lane) => lane == mine[0].lane ? 0f : net.SideBySide(lane, mine[0].lane) ? 14f : 4f;

    /// From the street to the place itself. The gates of the airfields are far from it.
    void ToTheDoor()
    {
        if (path.Count > 0) { Vector3 last = path[path.Count - 1]; path.RemoveAt(path.Count - 1); Straight(last, Target); }
        path.Add(Target);
    }

    /// The points of a lane from a to b metres.
    void Along(RoadNetwork.Lane lane, float a, float b)
    {
        for (int i = 0; i < lane.points.Length; i++)
        {
            if (lane.dist[i] < a) continue;
            if (lane.dist[i] > b) break;
            if (path.Count == 0 || (path[path.Count - 1] - lane.points[i]).sqrMagnitude > 4f) path.Add(lane.points[i]);
        }
    }

    /// From a to b without a street, with a point every 30 m: he is always near one of them, so the way need not be looked for again and again. b itself is not added.
    void Straight(Vector3 a, Vector3 b)
    {
        int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / 30f));
        for (int i = 0; i < n; i++) path.Add(Vector3.Lerp(a, b, (float)i / n));
    }

    /// Fills cost, run and from for all lanes. from: the lane before, or -2 - lane for the first one behind the street he is on. That street is left at one of its ends, so a place behind him needs a turn on the street or a way around the block.
    void Search(RoadNetwork net, Vector3 on)
    {
        int n = net.lanes.Length;
        if (cost == null || cost.Length != n) { cost = new float[n]; run = new float[n]; from = new int[n]; closed = new bool[n]; }
        for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; from[i] = -1; closed[i] = false; }
        heap.Clear(); heapKey.Clear();
        foreach (var m in mine)
        {
            Leave(net, m.lane, on, m.more); float more = m.more;
            for (int i = net.lanes[m.lane].left, k = 0; i >= 0 && k < 8; i = net.lanes[i].left, k++) Leave(net, i, on, more += Change);
            more = m.more;
            for (int i = net.lanes[m.lane].right, k = 0; i >= 0 && k < 8; i = net.lanes[i].right, k++) Leave(net, i, on, more += Change);
        }
        while (heap.Count > 0)
        {
            int l = Pop();
            if (closed[l]) continue;
            closed[l] = true;
            var lane = net.lanes[l];
            foreach (int m in lane.next) Relax(l, m, run[l] + lane.length, cost[l] + lane.length + (lane.IsConnector ? Crossing : 0f));
            if (lane.IsConnector) continue;
            if (lane.left >= 0) Relax(l, lane.left, run[l], cost[l] + Change);
            if (lane.right >= 0) Relax(l, lane.right, run[l], cost[l] + Change);
        }
    }

    void Leave(RoadNetwork net, int lane, Vector3 on, float more)
    {
        var l = net.lanes[lane]; l.Project(on, out float s);
        foreach (int m in l.next) Relax(-2 - lane, m, l.length - s, l.length - s + more);
    }

    void Relax(int l, int m, float metres, float c)
    {
        if (closed[m] || c >= cost[m]) return;
        cost[m] = c; run[m] = metres; from[m] = l; Push(m, c);
    }

    /// How far it is to each of these places by road, with one search for all of them.
    public void Measure(RoadNetwork net, Vector3 me, Vector3 heading, List<TownPlaces.Place> places)
    {
        foreach (var p in places) p.metres = Flat(p.at, me);                  // as a bird flies, where there is no street
        if (!net || Game.Mode == PlayerMode.Flying || !Here(net, me, heading, out var on)) return;
        Search(net, on); float off = Flat(me, on); if (off < 12f) off = 0f;
        foreach (var p in places)
        {
            if (!There(net, p.at)) continue;
            float way = Best(net, out _, out int b); if (b < 0) continue;
            net.lanes[theirs[b].lane].Sample(theirs[b].s, out var door, out _);
            p.metres = Mathf.Max(p.metres, off + way + Flat(door, p.at));
        }
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    void Push(int id, float key)
    {
        heap.Add(id); heapKey.Add(key);
        int i = heap.Count - 1;
        while (i > 0) { int p = (i - 1) / 2; if (heapKey[p] <= heapKey[i]) break; Swap(i, p); i = p; }
    }

    int Pop()
    {
        int top = heap[0], last = heap.Count - 1;
        Swap(0, last); heap.RemoveAt(last); heapKey.RemoveAt(last);
        int i = 0, n = heap.Count;
        while (true)
        {
            int a = i * 2 + 1, b = a + 1, m = i;
            if (a < n && heapKey[a] < heapKey[m]) m = a;
            if (b < n && heapKey[b] < heapKey[m]) m = b;
            if (m == i) break;
            Swap(i, m); i = m;
        }
        return top;
    }

    void Swap(int a, int b) { (heap[a], heap[b]) = (heap[b], heap[a]); (heapKey[a], heapKey[b]) = (heapKey[b], heapKey[a]); }
}
