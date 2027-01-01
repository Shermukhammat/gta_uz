using System.Collections.Generic;
using UnityEngine;

/// The lights of a race on the road: the gate he drives through next, the one after it, and arrows where the street bends.
/// Everything is white in the mesh, its colour comes from the renderer: a far gate becomes the next one without a new mesh.
public class RaceGates : MonoBehaviour
{
    public static readonly Color Next = new Color(1f, 0.44f, 0.12f), After = new Color(0.10f, 0.83f, 0.77f), Bend = new Color(1f, 0.20f, 0.42f), Home = new Color(1f, 0.93f, 0.78f);
    static readonly int Tint = Shader.PropertyToID("_BaseColor");
    const float Bright = 1.9f, Fade = 0.45f;         // over 1 = it glows; seconds until a gate behind him is gone

    class Beam { public GameObject go; public Mesh mesh; public MeshRenderer view; public int gate = -1; public Color colour; public float power, now; }
    readonly Beam[] gates = new Beam[3]; Beam arrows;
    MaterialPropertyBlock block; readonly Shape shape = new Shape();
    RaceRun run; List<Turn> turns;

    public static RaceGates Make(Transform under, Material glow)
    {
        var go = new GameObject("RaceGates"); go.transform.SetParent(under, false); var g = go.AddComponent<RaceGates>();
        for (int i = 0; i < 3; i++) g.gates[i] = g.NewLight("Gate" + i, glow);
        g.arrows = g.NewLight("Arrows", glow); g.block = new MaterialPropertyBlock(); g.Hide(); return g;
    }

    Beam NewLight(string name, Material glow)
    {
        var l = new Beam { go = new GameObject(name), mesh = new Mesh { name = name } }; l.go.transform.SetParent(transform, false); l.mesh.MarkDynamic();
        l.go.AddComponent<MeshFilter>().sharedMesh = l.mesh; l.view = l.go.AddComponent<MeshRenderer>(); l.view.sharedMaterial = glow;
        l.view.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; l.view.receiveShadows = false; return l;
    }

    void OnDestroy() { foreach (var l in gates) if (l != null) Destroy(l.mesh); if (arrows != null) Destroy(arrows.mesh); }

    /// How many lights are on: for tests.
    public int Lit { get { int n = arrows.go.activeSelf ? 1 : 0; foreach (var l in gates) if (l.go.activeSelf) n++; return n; } }

    /// The gate run.Next and the one behind it. Call it when a race begins and after every gate.
    public void Show(RaceRun r)
    {
        gameObject.SetActive(true);
        if (run != r) { run = r; turns = Turns(r.course); foreach (var l in gates) { l.gate = -1; l.go.SetActive(false); } }
        for (int k = 0; k < 2; k++)
        {
            int g = r.Next + k; if (g >= r.gates.Length) break;
            var l = Of(g) ?? Free(r.Next); bool last = g == r.gates.Length - 1;
            if (l.gate != g) { l.gate = g; shape.Clear(); Gate(shape, r.course, r.gates[g], last); shape.Into(l.mesh, l.go.transform); l.now = 0f; }
            l.colour = k > 0 ? last ? Home : After : last ? Home : Next; l.power = k > 0 ? 0.5f : 1f; l.go.SetActive(true);
        }
        float to = r.gates[Mathf.Min(r.Next + 1, r.gates.Length - 1)], from = r.Me.metres; shape.Clear();
        foreach (var t in turns) for (float lap = 0f; lap < to; lap += r.course.Length) { if (t.to + lap > from && t.from + lap < to) Arrows(shape, r.course, t); if (!r.course.loop) break; }
        arrows.go.SetActive(shape.v.Count > 0); if (shape.v.Count > 0) { shape.Into(arrows.mesh, arrows.go.transform); arrows.colour = Bend; arrows.power = arrows.now = 1f; Colour(arrows, 1f); }
    }

    public void Hide() { run = null; foreach (var l in gates) { l.gate = -1; l.go.SetActive(false); } arrows.go.SetActive(false); gameObject.SetActive(false); }

    Beam Of(int gate) { foreach (var l in gates) if (l.gate == gate) return l; return null; }
    /// One that is not in use, or the gate that lies furthest behind him.
    Beam Free(int next) { Beam best = null; foreach (var l in gates) if (l.gate < next && (best == null || l.gate < best.gate)) best = l; return best; }

    void Update()
    {
        if (run == null) return;
        float beat = 0.88f + 0.12f * Mathf.Sin(Time.time * 5f);
        foreach (var l in gates)
        {
            if (l.gate < 0) continue;
            bool behind = l.gate < run.Next;
            l.now = Mathf.MoveTowards(l.now, behind ? 0f : l.power, Time.deltaTime / Fade);
            if (behind && l.now <= 0f) { l.gate = -1; l.go.SetActive(false); continue; }
            if (behind) l.colour = Color.Lerp(l.colour, Color.white, Time.deltaTime * 14f);
            Colour(l, behind || l.gate > run.Next ? 1f : beat);
        }
    }

    void Colour(Beam l, float beat) { var c = l.colour * (Bright * beat); c.a = l.now * beat; block.SetColor(Tint, c); l.view.SetPropertyBlock(block); }

    // ------------------------------------------------------------------ shapes
    public class Shape
    {
        public readonly List<Vector3> v = new List<Vector3>(256); public readonly List<Color> c = new List<Color>(256); public readonly List<int> t = new List<int>(512); readonly List<Vector2> uv = new List<Vector2>(256);
        public void Clear() { v.Clear(); c.Clear(); t.Clear(); uv.Clear(); }

        /// Two corners below, two above, in the same order; see-through as given at the bottom and at the top.
        public void Quad(Vector3 a, Vector3 b, Vector3 a2, Vector3 b2, Color low, Color high)
        {
            int k = v.Count; v.Add(a); v.Add(b); v.Add(a2); v.Add(b2); c.Add(low); c.Add(low); c.Add(high); c.Add(high); for (int i = 0; i < 4; i++) uv.Add(Vector2.zero);
            t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3);
        }

        /// The corners are places in the world: near zero they keep their exactness.
        public void Into(Mesh m, Transform at)
        {
            Vector3 zero = v[0]; for (int i = 0; i < v.Count; i++) v[i] -= zero;
            m.Clear(); m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); at.SetPositionAndRotation(zero, Quaternion.identity);
        }
    }

    static Color White(float a) => new Color(1f, 1f, 1f, a);
    const float Post = 6.4f, Thick = 0.34f, Veil = 1.7f, Beside = 1.7f;      // height of the pillars, half their width, height of the veil between them, metres from where a car may drive

    /// Two pillars of light and a low veil between them. The last one carries a chequered flag over the whole street.
    public static void Gate(Shape s, RaceCourse c, float metres, bool last)
    {
        int i = c.Near(metres); Vector3 way = c.way[i], across = Vector3.Cross(Vector3.up, way).normalized, l = c.Point(metres, -c.left[i] - Beside), r = c.Point(metres, c.right[i] + Beside);
        Vector3 up = Vector3.up, sunk = up * -0.3f;
        foreach (var p in new[] { l, r })
        {
            s.Quad(p + sunk - across * Thick, p + sunk + across * Thick, p + up * Post - across * Thick, p + up * Post + across * Thick, White(0.95f), White(last ? 0.95f : 0f));
            s.Quad(p + sunk - way * Thick, p + sunk + way * Thick, p + up * Post - way * Thick, p + up * Post + way * Thick, White(0.95f), White(last ? 0.95f : 0f));
        }
        s.Quad(l + sunk, r + sunk, l + up * Veil, r + up * Veil, White(0.42f), White(0f));
        if (!last) return;
        const float Cell = 0.62f; int n = Mathf.Max(4, Mathf.RoundToInt((r - l).magnitude / Cell)); Vector3 step = (r - l) / n;
        for (int row = 0; row < 3; row++)
            for (int k = 0; k < n; k++)
            {
                Vector3 a = l + step * k + up * (Post - (row + 1) * Cell); var col = (row + k) % 2 == 0 ? White(0.95f) : new Color(0.02f, 0.01f, 0.04f, 0.9f);
                s.Quad(a, a + step, a + up * Cell, a + step + up * Cell, col, col);
            }
    }

    /// A bend that a driver has to slow down for. side: + = to the right.
    public struct Turn { public float from, to; public int side; public float angle; }

    public static List<Turn> Turns(RaceCourse c)
    {
        var all = new List<Turn>(); float gap = c.Length / c.Count; int n = c.Count, first = 0;
        if (c.loop) while (first < n && Mathf.Abs(c.bend[first]) > Sharp) first++;             // not in the middle of one
        for (int k = 0; k < n; k++)
        {
            int i = (first + k) % n; if (Mathf.Abs(c.bend[i]) <= Sharp) continue;
            int side = c.bend[i] > 0f ? 1 : -1, e = k; float angle = 0f;
            while (e < n && c.bend[(first + e) % n] * side > Sharp) { angle += Mathf.Abs(c.bend[(first + e) % n]) * gap * Mathf.Rad2Deg; e++; }
            if (angle > 28f) { float from = (first + k) * gap; if (from >= c.Length) from -= c.Length; all.Add(new Turn { from = from, to = from + (e - k) * gap, side = side, angle = angle }); }
            k = e - 1;
        }
        return all;
    }
    const float Sharp = 1f / 190f;         // the corners of the ring road are wide, but fast cars have to brake there too

    /// No car of the race comes within so many metres of this place.
    static bool Beyond(RaceCourse c, Vector3 p, float room)
    {
        for (int i = 0; i < c.Count; i++)
        {
            Vector3 d = p - c.at[i], w = c.way[i]; if (Mathf.Abs(d.x * w.x + d.z * w.z) > RaceCourse.Gap) continue;
            float side = d.x * w.z - d.z * w.x; if (side > -c.left[i] - room && side < c.right[i] + room) return false;
        }
        return true;
    }

    /// Three arrows of light where he would leave the street if he went straight on, looking at him.
    public static void Arrows(Shape s, RaceCourse c, Turn t)
    {
        int i = c.Near(t.from), m = c.Near((t.from + t.to) * 0.5f); Vector3 way = c.way[i], right = Vector3.Cross(Vector3.up, way).normalized, up = Vector3.up;
        float radius = (t.to - t.from) / (Mathf.Max(20f, t.angle) * Mathf.Deg2Rad), edge = (t.side > 0 ? c.left[m] : c.right[m]) + 2.5f, on = Mathf.Min(45f, Mathf.Sqrt((radius + edge) * (radius + edge) - radius * radius)) + 2f;
        Vector3 from = c.Point(t.from); for (int k = 0; k < 30 && !(Beyond(c, from + way * on, 1.6f) && Beyond(c, from + way * on + right * 3.1f, 1.6f) && Beyond(c, from + way * on - right * 3.1f, 1.6f)); k++) on += 1.5f;
        Vector3 at = from + way * on + up * 1.5f - right * (t.side * 2.1f);
        for (int k = 0; k < 3; k++)
        {
            Vector3 a = at + right * (t.side * (k * 2.1f - 0.9f)), tip = a + right * (t.side * 1.2f); const float H = 1.25f, W = 0.62f; Vector3 wide = right * (t.side * W);
            var col = White(0.95f);
            s.Quad(a - up * H, a - up * H + wide, tip, tip + wide, col, col); s.Quad(tip, tip + wide, a + up * H, a + up * H + wide, col, col);
        }
    }
}
