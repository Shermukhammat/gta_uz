using UnityEngine;
using UnityEngine.Rendering;

/// The things of one filling that are not people: the tool, the hose or cable that follows it, and the flap of the car with the hole behind it.
/// A car that stands at the charging post keeps its own, so the cable one put in oneself hangs there as it was left.
public class FillShow
{
    public const int Points = 20, Round = 6, Fine = (Points - 1) * 2 + 1;       // of the hose: links that swing, corners round, rings that are drawn
    const int Long = 34;                                                       // links of one that goes round the car
    const float Half = 0.078f, Open = 100f;                                    // m, half the flap; degrees it opens
    static readonly int PaintId = Shader.PropertyToID("_PaintColor");

    public FuelPlan plan { get; private set; }
    public readonly ICar car;
    readonly Transform tool, hose; readonly MeshFilter shape; readonly Mesh tube;
    Rope rope; Vector3[] skin;
    static readonly Vector3[] bends = new Vector3[2];
    readonly Material metal;
    Transform flap, lid; float turn; bool drawn;

    public FillShow(FuelPlan p, ICar car, Material metal, FuelPlan.Grip at)
    {
        this.car = car; this.metal = metal;
        tool = Thing("Tool", null, metal, out shape); hose = Thing("Hose", null, Hose.Rubber, out var f);
        tube = new Mesh { name = "Hose" }; tube.MarkDynamic(); f.sharedMesh = tube;
        Take(p, at);
    }

    /// The same car, but another tool: the one that is given is where it is now.
    public void Take(FuelPlan p, FuelPlan.Grip at)
    {
        int links = p.round || p.kind == FuelPlan.Kind.Jet ? Long : Points;
        if (rope == null || rope.at.Length != links) { int rings = (links - 1) * 2 + 1; rope = new Rope(links); skin = new Vector3[rings * Round]; tube.Clear(); tube.vertices = skin; tube.triangles = Skin(rings); }
        plan = p; shape.sharedMesh = ToolMesh.Of(Kind(p)); rope.floor = p.ground; rope.radius = Thick(p.kind); rope.block = p.blocks[0]; rope.step = p.kerb; rope.stepTop = p.kerbTop;
        rope.solid = p.round; rope.blockTop = p.underBonnet ? p.lid.y - 0.05f : p.ground + 1f;
        Vector3 tail = at.P(FuelPlan.Tail); rope.length = Length(p.Far(tail), p.hose);
        rope.Lay(p.root, p.rootOut, tail, at.turn * FuelPlan.TailOut, bends, FuelPlan.Bends(p.blocks[0], p.end, p.root, tail, p.ground, bends)); drawn = false;
        Place(at);
    }

    /// Number of its shape in ToolMesh.
    public static int Kind(FuelPlan p) => p.kind == FuelPlan.Kind.Plug ? 3 : p.kind == FuelPlan.Kind.Gas ? 4 : p.kind == FuelPlan.Kind.Jet ? 5 : p.hook;
    public static float Thick(FuelPlan.Kind k) => k == FuelPlan.Kind.Gas ? 0.0115f : k == FuelPlan.Kind.Jet ? 0.022f : 0.0135f;
    /// How much of the hose is out when its ends are so far apart: enough to hang, not enough to lie in heaps.
    public static float Length(float far, float whole) => Mathf.Clamp(far * 1.15f + 0.75f, 1.3f, Mathf.Max(whole, far * 1.03f));

    /// One picture: where the tool is, and how far the flap is open.
    public void Step(FuelPlan.Grip at, float open, float dt)
    {
        Place(at); Turn(open);
        Vector3 tail = at.P(FuelPlan.Tail); float far = plan.Far(tail), want = Length(far, plan.hose), was = rope.length;
        rope.length = Mathf.Max(far * 1.02f, Mathf.MoveTowards(was, want, 2.4f * dt)); if (Mathf.Abs(rope.length - was) > 1e-4f) rope.Wake();
        bool calm = rope.Calm; rope.Step(plan.root, plan.rootOut, tail, at.turn * FuelPlan.TailOut, dt);
        if (calm && rope.Calm && drawn) return;
        Draw(rope.at, rope.radius, skin); tube.vertices = skin; drawn = true;
        Vector3 low = rope.at[0], high = low; for (int i = 1; i < rope.at.Length; i++) { low = Vector3.Min(low, rope.at[i]); high = Vector3.Max(high, rope.at[i]); }
        tube.bounds = new Bounds((low + high) * 0.5f, high - low + Vector3.one * 0.1f);
    }

    void Place(FuelPlan.Grip at) => tool.SetPositionAndRotation(at.at, at.turn);

    public void Gone()
    {
        if (tool) Object.Destroy(tool.gameObject); if (hose) Object.Destroy(hose.gameObject); if (flap) Object.Destroy(flap.gameObject); Object.Destroy(tube);
    }

    static Transform Thing(string name, Transform under, Material m, out MeshFilter f)
    {
        var go = new GameObject(name); if (under) go.transform.SetParent(under, false);
        f = go.AddComponent<MeshFilter>(); var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
        return go.transform;
    }

    // ---------------------------------------------------------------- the flap
    static Mesh hole, plate;

    void Turn(float open)
    {
        if (plan.underBonnet || !car.Alive() && !plan.plane) return;
        if (!flap) { if (open <= 0f) return; Flap(); }
        if (flap.gameObject.activeSelf != open > 0f) flap.gameObject.SetActive(open > 0f);
        if (open > 0f) lid.localRotation = Quaternion.Euler(0f, turn * Open * open, 0f);
    }

    /// A dark hole on the skin and a sheet in the colour of the car before it, hinged at its front edge.
    void Flap()
    {
        if (!hole)
        {
            var c = new ToolMesh.Clay(); ToolMesh.Hole(c, Half); hole = c.Make("Filler");
            c = new ToolMesh.Clay(); c.Box(Vector3.zero, Quaternion.identity, new Vector3(Half + 0.002f, Half + 0.002f, 0.003f), new Color32(255, 0, 0, 248)); plate = c.Make("Flap");
            var uv = new System.Collections.Generic.List<Vector2>(); for (int i = 0; i < c.at.Count; i++) uv.Add(new Vector2(16f / 1024f, 16f / 1024f)); plate.SetUVs(0, uv);      // the plain paint of every car's picture
        }
        flap = Thing("Flap", plan.plane ? plan.plane : car.transform, metal, out var f); f.sharedMesh = hole;
        var back = Quaternion.Inverse(plan.car.turn); Vector3 out_ = back * plan.lidOut;
        flap.localPosition = back * (plan.lid - plan.car.at) + out_ * 0.002f; flap.localRotation = Quaternion.LookRotation(out_, Vector3.up);
        turn = Vector3.Dot(flap.localRotation * Vector3.right, Vector3.forward) < 0f ? -1f : 1f;
        lid = new GameObject("Hinge").transform; lid.SetParent(flap, false); lid.localPosition = new Vector3(Half * turn, 0f, 0.006f);
        if (plan.plane) { var tin = new ToolMesh.Clay(); tin.Box(Vector3.zero, Quaternion.identity, new Vector3(Half + 0.002f, Half + 0.002f, 0.003f), new Color32(150, 156, 164, 255)); Thing("Lid", lid, metal, out f).localPosition = new Vector3(-Half * turn, 0f, 0f); f.sharedMesh = tin.Make("Flap"); return; }
        Renderer like = null; if (car.Rig && car.Rig.paintRenderers != null) foreach (var r in car.Rig.paintRenderers) if (r) { like = r; break; }
        if (!like) return;
        var sheet = Thing("Lid", lid, CarRig.Variant(like.sharedMaterial, 0), out f); f.sharedMesh = plate; sheet.localPosition = new Vector3(-Half * turn, 0f, 0f);
        var block = new MaterialPropertyBlock(); block.SetColor(PaintId, car.Rig.Paint); sheet.GetComponent<MeshRenderer>().SetPropertyBlock(block);
    }

    // ---------------------------------------------------------------- the skin of a hose
    /// Triangles of a tube with so many rings.
    public static int[] Skin(int rings)
    {
        var t = new int[(rings - 1) * Round * 6]; int n = 0;
        for (int i = 0; i + 1 < rings; i++) for (int k = 0; k < Round; k++)
        {
            int a = i * Round + k, b = i * Round + (k + 1) % Round, c = a + Round, d = b + Round;
            t[n++] = a; t[n++] = b; t[n++] = c; t[n++] = b; t[n++] = d; t[n++] = c;
        }
        return t;
    }

    /// Rings round the line of points, one more between each two of them, so that it bends softly. No garbage.
    public static void Draw(Vector3[] at, float thick, Vector3[] skin)
    {
        int n = at.Length, rings = (n - 1) * 2 + 1; Vector3 x = Vector3.zero;
        for (int i = 0; i < rings; i++)
        {
            int k = i >> 1; Vector3 p, dir;
            if ((i & 1) == 0) { p = at[k]; dir = at[Mathf.Min(k + 1, n - 1)] - at[Mathf.Max(k - 1, 0)]; }
            else { Vector3 a = at[Mathf.Max(k - 1, 0)], b = at[k], c = at[k + 1], d = at[Mathf.Min(k + 2, n - 1)]; p = (b + c) * 0.5625f - (a + d) * 0.0625f; dir = (c - b) * 1.375f - (d - a) * 0.125f; }
            dir = dir.normalized;
            if (x == Vector3.zero) x = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up);
            x -= dir * Vector3.Dot(x, dir); if (x.sqrMagnitude < 1e-6f) x = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up);
            x = x.normalized; Vector3 y = Vector3.Cross(dir, x);
            for (int r = 0; r < Round; r++) { float w = r * Mathf.PI * 2f / Round; skin[i * Round + r] = p + (x * Mathf.Cos(w) + y * Mathf.Sin(w)) * thick; }
        }
    }
}
