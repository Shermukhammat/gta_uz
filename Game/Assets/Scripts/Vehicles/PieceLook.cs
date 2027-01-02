using UnityEngine;

/// What one loose part of a car looks like: paint, window and inner lining, each a renderer of its own. While the part hangs it sits
/// under the body of the car, when it falls the same object goes to the thing on the road, so nothing jumps. Pooled by CarDebris.
public class PieceLook
{
    public readonly GameObject go;
    public readonly Transform t;
    public CarPiece Of { get; private set; }

    readonly MeshFilter[] mesh = new MeshFilter[3];
    readonly MeshRenderer[] show = new MeshRenderer[3];                 // paint, window, lining
    CarRig rig;
    Mesh near, rough;                                                    // of a wheel
    bool far;

    static MaterialPropertyBlock mpb, paint;
    static readonly int GoneId = Shader.PropertyToID("_Gone"), LampsAId = Shader.PropertyToID("_LampsA"), LampsBId = Shader.PropertyToID("_LampsB");

    public PieceLook()
    {
        go = new GameObject("Loose part") { layer = Layers.Car, hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave };
        t = go.transform;
        for (int i = 0; i < 3; i++)
        {
            var g = i == 0 ? go : new GameObject(i == 1 ? "Glass" : "Lining") { layer = Layers.Car };
            if (i > 0) g.transform.SetParent(t, false);
            mesh[i] = g.AddComponent<MeshFilter>(); var r = show[i] = g.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.BlendProbes; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.BlendProbes;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        }
    }

    /// Puts on the shape of a part and the paint, dents and dirt of its car. missing = bits of CarPart that are no longer on it (its mirror, its window).
    public void Wear(CarPiece p, CarRig from, int missing)
    {
        Of = p; rig = from; far = false;
        mesh[0].sharedMesh = p.mesh; mesh[1].sharedMesh = p.glass; mesh[2].sharedMesh = p.lining;
        var paint = First(from.paintRenderers); var glass = First(from.glassRenderers); var cabin = First(from.cabinRenderers);
        Set(0, p.mesh && paint, paint ? CarRig.Variant(paint.sharedMaterial, 2) : null);
        Set(1, p.glass && glass, glass ? CarRig.Variant(glass.sharedMaterial, p.part == CarPart.Boot ? 2 : 0) : null);          // he looks at the window of an opened lid from below
        Set(2, p.lining && cabin, cabin ? cabin.sharedMaterial : null);
        Copy(missing);
    }

    /// Puts on a wheel: the mesh for near by, the one for farther away, and what the wheel of the car is painted with.
    public void WearWheel(CarPiece p, Renderer like, Mesh fromAfar)
    {
        Of = p; rig = null; far = false; near = p.mesh; rough = fromAfar;
        mesh[0].sharedMesh = p.mesh; mesh[1].sharedMesh = mesh[2].sharedMesh = null;
        Set(0, true, like.sharedMaterial); Set(1, false, null); Set(2, false, null);
        if (mpb == null) { mpb = new MaterialPropertyBlock(); paint = new MaterialPropertyBlock(); }
        like.GetPropertyBlock(mpb); show[0].SetPropertyBlock(mpb);
    }

    /// Metres from the eye.
    public void Away(float metres) { if (near && rough) { var m = metres < 14f ? near : rough; if (mesh[0].sharedMesh != m) mesh[0].sharedMesh = m; } }

    void Set(int i, bool on, Material m) { show[i].enabled = on; if (on) show[i].sharedMaterial = m; }

    static Renderer First(Renderer[] all) { if (all != null) foreach (var r in all) if (r) return r; return null; }

    /// Again the paint and the dents of the car, after they changed.
    public void Copy(int missing)
    {
        if (!rig) return;
        if (mpb == null) { mpb = new MaterialPropertyBlock(); paint = new MaterialPropertyBlock(); }
        for (int i = 0; i < 3; i++)
        {
            if (!show[i].enabled) continue;
            var from = First(i == 0 ? rig.paintRenderers : i == 1 ? rig.glassRenderers : rig.cabinRenderers);
            if (!from) continue;
            from.GetPropertyBlock(mpb);
            if (i == 0) from.GetPropertyBlock(paint); else if (i == 2) CarDamage.CopyDents(paint, mpb);          // the lining bends with the sheet it is on
            mpb.SetFloat(GoneId, missing);
            if (i == 0) { mpb.SetVector(LampsAId, Vector4.zero); mpb.SetVector(LampsBId, Vector4.zero); }
            show[i].SetPropertyBlock(mpb);
        }
    }

    /// The window of this part burst.
    public void NoGlass() => show[1].enabled = false;

    /// Something else is built in on its inner side.
    public void NoLining() => show[2].enabled = false;

    /// Too far away to be seen, or near again.
    public void Hide(bool on)
    {
        if (on == far) return;
        far = on;
        for (int i = 0; i < 3; i++) show[i].forceRenderingOff = on;
    }

    public void Shadow(bool on) => show[0].shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;

    internal void Rest() { rig = null; Of = null; near = rough = null; Hide(false); Shadow(false); for (int i = 0; i < 3; i++) mesh[i].sharedMesh = null; }
}
