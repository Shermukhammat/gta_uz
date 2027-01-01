using System.Collections.Generic;
using UnityEngine;

/// Finds the way along the real lanes from the player to a chosen place (A*), and keeps it up to date.
public class Gps
{
    public readonly List<Vector3> path = new List<Vector3>(256);
    public bool Active { get; private set; }
    public Vector3 Target { get; private set; }
    public float Remaining { get; private set; }        // metres
    public int Version { get; private set; }            // changes when the line must be redrawn

    public float arrive = 22f;                          // metres from the target that count as arrived

    float nextCheck;
    float[] cost; int[] from; bool[] closed;
    readonly List<int> heap = new List<int>(512);
    readonly List<float> heapKey = new List<float>(512);

    bool led;                                           // somebody else keeps the line up to date: a race

    public void SetTarget(Vector3 p) { Target = p; Active = true; led = false; nextCheck = 0f; }
    /// The line is already in path and leads to p. It stays until the next one, no way is looked for.
    public void Follow(Vector3 p, float metres) { Target = p; Remaining = metres; Active = led = true; Version++; }
    public void Clear() { Active = led = false; path.Clear(); Remaining = 0f; Version++; }

    /// Call every frame. Returns true once when the player arrives.
    public bool Tick(RoadNetwork net, Vector3 me, Vector3 heading)
    {
        if (!Active || led || !net || Time.unscaledTime < nextCheck) return false;
        nextCheck = Time.unscaledTime + 0.4f;
        if ((me - Target).sqrMagnitude < arrive * arrive) { Clear(); return true; }
        // Cut off what is already behind; search again when the player leaves the line.
        int near = -1; float best = 45f * 45f;
        for (int i = 0; i < Mathf.Min(path.Count, 60); i++)
        {
            float d = (path[i] - me).sqrMagnitude;
            if (d < best) { best = d; near = i; }
        }
        if (near < 0) Find(net, me, heading);
        else if (near > 0) { path.RemoveRange(0, near); Version++; }
        Remaining = 0f;
        for (int i = 1; i < path.Count; i++) Remaining += Vector3.Distance(path[i - 1], path[i]);
        return false;
    }

    void Find(RoadNetwork net, Vector3 me, Vector3 heading)
    {
        path.Clear(); Version++;
        int n = net.lanes.Length;
        int start = net.NearestLane(me, 80f, out float s0, heading), goal = net.NearestLane(Target, 160f, out float s1);
        if (start < 0 || goal < 0) return;
        if (cost == null || cost.Length != n) { cost = new float[n]; from = new int[n]; closed = new bool[n]; }
        for (int i = 0; i < n; i++) { cost[i] = float.MaxValue; from[i] = -1; closed[i] = false; }
        heap.Clear(); heapKey.Clear();
        cost[start] = 0f; Push(start, 0f);
        while (heap.Count > 0)
        {
            int l = Pop();
            if (closed[l]) continue;
            closed[l] = true;
            if (l == goal && (l != start || s1 >= s0)) break;
            var lane = net.lanes[l];
            float leave = cost[l] + (l == start ? lane.length - s0 : lane.length);
            Relax(net, l, lane.next, leave + (lane.IsConnector ? 6f : 0f));
            if (!lane.IsConnector)
            {
                if (lane.left >= 0) Relax1(net, l, lane.left, cost[l] + 12f);
                if (lane.right >= 0) Relax1(net, l, lane.right, cost[l] + 12f);
            }
        }
        if (cost[goal] == float.MaxValue) return;
        var chain = new List<int>();
        for (int l = goal; l >= 0; l = from[l]) { chain.Add(l); if (l == start) break; }
        chain.Reverse();
        for (int k = 0; k < chain.Count; k++)
        {
            var lane = net.lanes[chain[k]];
            bool sideStep = k + 1 < chain.Count && (chain[k + 1] == lane.left || chain[k + 1] == lane.right);
            if (sideStep && k > 0) continue;            // lane changes: draw only the lane that is used in the end
            foreach (var p in lane.points)
            {
                if (chain[k] == start && Before(lane, p, s0)) continue;
                if (chain[k] == goal && !Before(lane, p, s1 + 1f)) break;
                if (path.Count == 0 || (path[path.Count - 1] - p).sqrMagnitude > 4f) path.Add(p);
            }
        }
        path.Add(Target);
    }

    static bool Before(RoadNetwork.Lane lane, Vector3 p, float s) { lane.Project(p, out float ps); return ps < s; }

    void Relax(RoadNetwork net, int l, int[] next, float c) { foreach (int m in next) Relax1(net, l, m, c); }

    void Relax1(RoadNetwork net, int l, int m, float c)
    {
        if (closed[m] || c >= cost[m]) return;
        cost[m] = c; from[m] = l;
        Push(m, c + Vector3.Distance(net.lanes[m].points[0], Target) * 0.9f);
    }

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
