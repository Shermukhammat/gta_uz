using UnityEngine;

/// One sees the air round the fighter that is flown: mist over the wings in hard turns, two thin trails from the wing tips, a white cone for a moment when it gets very fast,
/// and lines of wind flying past. Few triangles, no particles.
[DefaultExecutionOrder(115)]                    // after the pilot moved the plane
public class JetAir : MonoBehaviour
{
    public JetPilot pilot;
    public Material air;                        // UZ/Air (GameBuilder)

    public const float Sound = 0.91f;           // of the highest speed: there the cone stands

    static readonly int MuchId = Shader.PropertyToID("_Much"), KindId = Shader.PropertyToID("_Kind"), TravelId = Shader.PropertyToID("_Travel");
    readonly MeshRenderer[] mist = new MeshRenderer[2]; readonly TrailRenderer[] trails = new TrailRenderer[2]; MeshRenderer cone, wind;
    MaterialPropertyBlock look; Jet shown; float turnMist, trail, ring, blow, travel, flown; bool past;

    /// Mist over the wings, 0..1: the harder it pulls and the faster the air, the more.
    public static float Mist(float load, float speed) => Mathf.InverseLerp(4f, 7.5f, load) * Mathf.InverseLerp(55f, 110f, speed);
    /// Trails of the wing tips, 0..1.
    public static float Trail(float load, float speed) => Mathf.InverseLerp(2.4f, 4.5f, load) * Mathf.InverseLerp(50f, 90f, speed);
    /// The cone: only in a narrow band of speed, and only with the afterburner.
    public static float Cone(float speed, float top, float burner) => Mathf.Clamp01(1.25f - Mathf.Abs(speed / top - Sound) / 0.035f) * Mathf.Clamp01(burner * 2f - 1f);
    /// Lines of wind, 0..1.
    public static float Wind(float speed, float top) => Mathf.InverseLerp(0.62f, 1f, speed / top);

    void LateUpdate()
    {
        var j = pilot.Now; bool on = j && air && !j.Broken && !j.numbers.heavy && !j.Flight.grounded; float dt = Time.deltaTime;
        if (!on) { if (shown) { shown = null; Show(false); } return; }
        if (!cone) Make();
        if (shown != j) { shown = j; Fit(j); Show(true); turnMist = trail = ring = blow = 0f; past = false; }
        var f = j.Flight; transform.SetPositionAndRotation(j.transform.position, j.transform.rotation);
        float top = f.numbers.top, soft = 1f - Mathf.Exp(-7f * dt), c = Cone(f.Speed, top, f.Burner);
        turnMist = Mathf.Lerp(turnMist, Mist(f.Load, f.Speed), soft); trail = Mathf.Lerp(trail, Trail(f.Load, f.Speed), soft); ring = Mathf.Lerp(ring, c, soft); blow = Mathf.Lerp(blow, Wind(f.Speed, top), soft);
        travel = Mathf.Repeat(travel + f.Speed * dt * 0.02f, 628.3185f); flown = Mathf.Repeat(flown + f.Speed * dt / 120f, 1f);
        bool fast = f.Speed > top * Sound; if (fast && !past && f.Burner > 0.5f) Sfx.Play("explosion", j.transform.position - j.transform.forward * 30f, 0.35f, 0.55f); past = fast || past && f.Speed > top * 0.8f;
        for (int s = 0; s < 2; s++)
        {
            bool torn = f.lame != 0f && (s == 0 ? f.lame > 0f : f.lame < 0f);
            Set(mist[s], turnMist * 0.85f, 0f, travel); var t = trails[s]; bool pulls = trail > 0.04f && !torn; if (t.emitting != pulls) t.emitting = pulls; Set(t, Mathf.Max(0.25f, trail) * 0.6f, 1f, 0f);
        }
        Set(cone, ring * 0.9f, 3f, travel); Set(wind, blow * 0.34f, 2f, flown);
    }

    void Set(Renderer r, float much, float kind, float t)
    {
        bool on = much > 0.01f; if (r.enabled != on) r.enabled = on; if (!on) return;
        look.SetFloat(MuchId, much); look.SetFloat(KindId, kind); look.SetFloat(TravelId, t); r.SetPropertyBlock(look);
    }

    void Show(bool on) { for (int s = 0; s < 2; s++) { trails[s].emitting = false; trails[s].Clear(); trails[s].enabled = on; mist[s].enabled = false; } cone.enabled = wind.enabled = false; }

    // ------------------------------------------------------------------ shapes
    void Make()
    {
        look = new MaterialPropertyBlock(); var ball = Ball();
        for (int s = 0; s < 2; s++)
        {
            mist[s] = Shape("Mist", ball);
            var t = trails[s] = new GameObject("Trail").AddComponent<TrailRenderer>(); t.transform.SetParent(transform, false); t.sharedMaterial = air; t.time = 1.5f; t.minVertexDistance = 3f; t.emitting = false; t.autodestruct = false;
            t.widthCurve = new AnimationCurve(new Keyframe(0f, 0.10f), new Keyframe(0.3f, 0.28f), new Keyframe(1f, 0.6f)); t.textureMode = LineTextureMode.Stretch; Plain(t);
            t.colorGradient = new Gradient { colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.5f, 0.4f), new GradientAlphaKey(0f, 1f) } };
        }
        cone = Shape("Cone", Skirt()); wind = Shape("Wind", Lines());
    }

    /// To the size of this plane.
    void Fit(Jet j)
    {
        var p = j.feelers; Vector3 tip = p[1], mid = p.Length > 5 ? p[5] : Vector3.Lerp(p[4], tip, 0.5f); float half = Mathf.Abs(tip.x);
        for (int s = 0; s < 2; s++)
        {
            float side = s == 0 ? 1f : -1f; var m = mist[s].transform;
            m.localPosition = new Vector3(side * half * 0.5f, mid.y + 0.34f, Mathf.Lerp(mid.z, tip.z, 0.4f) + 0.3f); m.localRotation = Quaternion.Euler(0f, side * 20f, 0f); m.localScale = new Vector3(half * 0.46f, 0.5f, 2.3f);
            trails[s].transform.localPosition = new Vector3(side * half, tip.y, tip.z - 0.5f);
        }
        cone.transform.localPosition = new Vector3(0f, 0.25f, j.length * 0.02f); cone.transform.localScale = new Vector3(half * 0.82f, half * 0.82f, j.length * 0.3f);
    }

    MeshRenderer Shape(string name, Mesh mesh)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = air; Plain(r); r.enabled = false; return r;
    }

    static void Plain(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off; }

    /// Round, radius 1.
    public static Mesh Ball()
    {
        const int N = 14, M = 8; var v = new Vector3[(N + 1) * (M + 1)]; var c = new Color32[v.Length]; var t = new int[N * M * 6]; int q = 0;
        for (int y = 0; y <= M; y++) for (int x = 0; x <= N; x++)
        {
            float a = x * Mathf.PI * 2f / N, b = y * Mathf.PI / M; v[y * (N + 1) + x] = new Vector3(Mathf.Sin(b) * Mathf.Cos(a), Mathf.Cos(b), Mathf.Sin(b) * Mathf.Sin(a)); c[y * (N + 1) + x] = new Color32(255, 255, 255, 255);
            if (x < N && y < M) Quad(t, ref q, y * (N + 1) + x, N + 1);
        }
        return Done("AirBall", v, v, c, null, t);
    }

    /// The cone: thin in front, widest and thickest at its back edge.
    public static Mesh Skirt()
    {
        const int N = 32, M = 6; var v = new Vector3[(N + 1) * (M + 1)]; var n = new Vector3[v.Length]; var c = new Color32[v.Length]; var t = new int[N * M * 6]; int q = 0;
        for (int y = 0; y <= M; y++) for (int x = 0; x <= N; x++)
        {
            float a = x * Mathf.PI * 2f / N, k = y == M ? 1f : y / (M - 1f) * 0.94f, r = 0.2f + 0.8f * Mathf.Pow(k, 0.8f); int i = y * (N + 1) + x; v[i] = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0.5f - k);
            n[i] = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0.9f).normalized; c[i] = new Color32(255, 255, 255, (byte)(y == M ? 0 : 255f * Mathf.Pow(k, 1.5f))); if (x < N && y < M) Quad(t, ref q, i, N + 1);
        }
        return Done("AirCone", v, n, c, null, t);
    }

    /// Thin lines round the plane, along its way. Every one is two crossed strips, so it is seen from everywhere.
    public static Mesh Lines()
    {
        const int N = 26; var rnd = new System.Random(7); var v = new Vector3[N * 8]; var n = new Vector3[v.Length]; var c = new Color32[v.Length]; var u = new Vector2[v.Length]; var t = new int[N * 12]; int q = 0;
        for (int k = 0; k < N; k++)
        {
            float a = (k + (float)rnd.NextDouble()) * Mathf.PI * 2f / N, r = 9f + 15f * (float)rnd.NextDouble(), z = (float)rnd.NextDouble(), l = 5f + 6f * (float)rnd.NextDouble(); Vector3 at = new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, 0f);
            for (int s = 0; s < 2; s++)
            {
                Vector3 w = (s == 0 ? Vector3.right : Vector3.up) * 0.035f; int o = k * 8 + s * 4; v[o] = at - w - Vector3.forward * l; v[o + 1] = at + w - Vector3.forward * l; v[o + 2] = at - w + Vector3.forward * l; v[o + 3] = at + w + Vector3.forward * l;
                for (int e = 0; e < 4; e++) { n[o + e] = Vector3.up; u[o + e] = new Vector2(0f, z); c[o + e] = new Color32(255, 255, 255, (byte)(e < 2 ? 0 : 230)); }
                t[q++] = o; t[q++] = o + 2; t[q++] = o + 1; t[q++] = o + 1; t[q++] = o + 2; t[q++] = o + 3;
            }
        }
        var m = Done("AirLines", v, n, c, u, t); m.bounds = new Bounds(Vector3.zero, Vector3.one * 200f); return m;
    }

    static void Quad(int[] t, ref int q, int i, int row) { t[q++] = i; t[q++] = i + row; t[q++] = i + 1; t[q++] = i + 1; t[q++] = i + row; t[q++] = i + row + 1; }
    static Mesh Done(string name, Vector3[] v, Vector3[] n, Color32[] c, Vector2[] u, int[] t) { var m = new Mesh { name = name, hideFlags = HideFlags.DontSave, vertices = v, normals = n, colors32 = c }; if (u != null) m.uv = u; m.triangles = t; m.RecalculateBounds(); return m; }
}
