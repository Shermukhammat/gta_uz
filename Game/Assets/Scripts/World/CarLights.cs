using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

/// The lamps of the cars at night: glowing dots at their lamps (UZ/LampGlow), light on the road in front of other cars (UZ/LightPool), and the headlights
/// of the player's car, which fall on everything (UzBeam in UZLight.hlsl). Two meshes that are filled again in every frame, no garbage and no real lights.
[DefaultExecutionOrder(310)]
public class CarLights : MonoBehaviour
{
    public Material glow, pool;
    public Camera cam;

    const int MostPools = 20, MostDots = 160, Rows = 7, Across = 3, Corners = Rows * Across, Sides = (Rows - 1) * (Across - 1) * 6;
    const float PoolsTo = 75f, DotsTo = 320f, Range = 75f, Strength = 8.5f, PoolStrength = 2.6f;

    struct Dot { public Vector3 at; public Color32 color; public Vector2 corner; }
    struct Piece { public Vector3 at; public Vector2 on; public Vector4 info; }
    NativeArray<Dot> dots; NativeArray<Piece> pieces;
    Mesh dotMesh, poolMesh; MeshRenderer dotView, poolView;

    /// How many are lit right now, for tests and measuring.
    public int Dots { get; private set; }
    public int Pools { get; private set; }
    public float Beam { get; private set; }

    static readonly int AtId = Shader.PropertyToID("_UzBeamAt"), ToId = Shader.PropertyToID("_UzBeamTo"), SideId = Shader.PropertyToID("_UzBeamSide"), UpId = Shader.PropertyToID("_UzBeamUp"), ColorId = Shader.PropertyToID("_UzBeamColor");
    const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

    void OnEnable()
    {
        dots = new NativeArray<Dot>(MostDots * 4, Allocator.Persistent); pieces = new NativeArray<Piece>(MostPools * Corners, Allocator.Persistent);
        dotView = View("Lamps of cars", glow, out dotMesh); poolView = View("Light of cars", pool, out poolMesh);

        dotMesh.SetVertexBufferParams(dots.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        poolMesh.SetVertexBufferParams(pieces.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4));
        var a = new ushort[MostDots * 6];
        for (int i = 0; i < MostDots; i++) { int c = i * 4, k = i * 6; a[k] = a[k + 3] = (ushort)c; a[k + 1] = (ushort)(c + 1); a[k + 2] = a[k + 4] = (ushort)(c + 2); a[k + 5] = (ushort)(c + 3); }
        var b = new ushort[MostPools * Sides]; int n = 0;
        for (int i = 0; i < MostPools; i++) for (int r = 0; r < Rows - 1; r++) for (int x = 0; x < Across - 1; x++)
        {
            int c = i * Corners + r * Across + x;
            b[n++] = (ushort)c; b[n++] = (ushort)(c + Across); b[n++] = (ushort)(c + 1); b[n++] = (ushort)(c + 1); b[n++] = (ushort)(c + Across); b[n++] = (ushort)(c + Across + 1);
        }
        Fill(dotMesh, a); Fill(poolMesh, b);
    }

    static void Fill(Mesh m, ushort[] tri)
    {
        m.SetIndexBufferParams(tri.Length, IndexFormat.UInt16); m.SetIndexBufferData(tri, 0, 0, tri.Length, Quiet);
        m.subMeshCount = 1; m.SetSubMesh(0, new SubMeshDescriptor(0, 0), Quiet);
        m.bounds = new Bounds(Vector3.zero, Vector3.one * 9000f);
    }

    MeshRenderer View(string name, Material mat, out Mesh mesh)
    {
        var g = new GameObject(name) { hideFlags = HideFlags.DontSave }; g.transform.SetParent(transform, false);
        mesh = new Mesh { name = name, hideFlags = HideFlags.DontSave }; mesh.MarkDynamic();
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.enabled = false;
        return r;
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(ColorId, Vector4.zero); Beam = 0f;
        if (dots.IsCreated) dots.Dispose(); if (pieces.IsCreated) pieces.Dispose();
        if (dotView) Destroy(dotView.gameObject); if (poolView) Destroy(poolView.gameObject);
        if (dotMesh) Destroy(dotMesh); if (poolMesh) Destroy(poolMesh);
    }

    void LateUpdate()
    {
        var day = DayLight.Instance; float night = day ? Mathf.Max(day.Look.night, day.Look.glow * 0.3f) : 0f;
        Headlights(night);
        Dots = Pools = 0;
        if (cam && DayLight.Lamps > 0.01f)
        {
            Vector3 eye = cam.transform.position; var all = CarRegistry.All;
            for (int i = 0; i < all.Count; i++) if (CarRegistry.Alive(all[i])) Car(all[i], eye, night);
        }
        Send(dotMesh, dotView, dots, Dots * 4, Dots * 6); Send(poolMesh, poolView, pieces, Pools * Corners, Pools * Sides);
    }

    static void Send<T>(Mesh m, MeshRenderer view, NativeArray<T> of, int corners, int sides) where T : struct
    {
        if (view.enabled != sides > 0) view.enabled = sides > 0;
        if (sides == 0) return;
        m.SetVertexBufferData(of, 0, 0, corners, 0, Quiet); m.SetSubMesh(0, new SubMeshDescriptor(0, sides), Quiet);
    }

    // ------------------------------------------------------------------ the player's headlights
    void Headlights(float night)
    {
        var c = Game.PlayerCar; var rig = c.Alive() ? c.Rig : null; Vector3 a = default, b = default;
        Beam = rig && (rig.LampState & Lamps.Head) != 0 ? night * Living(rig, out a, out b) : 0f;
        if (Beam < 0.01f) { Beam = 0f; Shader.SetGlobalVector(ColorId, Vector4.zero); return; }
        var t = rig.transform; Vector3 f = t.forward, r = t.right; float half = Mathf.Abs(b.x - a.x) * 0.5f;
        Vector4 With(Vector3 v, float w) => new Vector4(v.x, v.y, v.z, w);
        Shader.SetGlobalVector(AtId, With(t.TransformPoint((a + b) * 0.5f), (rig.LampState & Lamps.High) != 0 ? 1f : 0f));
        Shader.SetGlobalVector(ToId, With(f, Range)); Shader.SetGlobalVector(SideId, With(r, half)); Shader.SetGlobalVector(UpId, With(t.up, 0f));
        float s = Strength * Beam; bool white = c.Spec && c.Spec.electric;             // warm bulbs, and the white lamps of the newest cars
        Shader.SetGlobalVector(ColorId, white ? new Vector4(0.93f * s, 0.95f * s, 0.98f * s, 1f) : new Vector4(s, 0.92f * s, 0.78f * s, 1f));
    }

    /// The outermost headlights that still shine. Returns how much light is left: 1 with both, half with one, nothing when both are broken.
    static float Living(CarRig rig, out Vector3 a, out Vector3 b)
    {
        a = b = default; int n = 0; var all = rig.headLamps;
        if (all != null) for (int i = 0; i < all.Length; i++) if (rig.Works(all[i])) { if (n++ == 0) a = all[i]; b = all[i]; }
        return n == 0 ? 0f : n == 1 ? 0.5f : 1f;
    }

    // ------------------------------------------------------------------ every car
    static readonly Color Head = new Color(0.30f, 0.28f, 0.24f), Tail = new Color(0.35f, 0.006f, 0.003f), Brake = new Color(1f, 0.022f, 0.010f), Turn = new Color(0.85f, 0.235f, 0.012f);

    void Car(ICar c, Vector3 eye, float night)
    {
        var rig = c.Rig; if (!rig) return;
        var l = rig.LampState; if ((l & (Lamps.Head | Lamps.Tail | Lamps.Brake | Lamps.Left | Lamps.Right)) == 0) return;
        var t = rig.transform; Vector3 p = t.position, f = t.forward, away = p - eye; float d2 = away.sqrMagnitude;
        if (d2 > DotsTo * DotsTo) return;
        var heads = rig.headLamps; var tails = rig.tailLamps; var turns = rig.turnLamps;
        if ((l & Lamps.Head) != 0 && heads != null)
        {
            for (int i = 0; i < heads.Length; i++)
            {
                if (!rig.Works(heads[i])) continue;
                Vector3 at = t.TransformPoint(heads[i]); float s = Vector3.Dot(f, (eye - at).normalized);          // 1 = one looks straight into the lamp
                if (s > 0.06f) Put(at, Head, 0.26f, Mathf.Min(1f, s * 3f) * (0.35f + 1.05f * s * s * s * s));
            }
            if (d2 < PoolsTo * PoolsTo && !ReferenceEquals(c, Game.PlayerCar)) { float left = Living(rig, out var a, out var b); Pool(t, a, b, p, f, left * night * Mathf.Clamp01((PoolsTo - Mathf.Sqrt(d2)) * 0.06f)); }
        }
        if ((l & (Lamps.Tail | Lamps.Brake)) != 0 && tails != null)
        {
            bool brake = (l & Lamps.Brake) != 0;
            for (int i = 0; i < tails.Length; i++)
            {
                if (!rig.Works(tails[i])) continue;
                Vector3 at = t.TransformPoint(tails[i]); float s = -Vector3.Dot(f, (eye - at).normalized);
                if (s > 0.06f) Put(at, brake ? Brake : Tail, brake ? 0.19f : 0.15f, Mathf.Min(1f, s * 2.2f));
            }
        }
        if ((l & (Lamps.Left | Lamps.Right)) != 0 && turns != null)
        {
            Vector3 r = t.right;
            for (int i = 0; i < turns.Length; i++)
            {
                Vector3 lamp = turns[i]; if ((l & (lamp.x < 0f ? Lamps.Left : Lamps.Right)) == 0 || !rig.Works(lamp)) continue;
                Vector3 at = t.TransformPoint(lamp), out_ = f * (lamp.z > 0f ? 0.85f : -0.85f) + r * (lamp.x > 0f ? 0.5f : -0.5f);      // they stand at the corners and are seen from the side too
                float s = Vector3.Dot(out_, (eye - at).normalized); if (s > 0.06f) Put(at, Turn, 0.17f, Mathf.Min(1f, s * 2.2f));
            }
        }
    }

    void Put(Vector3 at, Color c, float size, float power)
    {
        if (Dots >= MostDots) return;
        static byte Root(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(Mathf.Max(0f, v)) * 255f), 0, 255);
        var d = new Dot { at = at, color = new Color32(Root(c.r * power), Root(c.g * power), Root(c.b * power), (byte)Mathf.RoundToInt(size / 4f * 255f)) }; int n = Dots++ * 4;
        d.corner = new Vector2(-1f, -1f); dots[n] = d; d.corner = new Vector2(1f, -1f); dots[n + 1] = d; d.corner = new Vector2(1f, 1f); dots[n + 2] = d; d.corner = new Vector2(-1f, 1f); dots[n + 3] = d;
    }

    /// A carpet of light: 25 m long, wider and wider. Its height comes from the ground (UZLightPool.shader).
    void Pool(Transform t, Vector3 a, Vector3 b, Vector3 p, Vector3 f, float power)
    {
        if (Pools >= MostPools || power < 0.02f) return;
        Vector2 way = new Vector2(f.x, f.z).normalized; if (way == Vector2.zero || t.up.y < 0.6f) return;            // lies on its roof
        Vector3 m = t.TransformPoint((a + b) * 0.5f); int n = Pools++ * Corners; var info = new Vector4(way.x, way.y, Mathf.Abs(b.x - a.x) * 0.5f, PoolStrength * power);
        for (int r = 0; r < Rows; r++) for (int s = -1; s <= 1; s++)
        {
            float z = 0.3f + r * 4.2f, x = s * (1.6f + z * 0.42f);
            pieces[n++] = new Piece { at = new Vector3(m.x + way.x * z + way.y * x, p.y, m.z + way.y * z - way.x * x), on = new Vector2(x, z), info = info };
        }
    }
}
