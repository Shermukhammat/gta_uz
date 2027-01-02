using System;
using UnityEngine;

/// The drivable car. Looks what the wheels stand on, asks the driver, lets CarDynamics work out one physics step and
/// gives the result to the Rigidbody. Also the ICar view for HUD, sound, effects, traffic and the player on foot.
/// There is no WheelCollider: wheels, tyres, engine and gearbox are plain classes in Scripts/Vehicles.
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
[DefaultExecutionOrder(-20)]
public partial class CarController : MonoBehaviour, ICar, IRoad
{
    public CarSpec spec;

    const float SteerRate = 420f;             // degrees per second the front wheels can turn
    const float FlippedWait = 2.5f;
    const float SteeringRatio = 6.5f;         // degrees the steering wheel is seen to turn for one degree at the tyres: half of a real one, buttons turn the tyres in an instant
    const float FastestHands = 420f, HandTime = 0.14f;     // degrees per second the driver turns it, and s until it has caught up
    const float GuideRate = 7f, GuideMost = 6f;      // Guide(): per second, rad/s2
    const float GasStarts = 0.4f;             // seconds the player must hold the gas to start an engine he switched off

    Rigidbody rb;
    CarRig rig;
    CarDynamics machine;
    WheelProbe probe;
    PedalLogic pedals;
    ICarDriver driver;
    CarInput input;
    CarControls controls;
    bool ready, simulated = true, fresh = true, headLamps, evening, key;
    float steer, hands, handSpeed, flipped, still, bumpWait, kerbWait, scrapeWait, grindWait, safeTimer, gasHeld;
    Vector3 safePos; Quaternion safeRot = Quaternion.identity; bool hasSafe;
    // for the picture: state before the last physics step, and how far the visible ground is from the one the springs feel
    readonly float[] oldTravel = new float[4], oldAngle = new float[4], oldSteer = new float[4], seenSteer = new float[4], turned = new float[4], offset = new float[4], oldOffset = new float[4];

    // ------------------------------------------------------------------ ICar
    public Rigidbody Body => rb;
    public CarSpec Spec => spec;
    public CarRig Rig => rig;
    public CarInput Input => input;
    public float SpeedKmh { get; private set; }
    public float ForwardSpeed { get; private set; }
    public float Rpm => simulated ? Mathf.Abs(machine.engine.Rpm) : fakeRpm;
    public float Load => simulated ? machine.engine.Load : fakeLoad;
    public int Gear => simulated ? (driver == null ? 0 : machine.Box.Gear) : fakeGear;
    public bool Shifting => simulated && machine.Box.Shifting;
    public bool EngineOn => Ignition && (!simulated || machine.engine.On);
    public bool HandbrakeOn => driver == null || input.handbrake;
    public float SteerAngle => simulated ? machine.SteerAngle : 0f;
    public int WheelCount => 4;
    public float Shoved => shoved;
    public event Action<CarImpact> Impact;

    /// Physics details for tests and tuning tools.
    public CarDynamics Machine => machine;

    /// 0 = healthy .. 1 = the engine hardly pulls any more. Set by CarDamage.
    public float Weak { get; set; }
    /// Nothing left to burn (CarFuel): the engine dies and does not start again before something is in it. The key can stay on.
    public bool Dry { get => dry; set { if (dry == value) return; Init(); dry = value; machine.SetIgnition(Ignition && !dry, false); } }
    bool dry;
    /// Share of its power the engine gives on what it burns now. Set by CarFuel.
    public float Strength { get; set; } = 1f;
    /// Burnt out: nobody can drive it again.
    public bool Wrecked { get; set; }
    /// Degrees a bent front axle steers by itself, + = to the right. Set by CarDamage.
    public float Pull { get; set; }
    /// Resistance of the air compared to a whole car.
    public float AirDrag { get => machine.airDrag; set => machine.airDrag = value; }

    readonly float[] bent = new float[4];            // degrees a knocked wheel leans in

    /// A hit near a wheel (car space) knocks it: it leans and holds the road a little less.
    public void Bend(Vector3 at, Vector3 into, float lost)
    {
        if (!rig || into.y < -0.7f) return;
        for (int i = 0; i < 4; i++)
        {
            Vector3 w = rig.WheelRest(i);
            float hard = lost * Mathf.Clamp01(1.3f - new Vector2(w.x - at.x, w.z - at.z).magnitude / 1.25f);
            if (hard < 5f || (WheelsOff & 1 << i) != 0) continue;
            bent[i] = Mathf.Min(9f, bent[i] + (hard - 4f) * 0.9f);
            machine.wheels[i].whole = Mathf.Lerp(1f, 0.85f, bent[i] / 6f);
        }
    }

    /// Four good wheels again.
    public void Straighten()
    {
        for (int i = 0; i < 4; i++)
        {
            bent[i] = 0f; machine.wheels[i].whole = 1f;
            if ((WheelsOff & 1 << i) != 0) { machine.TearOff(i, false); WheelStub.Show(this, i, false); }
        }
        WheelsOff = 0; Limps();
    }

    const float LimpTop = 12.5f;                     // m/s
    float limp;                                      // degrees the car steers by itself towards the corner that drags
    void Limps()
    {
        limp = 0f;
        for (int i = 0; i < 4; i++) if ((WheelsOff & 1 << i) != 0) limp += (i % 2 == 0 ? -1f : 1f) * (i < 2 ? 2.6f : 1.6f);
    }

    /// Wheels that were torn off: bit 0 = front left, 1 = front right, 2 = rear left, 3 = rear right.
    public int WheelsOff { get; private set; }

    /// The wheel that this hit (car space) tears off, -1 = none. was, lost = hardest hit of this crash before and with this one, m/s
    /// (see WheelRules). dice = 0 to 1: a crash asks it once, not once per contact, so only what this contact adds to the chance counts.
    public int TearsOff(Vector3 at, Vector3 into, float was, float lost, float dice)
    {
        if (!rig || into.y < -0.7f) return -1;
        float radius = machine.wheels[0].tall, width = spec.tyreWidth;
        int i = WheelRules.Nearest(at, rig.WheelRest, radius, width, WheelsOff);
        if (i < 0) return -1;
        float gap = WheelRules.Gap(at, rig.WheelRest(i), radius, width), before = WheelRules.Chance(was, gap, bent[i]), chance = WheelRules.Chance(lost, gap, bent[i]);
        return chance > before && dice * (1f - before) < chance - before ? i : -1;
    }

    /// The car goes on without this wheel: that corner sinks onto the brake disc, drags over the road and pulls to its side.
    /// What rolls away is made by CarDamage.
    public void LoseWheel(int i)
    {
        Init();
        if ((WheelsOff & 1 << i) != 0) return;
        WheelsOff |= 1 << i; bent[i] = 0f;
        machine.TearOff(i, true); WheelStub.Show(this, i, true); Limps();
        if (simulated) rb.WakeUp();
    }

    /// Degrees every wheel leans, to be saved.
    public float[] Leaning { get => (float[])bent.Clone(); set { for (int i = 0; i < 4 && value != null && i < value.Length; i++) if ((WheelsOff & 1 << i) == 0) { bent[i] = Mathf.Clamp(value[i], 0f, 9f); machine.wheels[i].whole = Mathf.Lerp(1f, 0.85f, bent[i] / 6f); } } }

    /// Lamps switched on from outside. The car itself adds daytime, brake and reverse lamps, and its turn lights.
    public Lamps ExtraLamps { get; set; }

    /// Turn lights and hazard lights. They blink by themselves while the car is a real one; a car on rails gets its lamps from TrafficManager.
    public TurnSignal Signal { get; } = new TurnSignal();

    /// Switches lamps on from outside, whoever moves the car: a real one sets its lamps itself in every picture.
    public static void Light(ICar car, Lamps on)
    {
        if (car is CarController own) { own.ExtraLamps = on; if (own.simulated) return; }
        if (car.Rig) car.Rig.SetLamps(on);
    }

    /// null = nobody inside: engine off, parking brake on.
    public ICarDriver Driver
    {
        get => driver;
        set
        {
            Init();
            if (Wrecked) value = null;
            if (driver == value) { if (value == null && runsOn) { runsOn = false; Turn(false, false); } return; }
            bool ran = EngineOn, stays = value == null && leaves && Ignition;
            driver = value; runsOn = stays; leaves = false;
            pedals.Reset(ForwardSpeed);
            if (!stays) Turn(value != null, value != null && (ran || Mathf.Abs(ForwardSpeed) > 3f));
            if (value != null && Mathf.Abs(ForwardSpeed) < 1f) machine.FirstGear();      // not in reverse because the last driver backed into the place
            still = 0f;
            if (simulated) rb.WakeUp();
        }
    }

    /// The next one who gets out leaves the key turned: an engine that runs goes on running in the empty car.
    public void LeaveRunning() => leaves = true;
    bool leaves, runsOn;

    /// The key. The engine starts by itself when somebody gets in and stops when he leaves (but see LeaveRunning); in between it can be switched.
    public bool Ignition
    {
        get => (driver != null || runsOn) && key;
        set { Init(); if ((driver != null || runsOn) && key != value) { Turn(value, false); if (driver == null) runsOn = false; } }
    }

    void Turn(bool on, bool running)
    {
        key = on; gasHeld = 0f;
        machine.SetIgnition(on && !dry, running);
        if (rig) rig.SetDash(on ? 1f : 0f);
    }

    public WheelState GetWheel(int i)
    {
        var w = machine.wheels[i];
        if (!simulated)
            return new WheelState { grounded = true, point = transform.TransformPoint(rig.WheelRest(i) - new Vector3(0f, w.radius, 0f)), normal = transform.up, load = w.spring.load, compression = 0.5f, angularVelocity = ForwardSpeed / w.rolling };
        return new WheelState
        {
            grounded = w.grounded, point = w.patch, normal = w.contact.normal, surface = w.contact.surface, load = w.load,
            slipRatio = w.slipRatio, slipAngle = w.slipAngle, skid = w.off ? 0f : w.skid, off = w.off, compression = w.spring.Compression(w.travel), angularVelocity = w.speed
        };
    }

    // ------------------------------------------------------------------ setup
    void Awake() => Init();

    /// Safe to call more than once. Tests that build a car in edit mode call it themselves.
    public void Init()
    {
        if (ready) return;
        ready = true;
        rb = GetComponent<Rigidbody>();
        rig = GetComponent<CarRig>();
        if (!spec) { spec = ScriptableObject.CreateInstance<CarSpec>(); if (Application.isPlaying) Debug.LogError($"[Cars] {name} has no numbers, it drives like a Nexia 2"); }        // the defaults
        if (!rig) rig = LegacyRig();

        machine = new CarDynamics(); probe = new WheelProbe(this); pedals = new PedalLogic();
        var centres = new Vector3[4];
        for (int i = 0; i < 4; i++) centres[i] = rig.WheelRest(i);
        machine.Setup(spec, centres, VisibleRadius());
        pedals.Reset();

        rb.mass = machine.Mass;
        rb.centerOfMass = machine.CentreOfMass;
        rb.inertiaTensorRotation = Quaternion.identity;
        rb.inertiaTensor = machine.Inertia;
        rb.linearDamping = 0f; rb.angularDamping = 0.02f;
        rb.maxAngularVelocity = 14f;
        rb.maxDepenetrationVelocity = 3f;                                    // spawned inside a wall: pushed out, not shot out
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = rb.isKinematic ? CollisionDetectionMode.Discrete : CollisionDetectionMode.Continuous;
        PrepareColliders();
    }

    /// Radius of the tyre you see. A wrong number in the rig would let the tyres sink into the road or float above it,
    /// so the mesh is measured. Also reports a wheel that would wobble because its pivot is not in its centre.
    float VisibleRadius()
    {
        float most = 0f; Vector3 middle = Vector3.zero;
        foreach (var f in rig.wheels[0] ? rig.wheels[0].GetComponentsInChildren<MeshFilter>(true) : new MeshFilter[0])
        {
            if (!f.sharedMesh) continue;
            Matrix4x4 m = transform.worldToLocalMatrix * f.transform.localToWorldMatrix;
            Vector3 e = f.sharedMesh.bounds.extents;
            float half = Mathf.Abs(m.m10) * e.x + Mathf.Abs(m.m11) * e.y + Mathf.Abs(m.m12) * e.z;
            if (half > most) { most = half; middle = m.MultiplyPoint3x4(f.sharedMesh.bounds.center) - rig.WheelRest(0); }
        }
        if (most < rig.wheelRadius * 0.7f || most > rig.wheelRadius * 1.4f) return rig.wheelRadius;       // no mesh, or not a wheel
        if (Mathf.Abs(most - rig.wheelRadius) > 0.006f) Debug.LogWarning($"[Cars] {spec.id}: the rig says wheel radius {rig.wheelRadius:F3}, the mesh is {most:F3}. Using the mesh.");
        if (new Vector2(middle.y, middle.z).magnitude > 0.008f) Debug.LogWarning($"[Cars] {spec.id}: the front left wheel turns around a point {new Vector2(middle.y, middle.z).magnitude * 100f:F1} cm off its centre, it will wobble.");
        return most;
    }

    static PhysicsMaterial bodyMaterial;

    void PrepareColliders()
    {
        if (!bodyMaterial)
            bodyMaterial = new PhysicsMaterial("CarBody") { dynamicFriction = 0.28f, staticFriction = 0.28f, bounciness = 0.05f, frictionCombine = PhysicsMaterialCombine.Minimum, bounceCombine = PhysicsMaterialCombine.Average };
        foreach (var c in GetComponentsInChildren<Collider>(true))
        {
            if (!c.sharedMaterial) c.sharedMaterial = bodyMaterial;
            if ((Layers.WheelMask & (1 << c.gameObject.layer)) != 0) c.gameObject.layer = Layers.Car;    // the wheels must not stand on their own car
            if (c is BoxCollider box) ClearKerbs(box);
        }
    }

    /// Pavements are up to 19 cm high and the nose dives when braking, so a body box that hangs lower than that gets stuck on
    /// every kerb. Its lower edge is raised to where the wheels can still lift the car over: higher in front of and behind the axles.
    void ClearKerbs(BoxCollider box)
    {
        Matrix4x4 m = transform.worldToLocalMatrix * box.transform.localToWorldMatrix;
        if (Mathf.Abs(m.m11) < 1e-3f || Mathf.Abs(m.m10) + Mathf.Abs(m.m12) > 0.05f * Mathf.Abs(m.m11)) return;      // not upright
        Vector3 middle = m.MultiplyPoint3x4(box.center);
        float high = box.size.y * Mathf.Abs(m.m11), along = box.size.z * Mathf.Abs(m.m22) * 0.5f, r = machine.wheels[0].radius;
        bool overhang = middle.z + along > rig.WheelRest(0).z + 0.25f || middle.z - along < rig.WheelRest(2).z - 0.25f;
        float lift = r * (overhang ? 1.15f : 0.85f) - (middle.y - high * 0.5f);
        if (lift <= 0f || high - lift < 0.15f) return;
        box.size -= new Vector3(0f, lift / Mathf.Abs(m.m11), 0f);
        box.center += new Vector3(0f, lift * 0.5f / m.m11, 0f);
    }

    void OnEnable() { CarRegistry.Add(this); fresh = true; ExtraLamps = Lamps.None; Signal.Off(); }        // fresh: also when a pooled car is switched on again
    void OnDisable() => CarRegistry.Remove(this);

    void Start()
    {
        LegacyStart();
        if (!Ignition) rig.SetDash(0f);
        if (!GetComponent<CarContactShadow>()) gameObject.AddComponent<CarContactShadow>();
        if (!GetComponent<CarDamage>()) gameObject.AddComponent<CarDamage>();
        CarEffects.Wake();
    }

    // ------------------------------------------------------------------ physics step
    int sweep;
    void FixedUpdate() => Tick(Time.fixedDeltaTime);

    /// One physics step before the physics engine moves the body.
    public void Tick(float dt)
    {
        if (!simulated) { Follow(dt); return; }
        if (driver == null && !fresh && rb.IsSleeping()) { SpeedKmh = ForwardSpeed = 0f; shoved = 0f; own = Vector3.zero; return; }
        Feel(dt);

        if (++sweep >= 3 && SpeedKmh > 7f)                                  // bushes and flowers under the car
        {
            sweep = 0;
            var size = rig ? rig.bounds.extents : new Vector3(0.85f, 0.7f, 2.2f);
            float keep = Breakables.Sweep(rb.position, rb.rotation, size.x, size.z, rb.linearVelocity);
            if (keep < 1f) rb.linearVelocity *= keep;
        }

        Quaternion r = rb.rotation;
        var body = new BodyState
        {
            right = r * Vector3.right, up = r * Vector3.up, forward = r * Vector3.forward,
            velocity = rb.linearVelocity, angularVelocity = rb.angularVelocity
        };
        before = body.velocity; spinBefore = body.angularVelocity;
        body.com = rb.position + r * machine.CentreOfMass;
        ForwardSpeed = Vector3.Dot(body.velocity, body.forward);
        SpeedKmh = body.velocity.magnitude * 3.6f;
        if (fresh) machine.MatchSpeed(ForwardSpeed);

        for (int i = 0; i < 4; i++) { var w = machine.wheels[i]; oldTravel[i] = w.travel; oldSteer[i] = w.steer; oldAngle[i] = w.angle; oldOffset[i] = offset[i]; }
        FindGround(body, dt);

        input = driver != null ? driver.Read(this, dt) : default;
        bool easy = driver is PlayerDriver; var helped = driver as IHelpedDriver;
        gasHeld = easy && !key && input.throttle > 0.3f ? gasHeld + dt : 0f;
        if (gasHeld > GasStarts) Ignition = true;
        machine.gearbox.top = easy ? 0.80f : 0.97f; machine.help = easy ? CarDynamics.HelpFor(spec) : helped != null ? Mathf.Lerp(1f, CarDynamics.HelpFor(spec), helped.Help) : 1f;      // traffic and police drive like the real cars
        // The player's car stands like a rock. Any other one gives way when it is pushed hard: the parking brake holds the rear
        // wheels, a waiting driver has his foot lightly on the pedal.
        machine.holdFront = easy ? 1.4f : driver == null ? 0.12f : 0.3f; machine.holdRear = easy ? 1.4f : driver == null ? 0.6f : 0.3f;
        machine.footing = easy ? 1f - 0.5f * Mathf.Clamp01(stunned / 0.25f) : 1f - 0.68f * Mathf.Clamp01(shoved / 0.25f);
        float gas = Mathf.Clamp01(input.throttle) * (1f - 0.55f * Weak) * Strength, brake = Mathf.Clamp01(input.brake);
        if (WheelsOff != 0) gas *= Mathf.Clamp01((LimpTop - Mathf.Abs(ForwardSpeed)) / 4f);           // the whole car shakes: nobody drives faster on a brake disc
        controls = input.manual ? pedals.StepManual(dt, gas, brake, input.handbrake, ForwardSpeed, input.clutchPedal, machine.manual.Gear != 0, machine.ClutchTorque / machine.engine.MaxTorque, !machine.engine.On && !machine.manual.Open)
            : pedals.Step(dt, gas, brake, input.handbrake, ForwardSpeed, driver != null, machine.gearbox);
        controls.manual = input.manual; controls.gear = input.gear; controls.ownClutch = input.clutchPedal; controls.clutch = Mathf.Clamp01(input.clutch);
        steer = Mathf.MoveTowards(steer, Mathf.Clamp(input.steer, -1f, 1f) * spec.maxSteer, SteerRate * dt);
        float drift = (Pull + limp) * Mathf.Clamp01((Mathf.Abs(ForwardSpeed) - 2f) / 4f);           // not at walking speed, a parked car would creep round
        controls.steer = steer + drift;

        machine.Step(dt, body, controls);
        Vector3 push = machine.Impulse, twist = machine.AngularImpulse;
        if (float.IsNaN(push.x + push.y + push.z + twist.x + twist.y + twist.z)) { machine.Clear(); fresh = true; return; }      // never pass nonsense on
        rb.AddForce(push, ForceMode.Impulse);
        rb.AddTorque(twist, ForceMode.Impulse);
        own = body.velocity + push / rb.mass + Physics.gravity * dt;
        if (easy) Guide(body, ((PlayerDriver)driver).steering.Asked + drift); else if (helped != null) Guide(body, helped.Asked + drift);

        int standing = 0;
        for (int i = 0; i < 4; i++) { turned[i] = machine.wheels[i].Turning * dt; if (machine.wheels[i].grounded) standing++; }
        if (fresh) for (int i = 0; i < 4; i++) { oldTravel[i] = machine.wheels[i].travel; oldOffset[i] = offset[i]; }
        fresh = false;

        bool noseUp = !machine.wheels[0].grounded && !machine.wheels[1].grounded;
        if (standing == 0 || (noseUp && standing <= 2)) CalmInAir(body, standing == 0 ? 2.2f : 1.3f);
        Sounds(dt);
        Rest(dt);
        Safety(body, standing, dt);
    }

    // ------------------------------------------------------------------ pushed from outside
    const float ShoveFrom = 0.8f;                    // m/s2: less than this is not a push
    const float StunFrom = 2.5f;                     // m/s that a hit must change at once to throw the player's car about
    Vector3 own;                                     // the speed the car would have now if nothing had touched it
    float shoved, stunned, jolt;

    /// Another car, a wall, a blast: whatever changed the speed since the last step besides the tyres, the air and the weight.
    /// A pushed car loses its hold on the road for a moment, so it slides and turns instead of standing there like a wall.
    /// The player's car only does that after a hard hit, and only as long as it takes to catch it again.
    void Feel(float dt)
    {
        Vector3 got = fresh ? Vector3.zero : rb.linearVelocity - own;
        float hard = Mathf.Max(0f, new Vector2(got.x, got.z).magnitude - 0.7f * Mathf.Abs(got.y));      // the belly on the road or on a ramp is no shove
        jolt = fresh ? 0f : jolt * 0.8f + hard;
        shoved = Mathf.Max(fresh ? 0f : shoved - dt, hard > ShoveFrom * dt ? Mathf.Min(1.6f, 0.25f + hard * 0.2f) : 0f);
        stunned = Mathf.Max(fresh ? 0f : stunned - dt, jolt > StunFrom ? Mathf.Min(0.9f, jolt * 0.07f) : 0f);
    }

    /// The car turns where the player steers, without the delay of a heavy body: a soft push brings the turning speed to what the
    /// front wheels ask for, as far as the tyres can hold it. The same push stops a tail that swings round too fast, so a slide
    /// grows slowly and is easy to catch. With the handbrake pulled the car may drift, but not turn all the way round.
    /// asked: where the player turns the front wheels, degrees. The opposite lock that the steering adds by itself in a slide is
    /// not in it, otherwise the car would swing to the other side when the button is let go.
    void Guide(in BodyState b, float asked)
    {
        var w = machine.wheels;
        if (ForwardSpeed < 2f || WheelsOff != 0 || !w[2].grounded || !w[3].grounded || (!w[0].grounded && !w[1].grounded)) return;
        float yaw = Vector3.Dot(b.angularVelocity, b.up), side = Vector3.Dot(b.velocity, b.right);
        float most = 9.8f * spec.grip * machine.help * Mathf.Min(w[0].contact.grip, w[2].contact.grip) / ForwardSpeed, push;
        if (input.handbrake)
        {
            float drift = Mathf.Atan2(side - yaw * spec.wheelbase * spec.frontWeight, ForwardSpeed) * Mathf.Rad2Deg;       // of the rear axle
            float extra = Mathf.Abs(yaw) - most * 0.4f, k = Mathf.Clamp01((Mathf.Abs(drift) - 25f) / 20f) * Mathf.Clamp01((ForwardSpeed - 5f) / 4f);
            if (drift * yaw >= 0f || extra <= 0f || k <= 0f) return;         // the tail is already coming back
            push = -Mathf.Sign(yaw) * Mathf.Min(extra * 5f, 3f) * k;
        }
        else
        {
            float wheel = Mathf.Clamp(machine.SteerAngle, Mathf.Min(0f, asked), Mathf.Max(0f, asked));
            float want = Mathf.Clamp(ForwardSpeed * Mathf.Tan(wheel * Mathf.Deg2Rad) / spec.wheelbase, -most, most);
            push = Mathf.Clamp((want - yaw) * GuideRate, -GuideMost, GuideMost) * Mathf.Clamp01((ForwardSpeed - 2f) / 4f);
        }
        rb.AddTorque(b.up * push * (1f - Mathf.Clamp01(stunned / 0.25f)), ForceMode.Acceleration);
    }

    void FindGround(in BodyState b, float dt)
    {
        float rise = (3f + 0.15f * b.velocity.magnitude + Mathf.Max(0f, -Vector3.Dot(b.velocity, b.up))) * dt, fade = Mathf.Exp(-dt / 0.3f);
        for (int i = 0; i < 4; i++)
        {
            var w = machine.wheels[i];
            // Look where the wheel will be at the end of this step: that is where the picture shows it next.
            Vector3 arm = b.right * w.rest.x + b.up * w.rest.y + b.forward * w.rest.z;
            Vector3 centre = b.com + arm + (b.velocity + Vector3.Cross(b.angularVelocity, arm)) * dt;
            float a = w.steer * Mathf.Deg2Rad;
            Vector3 heading = i < 2 ? b.right * Mathf.Sin(a) + b.forward * Mathf.Cos(a) : b.forward;
            float x = probe.Find(centre, b.up, heading, w.radius, spec.tyreWidth, w.spring.bump, w.spring.droop, ref w.edges, out w.contact);
            w.settle *= fade;
            offset[i] = 0f;
            // Over a sharp edge at speed the ground falls away faster than the spring can push the wheel down: it hangs for a moment.
            if (!fresh && x < w.travel - CarDynamics.DropSpeed * dt) w.contact = default;
            if (!w.contact.hit) continue;
            float felt = 0f;                                                   // how much higher the springs feel the ground than you see it
            if (fresh) w.settle = Mathf.Clamp(x, -0.06f, 0.09f);
            else felt = Mathf.Min(0f, w.travel + rise - x);                    // the tyre soaks up a sharp edge

            // Small bumps of the ground, felt by the springs and seen in the body.
            felt += Surfaces.Bumps(w.contact.surface) * Rough(w.contact.point, b.velocity.magnitude);
            w.contact.point += b.up * felt;
            offset[i] = -felt;
        }
    }

    /// Uneven ground. Long waves on which the body gently rises and falls, then middle and short bumps, about -0.7 .. 0.7.
    /// Each fades out at the speed where it would come faster than the physics can follow, because then it is only trembling.
    static float Rough(Vector3 p, float speed)
    {
        float h = 0f;
        Add(0.045f, 9f); Add(0.11f, 4.5f); Add(0.35f, 0.9f); Add(1.3f, 0.7f); Add(4.1f, 0.3f);
        return h;
        void Add(float perMetre, float size)
        {
            float k = Mathf.Clamp01(1.6f - perMetre * speed / 9f);
            if (k > 0f) h += k * size * (Mathf.PerlinNoise(p.x * perMetre + 97f, p.z * perMetre + 31f) - 0.5f);
        }
    }

    bool IRoad.Ray(Vector3 origin, Vector3 direction, float length, out float distance, out Vector3 normal, out SurfaceType surface)
    {
        if (Physics.Raycast(origin, direction, out RaycastHit hit, length, Layers.WheelMask, QueryTriggerInteraction.Ignore))
        {
            distance = hit.distance; normal = hit.normal; surface = Surfaces.Of(hit.collider);
            return true;
        }
        distance = length; normal = Vector3.up; surface = SurfaceType.Asphalt;
        return false;
    }

    /// In the air the nose drops only slowly, so a jump does not end on the roof.
    void CalmInAir(in BodyState b, float strength)
    {
        Vector3 w = b.angularVelocity;
        rb.AddTorque(-(w - b.up * Vector3.Dot(w, b.up)) * strength, ForceMode.Acceleration);
    }

    /// Nobody inside and standing still: the physics engine may sleep.
    void Rest(float dt)
    {
        still = driver == null && SpeedKmh < 0.1f && rb.angularVelocity.sqrMagnitude < 1e-4f ? still + dt : 0f;
        if (still > 0.8f) rb.Sleep();
    }

    /// The player's car turns itself upright after lying on its side or roof for a moment.
    void Safety(in BodyState b, int standing, float dt)
    {
        safeTimer -= dt;
        if (b.up.y > 0.8f && standing == 4 && safeTimer <= 0f) { safeTimer = 1f; safePos = rb.position; safeRot = rb.rotation; hasSafe = true; }
        if (!(driver is PlayerDriver)) return;
        flipped = b.up.y < 0.3f && SpeedKmh < 6f ? flipped + dt : 0f;
        if (flipped > FlippedWait || rb.position.y < -60f) ResetCar();
    }

    // ------------------------------------------------------------------ placing the car
    /// Puts the car upright on the ground at this place, stopped.
    public void Teleport(Vector3 position, Quaternion rotation)
    {
        Init();
        Vector3 fwd = rotation * Vector3.forward; fwd.y = 0f;
        fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.forward;
        Vector3 side = Vector3.Cross(Vector3.up, fwd);

        // Stand on the four points under the wheels: right on slopes and half on a kerb.
        Vector3 f = Vector3.zero, k = Vector3.zero, l = Vector3.zero, r = Vector3.zero, mid = Vector3.zero;
        bool all = true;
        for (int i = 0; i < 4; i++)
        {
            Vector3 c = rig.WheelRest(i);
            Vector3 p = position + side * c.x + fwd * c.z;
            if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out RaycastHit hit, 8f, Layers.WheelMask, QueryTriggerInteraction.Ignore) && hit.normal.y > 0.6f) p = hit.point;
            else all = false;
            if (i < 2) f += p; else k += p;
            if (i % 2 == 0) l += p; else r += p;
            mid += p * 0.25f;
        }
        Vector3 ahead = (f - k).normalized, right = (r - l).normalized, up = Vector3.Cross(ahead, right).normalized;
        if (!all || up.y < 0.6f) { ahead = fwd; up = Vector3.up; }
        Quaternion q = Quaternion.LookRotation(ahead, up);
        float middle = (rig.WheelRest(0).z + rig.WheelRest(2).z) * 0.5f;
        Vector3 pos = mid - ahead * middle;

        transform.SetPositionAndRotation(pos, q);
        rb.position = pos; rb.rotation = q;
        if (!rb.isKinematic) { rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero; rb.WakeUp(); }
        machine.Clear(); pedals.Reset();
        steer = 0f; flipped = 0f; still = 0f; fresh = true; ForwardSpeed = SpeedKmh = 0f;
        fakeVelocity = fakeSpin = Vector3.zero; hasLast = false;
    }

    /// Rolls at this speed from now on, in the right gear. Not a hit: the tyres keep their hold on the road.
    public void Roll(Vector3 velocity)
    {
        Init();
        rb.linearVelocity = own = velocity; shoved = stunned = jolt = 0f;
        ForwardSpeed = Vector3.Dot(velocity, transform.forward); SpeedKmh = velocity.magnitude * 3.6f;
        machine.MatchSpeed(ForwardSpeed);
    }

    /// Upright again on the same spot, or on the last good spot when the car fell out of the world.
    public void ResetCar()
    {
        bool lost = rb.position.y < -20f;
        Vector3 p = lost && hasSafe ? safePos : rb.position;
        Vector3 fwd = transform.forward; if (Mathf.Abs(fwd.y) > 0.95f) fwd = safeRot * Vector3.forward;
        Teleport(p, Quaternion.LookRotation(new Vector3(fwd.x, 0f, fwd.z).normalized, Vector3.up));
    }

    // ------------------------------------------------------------------ moved by traffic code
    Vector3 lastPos, fakeVelocity, fakeSpin;
    Quaternion lastRot;
    bool hasLast;
    float fakeRpm, fakeLoad;
    int fakeGear = 1;

    /// false = no own physics: kinematic body moved by traffic code, wheels posed through CarRig, lamps left alone.
    /// Back to true: the car keeps the speed and turn it had, with the right gear and revs, and sinks softly onto its springs.
    public bool Simulated
    {
        get => simulated;
        set
        {
            Init();
            if (simulated == value) return;
            if (value)
            {
                rb.isKinematic = false;
                rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
                rb.linearVelocity = fakeVelocity; rb.angularVelocity = fakeSpin;
                ForwardSpeed = Vector3.Dot(fakeVelocity, transform.forward);
                machine.Clear(); pedals.Reset(ForwardSpeed); fresh = true; steer = 0f;
                machine.SetIgnition(Ignition && !dry, true);
                rb.WakeUp();
            }
            else
            {
                fakeVelocity = rb.linearVelocity; fakeSpin = rb.angularVelocity; hasLast = false;
                fakeRpm = machine.engine.Rpm; fakeGear = Mathf.Max(1, machine.gearbox.Gear);
                rb.collisionDetectionMode = CollisionDetectionMode.Discrete;
                rb.isKinematic = true;
            }
            simulated = value;
        }
    }

    /// Speed, gear and revs of a car that traffic code moves, so sound and hand-over are right.
    void Follow(float dt)
    {
        Vector3 p = transform.position; Quaternion q = transform.rotation;
        if (hasLast && dt > 0f)
        {
            Vector3 v = (p - lastPos) / dt;
            fakeVelocity = v.sqrMagnitude < 70f * 70f ? Vector3.Lerp(fakeVelocity, v, 0.35f) : Vector3.zero;
            (q * Quaternion.Inverse(lastRot)).ToAngleAxis(out float deg, out Vector3 axis);
            if (deg > 180f) deg -= 360f;
            Vector3 s = float.IsInfinity(axis.x) ? Vector3.zero : axis * (deg * Mathf.Deg2Rad / dt);
            fakeSpin = s.sqrMagnitude < 25f ? Vector3.Lerp(fakeSpin, s, 0.35f) : Vector3.zero;
        }
        lastPos = p; lastRot = q; hasLast = true;

        float before = ForwardSpeed;
        ForwardSpeed = Vector3.Dot(fakeVelocity, transform.forward);
        SpeedKmh = fakeVelocity.magnitude * 3.6f;
        var box = machine.gearbox;
        float wheelRpm = Mathf.Abs(ForwardSpeed) / machine.wheels[0].rolling * EngineModel.ToRpm;
        if (fakeGear < box.Count && wheelRpm * box.Of(fakeGear) > box.UpAt(0.4f)) fakeGear++;
        else if (fakeGear > 1 && wheelRpm * box.Of(fakeGear - 1) < box.UpAt(0.4f) * 0.72f) fakeGear--;
        float idle = Ignition ? spec.idleRpm : 0f;
        fakeRpm = Mathf.Lerp(fakeRpm, Mathf.Max(idle, wheelRpm * box.Of(fakeGear)), 0.2f);
        float pull = dt > 0f ? (ForwardSpeed - before) / dt : 0f;
        fakeLoad = Mathf.Lerp(fakeLoad, driver == null ? 0f : Mathf.Clamp01(0.12f + pull * 0.3f + ForwardSpeed * 0.008f), 0.12f);
    }

    // ------------------------------------------------------------------ what you see
    void Update()
    {
        if (!ReferenceEquals(Game.PlayerCar, this)) return;
        bool dark = DayClock.Dark;
        if (dark != evening) { evening = dark; headLamps = dark; }               // in the evening the lamps go on by themselves, in the morning off
        if (GameInput.LightsDown) headLamps = !headLamps;
        if (Autopilot.On) return;                                                // it drives by itself: his keys do nothing
        if (GameInput.EngineDown && CarPapers.Of(this).wires <= 0f) Ignition = !Ignition;            // without the key there is nothing to turn
        if (GameInput.SignalLeftDown) Signal.Left();
        if (GameInput.SignalRightDown) Signal.Right();
        if (GameInput.HazardDown) Signal.Warn(!Signal.Hazard);
    }

    void LateUpdate()
    {
        if (!simulated) return;
        if (Signal.On) Signal.Step(Time.deltaTime, Vector3.Dot(rb.angularVelocity, transform.up) * Mathf.Rad2Deg, Mathf.Abs(ForwardSpeed));
        float step = Time.fixedDeltaTime;
        Show(step > 0f ? Mathf.Clamp01((Time.time - Time.fixedTime) / step) : 1f, Time.deltaTime);
    }

    /// Poses the wheels between the last two physics steps (t = 0..1), like the interpolated body, turns the steering wheel
    /// and sets the lamps. dt = time since the last picture.
    public void Show(float t, float dt = 1f)
    {
        if (!rig) return;
        Vector3 side = transform.right;
        float catchUp = 1f - Mathf.Exp(-14f * dt);
        for (int i = 0; i < 4; i++)
        {
            var w = machine.wheels[i];
            seenSteer[i] += (Mathf.Lerp(oldSteer[i], w.steer, t) - seenSteer[i]) * catchUp;           // the buttons snap, the eye wants a movement
            // The tyre stands on the ground you see, also while the springs are still busy with a kerb.
            float up = Mathf.Lerp(oldTravel[i] + oldOffset[i], w.travel + offset[i], t);
            rig.PoseWheel(i, Mathf.Clamp(up, -w.spring.droop, w.spring.bump + 0.05f), seenSteer[i], oldAngle[i] + turned[i] * t);
            if (bent[i] > 0f && rig.wheels[i]) rig.wheels[i].localRotation = Quaternion.Euler(0f, bent[i] * (i % 2 == 0 ? 0.35f : -0.35f), i % 2 == 0 ? -bent[i] : bent[i]) * rig.wheels[i].localRotation;
            // The arms keep the tyres more upright than the leaning body.
            if (!w.grounded || !rig.wheels[i]) continue;
            float lean = Mathf.Asin(Mathf.Clamp(-Vector3.Dot(side, w.contact.normal), -0.2f, 0.2f)) * Mathf.Rad2Deg;
            rig.wheels[i].localRotation = Quaternion.Euler(0f, 0f, lean * 0.6f) * rig.wheels[i].localRotation;
        }
        // The steering wheel follows the tyres the way arms turn it: it starts gently, and a short press moves it only a little.
        float want = Mathf.Lerp(oldSteer[0] + oldSteer[1], machine.wheels[0].steer + machine.wheels[1].steer, t) * 0.5f;
        want *= SteeringRatio / (1f + Mathf.Abs(want) / 70f);                            // full lock: about 150 degrees
        if (dt >= 0.5f) { hands = want; handSpeed = 0f; }
        else if (dt > 0f) hands = Mathf.SmoothDamp(hands, want, ref handSpeed, HandTime, FastestHands, dt);
        rig.TurnSteeringWheel(hands);

        Lamps l = Lamps.None;
        if (driver != null)
        {
            l = ExtraLamps;
            if (headLamps) l |= Lamps.Head | Lamps.Tail;
            if (controls.brake > 0.02f || machine.MotorBrakes) l |= Lamps.Brake;
            if (machine.Box.Gear < 0) l |= Lamps.Reverse;
            if (EngineOn) l |= Lamps.Day;
            l |= Signal.Lamps;
        }
        else if (Signal.Hazard) l = Signal.Lamps;                       // he left the car at the roadside with its hazard lights on
        rig.SetLamps(l);
    }

    Vector3 LeverPlace => transform.TransformPoint(0f, 0.6f, 0.3f);

    // ------------------------------------------------------------------ knocks
    void Sounds(float dt)
    {
        if (machine.Box.WentIn) Sfx.Play("gear_shift", LeverPlace, machine.ByHand ? 0.6f : 0.18f);
        if (machine.Ground) Sfx.Play("gear_grind", LeverPlace, 0.8f);
        bumpWait -= dt; kerbWait -= dt; grindWait -= dt;
        if (SpeedKmh < 4f) return;
        for (int i = 0; i < 4; i++)
        {
            var w = machine.wheels[i];
            if (!w.grounded) continue;
            if (w.off) { Grind(w); continue; }
            float hit = (w.travel - oldTravel[i]) / dt;
            if (kerbWait <= 0f && w.contact.climb > 0.3f && hit > 1f) { kerbWait = 0.12f; Sfx.Play("kerb", w.patch, Mathf.Clamp01(hit * 0.25f)); }
            else if (bumpWait <= 0f && w.travel > w.spring.bump * 0.85f && hit > 0.6f) { bumpWait = 0.3f; Sfx.Play("bump", w.patch, Mathf.Clamp01(hit * 0.3f)); }
        }
    }

    /// The brake disc of a lost wheel grinds over the road.
    void Grind(Wheel w)
    {
        if (grindWait > 0f || w.slideSpeed < 1.5f) return;
        grindWait = 0.06f;
        if (!w.contact.loose) CrashEffects.Sparks(w.patch, rb.linearVelocity * 0.45f, 2);
        if (!ReferenceEquals(this, Game.PlayerCar) && scrapeWait <= 0f) { scrapeWait = 0.3f; Sfx.Play("rub", w.patch, Mathf.Clamp01(w.slideSpeed * 0.03f)); }      // the player's car has a loop of its own in CarAudio
    }

    Vector3 before, spinBefore;               // speed and turn at the start of the physics step
    /// Speed at the start of this physics step: in a crash the one before the hit.
    public Vector3 SpeedBefore => before;

    void OnCollisionEnter(Collision c)
    {
        if (BreaksIt(c)) return;
        Knock(c, 0.6f); WakeOther(c);
    }

    /// Lamps, signs and trees give way to a fast car. The physics engine has just stopped the car as if they were walls,
    /// so it gets back the speed it had, minus what the breaking takes.
    bool BreaksIt(Collision c)
    {
        if (!simulated || c.rigidbody || c.contactCount == 0) return false;
        var p = c.GetContact(0);
        float into = Mathf.Abs(Vector3.Dot(before, p.normal));
        if (!Breakables.Hit(c.collider, p.point, before, into, out float keep)) return false;
        rb.linearVelocity = before * keep; rb.angularVelocity = spinBefore;
        Impact?.Invoke(new CarImpact { point = p.point, normal = p.normal, impulse = rb.mass * before.magnitude * (1f - keep), speed = into, other = c.collider });
        return true;
    }

    /// A car moved by traffic code has endless weight for the physics engine, so running into it would feel like a wall.
    /// It becomes a normal car in the same moment, and both cars share the push by their mass. (TrafficManager wakes nearly every
    /// car before it is touched; this is for the rest.)
    void WakeOther(Collision c)
    {
        if (!simulated || !c.rigidbody || !c.rigidbody.isKinematic || c.contactCount == 0) return;
        var other = c.rigidbody.GetComponent<CarController>();
        if (!other || other.simulated || c.impulse.magnitude < rb.mass * 0.3f) return;
        Vector3 p = Vector3.zero, n = c.GetContact(0).normal, push = c.impulse;
        for (int i = 0; i < c.contactCount; i++) p += c.GetContact(i).point / c.contactCount;
        if (Vector3.Dot(push, n) < 0f) push = -push;                                        // what this car got from the hit
        float mine = CrashShare(rb.mass, other.spec.mass);
        other.Simulated = true;
        rb.AddForceAtPosition(-push * (1f - mine), p, ForceMode.Impulse);
        other.rb.AddForceAtPosition(-push * mine, p, ForceMode.Impulse);
    }

    /// Part of the push a car really gets when the other one can move too (1 = the other is a wall).
    public static float CrashShare(float mass, float otherMass) => otherMass / (mass + otherMass);

    float leaned;

    /// The nose against a bin or a sign and the foot on the pedal: after a moment it falls over. Lamps, poles and trees hold.
    bool Topples(Collision c)
    {
        if (!simulated || c.rigidbody || c.contactCount == 0 || c.gameObject.layer != Layers.Prop) return false;
        bool back = Gear < 0; float foot = back ? Mathf.Max(input.brake, input.throttle) : input.throttle, dt = Time.fixedDeltaTime;
        leaned = foot > 0.15f && Mathf.Abs(ForwardSpeed) < 2.5f && c.impulse.magnitude > rb.mass * 0.4f * dt ? leaned + dt : 0f;
        if (leaned < 0.2f) return false;
        leaned = 0f;
        for (int i = 0; i < c.contactCount; i++) if (Breakables.Push(c.collider, c.GetContact(i).point, transform.forward * (back ? -1.5f : 1.5f))) return true;
        return false;
    }

    void OnCollisionStay(Collision c)
    {
        if (Topples(c)) return;
        scrapeWait -= Time.fixedDeltaTime;
        if (scrapeWait > 0f) return;
        Knock(c, 2.5f);
        if (c.contactCount == 0) return;
        var p = c.GetContact(0);
        float slide = Vector3.ProjectOnPlane(c.relativeVelocity, p.normal).magnitude;
        if (slide > 1.5f) { scrapeWait = 0.18f; if (!ReferenceEquals(this, Game.PlayerCar)) Sfx.Play("rub", p.point, Mathf.Clamp01(slide * 0.03f)); }   // the player's car has a loop of its own in CarAudio
    }

    void Knock(Collision c, float least)
    {
        if (Impact == null || c.contactCount == 0) return;
        var p = c.GetContact(0);
        Vector3 middle = Vector3.zero;
        for (int i = 0; i < c.contactCount; i++) middle += c.GetContact(i).point / c.contactCount;
        float impulse = c.impulse.magnitude, speed = Mathf.Max(Mathf.Abs(Vector3.Dot(c.relativeVelocity, p.normal)), impulse / Mathf.Max(1f, rb.mass));
        if (speed < least) return;
        Impact(new CarImpact { point = middle, normal = p.normal, impulse = impulse, speed = speed, other = c.collider });
    }
}
