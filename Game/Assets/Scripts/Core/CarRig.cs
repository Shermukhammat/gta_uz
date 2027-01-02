using System.Collections.Generic;
using UnityEngine;

[System.Flags]
public enum Lamps
{
    None = 0, Head = 1, High = 2, Tail = 4, Brake = 8, Reverse = 16,
    Left = 32, Right = 64,              // turn lights in the bright half of their blinking
    Day = 128,                          // daytime lights: the engine runs
    SignalL = 256, SignalR = 512        // this side is signalling, also in the dark half: a white strip that turns orange waits
}

/// The visible parts of a car prefab, filled in by the car importer. Used by physics, traffic, lights and
/// the player on foot. Prefab layout (car faces +Z, origin on the ground in the middle of the four wheels):
///   <root>  CarRig, CarController, Rigidbody
///     Body        everything that leans on the suspension: LOD0..3, glass, interior
///     Wheel_FL, Wheel_FR, Wheel_RL, Wheel_RR   pivot in the wheel centre, +X = right
///     Colliders   box or convex colliders, layer Car
///   Driver's door (front left) and steering wheel are own transforms inside Body, see the fields below.
public class CarRig : MonoBehaviour
{
    public Transform body;
    public Transform[] wheels = new Transform[4];   // FL FR RL RR
    public Renderer[] paintRenderers;               // use the paint shader (_PaintColor)
    public Renderer[] lampRenderers;                // use the paint shader lamp properties
    public Renderer[] cabinRenderers = new Renderer[0];   // the inside: dials and screens glow with the ignition
    public Renderer[] glassRenderers = new Renderer[0];   // see-through windows of the near model: the body's, then the driver's
    public CarPiece[] pieces = new CarPiece[0];           // what can come off in a crash (CarPieces)
    public Material cabinColours;                   // the picture that the insides of all cars share: airbags and bare brake discs take their colours from it
    public bool cabinPaint;                         // the inside was made by Blender/cars/cabin: its white cell takes the colour of the car
    public CabinGauges gauges;                      // moving needles, only while somebody looks through the driver's eyes, may be null
    public LODGroup lod;
    public Bounds bounds;                           // whole car, local space
    public float wheelRadius = 0.288f;
    public Vector3 driverSeat = new Vector3(-0.36f, 0.45f, 0.1f);   // hip point, local
    public Vector3 driverDoor = new Vector3(-1.35f, 0f, 0.25f);     // where a person stands to get in, local
    public Vector3 backSeat;                        // hip point behind the driver, only in cars whose left rear door opens (the police's), else zero
    public Vector3 driverEye = new Vector3(-0.36f, 1.12f, 0.02f);   // camera of the first person view, local
    /// It belongs in front of the face of whoever sits there: a few centimetres beside or behind it, and the picture looks out of an empty collar.
    public static Vector3 EyeFor(Vector3 seat, Vector3 eye) => new Vector3(seat.x, Mathf.Clamp(eye.y, seat.y + 0.61f, seat.y + 0.67f), Mathf.Clamp(eye.z, seat.z, seat.z + 0.12f));
    public Transform door;                          // driver's door with glass and mirror, pivot on the hinge, null = does not open
    public float doorAngle = 62f;                   // degrees when fully open, turns around its local up axis
    public Transform steeringWheel;                 // turns around its local forward axis (the column), may be null
    public Vector3[] headLamps, tailLamps;          // local, for light cones and glow
    public Vector3[] turnLamps = new Vector3[0];    // front left, front right, rear left, rear right
    public Vector3 exhaust;
    /// Where petrol, the charger and gas go in, and which way the body looks there. On the left side of the car, the gas valve under the bonnet. Zero = there is none.
    public Vector3 fill, fillOut, plug, plugOut, valve;

    static readonly int PaintId = Shader.PropertyToID("_PaintColor");
    static readonly int LampsAId = Shader.PropertyToID("_LampsA");   // head, high, tail, brake
    static readonly int LampsBId = Shader.PropertyToID("_LampsB");   // reverse, left, right, daytime
    static readonly int GlowId = Shader.PropertyToID("_Glow"), CullId = Shader.PropertyToID("_Cull"), BackId = Shader.PropertyToID("_Back");
    MaterialPropertyBlock mpb;
    Color paint = Color.white;
    Lamps lamps;
    float dash = 1f;
    bool inside, torn;
    /// The same material with other backs of the panels: 0 as built, 1 the driver's view, 2 parts are missing.
    static readonly Dictionary<Material, Material[]> variants = new Dictionary<Material, Material[]>();
    Vector3[] wheelRest;
    Quaternion doorRest, steerRest;

    public Color Paint => paint;
    /// Somebody looks out of it: the backs of the panels are drawn and the needles move.
    public bool SeenFromInside => inside;
    public Lamps LampState => lamps;
    /// Broken lamps: front left, front right, rear left, rear right (0 or 1). Set by CarDamage.
    public Vector4 Broken { get; set; }
    /// Does the lamp at this place still shine when it is on?
    public bool Works(Vector3 lamp) => Broken[LampRules.Corner(lamp)] < 0.5f;

    void Awake() => CacheRest();

    void CacheRest()
    {
        if (wheelRest != null) return;
        wheelRest = new Vector3[wheels.Length];
        for (int i = 0; i < wheels.Length; i++) if (wheels[i]) wheelRest[i] = wheels[i].localPosition;
        if (door) doorRest = door.localRotation;
        if (steeringWheel) steerRest = steeringWheel.localRotation;
    }

    /// Wheel position as modelled (car standing still on flat ground), local space.
    public Vector3 WheelRest(int i) { CacheRest(); return wheelRest[i]; }

    /// up = metres above the rest position, steer in degrees (+ right), spin in degrees (+ forward).
    public void PoseWheel(int i, float up, float steer, float spin)
    {
        CacheRest();
        var w = wheels[i];
        if (!w) return;
        w.localPosition = wheelRest[i] + new Vector3(0f, up, 0f);
        w.localRotation = Quaternion.Euler(0f, steer, 0f) * Quaternion.Euler(spin, 0f, 0f);
    }

    /// 0 = closed, 1 = open.
    public float DoorOpen { get; private set; }
    public void SetDoor(float open)
    {
        CacheRest();
        DoorOpen = Mathf.Clamp01(open);
        if (door) door.localRotation = doorRest * Quaternion.Euler(0f, doorAngle * DoorOpen, 0f);
    }

    /// Steering wheel in degrees, + = right.
    public void TurnSteeringWheel(float degrees)
    {
        CacheRest();
        if (steeringWheel) steeringWheel.localRotation = steerRest * Quaternion.Euler(0f, 0f, -degrees);
    }

    public void SetPaint(Color c) { paint = c; Push(); }

    public void SetLamps(Lamps on)
    {
        if (on == lamps) return;
        lamps = on;
        Push();
    }

    /// Light of the dials and screens: 0 = ignition off, 1 = on.
    public void SetDash(float light)
    {
        if (Mathf.Approximately(light, dash)) return;
        dash = light;
        PushCabin();
    }

    /// The driver's view. The models have no inner side of the body panels: here their backs are drawn dark, so that no sky
    /// shines through a gap, and the needles of the instruments move.
    public void SetInside(bool on)
    {
        if (on == inside) return;
        inside = on;
        if (gauges) gauges.gameObject.SetActive(on);
        Wear();
    }

    /// Parts are missing: one can look into the car, so the inner side of the panels is drawn as metal. The far models have so few
    /// triangles that the edge of a missing part gets ragged, so the better ones stay twice as long.
    public void SetTorn(bool on)
    {
        if (on == torn) return;
        torn = on;
        if (lod) lod.size *= on ? 2f : 0.5f;
        Wear();
    }

    void Wear()
    {
        if (paintRenderers == null) return;
        foreach (var r in paintRenderers) if (r) r.sharedMaterial = Variant(r.sharedMaterial, inside ? 1 : torn ? 2 : 0);
    }

    /// A render state cannot be set for one car, so every look of the backs needs its own copy of the material, made once.
    public static Material Variant(Material m, int kind)
    {
        if (!m) return m;
        if (!variants.TryGetValue(m, out var set) || !set[0])
        {
            if (kind == 0 || !m.HasProperty(CullId)) return m;
            set = new[] { m, null, null };
            variants[m] = set;
        }
        if (!set[kind])
        {
            var copy = new Material(set[0]) { name = set[0].name + (kind == 1 ? " inside" : " torn"), hideFlags = HideFlags.DontSave };
            copy.SetFloat(CullId, 0f);
            if (copy.HasProperty(BackId)) copy.SetFloat(BackId, kind == 2 ? 1f : 0f);
            set[kind] = copy; variants[copy] = set;
        }
        return set[kind];
    }

    float On(Lamps l) => (lamps & l) != 0 ? 1f : 0f;

    void Push()
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        Apply(paintRenderers);
        Apply(lampRenderers);
        PushCabin();
    }

    void PushCabin()
    {
        if (cabinRenderers == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        foreach (var r in cabinRenderers)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb);
            if (cabinPaint) mpb.SetColor(PaintId, paint);
            mpb.SetFloat(GlowId, dash * 1.2f);
            r.SetPropertyBlock(mpb);
        }
    }

    void Apply(Renderer[] rs)
    {
        if (rs == null) return;
        foreach (var r in rs)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(PaintId, paint);
            mpb.SetVector(LampsAId, new Vector4(On(Lamps.Head), On(Lamps.High), On(Lamps.Tail), On(Lamps.Brake)));
            mpb.SetVector(LampsBId, new Vector4(On(Lamps.Reverse), Mathf.Max(On(Lamps.Left), 0.25f * On(Lamps.SignalL)), Mathf.Max(On(Lamps.Right), 0.25f * On(Lamps.SignalR)), On(Lamps.Day)));
            r.SetPropertyBlock(mpb);
        }
    }
}
