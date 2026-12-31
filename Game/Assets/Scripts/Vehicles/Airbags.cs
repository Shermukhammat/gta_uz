using System.Collections.Generic;
using UnityEngine;

/// Airbags of all cars: they shoot out in a crash, stay hard for a moment, sink in and hang there until the car is repaired.
/// The cushions are small nets of points made here and dressed in the cloth of the cabin texture; they only move for the first
/// two seconds. When they open: CrashHarm. How many a car has: CarSpec.airbags.
public class Airbags : MonoBehaviour
{
    public const float Out = 0.045f, Hard = 0.34f, Limp = 1.25f;       // s: shooting out, hard, sinking in
    const int Around = 32, Rings = 14, Most = 14;
    const float Far = 15f;                                              // m from the camera: further away nobody sees them behind the glass
    static readonly Vector2 Cloth = new Vector2((30 * 24 + 12) / 1024f, 12f / 1024f);        // light cloth in the palette of the cabin texture

    class Bag
    {
        public GameObject go; public Transform t; public Mesh mesh; public MeshRenderer skin;
        public CarController car; public Bags kind; public Vector3 size; public float age; public bool still;
    }

    static Airbags instance;
    static readonly List<Bag> open = new List<Bag>(Most), spare = new List<Bag>(Most);
    static readonly Vector3[] points = new Vector3[Around * (Rings - 1) + 2];
    static int[] net;
    static Transform eye; float nextLook;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { instance = null; open.Clear(); spare.Clear(); eye = null; }

    /// Those that hang out of this car, open or empty.
    public static Bags Of(CarController car) { Bags b = Bags.None; foreach (var x in open) if (x.car == car) b |= x.kind; return b; }
    public static int Count => open.Count;

    // ------------------------------------------------------------------ in and out
    /// empty = they hang there already (a saved car).
    public static void Open(CarController car, Bags which, bool empty = false)
    {
        if (!car || !car.Rig || which == Bags.None) return;
        for (int i = 0; i < 4; i++)
        {
            var kind = (Bags)(1 << i);
            if ((which & kind) == 0 || (Of(car) & kind) != 0 || !Place(car.Rig, kind, out var parent, out var at, out var turn, out var size)) continue;
            var b = Take();
            b.car = car; b.kind = kind; b.size = size; b.age = empty ? 99f : 0f; b.still = false;
            b.skin.sharedMaterial = car.Rig.cabinColours;
            b.t.SetParent(parent, false); b.t.localPosition = at; b.t.localRotation = turn; b.t.localScale = Vector3.one;
            b.skin.enabled = true; b.go.SetActive(true);
            open.Add(b);
            Shape(b);
            if (empty) continue;
            Vector3 from = b.t.TransformPoint(new Vector3(0f, 0f, -size.z));
            CrashEffects.Powder(from, car.Simulated ? car.Body.linearVelocity : Vector3.zero, kind >= Bags.CurtainL ? 5 : 8);
        }
        if (!empty) Sfx.Play("airbag", car.transform.TransformPoint(car.Rig.driverEye), 0.95f);
        if (!Application.isPlaying) return;
        if (!instance) instance = new GameObject("Airbags").AddComponent<Airbags>();
        instance.enabled = true;
    }

    /// Repaired, burnt or gone.
    public static void Fold(CarController car)
    {
        for (int i = open.Count - 1; i >= 0; i--) if (open[i].car == car || !open[i].t) Drop(i);
    }

    static void Drop(int i)
    {
        var b = open[i]; open.RemoveAt(i);
        if (!b.t) return;                                                 // went away together with its car
        if (!Application.isPlaying) { DestroyImmediate(b.mesh); DestroyImmediate(b.go); return; }        // tests and pictures leave nothing in the scene
        b.car = null; b.go.SetActive(false); b.t.SetParent(instance ? instance.transform : null, false);
        spare.Add(b);
    }

    static Bag Take()
    {
        for (int i = spare.Count - 1; i >= 0; i--) { var s = spare[i]; spare.RemoveAt(i); if (s.t) return s; }
        if (open.Count >= Most) { Drop(0); if (spare.Count > 0) { var s = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1); return s; } }
        var b = new Bag { go = new GameObject("Airbag") { layer = Layers.Car }, mesh = new Mesh { name = "Airbag" } };
        b.t = b.go.transform; b.mesh.MarkDynamic();
        b.go.AddComponent<MeshFilter>().sharedMesh = b.mesh;
        b.skin = b.go.AddComponent<MeshRenderer>();
        b.skin.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        int n = points.Length;
        var uv = new Vector2[n]; var dye = new Color32[n];
        for (int i = 0; i < n; i++)
        {
            int ring = i == 0 ? 0 : (i - 1) / Around + 1;
            float shade = Mathf.Lerp(185f, 90f, ring / (float)Rings) * (ring == Rings / 2 ? 0.62f : ring == 3 ? 0.80f : 1f);          // the seams: around the rim and where the straps are sewn on
            if (ring > 1 && ring < Rings / 2) shade *= (i - 1) % 4 == 1 ? 0.80f : (i - 1) % 4 == 3 ? 1f : 0.93f;                       // the folds of the empty cloth, which a full one still shows
            uv[i] = Cloth; dye[i] = new Color32((byte)shade, 0, 168, 248);                                                             // A: part 15 is never hidden (UZCarDent.hlsl), B: no lamp
        }
        b.mesh.vertices = points; b.mesh.uv = uv; b.mesh.colors32 = dye; b.mesh.triangles = Net();
        return b;
    }

    /// Rings of points from the middle of the front over the rim to the middle of the back.
    static int[] Net()
    {
        if (net != null) return net;
        var t = new List<int>(Around * (Rings - 1) * 6); int last = points.Length - 1;
        int P(int ring, int i) => 1 + (ring - 1) * Around + i % Around;
        for (int i = 0; i < Around; i++)
        {
            t.Add(0); t.Add(P(1, i + 1)); t.Add(P(1, i));
            for (int r = 1; r < Rings - 1; r++) { t.Add(P(r, i)); t.Add(P(r, i + 1)); t.Add(P(r + 1, i)); t.Add(P(r, i + 1)); t.Add(P(r + 1, i + 1)); t.Add(P(r + 1, i)); }
            t.Add(last); t.Add(P(Rings - 1, i)); t.Add(P(Rings - 1, i + 1));
        }
        return net = t.ToArray();
    }

    // ------------------------------------------------------------------ where they sit
    /// In the space of the parent. -Z of a bag points at the person it protects, Y is up.
    static bool Place(CarRig rig, Bags kind, out Transform parent, out Vector3 at, out Quaternion turn, out Vector3 size)
    {
        parent = rig.body ? rig.body : rig.transform; at = size = Vector3.zero; turn = Quaternion.identity;
        if (!rig.cabinColours) return false;
        var wheel = rig.steeringWheel;
        Vector3 hub = wheel ? rig.transform.InverseTransformPoint(wheel.position) : new Vector3(rig.driverEye.x, rig.driverEye.y - 0.33f, rig.driverEye.z + 0.5f);
        float room = Mathf.Clamp(hub.z - rig.driverEye.z - 0.22f, 0.18f, 0.32f);            // it ends a hand in front of the chest
        switch (kind)
        {
            case Bags.Driver:
                size = new Vector3(0.60f, 0.60f, room);
                if (wheel) { parent = wheel; at = new Vector3(0f, -Mathf.Clamp(0.24f - (rig.driverEye.y - hub.y), 0f, 0.05f), -0.03f); } else at = hub;        // a high wheel: a little lower, so one still sees over it
                return true;
            case Bags.Passenger:
                at = new Vector3(-hub.x, hub.y + 0.03f, hub.z + 0.12f); size = new Vector3(0.52f, 0.54f, room + 0.16f); turn = Quaternion.Euler(8f, 0f, 0f);
                return true;
            default:
                // Along the side windows, from the front pillar to the back seat.
                float side = kind == Bags.CurtainL ? -1f : 1f, from = rig.driverEye.z - 0.95f, to = hub.z - 0.12f, top = rig.driverEye.y + 0.12f, low = rig.driverEye.y - 0.26f, x = Mathf.Abs(rig.driverEye.x) + 0.24f;
                foreach (var p in rig.pieces)
                {
                    if (p.part != CarPart.WindDR) continue;
                    top = p.center.y + p.size.y * 0.5f; low = top - Mathf.Min(0.42f, p.size.y); x = Mathf.Abs(p.center.x) - p.size.x * 0.5f - 0.015f; to = Mathf.Min(to, p.center.z + p.size.z * 0.5f - 0.1f);
                }
                at = new Vector3(side * x, (top + low) * 0.5f, (from + to) * 0.5f);
                size = new Vector3(to - from, top - low, Mathf.Clamp(x - Mathf.Abs(rig.driverEye.x) - 0.13f, 0.05f, 0.11f));           // it ends a hand beside the head
                turn = Quaternion.LookRotation(new Vector3(side, 0f, 0f), Vector3.up);
                return true;
        }
    }

    // ------------------------------------------------------------------ the shape
    /// a = angle around the middle, s = 0 middle of the front .. 1 where it is fastened, air = how far it is out, limp = how far it has sunk in.
    public static Vector3 Point(Bags kind, Vector3 size, float a, float s, float air, float limp)
    {
        float th = s * Mathf.PI, round = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(th)), 0.72f), front = Mathf.Pow(Mathf.Clamp01((1f + Mathf.Cos(th)) * 0.5f), 0.8f);
        float x = round * Mathf.Cos(a), y = round * Mathf.Sin(a), wide = Mathf.Lerp(0.2f, 1f, air);
        bool curtain = kind >= Bags.CurtainL;
        if (curtain) { x = Mathf.Sign(x) * Mathf.Pow(Mathf.Abs(x), 0.55f); y = Mathf.Sign(y) * Mathf.Pow(Mathf.Abs(y), 0.75f); }      // long and square
        float seam = round * round * round, pucker = 0.010f * seam * Mathf.Sin(a * 8f) + (curtain ? 0.016f * Mathf.Cos(x * size.x * 17f) * front : 0.022f * Mathf.Exp(-(s - 0.21f) * (s - 0.21f) * 260f));      // the straps inside pull a ring in
        Vector3 full = curtain
            ? new Vector3(x * size.x * 0.5f, size.y * (0.5f - (0.5f - y * 0.5f) * wide), -front * size.z * Mathf.Lerp(0.2f, 1f, air) + pucker)
            : new Vector3(x * size.x * 0.5f * wide, y * size.y * 0.5f * wide, -front * size.z * Mathf.Lerp(0.12f, 1f, Mathf.Sqrt(air)) + pucker);
        if (limp <= 0f) return full;
        // Empty it is a cloth that hangs from where it is fastened, gathered there: the folds run outwards and it is wider at the bottom.
        float w = x * size.x * 0.5f, low = (1f - y) * 0.5f;
        float fold = curtain ? 0.020f * Mathf.Sin(w * 34f + 0.7f) + 0.013f * Mathf.Sin(y * 7f + w * 19f) : 0.026f * Mathf.Sin(a * 8f + 0.9f * Mathf.Sin(a * 3f + 0.6f) + 0.35f * Mathf.Sin(s * 9f)) * (0.75f + 0.25f * Mathf.Sin(a * 3f + 1f)) * round + 0.016f * Mathf.Sin(y * 5.5f + w * 9f);
        Vector3 cloth = curtain
            ? new Vector3(w * 0.98f, size.y * (0.5f - (0.5f - y * 0.5f) * 0.42f) - 0.02f, -0.012f - front * 0.022f + fold * 0.6f)
            : new Vector3(w * Mathf.Lerp(0.50f, 0.86f, low) + 0.02f * low * Mathf.Sin(y * 4f), -size.y * 0.30f + y * size.y * 0.33f, -0.012f - 0.05f * low * low - front * 0.018f + fold);
        float k = limp * limp * (3f - 2f * limp);
        return Vector3.Lerp(full, cloth, k);
    }

    static void Shape(Bag b)
    {
        float air = Mathf.Clamp01(b.age / Out), limp = Mathf.Clamp01((b.age - Hard) / Limp);
        if (b.age < Hard) air *= 1f + 0.07f * Mathf.Exp(-b.age * 16f) * Mathf.Sin(b.age * 55f);       // it trembles when it is full
        points[0] = Point(b.kind, b.size, 0f, 0f, air, limp); points[points.Length - 1] = Point(b.kind, b.size, 0f, 1f, air, limp);
        for (int r = 1, n = 1; r < Rings; r++)
            for (int i = 0; i < Around; i++) points[n++] = Point(b.kind, b.size, i * 2f * Mathf.PI / Around, r / (float)Rings, air, limp);
        b.mesh.vertices = points; b.mesh.RecalculateNormals(); b.mesh.RecalculateBounds();
        b.still = b.age > Hard + Limp;
    }

    /// Tests and pictures call it themselves.
    public static void Step(float dt)
    {
        for (int i = open.Count - 1; i >= 0; i--)
        {
            var b = open[i];
            if (!b.t || !b.car) { Drop(i); continue; }
            if (b.still) continue;
            b.age += dt; Shape(b);
        }
    }

    void Update()
    {
        if (open.Count == 0) { enabled = false; return; }
        Step(Time.deltaTime);
        if (Time.unscaledTime < nextLook) return;
        nextLook = Time.unscaledTime + 0.2f;
        if (!eye) { var c = Camera.main; if (!c) return; eye = c.transform; }
        foreach (var b in open) if (b.t) b.skin.enabled = (b.t.position - eye.position).sqrMagnitude < Far * Far;
    }
}
