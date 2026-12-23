using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// Soft dark patch under the car, darker at the four tyres, so the car sits on the ground instead of floating.
/// One small mesh per car model and one material for all cars. It lies flat on the road, does not lean with the body,
/// and fades when the car is in the air. Added by CarController.
public class CarContactShadow : MonoBehaviour
{
    public float fadeHeight = 1.1f;                      // gone this high above the ground
    public float farAway = 110f;                         // not drawn further than this from the player

    static readonly Dictionary<CarSpec, Mesh> meshes = new Dictionary<CarSpec, Mesh>();
    static readonly int StrengthId = Shader.PropertyToID("_Strength");
    static MaterialPropertyBlock block;

    CarController car;
    Transform patch;
    MeshRenderer view;
    bool faded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => meshes.Clear();

    void Start()
    {
        car = GetComponent<CarController>();
        var assets = CarEffectAssets.Get();
        if (!car || !assets) { enabled = false; return; }
        car.Init();
        var go = new GameObject("ContactShadow");
        patch = go.transform;
        go.AddComponent<MeshFilter>().sharedMesh = MeshOf(car);
        view = go.AddComponent<MeshRenderer>();
        view.sharedMaterial = assets.shadow;
        view.shadowCastingMode = ShadowCastingMode.Off; view.receiveShadows = false;
        view.lightProbeUsage = LightProbeUsage.Off; view.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    /// One wide patch for the body and one small dark patch for each tyre, in metres.
    static Mesh MeshOf(CarController car)
    {
        var s = car.spec;
        if (meshes.TryGetValue(s, out var m) && m) return m;
        var rig = car.Rig;
        // Size of the visible car when the rig knows it, else from the spec.
        Vector3 size = rig.bounds.size.x > 0.5f ? rig.bounds.size : s.size;
        float middle = rig.bounds.size.x > 0.5f ? rig.bounds.center.z : 0f;
        var pos = new List<Vector3>(); var uv = new List<Vector2>(); var col = new List<Color32>(); var tri = new List<int>();
        void Quad(float x, float z, float w, float l, float u0, byte dark)
        {
            int b = pos.Count;
            for (int i = 0; i < 4; i++)
            {
                float a = i % 2 == 0 ? 0f : 1f, c = i < 2 ? 0f : 1f;
                pos.Add(new Vector3(x + (a - 0.5f) * w, 0f, z + (c - 0.5f) * l));
                uv.Add(new Vector2(u0 + a * 0.5f, c)); col.Add(new Color32(0, 0, 0, dark));
            }
            tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
        }
        Quad(0f, middle, size.x * 1.34f, size.z * 1.16f, 0f, 178);
        for (int i = 0; i < 4; i++)
        {
            Vector3 w = rig.WheelRest(i);
            Quad(w.x, w.z, s.tyreWidth * 2.7f, rig.wheelRadius * 2.5f, 0.5f, 205);
        }
        m = new Mesh { name = "ContactShadow " + s.id };
        m.SetVertices(pos); m.SetUVs(0, uv); m.SetColors(col); m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        meshes[s] = m;
        return m;
    }

    void LateUpdate()
    {
        if (!patch) return;
        Transform t = transform;
        Vector3 at = t.position;
        if (Game.Focus && (Game.Focus.position - at).sqrMagnitude > farAway * farAway) { view.enabled = false; return; }

        Vector3 up = t.up, ground = at;
        if (car.Simulated)
        {
            Vector3 sum = Vector3.zero, normal = Vector3.zero; int n = 0;
            for (int i = 0; i < 4; i++) { var w = car.GetWheel(i); if (w.grounded) { sum += w.point; normal += w.normal; n++; } }
            if (n >= 2) { ground = sum / n; up = normal.normalized; }
            else if (Physics.Raycast(at + Vector3.up * 0.5f, Vector3.down, out var hit, 6f, Layers.WheelMask, QueryTriggerInteraction.Ignore)) { ground = hit.point; up = hit.normal; }
            else { view.enabled = false; return; }
        }
        float height = Vector3.Dot(at - ground, up);
        float strength = Mathf.Clamp01(1f - (height - 0.04f) / fadeHeight);
        view.enabled = strength > 0.02f;
        if (!view.enabled) return;

        Vector3 ahead = Vector3.ProjectOnPlane(t.forward, up);
        if (ahead.sqrMagnitude < 0.01f) ahead = Vector3.ProjectOnPlane(t.up, up);
        patch.SetPositionAndRotation(at - up * (height - 0.014f), Quaternion.LookRotation(ahead, up));

        // The property block is only used in the air: on the ground all shadows share one batch.
        if (strength < 0.995f)
        {
            if (block == null) block = new MaterialPropertyBlock();
            block.SetFloat(StrengthId, strength);
            view.SetPropertyBlock(block); faded = true;
        }
        else if (faded) { view.SetPropertyBlock(null); faded = false; }
    }

    void OnEnable() { if (view) view.enabled = true; }
    void OnDisable() { if (view) view.enabled = false; }
    void OnDestroy() { if (patch) Destroy(patch.gameObject); }
}
