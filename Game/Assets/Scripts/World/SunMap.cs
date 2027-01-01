using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

/// The houses and trees around the player drawn as the sun (at night the moon) sees them: shadows of the whole neighbourhood that turn and grow
/// with the hour. Close to the camera Unity draws sharper ones, this map takes over where they end (UZLight.hlsl). It is drawn again only when
/// the sun or the player has moved on, houses in one frame and trees in the next: about 20 000 simple triangles.
public class SunMap : MonoBehaviour
{
    public CityWorld world;
    public Material solid;                  // UZ/SunMap
    [Tooltip("Everything big that CityWorld does not draw: famous buildings, hangar, airport, gas stations")]
    public Mesh others;

    public const float Half = 512f, Tall = 60f, Depth = 900f;           // metres from the middle of the map to its edge; of the houses; towards the sun
    const int HouseDots = 2048, TreeDots = 1024;
    const float Level = 8f, Walk = 40f;                                 // height of the middle; how far he may go until the map follows

    static readonly int MapId = Shader.PropertyToID("_UzSunMap"), TreeId = Shader.PropertyToID("_UzTreeMap"), ReadId = Shader.PropertyToID("_UzSunVP"), InfoId = Shader.PropertyToID("_UzSunInfo"),
        DrawId = Shader.PropertyToID("_UzMapVP"), LeafId = Shader.PropertyToID("_BaseMap"), CutId = Shader.PropertyToID("_Cutoff");

    readonly RenderTexture[] houses = new RenderTexture[2], trees = new RenderTexture[2];
    readonly Dictionary<Material, Material> leaves = new Dictionary<Material, Material>();
    CommandBuffer cmd;
    Matrix4x4 draw, read;
    Vector3 right, up, middle; float high;
    Vector3 madeFor, madeAt;                // direction and place of the newest map
    float soonest;                          // time of the next one
    int shown = -1; bool halfDone;

    /// How often it was drawn, for tests and measuring.
    public int Drawn { get; private set; }
    public RenderTexture Houses => shown < 0 ? null : houses[shown];

    /// toLight = direction to the light; open = sun on the ground beyond the map; now = he was moved or the hour jumped.
    public void Follow(Vector3 toLight, Vector3 eye, float open, bool now)
    {
        if (!world || !world.data || !solid) return;
        Shader.SetGlobalVector(InfoId, new Vector4(shown >= 0 || now ? 1f : 0f, open, 0f, 0f));
        if (halfDone && !now) { Draw(trees[1 - shown & 1], true); Show(); return; }
        if (shown >= 0 && !now && !Due(toLight, eye)) return;
        if (!houses[0]) Make();
        Aim(toLight, eye);
        Draw(houses[1 - shown & 1], false); halfDone = true;
        if (shown >= 0 && !now) return;
        Draw(trees[1 - shown & 1], true); Show();
        Shader.SetGlobalVector(InfoId, new Vector4(1f, open, 0f, 0f));
    }

    /// The lower the sun, the faster its shadows run over the ground: a new map when those of a house would be half a metre off.
    bool Due(Vector3 toLight, Vector3 eye)
    {
        float dx = eye.x - madeAt.x, dz = eye.z - madeAt.z;
        if (dx * dx + dz * dz > Walk * Walk) return true;
        // At sunset they would run so fast that the map were never ready: ten times a second is enough. (The way between two such near directions
        // is measured along the chord, Vector3.Angle is too rough for a hundredth of a degree.)
        if (Time.unscaledTime < soonest) return false;
        float y = Mathf.Max(toLight.y, 0.05f);
        return (toLight - madeFor).magnitude * Mathf.Rad2Deg > y * y * 0.95f;
    }

    void Show()
    {
        shown = 1 - shown & 1; halfDone = false; Drawn++;
        Shader.SetGlobalTexture(MapId, houses[shown]); Shader.SetGlobalTexture(TreeId, trees[shown]); Shader.SetGlobalMatrix(ReadId, read);
    }

    void Make()
    {
        for (int i = 0; i < 2; i++) { houses[i] = Depths(HouseDots, "Sun map houses"); trees[i] = Depths(TreeDots, "Sun map trees"); }
        cmd = new CommandBuffer { name = "Sun map" };
    }

    /// The same kind of texture as Unity's own shadow maps, so that the graphics chip compares and smooths it.
    static RenderTexture Depths(int dots, string name)
    {
        var d = new RenderTextureDescriptor(dots, dots, GraphicsFormat.None, GraphicsFormatUtility.GetDepthStencilFormat(16, 0)) { shadowSamplingMode = ShadowSamplingMode.CompareDepths };
        var t = new RenderTexture(d) { name = name, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        t.Create();
        return t;
    }

    // ------------------------------------------------------------------ where it looks from

    /// View and projection of a map for this light around this place, and the way from the city to the dots of the map (0..1).
    public static void Fit(Vector3 toLight, Vector3 around, int dots, out Matrix4x4 view, out Matrix4x4 projection, out float high)
    {
        Vector3 f = -toLight.normalized, r = Vector3.Cross(Mathf.Abs(f.y) > 0.99f ? Vector3.forward : Vector3.up, f).normalized, u = Vector3.Cross(f, r);
        high = Half * Mathf.Abs(f.y) + Tall * Mathf.Sqrt(f.x * f.x + f.z * f.z);
        // whole dots: while only the player moves, the edges of the shadows stand still
        float w = 2f * Half / dots, h = 2f * high / dots;
        float x = Mathf.Round(Vector3.Dot(r, around) / w) * w, y = Mathf.Round(Vector3.Dot(u, around) / h) * h, z = Vector3.Dot(f, around);
        view = Matrix4x4.identity;
        view.SetRow(0, new Vector4(r.x, r.y, r.z, -x)); view.SetRow(1, new Vector4(u.x, u.y, u.z, -y)); view.SetRow(2, new Vector4(-f.x, -f.y, -f.z, z));       // a camera looks along -z
        projection = Matrix4x4.Ortho(-Half, Half, -high, high, -Depth, Depth);
    }

    /// From the city to the map: 0..1 over the picture, and the depth as this graphics system stores it.
    public static Matrix4x4 Read(Matrix4x4 view, Matrix4x4 projection, bool reversed)
    {
        if (reversed) projection.SetRow(2, -projection.GetRow(2));
        var half = Matrix4x4.identity;
        half.m00 = half.m11 = half.m22 = 0.5f; half.m03 = half.m13 = half.m23 = 0.5f;
        return half * (projection * view);
    }

    void Aim(Vector3 toLight, Vector3 eye)
    {
        soonest = Time.unscaledTime + 0.1f; madeFor = toLight; madeAt = eye; middle = new Vector3(eye.x, Level, eye.z);
        Fit(toLight, middle, HouseDots, out var view, out var projection, out high);
        right = view.GetRow(0); up = view.GetRow(1);
        draw = GL.GetGPUProjectionMatrix(projection, true) * view;
        read = Read(view, projection, SystemInfo.usesReversedZBuffer);
    }

    bool Inside(in Bounds b)
    {
        Vector3 c = b.center - middle, e = b.extents;
        return Mathf.Abs(Vector3.Dot(right, c)) < Half + Mathf.Abs(right.x) * e.x + Mathf.Abs(right.y) * e.y + Mathf.Abs(right.z) * e.z
            && Mathf.Abs(Vector3.Dot(up, c)) < high + Mathf.Abs(up.x) * e.x + Mathf.Abs(up.y) * e.y + Mathf.Abs(up.z) * e.z;
    }

    void Draw(RenderTexture to, bool green)
    {
        var before = RenderTexture.active;
        cmd.Clear();
        cmd.SetRenderTarget(to, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);
        cmd.ClearRenderTarget(true, false, Color.clear);
        cmd.SetGlobalMatrix(DrawId, draw);
        foreach (var s in world.data.sectors)
        {
            if (!Inside(s.bounds)) continue;
            if (!green) { foreach (var p in s.houses) if (p.mesh) cmd.DrawMesh(p.mesh, Matrix4x4.identity, solid, 4, 0); }
            else foreach (var p in s.trees) if (p.mesh && p.material) cmd.DrawMesh(p.mesh, Matrix4x4.identity, Leaf(p.material), p.subMesh, 1);
        }
        if (!green && others) for (int i = 0; i < others.subMeshCount; i++) cmd.DrawMesh(others, Matrix4x4.identity, solid, i, 0);
        Graphics.ExecuteCommandBuffer(cmd);
        RenderTexture.active = before;
    }

    Material Leaf(Material of)
    {
        if (leaves.TryGetValue(of, out var m) && m) return m;
        m = new Material(solid) { hideFlags = HideFlags.DontSave };
        m.SetTexture(LeafId, of.GetTexture(LeafId)); if (of.HasProperty(CutId)) m.SetFloat(CutId, of.GetFloat(CutId));
        return leaves[of] = m;
    }

    void OnDisable()
    {
        Shader.SetGlobalVector(InfoId, Vector4.zero); shown = -1; halfDone = false;
        for (int i = 0; i < 2; i++) { Away(ref houses[i]); Away(ref trees[i]); }
        foreach (var m in leaves.Values) if (m) Destroy(m);
        leaves.Clear(); cmd?.Release(); cmd = null;
    }

    static void Away(ref RenderTexture t) { if (t) { t.Release(); Destroy(t); } t = null; }
}
