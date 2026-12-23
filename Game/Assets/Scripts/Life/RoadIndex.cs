using System;
using System.Collections.Generic;
using UnityEngine;

/// What traffic and people need to know about the streets, worked out from the RoadNetwork:
/// lanes that lead into a lane, safe speeds in bends, where zebras cross a lane, and which ways across a junction collide.
public class RoadIndex
{
    public struct Zebra { public int crosswalk; public float s; public float at; }    // at = metres from kerb node a
    public struct Conflict { public int lane; public float from, to, otherFrom, otherTo; }

    public const float ZebraHalf = 2f;          // half of a zebra, along the lane
    const float ClashWidth = 2.45f;             // centre lines closer than this cannot be used side by side
    const float SideGrip = 2.5f;                // m/s^2 drivers accept in a bend
    const float EaseOff = 1.7f;                 // m/s^2 used to slow down for a bend

    public readonly RoadNetwork net;
    public readonly int[][] prev;
    public readonly float[] stopLine;           // s where a front bumper has to stay behind at a red light
    readonly float[][] safe;                    // m/s at each lane point
    readonly Zebra[][] zebras;
    readonly Conflict[][] conflicts;            // per connector, filled when the junction is first used
    readonly List<int>[] connectors;            // per junction
    readonly bool[] junctionReady;
    static readonly Zebra[] NoZebras = new Zebra[0];
    static readonly Conflict[] NoConflicts = new Conflict[0];

    public RoadIndex(RoadNetwork net)
    {
        this.net = net;
        net.Prepare();
        int n = net.lanes.Length;
        var into = new List<int>[n];
        for (int i = 0; i < n; i++) into[i] = new List<int>(2);
        connectors = new List<int>[net.junctions.Length];
        for (int i = 0; i < connectors.Length; i++) connectors[i] = new List<int>();
        junctionReady = new bool[connectors.Length];
        safe = new float[n][];
        zebras = new Zebra[n][];
        conflicts = new Conflict[n][];
        stopLine = new float[n];
        foreach (var l in net.lanes)
        {
            foreach (int k in l.next) if (k >= 0 && k < n) into[k].Add(l.id);
            if (l.IsConnector && l.junction < connectors.Length) connectors[l.junction].Add(l.id);
            safe[l.id] = SafeSpeeds(l);
            zebras[l.id] = NoZebras;
            conflicts[l.id] = NoConflicts;
        }
        prev = new int[n][];
        for (int i = 0; i < n; i++) prev[i] = into[i].ToArray();
        FindZebras();
        foreach (var l in net.lanes)
        {
            stopLine[l.id] = l.length;
            foreach (var z in zebras[l.id])
                if (!l.IsConnector && l.length - z.s < 14f) stopLine[l.id] = Mathf.Min(stopLine[l.id], Mathf.Max(0f, z.s - ZebraHalf - 1f));
        }
    }

    // ---- speed ----------------------------------------------------------------------------
    static float[] SafeSpeeds(RoadNetwork.Lane l)
    {
        int n = l.points.Length;
        var v = new float[Mathf.Max(1, n)];
        float limit = Mathf.Max(10f, l.speedKmh) / 3.6f;
        for (int i = 0; i < n; i++)
        {
            v[i] = limit;
            if (i == 0 || i == n - 1) continue;
            Vector3 a = l.points[i] - l.points[i - 1], b = l.points[i + 1] - l.points[i];
            a.y = b.y = 0f;
            float la = a.magnitude, lb = b.magnitude;
            if (la < 0.05f || lb < 0.05f) continue;
            float turn = Mathf.Acos(Mathf.Clamp(Vector3.Dot(a, b) / (la * lb), -1f, 1f));
            float k = turn / Mathf.Max(0.5f, (la + lb) * 0.5f);
            if (k > 1e-3f) v[i] = Mathf.Clamp(Mathf.Sqrt(SideGrip / k), 2.6f, limit);
        }
        if (n > 2) { v[0] = Mathf.Min(v[0], v[1] * 1.15f); v[n - 1] = Mathf.Min(v[n - 1], v[n - 2] * 1.15f); }
        for (int i = n - 2; i >= 0; i--)
            v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[i + 1] * v[i + 1] + 2f * EaseOff * (l.dist[i + 1] - l.dist[i])));
        return v;
    }

    /// Highest sensible speed at this place, already slowing down for the next bend of the same lane.
    public float SafeSpeed(int lane, float s)
    {
        var l = net.lanes[lane];
        var v = safe[lane];
        if (v.Length < 2) return v[0];
        int lo = 0, hi = v.Length - 1;
        while (hi - lo > 1) { int m = (lo + hi) >> 1; if (l.dist[m] <= s) lo = m; else hi = m; }
        float t = Mathf.Clamp01((s - l.dist[lo]) / Mathf.Max(1e-3f, l.dist[hi] - l.dist[lo]));
        return Mathf.Lerp(v[lo], v[hi], t);
    }

    // ---- zebras ---------------------------------------------------------------------------
    public Zebra[] ZebrasOn(int lane) => zebras[lane];

    void FindZebras()
    {
        var near = new List<int>();
        var found = new List<Zebra>[net.lanes.Length];
        for (int c = 0; c < net.crosswalks.Length; c++)
        {
            var cw = net.crosswalks[c];
            if (cw.a < 0 || cw.b < 0 || cw.a >= net.walk.Length || cw.b >= net.walk.Length) continue;
            Vector3 a = net.walk[cw.a].pos, b = net.walk[cw.b].pos;
            float len = Flat(b - a);
            if (len < 0.5f) continue;
            net.LanesNear((a + b) * 0.5f, len * 0.5f + 10f, near);
            foreach (int id in near)
            {
                var l = net.lanes[id];
                for (int i = 0; i + 1 < l.points.Length; i++)
                {
                    if (!Cross(l.points[i], l.points[i + 1], a, b, out float t, out float u)) continue;
                    (found[id] ??= new List<Zebra>(2)).Add(new Zebra { crosswalk = c, s = l.dist[i] + t * (l.dist[i + 1] - l.dist[i]), at = u * len });
                    break;
                }
            }
        }
        for (int i = 0; i < found.Length; i++)
            if (found[i] != null) { found[i].Sort((x, y) => x.s.CompareTo(y.s)); zebras[i] = found[i].ToArray(); }
    }

    static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    /// Do the segments p-q and a-b cross, seen from above? t, u = where, 0..1 on each.
    static bool Cross(Vector3 p, Vector3 q, Vector3 a, Vector3 b, out float t, out float u)
    {
        float rx = q.x - p.x, rz = q.z - p.z, sx = b.x - a.x, sz = b.z - a.z;
        float d = rx * sz - rz * sx;
        t = u = 0f;
        if (Mathf.Abs(d) < 1e-5f) return false;
        t = ((a.x - p.x) * sz - (a.z - p.z) * sx) / d;
        u = ((a.x - p.x) * rz - (a.z - p.z) * rx) / d;
        return t >= 0f && t < 1f && u > -0.02f && u < 1.02f;
    }

    // ---- junctions ------------------------------------------------------------------------
    readonly Dictionary<int, bool> mainStreet = new Dictionary<int, bool>();

    /// Is the street before this connector clearly faster than all streets it meets at the junction?
    public bool IsMainStreet(int connector)
    {
        if (mainStreet.TryGetValue(connector, out bool yes)) return yes;
        float mine = Approach(connector);
        yes = true;
        foreach (var c in ConflictsOf(connector)) if (Dir(c.lane, connector) && Approach(c.lane) > mine - 14f) yes = false;
        return mainStreet[connector] = yes;
    }

    float Approach(int connector) => prev[connector].Length > 0 ? net.lanes[prev[connector][0]].speedKmh : 50f;

    /// Do the two connectors come from different streets (not the same or the opposite direction)?
    bool Dir(int a, int b)
    {
        net.lanes[a].Sample(0f, out _, out var da); net.lanes[b].Sample(0f, out _, out var db);
        return Mathf.Abs(da.x * db.x + da.z * db.z) < 0.8f;
    }

    public List<int> ConnectorsOf(int junction) => connectors[junction];

    /// Other ways across the same junction that touch this connector.
    public Conflict[] ConflictsOf(int connector)
    {
        int j = net.lanes[connector].junction;
        if (j >= 0 && j < junctionReady.Length && !junctionReady[j]) PrepareJunction(j);
        return conflicts[connector];
    }

    void PrepareJunction(int j)
    {
        junctionReady[j] = true;
        var ids = connectors[j];
        var lists = new List<Conflict>[ids.Count];
        for (int i = 0; i < ids.Count; i++) lists[i] = new List<Conflict>();
        for (int i = 0; i < ids.Count; i++)
            for (int k = i + 1; k < ids.Count; k++)
            {
                var a = net.lanes[ids[i]]; var b = net.lanes[ids[k]];
                if (!Touch(a, b, out float a0, out float a1) || !Touch(b, a, out float b0, out float b1)) continue;
                lists[i].Add(new Conflict { lane = b.id, from = a0, to = a1, otherFrom = b0, otherTo = b1 });
                lists[k].Add(new Conflict { lane = a.id, from = b0, to = b1, otherFrom = a0, otherTo = a1 });
            }
        for (int i = 0; i < ids.Count; i++) conflicts[ids[i]] = lists[i].ToArray();
    }

    /// Stretch of a that is too close to b.
    static bool Touch(RoadNetwork.Lane a, RoadNetwork.Lane b, out float from, out float to)
    {
        from = float.MaxValue; to = -1f;
        int steps = Mathf.Max(2, Mathf.CeilToInt(a.length));
        for (int i = 0; i <= steps; i++)
        {
            float s = a.length * i / steps;
            a.Sample(s, out var p, out _);
            if (b.Project(p, out _) > ClashWidth * ClashWidth) continue;
            from = Mathf.Min(from, s); to = Mathf.Max(to, s);
        }
        return to >= 0f;
    }
}
