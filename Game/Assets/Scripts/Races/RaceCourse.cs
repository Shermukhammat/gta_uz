using System.Collections.Generic;
using UnityEngine;

/// The way of a street race over the lanes of the city: the line that a good driver takes, and the room that he has on both sides of it.
/// Made when the race is opened. Knows nothing of the scene.
public class RaceCourse
{
    /// Metres between two points of the line.
    public const float Gap = 4f;
    const float HalfCar = 1.2f;                       // half a car and a hand's breadth to the kerb

    public Vector3[] at, way;                         // the line, and where it goes there (flat)
    public float[] left, right;                       // metres from the line to where the middle of a car may still be
    public float[] bend;                              // 1 / radius, + = to the right
    public bool loop;
    public float Length { get; private set; }
    public int Count => at.Length;

    struct Place { public Vector3 p, n; public float lo, hi, o; }                       // middle of a lane, to the right of it, room to both sides, where the line goes

    /// through: places in the middle of the streets that the race uses, in driving direction. The first one is the start. Null = there is no such way.
    public static RaceCourse Make(RoadNetwork net, LaneRoute routes, Vector3[] through, bool loop)
    {
        var lanes = new List<int>(128);
        if (!Lanes(net, routes, through, loop, lanes, out float from, out float to)) return null;
        var road = Road(net, lanes, from, to);
        if (road.Length < 8) return null;
        Smooth(road, loop);
        return new RaceCourse(road, loop);
    }

    // ------------------------------------------------------------------ which lanes
    static bool Lanes(RoadNetwork net, LaneRoute routes, Vector3[] through, bool loop, List<int> lanes, out float from, out float to)
    {
        int n = through.Length; var id = new int[n]; var s = new float[n]; var leg = new List<int>(64); net.Prepare(); from = to = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 before = through[loop ? (i + n - 1) % n : Mathf.Max(0, i - 1)], after = through[loop ? (i + 1) % n : Mathf.Min(n - 1, i + 1)], h = after - before; h.y = 0f;
            id[i] = Lane(net, through[i], h.normalized, leg, out s[i]);
            if (id[i] < 0) return false;
        }
        lanes.Clear();
        for (int i = 0; i < (loop ? n : n - 1); i++)
        {
            int j = (i + 1) % n;
            if (net.SideBySide(id[i], id[j]))
            {
                // The same street: he stays in his lane. Looked for from lane to lane it would be a way round the block.
                net.lanes[id[i]].Project(through[j], out float on);
                if (on >= s[i]) { if (lanes.Count == 0) lanes.Add(id[i]); if (j > 0) { id[j] = id[i]; s[j] = on; } continue; }
            }
            if (routes.Find(id[i], s[i], id[j], s[j], leg) < 0f) return false;
            for (int k = lanes.Count > 0 ? 1 : 0; k < leg.Count; k++) lanes.Add(leg[k]);
        }
        from = s[0]; to = s[loop ? 0 : n - 1];
        return lanes.Count > 0;
    }

    /// The lane beside this place that goes this way.
    static int Lane(RoadNetwork net, Vector3 p, Vector3 heading, List<int> near, out float s)
    {
        net.LanesNear(p, 60f, near); int best = -1; float least = 50f * 50f; s = 0f;
        foreach (int i in near)
        {
            var l = net.lanes[i]; if (l.IsConnector) continue;
            l.Project(p, out float at); l.Sample(at, out var q, out var d); q -= p; float off = q.x * q.x + q.z * q.z;
            if (off < least && Vector3.Dot(d, heading) > 0.5f) { least = off; best = i; s = at; }
        }
        return best;
    }

    // ------------------------------------------------------------------ the road along them
    static Place[] Road(RoadNetwork net, List<int> lanes, float from, float to)
    {
        var road = new List<Place>(1024); var beside = new List<int>(8); float carry = 0f;
        for (int k = 0; k < lanes.Count; k++)
        {
            var l = net.lanes[lanes[k]];
            float s = k == 0 ? from : carry, end = k == lanes.Count - 1 ? to : l.length;
            if (k == lanes.Count - 1 && lanes.Count == 1 && to < from) end = l.length;
            Beside(net, lanes, k, beside);
            for (; s < end; s += Gap)
            {
                l.Sample(s, out var p, out var d); d.y = 0f; d.Normalize();
                var q = new Place { p = p, n = new Vector3(d.z, 0f, -d.x) }; float side = Mathf.Max(0.35f, l.width * 0.5f - HalfCar);
                q.lo = -side; q.hi = side;
                foreach (int b in beside)
                {
                    var m = net.lanes[b]; m.Project(p, out float ms); m.Sample(ms, out var mp, out var md);
                    if (Vector3.Dot(md, d) < 0.7f || ms <= 0.01f && s > Gap || ms >= m.length - 0.01f && s < l.length - Gap) continue;       // it ends before or starts later
                    float o = Vector3.Dot(mp - p, q.n); side = Mathf.Max(0.35f, m.width * 0.5f - HalfCar);
                    q.lo = Mathf.Min(q.lo, o - side); q.hi = Mathf.Max(q.hi, o + side);
                }
                q.o = (q.lo + q.hi) * 0.5f;
                road.Add(q);
            }
            carry = s - end;
        }
        return road.ToArray();
    }

    /// The lanes beside number k of the way. At a junction: everybody who goes the same way there.
    static void Beside(RoadNetwork net, List<int> lanes, int k, List<int> into)
    {
        into.Clear(); var l = net.lanes[lanes[k]];
        if (!l.IsConnector)
        {
            for (int m = l.left, i = 0; m >= 0 && i < 8; m = net.lanes[m].left, i++) into.Add(m);
            for (int m = l.right, i = 0; m >= 0 && i < 8; m = net.lanes[m].right, i++) into.Add(m);
            return;
        }
        if (k == 0 || k == lanes.Count - 1) return;
        int a = lanes[k - 1], b = lanes[k + 1];
        void From(int lane)
        {
            foreach (int x in net.lanes[lane].next)
                if (x != l.id && net.lanes[x].junction == l.junction) foreach (int y in net.lanes[x].next) if (net.SideBySide(y, b)) { into.Add(x); break; }
        }
        From(a);
        for (int m = net.lanes[a].left, i = 0; m >= 0 && i < 8; m = net.lanes[m].left, i++) From(m);
        for (int m = net.lanes[a].right, i = 0; m >= 0 && i < 8; m = net.lanes[m].right, i++) From(m);
    }

    // ------------------------------------------------------------------ the line of a good driver
    /// Bends as little as the room allows: wide into a turn, close to the corner, wide out of it. First in big steps, then finer.
    static void Smooth(Place[] r, bool loop)
    {
        int n = r.Length;
        for (int step = 16; step >= 1; step /= 2)
        {
            int m = loop ? Mathf.Max(6, n / step) : (n - 1) / step + 1;
            int At(int i) => loop ? (int)((long)(((i % m) + m) % m) * n / m) : Mathf.Clamp(i, 0, m - 1) * step;
            for (int round = 0; round < (step > 1 ? 160 : 90); round++)
                for (int i = 0; i < m; i++)
                {
                    if (!loop && (i < 2 || i > m - 3)) continue;
                    int c = At(i); Vector3 P(int k) { int j = At(k); return r[j].p + r[j].n * r[j].o; }
                    Vector3 g = P(i - 2) - 4f * P(i - 1) + 6f * P(i) - 4f * P(i + 1) + P(i + 2);
                    r[c].o = Mathf.Clamp(r[c].o - 1.5f * Vector3.Dot(g, r[c].n) / 6f, r[c].lo, r[c].hi);
                }
            if (step == 1) break;
            // The points between them, for the next finer step.
            for (int i = 0; i < (loop ? m : m - 1); i++)
            {
                int a = At(i), b = At(i + 1); if (b <= a) b += n;
                float oa = Across(r[a]), ob = Across(r[b % n]);
                for (int j = a + 1; j < b; j++) { var q = r[j % n]; float t = (j - a) / (float)(b - a), w = Mathf.Lerp(oa, ob, t); r[j % n].o = Mathf.Lerp(q.lo, q.hi, w); }
            }
        }
    }
    static float Across(in Place q) => q.hi - q.lo < 0.01f ? 0.5f : Mathf.Clamp01((q.o - q.lo) / (q.hi - q.lo));

    RaceCourse(Place[] r, bool loop)
    {
        this.loop = loop; int n = r.Length;
        // Even steps along the line itself.
        var line = new Vector3[n + (loop ? 1 : 0)]; var s = new float[line.Length];
        for (int i = 0; i < line.Length; i++) { line[i] = r[i % n].p + r[i % n].n * r[i % n].o; if (i > 0) s[i] = s[i - 1] + Vector3.Distance(line[i - 1], line[i]); }
        Length = s[s.Length - 1]; int count = loop ? Mathf.RoundToInt(Length / Gap) : Mathf.FloorToInt(Length / Gap) + 1; float gap = loop ? Length / count : Gap;
        at = new Vector3[count]; way = new Vector3[count]; left = new float[count]; right = new float[count]; bend = new float[count];
        for (int i = 0, k = 0; i < count; i++)
        {
            float d = i * gap; while (k < s.Length - 2 && s[k + 1] < d) k++;
            float t = Mathf.Clamp01((d - s[k]) / Mathf.Max(0.001f, s[k + 1] - s[k])); at[i] = Vector3.Lerp(line[k], line[k + 1], t);
            var a = r[k % n]; var b = r[(k + 1) % n]; left[i] = Mathf.Lerp(a.o - a.lo, b.o - b.lo, t); right[i] = Mathf.Lerp(a.hi - a.o, b.hi - b.o, t);
        }
        var raw = new float[count];
        for (int i = 0; i < count; i++)
        {
            Vector3 w = at[Index(i + 1)] - at[Index(i - 1)]; w.y = 0f; way[i] = w.normalized;
            Vector3 a = at[Index(i - 2)], b = at[i], c = at[Index(i + 2)]; a.y = b.y = c.y = 0f; Vector3 u = b - a, v = c - b;
            float across = Vector3.Cross(u, v).y, all = u.magnitude * v.magnitude * (c - a).magnitude; raw[i] = all < 0.01f ? 0f : 2f * across / all;
        }
        for (int i = 0; i < count; i++) bend[i] = 0.25f * raw[Index(i - 1)] + 0.5f * raw[i] + 0.25f * raw[Index(i + 1)];
    }

    // ------------------------------------------------------------------ asking it
    public int Index(int i) => loop ? ((i % Count) + Count) % Count : Mathf.Clamp(i, 0, Count - 1);
    float Step => loop ? Length / Count : Gap;

    /// The place on the line this many metres from the start. side: metres to the right of it.
    public Vector3 Point(float s, float side = 0f)
    {
        float f = s / Step; if (!loop) f = Mathf.Clamp(f, 0f, Count - 1.001f);
        int i = Mathf.FloorToInt(f); float t = f - i; int a = Index(i), b = Index(i + 1);
        Vector3 w = Vector3.Lerp(way[a], way[b], t); return Vector3.Lerp(at[a], at[b], t) + new Vector3(w.z, 0f, -w.x) * side;
    }

    public int Near(float s) => Index(Mathf.RoundToInt(s / Step));

    /// Metres from the start of the place beside p, looked for around the place "guess", and how far p is beside the line (+ = right of it).
    public float Along(Vector3 p, float guess, out float side, int reach = 12)
    {
        int m = Mathf.RoundToInt(guess / Step), best = m; float least = float.MaxValue;
        for (int k = -reach; k <= reach; k++) { Vector3 v = p - at[Index(m + k)]; float d = v.x * v.x + v.z * v.z; if (d < least) { least = d; best = m + k; } }
        int i = Index(best); Vector3 off = p - at[i], w = way[i]; side = off.x * w.z - off.z * w.x;
        float s = (loop ? best : i) * Step + Mathf.Clamp(off.x * w.x + off.z * w.z, -Step, Step);
        return loop ? s : Mathf.Clamp(s, 0f, Length);
    }

    /// The place beside p between two places of the line, metres from the start.
    public float Between(Vector3 p, float from, float to, out float side)
    {
        int a = Mathf.FloorToInt(from / Step), b = Mathf.CeilToInt(to / Step), best = a; if (!loop) { a = Mathf.Clamp(a, 0, Count - 1); b = Mathf.Clamp(b, 0, Count - 1); best = a; }
        float least = float.MaxValue;
        for (int m = a; m <= b; m++) { Vector3 v = p - at[Index(m)]; float d = v.x * v.x + v.z * v.z; if (d < least) { least = d; best = m; } }
        return Along(p, best * Step, out side, 1);
    }

    /// The nearest place of the whole line.
    public float Anywhere(Vector3 p, out float side)
    {
        int best = 0; float least = float.MaxValue;
        for (int i = 0; i < Count; i++) { Vector3 v = p - at[i]; float d = v.x * v.x + v.z * v.z; if (d < least) { least = d; best = i; } }
        return Along(p, best * Step, out side, 2);
    }

    /// How fast a car may be at every point: what the bend allows, and slow enough to brake for the next one. m/s and m/s2.
    public float[] Pace(float sideways, float brakes, float top)
    {
        var v = new float[Count];
        for (int i = 0; i < Count; i++) v[i] = Mathf.Min(top, Mathf.Sqrt(sideways / Mathf.Max(1e-5f, Mathf.Abs(bend[i]))));
        if (!loop) v[Count - 1] = 0f;                                       // here the course ends
        for (int k = loop ? 2 * Count - 1 : Count - 2; k >= 0; k--) { int i = Index(k), j = Index(k + 1); v[i] = Mathf.Min(v[i], Mathf.Sqrt(v[j] * v[j] + 2f * brakes * Step)); }
        return v;
    }
}
