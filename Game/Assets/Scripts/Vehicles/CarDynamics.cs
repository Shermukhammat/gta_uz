using UnityEngine;

/// How the body moves right now, as the physics engine has it. Axes are unit vectors, everything in world space.
public struct BodyState
{
    public Vector3 com, right, up, forward, velocity, angularVelocity;
}

/// Pedals and wheel after the driver logic (see PedalLogic): what the machine itself gets.
public struct CarControls
{
    public float throttle, brake;     // 0..1
    public float steer;               // degrees at the front wheels, + = right
    public float hold;                // 0..1 parking / hill-hold on all wheels
    public bool handbrake;
    public bool manual;               // the driver shifts: gear = place of the lever
    public int gear;
    public bool ownClutch;            // and he works the clutch too: clutch = pedal, 1 = pressed
    public float clutch;
}

/// One wheel: fixed numbers, the ground under it, and its state.
public class Wheel
{
    // fixed
    public bool front, left, driven;
    public Vector3 rest;              // wheel centre at rest, from the centre of mass, body axes
    public float radius, rolling;     // m: size of the tyre, and radius it rolls with
    public float inertia;             // kg m^2
    public float rollCentre;          // m above the ground where side forces reach the body
    public SuspensionCorner spring;
    public TyreSpec tyre;

    // set before every step
    public WheelContact contact;
    public SeenEdges edges;           // memory of the probe
    public float settle;              // m, fades out: lets a freshly placed car sink onto its springs without a jump

    // state
    public float steer;               // degrees
    public float travel;              // m above rest
    public float sink;                // m/s, how fast the wheel is being pushed up into the body
    public float speed;               // rad/s
    public float angle;               // degrees turned, for the picture
    /// Degrees per second for the picture: the visible tyre rolls on its own radius, so it never seems to slip.
    public float Turning => speed * rolling / radius * Mathf.Rad2Deg;
    public float load;                // N on the road
    public float along, side;         // N, tyre force on the car: forward and to the right
    public float slipRatio;           // + = pulling (wheel faster than the road), - = braking
    public float slipAngle;           // rad, + = the tyre slides to the right
    public float slideSpeed;          // m/s of the rubber over the road
    public float skid;                // 0 rolling .. 1 sliding
    public Vector3 patch;             // world point where the tyre touches
    public bool grounded;
    public float whole = 1f;          // grip left after a crash knocked it
    public bool off;                  // torn off: the car stands on the brake disc, which does not turn and grinds over the road
    public float tall;                // m, radius of the whole tyre

    // tyre twist (m), wheel frame. This is the "spring" of the tyre: it gives the delay when a force builds up,
    // and it holds the car still on a hill.
    internal float twistLong, twistSide;
    internal float sin, cos, brakeTorque, sidePrev, absRelease = 1f, vLong, vSide, rho;

    // the ground of the step before, and how much higher the new one is (m)
    internal bool hadGround;
    internal Vector3 oldPoint, oldNormal;
    internal float lift;
}

/// The whole car as a machine: suspension, tyres, engine, clutch, gearbox, differential and brakes.
/// One physics step is cut into inner steps of about 2.5 ms in which the body moves too. That keeps stiff parts
/// (tyres, clutch, wheel spin) calm at a 50 Hz physics rate, from standstill to top speed.
/// The result is one push and one twist for the rigid body. Plain class, no scene.
public class CarDynamics
{
    const float G = 9.81f, AirDensity = 1.2f;
    const float InnerStep = 0.0026f;
    const float MaxRho = 7f;                  // more slip than this changes nothing
    /// Slip angle (degrees) with the most side grip, front and rear. The front gives a little more: every family car
    /// first pushes wide instead of swinging its tail.
    public const float FrontBestSlip = 9f, RearBestSlip = 7.4f;
    /// m/s at which the spring pushes a hanging wheel down.
    public const float DropSpeed = 2.5f;

    public readonly Wheel[] wheels = { new Wheel(), new Wheel(), new Wheel(), new Wheel() };
    public readonly EngineModel engine = new EngineModel();
    public readonly AutoGearbox gearbox = new AutoGearbox();
    public readonly ManualGearbox manual = new ManualGearbox();
    /// The gearbox in use.
    public Gearbox Box => byHand ? manual : (Gearbox)gearbox;
    public bool ByHand => byHand;
    /// The motor of an electric car slows it down so much that its brake lamps must be on (1.3 m/s2, the rule for real ones).
    public bool MotorBrakes => engine.Electric && engine.Back * Mathf.Abs(Box.Of(Box.Gear)) > 0.105f * Mass * G * wheels[0].rolling;
    /// A gear ground and stayed out in the last step.
    public bool Ground => byHand && manual.Ground;

    public float Mass { get; private set; }
    public Vector3 CentreOfMass { get; private set; }     // from the car origin (on the ground between the wheels)
    public Vector3 Inertia { get; private set; }          // kg m^2 around right, up, forward
    public float Wheelbase { get; private set; }

    /// Result of the last Step, for Rigidbody.AddForce / AddTorque with ForceMode.Impulse. Gravity is not in it.
    public Vector3 Impulse { get; private set; }
    public Vector3 AngularImpulse { get; private set; }
    public float SideG { get; private set; }              // smoothed side acceleration, + = pushed to the right
    public float ClutchTorque { get; private set; }

    /// Easy driving for the player: how much better than real ones his tyres and brakes hold, 1 = like the real car. A phone has no
    /// steering wheel and no seat to feel the car with. The springs feel only a part of the extra force, so the body leans and
    /// dives like in a real car driven hard, and a tall van does not fall over. With help every car has anti-lock brakes.
    public float help = 1f;
    const float DiveFelt = 0.75f;                         // part of the extra force that the springs feel under braking
    const float LeanFelt = -0.2f;                         // the same in bends: nothing of it, and a little less than in the real car
    const float CalmLean = 1.5f;                          // N per m/s and kg: the body leans over once and stays, it does not rock
    float leanFelt;                                       // even less for tall and narrow cars

    /// Grip of all tyres right now, 1 = normal. A car that is pushed or was just hit slides and spins before its tyres hold again.
    public float footing = 1f;
    /// Part of its wheel load that the brakes of a standing car hold with, front and rear. More than the tyres can take = locked wheels.
    public float holdFront = 1.4f, holdRear = 1.4f;

    /// The help a player gets in this car. A bus stays a bus.
    public static float HelpFor(CarSpec s) => Mathf.Lerp(1.9f, 1.3f, (s.mass - 2500f) / 8000f);

    CarSpec spec;
    public float airDrag = 1f;        // more than 1 when parts of the body are missing
    float drag, clutchMax, held, behindClutch, restart, shudder;
    int drivenCount;
    bool rearDriven, byHand, ignition;

    // body during the inner steps
    Vector3 right, up, forward, vel, spin, moved, com0, impulse, twist;
    CarControls input;
    float rollingGrowth;

    /// wheelCentres: FL FR RL RR in car space with the car at rest (null = from the spec). tyreRadius: visible radius (0 = from the spec).
    public void Setup(CarSpec s, Vector3[] wheelCentres = null, float tyreRadius = 0f)
    {
        spec = s;
        Mass = s.mass;
        float radius = tyreRadius > 0.05f ? tyreRadius : s.wheelRadius;
        float front = s.wheelbase * 0.5f, rear = -front;
        // A rig without proper wheels (missing or all in one place) falls back to the numbers of the spec.
        if (wheelCentres != null && (wheelCentres[0].z + wheelCentres[1].z - wheelCentres[2].z - wheelCentres[3].z < s.wheelbase || wheelCentres[1].x - wheelCentres[0].x < 0.3f)) wheelCentres = null;
        if (wheelCentres != null)
        {
            front = (wheelCentres[0].z + wheelCentres[1].z) * 0.5f;
            rear = (wheelCentres[2].z + wheelCentres[3].z) * 0.5f;
        }
        Wheelbase = front - rear;
        float comZ = rear + Wheelbase * s.frontWeight;
        CentreOfMass = new Vector3(0f, s.cogHeight, comZ);

        // Mass is spread a bit closer to the middle than in a solid box of this size.
        float w = s.size.x, hgt = s.size.y, len = s.size.z;
        Inertia = new Vector3((len * len + hgt * hgt) * 0.72f, (len * len + w * w) * 0.76f, w * w + hgt * hgt) * (Mass / 12f);

        engine.Setup(s);
        gearbox.Setup(s); manual.Setup(s);
        drag = 0.5f * AirDensity * s.dragCd * s.frontalArea;
        clutchMax = engine.MaxTorque * 1.6f;
        rearDriven = s.drive != DriveType.FrontWheel;
        float tips = 0.25f * (s.trackFront + s.trackRear) / s.cogHeight;      // side acceleration (g) at which it would fall over
        leanFelt = Mathf.Clamp((0.8f * tips / (0.86f * s.grip) - 1f) / (HelpFor(s) - 1f), -0.4f, LeanFelt);
        drivenCount = s.drive == DriveType.AllWheel ? 4 : 2;

        float tyreMass = 1050f * radius * radius * s.tyreWidth;      // about 15 kg for a small car
        for (int i = 0; i < 4; i++)
        {
            var t = wheels[i];
            t.front = i < 2; t.left = i % 2 == 0;
            t.driven = s.drive == DriveType.AllWheel || (s.drive == DriveType.FrontWheel) == t.front;
            Vector3 centre = wheelCentres != null ? wheelCentres[i]
                : new Vector3((t.left ? -0.5f : 0.5f) * (t.front ? s.trackFront : s.trackRear), radius, t.front ? front : rear);
            t.rest = centre - CentreOfMass;
            t.radius = t.tall = radius; t.rolling = s.wheelRadius; t.off = false;
            t.inertia = 0.75f * tyreMass * radius * radius + 0.05f;
            float load = Mass * G * 0.5f * (t.front ? s.frontWeight : 1f - s.frontWeight);
            t.spring = SuspensionCorner.Create(load, t.front ? s.frequencyFront : s.frequencyRear, s.damping, s.travel);
            t.tyre = new TyreSpec
            {
                grip = s.grip, refLoad = t.front ? Mass * G * 0.25f : Mathf.Max(load, Mass * G * 0.25f), loadLoss = 0.11f,
                peakAngle = Mathf.Tan((t.front ? FrontBestSlip : RearBestSlip) * Mathf.Deg2Rad), peakRatio = 0.12f,
                relaxLong = 0.55f * radius, relaxSide = 1.1f * radius
            };
            t.rollCentre = s.cogHeight * (t.front ? 0.10f : rearDriven ? 0.34f : 0.24f);
        }
        Clear();
    }

    /// Forget all motion: car placed somewhere new, standing on its springs.
    public void Clear()
    {
        foreach (var w in wheels)
        {
            w.travel = w.settle = w.speed = w.twistLong = w.twistSide = w.sidePrev = w.along = w.side = 0f;
            w.slipRatio = w.slipAngle = w.slideSpeed = w.skid = w.steer = 0f; w.absRelease = 1f; w.load = w.spring.load; w.grounded = w.hadGround = false; w.edges = default;
        }
        SideG = 0f; ClutchTorque = 0f;
        gearbox.Select(1); manual.Put(0);
    }

    const float DiscSmaller = 0.13f;       // m: the brake disc reaches less far down than the tyre
    const float DiscGrip = 0.55f;          // steel on asphalt, compared to a tyre

    /// A wheel is torn off, or a new one is put on (off = false).
    public void TearOff(int i, bool off)
    {
        var w = wheels[i];
        w.off = off; w.radius = off ? Mathf.Max(0.12f, w.tall - DiscSmaller) : w.tall; w.whole = off ? DiscGrip : 1f;
        w.speed = w.twistLong = w.twistSide = w.sidePrev = 0f; w.hadGround = false; w.edges = default;
    }

    /// Somebody turns the key. instantly: the engine already runs (or is dead) without the starter motor.
    public void SetIgnition(bool on, bool instantly) { ignition = on; restart = 0f; engine.SetOn(on, instantly); }

    /// The automatic starts in first, whatever gear the last driver left in.
    public void FirstGear() => gearbox.Select(1);

    /// Wheels, gear and engine already turning at this road speed (hand-over from traffic).
    public void MatchSpeed(float forwardSpeed)
    {
        foreach (var w in wheels) w.speed = forwardSpeed / w.rolling;
        float wheelRpm = Mathf.Abs(forwardSpeed) / wheels[0].rolling * EngineModel.ToRpm;
        gearbox.Select(forwardSpeed < -0.5f ? -1 : gearbox.GearFor(wheelRpm, 0.3f));
        engine.MatchRpm(wheelRpm * Mathf.Abs(gearbox.Of(gearbox.Gear)));
    }

    public float SteerAngle => (wheels[0].steer + wheels[1].steer) * 0.5f;

    // ------------------------------------------------------------------ one physics step
    public void Step(float dt, in BodyState body, in CarControls controls)
    {
        input = controls;
        if (input.manual != byHand) ChangeOver(body);
        int count = Mathf.Clamp(Mathf.CeilToInt(dt / InnerStep), 4, 24);
        float h = dt / count;

        com0 = body.com; moved = Vector3.zero; impulse = twist = Vector3.zero;
        right = body.right; up = body.up; forward = body.forward; vel = body.velocity; spin = body.angularVelocity;

        float roadSpeed = Vector3.Dot(vel, forward);
        if (spec.limiter > 0f) input.throttle *= Mathf.Clamp01((spec.limiter / 3.6f + 0.5f - roadSpeed) / 1f);      // fast cars are held at a speed by their electronics
        StepGearbox(dt, roadSpeed);
        SetSteering();
        SetBrakes();
        rollingGrowth = 1f + roadSpeed * roadSpeed / 2600f;           // tyres get harder to roll at speed
        foreach (var w in wheels) FeelGround(w);

        for (int k = 0; k < count; k++) Inner(h, dt, 1f - (k + 1f) / count);

        Impulse = impulse; AngularImpulse = twist;
        float g = Vector3.Dot(impulse, right) / (Mass * dt * G);
        SideG += (g - SideG) * Mathf.Clamp01(dt * 8f);
        foreach (var w in wheels) Report(w, dt);
        WatchEngine(dt);
    }

    /// From automatic to manual or back while driving: the gear that fits is already in.
    void ChangeOver(in BodyState body)
    {
        byHand = input.manual;
        float rpm = Vector3.Dot(body.velocity, body.forward) / wheels[0].rolling * EngineModel.ToRpm;
        if (byHand) manual.Put(Mathf.Abs(rpm) < 20f ? 0 : gearbox.Gear);
        else gearbox.Select(manual.Gear < 0 ? -1 : gearbox.GearFor(Mathf.Abs(rpm), input.throttle));
    }

    /// With a clutch pedal the engine stalls when it is dragged down too far. It starts again by itself as soon as nothing
    /// holds it (about 0.8 s until it runs), or when the rolling car turns it fast enough.
    void WatchEngine(float dt)
    {
        if (!ignition) return;
        bool free = !byHand || manual.Open;
        if (engine.On)
        {
            restart = 0f;
            bool dying = engine.Rpm < engine.Idle * 0.42f && behindClutch < engine.Idle * 0.7f;       // else the rolling car pulls it up again
            if (byHand && input.ownClutch && !engine.Starting && held > 0.05f && dying) engine.SetOn(false, false);
        }
        else if (free) { restart += dt; if (restart > 0.08f) engine.SetOn(true, false); }
        else { restart = 0f; if (engine.Rpm > engine.Idle * 0.7f) engine.Catch(); }
    }

    /// Bumps, kerbs and joints: the ground under the tyre is higher or lower than the old one would be here.
    /// The difference comes in during the step, so the damper feels it as speed and the car gets a jolt, not a jump.
    void FeelGround(Wheel w)
    {
        w.lift = 0f;
        if (w.contact.hit && w.hadGround)
        {
            float now = Height(w, w.contact.point, w.contact.normal), before = Height(w, w.oldPoint, w.oldNormal);
            w.lift = Mathf.Clamp(now - Mathf.Max(before, -w.spring.droop), -0.12f, 0.12f);
        }
        w.hadGround = w.contact.hit; w.oldPoint = w.contact.point; w.oldNormal = w.contact.normal;
    }

    /// Wheel height above rest at which the tyre stands on this plane.
    float Height(Wheel w, Vector3 point, Vector3 normal) =>
        (w.radius - Vector3.Dot(com0 + moved + right * w.rest.x + up * w.rest.y + forward * w.rest.z - point, normal)) / Mathf.Max(0.3f, Vector3.Dot(up, normal));

    void StepGearbox(float dt, float roadSpeed)
    {
        float worst = 0f;
        foreach (var w in wheels) if (w.driven && w.grounded) worst = Mathf.Max(worst, Mathf.Abs(w.slipRatio));
        float wheelRpm = Mathf.Abs(roadSpeed) / wheels[0].rolling * EngineModel.ToRpm;
        bool hold = Mathf.Abs(SideG) > 0.5f * help || worst > 0.3f || input.handbrake;
        if (byHand) manual.Step(dt, input.gear, input.ownClutch, input.clutch, roadSpeed, roadSpeed / wheels[0].rolling * EngineModel.ToRpm);
        else gearbox.Step(dt, wheelRpm, input.throttle, input.brake, hold, engine.Limiting);
        held = 0f;
    }

    /// The inner wheel turns more than the outer one.
    void SetSteering()
    {
        float d = input.steer * Mathf.Deg2Rad, tan = Mathf.Tan(d);
        for (int i = 0; i < 2; i++)
        {
            float inner = wheels[i].rest.x * tan / Wheelbase * 0.7f;            // 70 % Ackermann
            float a = Mathf.Atan(tan / (1f - inner));
            wheels[i].steer = a * Mathf.Rad2Deg; wheels[i].sin = Mathf.Sin(a); wheels[i].cos = Mathf.Cos(a);
        }
        wheels[2].sin = wheels[3].sin = 0f; wheels[2].cos = wheels[3].cos = 1f;
    }

    void SetBrakes()
    {
        foreach (var w in wheels)
        {
            if (w.off) { w.brakeTorque = 1e5f; continue; }
            float t = spec.brakeForce * 0.5f * (w.front ? spec.brakeFront : 1f - spec.brakeFront) * w.rolling * input.brake * help;
            // Brake pressure valve: the light rear axle must not lock before the front one.
            if (!w.front) t = Mathf.Min(t, 0.78f * w.tyre.grip * help * Mathf.Max(w.load, w.spring.load * 0.2f) * w.rolling);
            if (!w.front && input.handbrake) t += spec.handbrakeForce * 0.5f * w.rolling;
            t += input.hold * (w.front ? holdFront : holdRear) * w.spring.load * w.rolling;
            w.brakeTorque = t;
        }
    }

    // ------------------------------------------------------------------ one inner step
    /// left = part of the physics step that is still to come (1 .. 0).
    void Inner(float h, float dt, float left)
    {
        // Springs: how far is every wheel pressed up, and how fast.
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i];
            Vector3 n = w.contact.normal;
            float upn = w.contact.hit ? Vector3.Dot(up, n) : 0f;
            if (upn < 0.3f) { Hang(w, h); continue; }
            float x = Height(w, w.contact.point, n) - w.lift * left;
            if (x <= -w.spring.droop) { Hang(w, h); continue; }

            Vector3 patch = right * w.rest.x + up * (w.rest.y + x) + forward * w.rest.z - n * w.radius;
            Vector3 v = vel + Vector3.Cross(spin, patch);
            // Marks and smoke start where the tyre is at the start of the step: that is what the picture shows.
            if (impulse.sqrMagnitude == 0f || !w.grounded) w.patch = com0 + moved + patch;
            w.travel = x; w.grounded = true;
            float fall = -Vector3.Dot(v, n) / upn;
            w.sink = fall;
            w.load = w.spring.Force(x - w.settle, fall + w.lift / dt, fall);
        }
        float still = (help - 1f) * CalmLean * Mass;
        AntiRoll(wheels[0], wheels[1], spec.antiRollFront, still);
        AntiRoll(wheels[2], wheels[3], spec.antiRollRear, still);

        Vector3 force = vel * (-drag * airDrag * vel.magnitude), torque = Vector3.zero;
        for (int i = 0; i < 4; i++) if (wheels[i].grounded) Tyre(wheels[i], h, ref force, ref torque);

        Driveline(h);

        // Move the body so the next inner step sees the new speed.
        vel += (force / Mass + new Vector3(0f, -G, 0f)) * h;
        spin += (right * (Vector3.Dot(torque, right) / Inertia.x) + up * (Vector3.Dot(torque, up) / Inertia.y)
               + forward * (Vector3.Dot(torque, forward) / Inertia.z)) * h;
        moved += vel * h;
        right += Vector3.Cross(spin, right) * h; up += Vector3.Cross(spin, up) * h; forward += Vector3.Cross(spin, forward) * h;
        impulse += force * h; twist += torque * h;
    }

    static void Hang(Wheel w, float h)
    {
        w.grounded = false; w.load = w.along = w.side = w.sidePrev = w.twistLong = w.twistSide = w.rho = 0f;
        w.travel = Mathf.MoveTowards(w.travel, -w.spring.droop, DropSpeed * h);
    }

    static void AntiRoll(Wheel l, Wheel r, float stiffness, float still)
    {
        float f = stiffness * (Mathf.Max(l.travel, -l.spring.droop) - Mathf.Max(r.travel, -r.spring.droop));
        if (still > 0f && l.grounded && r.grounded) f += Mathf.Clamp(still * (l.sink - r.sink), -0.35f * l.spring.load, 0.35f * l.spring.load);      // a kerb under one wheel is not passed on
        if (l.grounded) l.load = Mathf.Max(0f, l.load + f);
        if (r.grounded) r.load = Mathf.Max(0f, r.load - f);
    }

    void Tyre(Wheel w, float h, ref Vector3 force, ref Vector3 torque)
    {
        Vector3 n = w.contact.normal;
        Vector3 patch = right * w.rest.x + up * (w.rest.y + w.travel) + forward * w.rest.z - n * w.radius;
        Vector3 v = vel + Vector3.Cross(spin, patch);
        Vector3 ahead = right * w.sin + forward * w.cos;
        ahead = (ahead - n * Vector3.Dot(ahead, n)).normalized;
        Vector3 across = Vector3.Cross(n, ahead);

        float vLong = Vector3.Dot(v, ahead), vSide = Vector3.Dot(v, across), tread = w.speed * w.rolling;
        float slide = vLong - tread, pace = Mathf.Max(Mathf.Abs(vLong), Mathf.Abs(tread));

        // The tyre twists until the rubber keeps up with the road. Rolling lets go of the old twist.
        float scale = TyreModel.SlipScale(w.contact.loose);
        float relaxL = w.tyre.relaxLong, relaxS = w.tyre.relaxSide;
        w.twistLong = (w.twistLong + slide * h) / (1f + pace * h / relaxL);
        w.twistSide = (w.twistSide + vSide * h) / (1f + pace * h / relaxS);
        float sx = w.twistLong / (relaxL * w.tyre.peakRatio * scale), sy = w.twistSide / (relaxS * w.tyre.peakAngle * scale);
        float rho = Mathf.Sqrt(sx * sx + sy * sy);
        if (rho > MaxRho) { float k = MaxRho / rho; sx *= k; sy *= k; w.twistLong *= k; w.twistSide *= k; rho = MaxRho; }

        // With the handbrake pulled the rear tyres get no help: the tail shall swing round.
        float boost = !w.off && (w.front || !input.handbrake) ? help : 1f;
        float lean = (1f + (boost - 1f) * leanFelt) / boost, dive = (1f + (boost - 1f) * DiveFelt) / boost;

        // Weight that goes through the suspension arms instead of the springs when the car corners.
        float track = Mathf.Abs(w.rest.x) * 2f;
        var other = wheels[w.front ? (w.left ? 1 : 0) : (w.left ? 3 : 2)];
        float arms = (w.sidePrev + other.sidePrev) * lean * w.rollCentre / track;
        float load = Mathf.Max(0f, w.load + (w.left ? arms : -arms));

        float most = TyreModel.Friction(w.tyre, load) * w.contact.grip * load * boost * w.whole * footing;
        float g = rho > 1e-3f ? TyreModel.Curve(rho, w.contact.loose) * most / rho : TyreModel.Stiffness(w.contact.loose) * most;
        float fx = -g * sx, fy = -g * sy;

        // Close to standstill the twist is a spring, and a spring needs a damper.
        float calm = 1f / (1f + pace * pace * 2f);
        if (calm > 0.02f)
        {
            float mass = w.spring.load / G;
            float damp = w.speed == 0f ? 36f * mass : Mathf.Min(36f * mass, 0.4f * w.inertia / (w.rolling * w.rolling * h));
            fx -= calm * slide * damp;
            fy -= calm * vSide * 28f * mass;
            float f = Mathf.Sqrt(fx * fx + fy * fy);
            if (f > most && f > 0f) { fx *= most / f; fy *= most / f; }
        }
        w.along = fx; w.side = fy; w.sidePrev = fy; w.vLong = vLong; w.vSide = vSide; w.rho = rho;

        // The help acts higher up, near the centre of mass: it moves the car but does not tip it.
        float tall = -Vector3.Dot(patch, n);
        Vector3 low = n * w.load - ahead * (w.load * w.contact.climb * 0.6f), pull = ahead * fx, high = across * fy;
        force += low + pull + high;
        torque += Vector3.Cross(patch, low) + Vector3.Cross(patch + n * (tall * (1f - dive)), pull)
                + Vector3.Cross(patch + n * (w.rollCentre + (tall - w.rollCentre) * (1f - lean)), high);
    }

    /// Engine, clutch, gears, open differential, brakes: all the turning parts.
    void Driveline(float h)
    {
        float wheelSpeed = 0f, wheelAccel = 0f, wheelInertia = 1f;
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i];
            if (!w.driven) continue;
            wheelSpeed += w.speed / drivenCount; wheelInertia = w.inertia;
            if (!w.off) wheelAccel -= w.along * w.rolling / w.inertia / drivenCount;
        }
        Box.Work(engine, wheelSpeed, input.throttle, clutchMax, h, out float ratio, out float gas, out float grip);
        if (ratio == 0f || (!byHand && (!engine.On || input.hold > 0.5f))) grip = 0f;
        if (input.handbrake && rearDriven && !(byHand && input.ownClutch)) grip = 0f;           // nobody pulls it without pressing the clutch
        float outer = wheelSpeed * ratio, outerAccel = wheelAccel * ratio, share = grip / clutchMax;
        float eff = ClutchTorque >= 0f ? spec.efficiency : 1f / spec.efficiency;                // the losses help the engine to brake
        held = Mathf.Max(held, share); behindClutch = outer * EngineModel.ToRpm;
        float engineTorque = engine.Torque(gas, h) + Shudder(gas, share, h);

        // Torque that would make both sides turn at the same speed at the end of this step, limited by what the clutch holds.
        float clutch = 0f;
        if (grip > 0f)
        {
            float ie = engine.Inertia;
            float want = ((engine.Speed - outer) / h + engineTorque / ie - outerAccel) / (1f / ie + ratio * ratio * eff / (drivenCount * wheelInertia));
            clutch = Mathf.Clamp(want, -grip, grip);
        }
        ClutchTorque = clutch;
        engine.Turn(engineTorque - clutch, h);

        float drive = clutch * ratio * eff / drivenCount, front = 1f;
        if (drivenCount == 4)                                                                   // all wheels pull: the axle that carries more gets more
        {
            float f = wheels[0].load + wheels[1].load, all = f + wheels[2].load + wheels[3].load;
            if (all > 1f) front = 2f * Mathf.Clamp(f / all, 0.3f, 0.7f);
        }
        for (int i = 0; i < 4; i++)
        {
            var w = wheels[i];
            float t = (w.driven ? drive * (w.front ? front : 2f - front) : 0f) - w.along * w.rolling;
            w.speed += t / w.inertia * h;
            // Brakes and rolling resistance can stop a wheel but never turn it backwards.
            float stop = (w.brakeTorque * AntiLock(w, h) + w.contact.rolling * rollingGrowth * w.load * w.rolling + 0.6f) / w.inertia * h;
            w.speed = Mathf.Abs(w.speed) <= stop ? 0f : w.speed - Mathf.Sign(w.speed) * stop;
        }
    }

    /// An engine that is dragged below its good range in a higher gear, or below idle in first, does not turn evenly any more:
    /// the whole car shakes a little.
    float Shudder(float gas, float share, float h)
    {
        if (!byHand || share < 0.25f || !engine.On || engine.Starting) return 0f;
        float from = engine.Idle * (manual.Gear > 1 ? 1.32f : 0.92f), deep = Mathf.Clamp01((from - engine.Rpm) / (engine.Idle * 0.38f));
        if (deep <= 0f) return 0f;
        shudder = Mathf.Repeat(shudder + h * 7.5f, 1f);
        return Mathf.Sin(shudder * 2f * Mathf.PI) * engine.MaxTorque * 0.42f * deep * (0.3f + 0.7f * gas);
    }

    /// Anti-lock: lets the brake go when the tyre slips more than its best, then presses again.
    float AntiLock(Wheel w, float h)
    {
        if (w.off || (!spec.abs && help <= 1f) || input.brake < 0.05f || Mathf.Abs(w.vLong) < 2f || (input.handbrake && !w.front)) { w.absRelease = 1f; return 1f; }
        bool slipping = w.vLong * w.speed >= 0f && Mathf.Abs(w.speed * w.rolling) < Mathf.Abs(w.vLong) * (1f - w.tyre.peakRatio * TyreModel.SlipScale(w.contact.loose) * 1.25f);
        w.absRelease = Mathf.Clamp(w.absRelease + (slipping ? -28f : 9f) * h, 0.05f, 1f);
        return w.absRelease;
    }

    // ------------------------------------------------------------------ what others see
    static void Report(Wheel w, float dt)
    {
        w.angle = Mathf.Repeat(w.angle + w.Turning * dt, 360f);
        if (!w.grounded) { w.slipRatio = w.slipAngle = w.slideSpeed = w.skid = 0f; return; }
        float tread = w.speed * w.rolling, pace = Mathf.Max(Mathf.Abs(w.vLong), Mathf.Abs(tread));
        w.slipRatio = pace > 0.3f ? (tread - w.vLong) * (w.vLong < 0f ? -1f : 1f) / Mathf.Max(pace, 1f) : 0f;
        w.slipAngle = Mathf.Abs(w.vLong) > 0.3f || Mathf.Abs(w.vSide) > 0.3f ? Mathf.Atan2(w.vSide, Mathf.Abs(w.vLong)) : 0f;
        float dx = w.vLong - tread;
        w.slideSpeed = Mathf.Sqrt(dx * dx + w.vSide * w.vSide);
        float k = Mathf.Clamp01((w.rho - 0.85f) / 1.9f);
        w.skid = k * (2f - k) * Mathf.Clamp01((w.slideSpeed - 0.25f) / 1.25f);
    }
}
