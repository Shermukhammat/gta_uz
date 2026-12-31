#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

/// A box on four springs that behaves enough like a car to test traffic and the player on foot.
/// Editor only, the game uses CarController.
public class BoxCar : MonoBehaviour, ICar
{
    public CarSpec spec;
    CarRig rig; Rigidbody rb;
    CarInput input;
    bool simulated = true;
    float spin, angle;

    public Rigidbody Body => rb ? rb : rb = GetComponent<Rigidbody>();
    public CarSpec Spec => spec;
    public CarRig Rig => rig ? rig : rig = GetComponent<CarRig>();
    ICarDriver driver; bool key;
    public ICarDriver Driver { get => driver; set { driver = value; key = value != null; } }
    public bool Ignition { get => driver != null && key; set => key = value; }
    public CarInput Input => input;
    public float SpeedKmh => Body.isKinematic ? 0f : Body.linearVelocity.magnitude * 3.6f;
    public float ForwardSpeed => Body.isKinematic ? 0f : Vector3.Dot(Body.linearVelocity, transform.forward);
    public float Rpm => 900f + Mathf.Abs(ForwardSpeed) * 120f;
    public float Load => input.throttle;
    public int Gear => ForwardSpeed < -0.5f ? -1 : 1;
    public bool Shifting => false;
    public bool EngineOn => Ignition;
    public bool HandbrakeOn => input.handbrake;
    public float SteerAngle => angle;
    public int WheelCount => 4;
    public float Shoved => 0f;
    public WheelState GetWheel(int i) => new WheelState { grounded = true, surface = SurfaceType.Asphalt };
    public event Action<CarImpact> Impact;

    void OnEnable() => CarRegistry.Add(this);
    void OnDisable() => CarRegistry.Remove(this);

    public bool Simulated
    {
        get => simulated;
        set { simulated = value; Body.isKinematic = !value; Body.interpolation = RigidbodyInterpolation.Interpolate; }
    }

    public void Teleport(Vector3 position, Quaternion rotation)
    {
        transform.SetPositionAndRotation(position, rotation); Body.position = position; Body.rotation = rotation;
        if (!Body.isKinematic) { Body.linearVelocity = Vector3.zero; Body.angularVelocity = Vector3.zero; }
    }

    void FixedUpdate()
    {
        if (!simulated) return;
        float dt = Time.fixedDeltaTime, v = ForwardSpeed;
        input = Driver != null ? Driver.Read(this, dt) : new CarInput { handbrake = true };
        float max = (spec ? spec.maxSteer : 36f) / (1f + Mathf.Abs(v) * 0.05f);
        angle = Mathf.MoveTowards(angle, input.steer * max, 160f * dt);
        float m = Body.mass, drive = input.throttle * 0.34f * m * 9.81f * Mathf.Clamp01(1.2f - Mathf.Abs(v) / 40f), stop = input.brake * 0.8f * m * 9.81f;
        if (input.brake > 0f && v < 0.5f) { drive = -input.brake * 0.2f * m * 9.81f; stop = 0f; }
        if (input.handbrake) stop = Mathf.Max(stop, 0.6f * m * 9.81f);
        else if (Driver != null && input.throttle < 0.02f && Mathf.Abs(v) < 0.6f) stop = Mathf.Max(stop, 0.3f * m * 9.81f);    // no pedal: it holds itself
        for (int i = 0; i < 4; i++)
        {
            Vector3 rest = Rig.WheelRest(i), top = transform.TransformPoint(rest + Vector3.up * 0.25f);
            float reach = 0.25f + Rig.wheelRadius + 0.12f;
            if (!Physics.Raycast(top, -transform.up, out var hit, reach, Layers.WheelMask, QueryTriggerInteraction.Ignore)) continue;
            float press = Mathf.Clamp(0.25f + Rig.wheelRadius + 0.09f - hit.distance, -0.1f, 0.25f);
            Vector3 pv = Body.GetPointVelocity(hit.point);
            float load = Mathf.Max(0f, press * m * 9.81f / 4f / 0.09f - Vector3.Dot(pv, transform.up) * m * 1.6f);
            Body.AddForceAtPosition(transform.up * load, hit.point);
            Vector3 f = Quaternion.AngleAxis(i < 2 ? angle : 0f, transform.up) * transform.forward, r = Vector3.Cross(transform.up, f);
            float along = Vector3.Dot(pv, f), across = Vector3.Dot(pv, r);
            float fx = drive / 4f - Mathf.Clamp(along * m / 4f / dt * 0.5f, -stop / 4f, stop / 4f) - along * 4f, fy = -across * m / 4f / dt * 0.35f;
            Vector2 grip = Vector2.ClampMagnitude(new Vector2(fx, fy), load * 0.9f);
            Body.AddForceAtPosition(f * grip.x + r * grip.y, hit.point + transform.up * 0.25f);
            Rig.PoseWheel(i, Mathf.Clamp(press - 0.09f, -0.1f, 0.1f), i < 2 ? angle : 0f, spin);
        }
        spin = Mathf.Repeat(spin + v * dt / Rig.wheelRadius * Mathf.Rad2Deg, 360f);
    }

    void OnCollisionEnter(Collision c)
    {
        if (c.contactCount == 0) return;
        var p = c.GetContact(0);
        Impact?.Invoke(new CarImpact { point = p.point, normal = p.normal, impulse = c.impulse.magnitude, speed = c.relativeVelocity.magnitude, other = c.collider });
    }

    // ---- making them ----------------------------------------------------------------------
    static Material paint, dark;

    /// The kinds of box cars, the last one is a bus.
    public static List<CarSpec> Catalog(Transform parent, Material paintMaterial = null, Material darkMaterial = null)
    {
        paint = paintMaterial; dark = darkMaterial;
        var list = new List<CarSpec>();
        Color[] colours = { new Color(0.88f, 0.89f, 0.88f), new Color(0.6f, 0.62f, 0.64f), new Color(0.06f, 0.06f, 0.07f), new Color(0.07f, 0.12f, 0.3f), new Color(0.35f, 0.04f, 0.07f) };
        list.Add(NewSpec("box_sedan", new Vector3(1.66f, 1.4f, 4.45f), 2.52f, 0.6f, colours, parent));
        list.Add(NewSpec("box_small", new Vector3(1.5f, 1.45f, 3.5f), 2.35f, 0.25f, colours, parent));
        list.Add(NewSpec("box_van", new Vector3(1.45f, 1.9f, 3.5f), 1.85f, 0.2f, colours, parent));
        list.Add(NewSpec("box_bus", new Vector3(2.5f, 3f, 10.5f), 5.4f, 0.06f, new[] { new Color(0.2f, 0.55f, 0.3f) }, parent));
        return list;
    }

    static CarSpec NewSpec(string id, Vector3 size, float wheelbase, float share, Color[] paints, Transform parent)
    {
        var s = ScriptableObject.CreateInstance<CarSpec>();
        s.name = s.id = id; s.size = size; s.wheelbase = wheelbase; s.trafficShare = share; s.paints = paints; s.mass = size.x * size.y * size.z * 105f;
        s.prefab = Make(s, parent).gameObject;
        s.prefab.SetActive(false);
        return s;
    }

    public static BoxCar Make(CarSpec s, Transform parent = null)
    {
        var root = new GameObject(s.id);
        root.SetActive(false);
        root.transform.SetParent(parent, false);
        root.layer = Layers.Car;
        var rb = root.AddComponent<Rigidbody>();
        rb.mass = s.mass; rb.interpolation = RigidbodyInterpolation.Interpolate; rb.angularDamping = 0.4f;
        float r = s.size.y > 2.5f ? 0.48f : 0.29f, w = s.size.x, h = s.size.y, l = s.size.z;
        var rig = root.AddComponent<CarRig>();
        rig.wheelRadius = r;
        rig.body = new GameObject("Body").transform; rig.body.SetParent(root.transform, false);
        var a = Box(rig.body, new Vector3(0f, r + (h - r) * 0.28f, 0f), new Vector3(w, (h - r) * 0.52f, l), true);
        var b = Box(rig.body, new Vector3(0f, r + (h - r) * 0.77f, -l * 0.04f), new Vector3(w * 0.86f, (h - r) * 0.46f, l * (h > 1.6f ? 0.92f : 0.5f)), false);
        rig.paintRenderers = new[] { a }; rig.lampRenderers = new Renderer[0];
        for (int i = 0; i < 4; i++)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            DestroyImmediate(g.GetComponent<Collider>());
            var pivot = new GameObject(new[] { "Wheel_FL", "Wheel_FR", "Wheel_RL", "Wheel_RR" }[i]).transform;
            pivot.SetParent(root.transform, false);
            pivot.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * (w * 0.5f - 0.12f), r, (i < 2 ? 0.5f : -0.5f) * s.wheelbase);
            g.transform.SetParent(pivot, false); g.transform.localRotation = Quaternion.Euler(0f, 0f, 90f); g.transform.localScale = new Vector3(r * 2f, 0.1f, r * 2f);
            if (dark) g.GetComponent<Renderer>().sharedMaterial = dark;
            rig.wheels[i] = pivot;
        }
        var col = new GameObject("Colliders"); col.layer = Layers.Car; col.transform.SetParent(root.transform, false);
        var box = col.AddComponent<BoxCollider>(); box.center = new Vector3(0f, r * 0.8f + (h - r * 0.8f) * 0.5f, 0f); box.size = new Vector3(w * 0.96f, h - r * 0.8f, l * 0.98f);
        rig.bounds = new Bounds(new Vector3(0f, h * 0.5f, 0f), s.size);
        rig.driverSeat = new Vector3(-w * 0.22f, h * 0.32f, s.wheelbase * 0.05f); rig.driverDoor = new Vector3(-w * 0.5f - 0.5f, 0f, s.wheelbase * 0.08f);
        rig.driverEye = rig.driverSeat + new Vector3(0f, 0.64f, 0.08f);
        if (h < 2.5f)
        {
            // A door on a hinge and a steering wheel, like the real cars have
            var hinge = new GameObject("Door").transform; hinge.SetParent(rig.body, false); hinge.localPosition = new Vector3(-w * 0.5f - 0.02f, 0f, rig.driverSeat.z + 0.72f);
            Box(hinge, new Vector3(0f, r + (h - r) * 0.33f, -0.52f), new Vector3(0.05f, (h - r) * 0.6f, 1.03f), true); Box(hinge, new Vector3(0.05f, r + (h - r) * 0.78f, -0.55f), new Vector3(0.03f, (h - r) * 0.34f, 0.9f), false);
            rig.door = hinge;
            var wheel = new GameObject("SteeringWheel").transform; wheel.SetParent(rig.body, false); wheel.localPosition = rig.driverSeat + new Vector3(0f, 0.335f, 0.375f); wheel.localRotation = Quaternion.Euler(25f, 0f, 0f);
            for (int i = 0; i < 12; i++) { var rim = Box(wheel, Quaternion.Euler(0f, 0f, i * 30f) * new Vector3(0.18f, 0f, 0f), new Vector3(0.025f, 0.1f, 0.025f), false); rim.transform.localRotation = Quaternion.Euler(0f, 0f, i * 30f); }
            rig.steeringWheel = wheel;
        }
        var car = root.AddComponent<BoxCar>(); car.spec = s;
        root.SetActive(true);
        rb.centerOfMass = new Vector3(0f, h * 0.36f, 0f);
        return car;
    }

    static Renderer Box(Transform parent, Vector3 at, Vector3 size, bool painted)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        DestroyImmediate(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = at; g.transform.localScale = size;
        var m = painted ? paint : dark;
        if (m) g.GetComponent<Renderer>().sharedMaterial = m;
        return g.GetComponent<Renderer>();
    }
}
#endif
