using System;
using UnityEngine;
using UnityEngine.Rendering;

/// Draws the city cheaply, in four steps of distance:
///   near       every house, tree, lamp and bench as instances with its own detail level, ground with all its paint
///   middle     one mesh with simple houses per 128 m, trees and lamps still as instances
///   far        ground, simple houses and trees of 256 m in one mesh each
///   very far   the same for 512 m, much coarser: the city goes on to its real end, so its edge is never seen
/// Whatever cannot be seen from this street corner is skipped (baked, see CityData.seen).
/// Works for every camera, also in the editor without play mode. Nothing is created while driving, no garbage.
[ExecuteAlways]
public class CityWorld : MonoBehaviour
{
    public CityData data;
    [Tooltip("Traffic light heads of each chunk, only switched on near the player")]
    public GameObject[] lights = Array.Empty<GameObject>();
    [Tooltip("Famous buildings: ordinary objects that are hidden while something stands in front of them")]
    public GameObject[] landmarks = Array.Empty<GameObject>();
    [Tooltip("Things nearer than the shadow distance stay this far outside the picture, for their shadows")]
    public float shadowMargin = 14f;

    const int MaxBatch = 400;
    struct Batch { public Matrix4x4[] m; public int n; public bool close; }
    Batch[][] batches;                      // model, level
    Matrix4x4[] matrices;                   // of all copies
    Vector4[] spheres;                      // world centre and radius
    readonly Plane[] planes = new Plane[6];
    readonly Vector4[] cull = new Vector4[6];
    bool[] near = Array.Empty<bool>(), far = Array.Empty<bool>(), veryFar = Array.Empty<bool>(), hidden = Array.Empty<bool>();
    Renderer[][] marks = Array.Empty<Renderer[]>();
    int lightCursor;
    static readonly int PaintEnd = Shader.PropertyToID("_UzPaintEnd");

    /// Counters of the last picture, for the measuring tool.
    /// PhoneExtra: phones take 125 copies at a time, so a longer batch counts there as several draw calls.
    public static int Instances, Batches, Grounds, Houses, Triangles, PhoneExtra;
    public static int Calls => Batches + Grounds + Houses;
    public static float Milliseconds;
#if UNITY_EDITOR
    static readonly System.Diagnostics.Stopwatch watch = new System.Diagnostics.Stopwatch();
#endif
    /// The measuring tool can switch the baked visibility off to compare.
    public static bool UseSeen = true;

    void OnEnable()
    {
        Prepare();
        RenderPipelineManager.beginCameraRendering += Draw;
    }

    void OnDisable() => RenderPipelineManager.beginCameraRendering -= Draw;

    public void Prepare()
    {
        batches = null;
        if (!data) return;
        int n = data.copies.Length;
        matrices = new Matrix4x4[n]; spheres = new Vector4[n];
        for (int i = 0; i < n; i++)
        {
            ref var c = ref data.copies[i];
            matrices[i] = Matrix4x4.TRS(c.pos, Quaternion.Euler(0f, c.yaw, 0f), new Vector3(c.scale, c.scale, c.scale));
            var m = data.models[c.model];
            Vector3 w = matrices[i].MultiplyPoint3x4(m.centre);
            spheres[i] = new Vector4(w.x, w.y, w.z, m.radius * c.scale);
        }
        var used = new int[data.models.Length]; foreach (var c in data.copies) used[c.model]++;
        batches = new Batch[data.models.Length][];
        for (int i = 0; i < batches.Length; i++)
        {
            batches[i] = new Batch[data.models[i].levels.Length];
            for (int k = 0; k < batches[i].Length; k++) batches[i][k].m = new Matrix4x4[Mathf.Clamp(used[i], 1, MaxBatch)];
        }
        near = new bool[data.chunks.Length]; far = new bool[data.sectors.Length]; veryFar = new bool[data.regions.Length];
        marks = new Renderer[landmarks.Length][]; hidden = new bool[landmarks.Length];
        for (int i = 0; i < marks.Length; i++) marks[i] = landmarks[i] ? landmarks[i].GetComponentsInChildren<Renderer>(true) : Array.Empty<Renderer>();
    }

    /// Takes one copy out of the picture, for things that a car knocked over (Breakables).
    public void Hide(int copy, bool on)
    {
        if (gone == null || gone.Length != data.copies.Length) gone = new bool[data.copies.Length];
        gone[copy] = on;
    }
    public bool Hidden(int copy) => gone != null && copy < gone.Length && gone[copy];
    bool[] gone;

    static float Distance(Vector2 min, Vector2 max, Vector3 p)
    {
        float dx = Mathf.Max(0f, Mathf.Max(min.x - p.x, p.x - max.x)), dz = Mathf.Max(0f, Mathf.Max(min.y - p.z, p.z - max.y));
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// One chunk of traffic lights per frame is switched on or off.
    void Update()
    {
        if (!Application.isPlaying || !data || !Game.Focus) return;
        int n = Mathf.Min(lights.Length, data.chunks.Length);
        for (int i = 0; i < n; i++)
        {
            lightCursor = (lightCursor + 1) % n;
            var g = lights[lightCursor];
            if (!g) continue;
            var c = data.chunks[lightCursor];
            float d = Distance(c.min, c.max, Game.Focus.position);
            bool on = g.activeSelf ? d < 165f : d < 145f;
            if (on != g.activeSelf) { g.SetActive(on); return; }
        }
    }

    bool Visible(in Bounds b)
    {
        Vector3 c = b.center, e = b.extents;
        for (int p = 0; p < 6; p++)
        {
            Vector4 q = cull[p];
            if (q.x * c.x + q.y * c.y + q.z * c.z + q.w + Mathf.Abs(q.x) * e.x + Mathf.Abs(q.y) * e.y + Mathf.Abs(q.z) * e.z < 0f) return false;
        }
        return true;
    }

    static readonly Matrix4x4 Here = Matrix4x4.identity;

    void Mesh_(Camera cam, Mesh mesh, int subMesh, Material mat, in Bounds bounds, bool shadow, ref int counter)
    {
        if (!mesh || !mat) return;
        var rp = new RenderParams(mat)
        {
            camera = cam, layer = 0, receiveShadows = true, shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off,
            worldBounds = bounds, lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off, renderingLayerMask = 1u
        };
        Graphics.RenderMesh(rp, mesh, subMesh, Here);
        counter++; Triangles += (int)(mesh.GetIndexCount(subMesh) / 3);
    }

    /// Switches a square between two distances with some slack, so it never flickers when the camera stands on the line.
    static bool Beyond(bool[] was, int i, float d, float limit, float slack) => was[i] = d > (was[i] ? limit - slack : limit);

    void Draw(ScriptableRenderContext context, Camera cam)
    {
        if (!data || batches == null || cam.cameraType == CameraType.Preview || (cam.cullingMask & 1) == 0) return;       // not for menu cameras
#if UNITY_EDITOR
        watch.Restart();
#endif
        var q = Quality.Now;
        Vector3 eye = cam.transform.position;
        Instances = Batches = Grounds = Houses = Triangles = PhoneExtra = 0;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        for (int i = 0; i < 6; i++) cull[i] = new Vector4(planes[i].normal.x, planes[i].normal.y, planes[i].normal.z, planes[i].distance);
        float zoom = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) / 0.5543f;           // 1 at 58 degrees
        float bias = q.lodBias / Mathf.Max(0.2f, zoom), shadow = q.shadowDistance;
        int seen = UseSeen && !cam.orthographic && cam.cameraType != CameraType.SceneView ? data.SeenAt(eye) : -1;
        float nearEnd = q.detailDistance, farFrom = nearEnd + 90f, veryFarFrom = Mathf.Max(q.drawDistance, farFrom + 150f);
        Shader.SetGlobalFloat(PaintEnd, farFrom + 10f);
        Marks(seen);

        for (int r = 0; r < data.regions.Length; r++)
        {
            var re = data.regions[r];
            float dr = Distance(re.min, re.max, eye);
            bool big = Beyond(veryFar, r, dr, veryFarFrom, 25f);
            if (dr > shadow + 40f && !Visible(re.bounds)) continue;
            if (big)
            {
                if (data.SeesAny(seen, re.chunks, 0) || data.SeesAny(seen, re.chunks, 1))
                    foreach (var p in re.parts) Mesh_(cam, p.mesh, p.subMesh, p.material, re.bounds, false, ref Houses);
                continue;
            }
            foreach (int s in re.sectors) Sector_(cam, s, eye, seen, bias, shadow, nearEnd, farFrom);
        }
        for (int i = 0; i < batches.Length; i++) for (int l = 0; l < batches[i].Length; l++) if (batches[i][l].n > 0) Flush(cam, i, l, eye);
#if UNITY_EDITOR
        Milliseconds = (float)watch.Elapsed.TotalMilliseconds;
#endif
    }

    void Sector_(Camera cam, int index, Vector3 eye, int seen, float bias, float shadow, float nearEnd, float farFrom)
    {
        var se = data.sectors[index];
        float ds = Distance(se.min, se.max, eye);
        bool whole = Beyond(far, index, ds, farFrom, 15f);
        if (ds > shadow + 40f && !Visible(se.bounds)) return;
        if (whole)
        {
            if (data.SeesAny(seen, se.chunks, 0)) Mesh_(cam, se.ground, 4, data.groundMaterial, se.bounds, false, ref Grounds);
            if (!data.SeesAny(seen, se.chunks, 1)) return;
            foreach (var p in se.houses) Mesh_(cam, p.mesh, 4, p.material, se.bounds, false, ref Houses);
            foreach (var p in se.trees) Mesh_(cam, p.mesh, p.subMesh, p.material, se.bounds, false, ref Houses);
            return;
        }
        foreach (int c in se.chunks)
        {
            var ch = data.chunks[c];
            float d = Distance(ch.min, ch.max, eye);
            bool simple = !(near[c] = d < (near[c] ? nearEnd + 10f : nearEnd));
            bool inside = Visible(ch.bounds);
            if (!inside && d > shadow + 40f) continue;
            if (inside && ch.ground && (d < 70f || data.Sees(seen, c * 2))) Mesh_(cam, se.ground, ch.slot, data.groundMaterial, ch.bounds, ch.groundShadow && d < shadow, ref Grounds);
            if (d >= 70f && !data.Sees(seen, c * 2 + 1)) continue;
            if (simple && inside) for (int k = 0; k < se.houses.Length; k++) if ((ch.houses >> k & 1) != 0) Mesh_(cam, se.houses[k].mesh, ch.slot, se.houses[k].material, ch.bounds, false, ref Houses);
            Copies(cam, ch.first, simple ? ch.tall : ch.count, eye, bias, shadow);
        }
    }

    /// Sorts copies into batches by model and detail level.
    void Copies(Camera cam, int first, int count, Vector3 eye, float bias, float shadow)
    {
        for (int i = first; i < first + count; i++)
        {
            if (gone != null && gone[i]) continue;
            Vector4 s = spheres[i];
            int mi = data.copies[i].model;
            var m = data.models[mi];
            float dx = s.x - eye.x, dy = s.y - eye.y, dz = s.z - eye.z, d = Mathf.Sqrt(dx * dx + dy * dy + dz * dz);
            if (m.end > 0f && d > m.end * bias + s.w) continue;
            bool close = m.shadow && d < shadow + s.w;
            float slack = close ? s.w + shadowMargin : s.w;
            bool inside = true;
            for (int p = 0; p < 4; p++)
                if (cull[p].x * s.x + cull[p].y * s.y + cull[p].z * s.z + cull[p].w < -slack) { inside = false; break; }
            if (!inside) continue;
            float gap = Mathf.Max(0f, d - s.w * (m.leaves ? 0.3f : 0.8f)), sc = bias * data.copies[i].scale;
            int l = 0;
            while (l < m.levels.Length - 1 && gap > m.levels[l].until * sc) l++;
            ref var b = ref batches[mi][l];
            b.m[b.n++] = matrices[i]; b.close |= close;
            if (b.n == b.m.Length) Flush(cam, mi, l, eye);
        }
    }

    void Flush(Camera cam, int model, int level, Vector3 eye)
    {
        ref var b = ref batches[model][level];
        var m = data.models[model]; var parts = m.levels[level].parts;
        for (int k = 0; k < parts.Length; k++)
        {
            var p = parts[k];
            if (!p.mesh || !p.material) continue;
            var rp = new RenderParams(p.material)
            {
                camera = cam, layer = 0, receiveShadows = true, shadowCastingMode = b.close ? ShadowCastingMode.On : ShadowCastingMode.Off,
                worldBounds = new Bounds(eye, new Vector3(1400f, 1400f, 1400f)), lightProbeUsage = LightProbeUsage.Off, reflectionProbeUsage = ReflectionProbeUsage.Off, renderingLayerMask = 1u
            };
            Graphics.RenderMeshInstanced(rp, p.mesh, p.subMesh, b.m, b.n);
            Batches++; PhoneExtra += (b.n - 1) / 125 * (b.close ? 2 : 1); Triangles += b.n * (int)(p.mesh.GetIndexCount(p.subMesh) / 3);
        }
        Instances += b.n;
        b.n = 0; b.close = false;
    }

    /// Landmarks that this street corner cannot see are not sent to the graphics card.
    void Marks(int seen)
    {
        for (int i = 0; i < marks.Length; i++)
        {
            bool hide = !data.Sees(seen, data.chunks.Length * 2 + i);
            if (hide == hidden[i]) continue;
            hidden[i] = hide;
            foreach (var r in marks[i]) if (r) r.forceRenderingOff = hide;
        }
    }
}
