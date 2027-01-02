using System;
using UnityEngine;

/// What the pilot does. pitch: 1 = nose up. roll: 1 = to the right.
public struct JetInput
{
    public float pitch, roll, throttle;
    public float rise;                  // standing on its jets: 1 = up, -1 = down, 0 = stay at this height
    public bool burner, brake;
    public bool stunt;                  // free rolls and loops, the jet does not level itself
}

/// The numbers of one kind of jet. Speeds in m/s.
[Serializable]
public class JetNumbers
{
    public float liftOff = 62f;         // from here the wings carry the whole jet
    public float cruise = 125f;         // full throttle
    public float top = 205f;            // with afterburner
    public float push = 12f;            // m/s2 at full throttle
    public float turn = 27f;            // degrees a second in a full bank
    public float rollRate = 130f;       // degrees a second
    public float stand = 2f;            // height of the middle of the jet over the ground, standing on its wheels
    public float bank = 72f;            // the most it leans
    public float climb = 55f;           // the steepest way up and down
    public float ease = 1f;             // how quickly it answers the stick: 1 = a fighter
    public float spool = 1.2f;          // seconds from no gas to full gas
    public float load = 7f;             // times its own weight in the hardest turn
    public float brakes = 13f;          // m/s2 on the ground
    public float pull = 0.3f;           // how much tighter it turns when he pulls the stick in the turn
    public float bleed = 7f;            // m/s2 that a turn with seven times its weight costs
    public float early = 0f;            // metres before the edge of the world where it turns back: wide turns need more room
    public bool heavy;                  // an airliner: no afterburner, no loops
    public bool hovers;                 // has a fan and a nozzle that turns down: straight up, straight down, and standing in the air

    /// A big passenger plane: slow and calm. Turns tighter than a real one, the land is only six kilometres wide.
    public static JetNumbers Liner(float stand) => new JetNumbers
    {
        stand = stand, liftOff = 64f, cruise = 120f, top = 120f, push = 4.6f, turn = 10f, rollRate = 26f, bank = 38f, climb = 17f, ease = 0.38f, spool = 3.2f, load = 2.6f, pull = 0.1f,
        brakes = 6.5f, early = 450f, heavy = true
    };
}

/// The flight of a jet, made for a thumb on a phone: the nose goes where the stick points, let go and it flies level again.
/// Knows nothing of the scene, so it can be tested without playing.
public partial class JetFlight
{
    public const float Gravity = 9.81f;
    public const float HardLanding = 11f;                     // m/s down: more breaks the jet
    public const float Low = 25f;                             // with the wheels up it stays this far above the ground and the roofs by itself

    public readonly JetNumbers numbers;
    public Vector3 position, velocity;
    public float heading, pitch, bank;                        // degrees. pitch up and bank to the right are positive
    public bool grounded, gearDown = true;
    /// Turns this way by itself instead of following the stick (edge of the world). NaN = off.
    public float forcedHeading = float.NaN;
    public float ceiling = 1500f;                             // height above the ground where the climb ends
    /// What the engines give, 0..1: follows the lever with a little delay.
    public float Power { get; private set; }
    /// The afterburner, 0..1.
    public float Burner { get; private set; }

    /// How many times his own weight the pilot feels. 1 = level flight.
    public float Load { get; private set; } = 1f;
    /// How far the nose looks above the way it flies, in degrees: the slower and the harder the turn, the more.
    public float Alpha { get; private set; }

    /// Where the ailerons and the tail planes are, -1..1: what he, or the help, does with the stick.
    public float Aileron { get; private set; }
    public float Elevator { get; private set; }

    float rollSpeed, pitchSpeed, pulling;

    public JetFlight(JetNumbers n) => numbers = n;

    public Quaternion Rotation => Quaternion.Euler(-pitch, heading, -bank);
    /// How it is seen: the nose a little above its way, as the wings need it.
    public Quaternion Attitude => Rotation * Quaternion.Euler(-Alpha, 0f, 0f);
    public Vector3 Forward => Rotation * Vector3.forward;
    public float Speed => velocity.magnitude;
    /// 1 = the wings carry the jet.
    public float Lift { get { float s = Mathf.Max(0f, Vector3.Dot(velocity, Forward)) / Off; return Mathf.Clamp01(s * s); } }
    public bool Stalling => !grounded && Carried < 0.8f;
    /// The warning before it: little more speed than the wings need.
    public bool Slow => !grounded && Jets <= 0f && Speed < Off * 1.02f;
    public float HeightOver(float ground) => position.y - numbers.stand - ground;
    /// The gas that keeps this speed, the way the nose points now.
    public float Hold(float speed)
    {
        return Mathf.Clamp01((Drag(speed) + Forward.y * Gravity * Weight + (gearDown ? 1.2f * Mathf.Clamp01(speed / 60f) : 0f)) / numbers.push);
    }
    const float Weight = 0.8f;                                // how much of its weight a climb costs. A real one pays all of it

    /// The air against it, m/s2. Without gas it glides about eight metres for each one it sinks.
    float Drag(float v) { float x = v / numbers.cruise; return numbers.push * x * x * Mathf.Min(1f, x * x); }
    float Thrust => dead || dry ? 0f : Mathf.Lerp(Power * numbers.push, Drag(numbers.top), Burner);

    public void Place(Vector3 wheels, float yaw)
    {
        position = wheels + Vector3.up * numbers.stand; velocity = Vector3.zero;
        heading = yaw; pitch = bank = rollSpeed = pitchSpeed = Power = Burner = Alpha = pulling = 0f; Load = 1f; Mend(); grounded = gearDown = true; forcedHeading = float.NaN; Hover = false; Jets = turning = 0f;
    }

    /// One step. ground = height of the ground below. ahead = the highest ground it reaches in the next two seconds, room = free metres before it: only the help
    /// looks at them. False = the jet hit it too hard and is broken.
    public bool Step(float dt, JetInput i, float ground, float ahead = float.MinValue, float room = 1e9f)
    {
        if (dt <= 0f) return true;
        if (numbers.heavy) i.burner = i.stunt = false;
        if (OnJets(dt, i, ground, Mathf.Max(ground, ahead), room)) { position += velocity * dt; Feel(dt, 0f, ground); return Touch(ground, dt); }
        if (dead || dry) { i.throttle = 0f; i.burner = false; }
        Power = Mathf.MoveTowards(Power, i.burner ? 1f : i.throttle, dt / numbers.spool); Burner = Mathf.MoveTowards(Burner, i.burner ? 1f : 0f, dt * 2.5f);
        if (grounded) Taxi(dt, i); else Fly(dt, i, ground, Mathf.Max(ground, ahead));
        Push(dt, i);
        position += velocity * dt;
        return Touch(ground, dt);
    }

    void Fly(float dt, JetInput i, float ground, float highest)
    {
        Aileron = Elevator = 0f; if (spins) { Tumble(dt); Feel(dt, 2f, ground); return; }
        float air = Mathf.Clamp01(Speed / (numbers.liftOff * 0.7f)), v = Mathf.Max(30f, Speed), m = Speed / Off;    // slow air, weak rudders
        float hard = i.stunt ? 1f : Mathf.Lerp(0.8f, 1f, pulling), most = Mathf.Min(numbers.load, 2.4f * m * m * hard) * Gravity / v * Mathf.Rad2Deg;                                      // degrees a second: more the pilot or the wings do not stand
        bool turningBack = !float.IsNaN(forcedHeading);
        if (turningBack)
        {
            i.roll = Mathf.Clamp(Mathf.DeltaAngle(heading, forcedHeading) / 25f, -1f, 1f); i.stunt = false;
            if (i.pitch < 0f) i.pitch *= 0.3f;
        }
        float wantRoll, wantPitch;
        if (i.stunt)
        {
            wantRoll = i.roll * numbers.rollRate + lame * 45f;
            Ease(ref rollSpeed, wantRoll * air, dt); Ease(ref pitchSpeed, i.pitch * Mathf.Min(55f, most * 1.3f) * (i.pitch > 0f ? 1f : 0.5f) * air, dt);
            // Real rotations about the jet's own axes, so loops and rolls work in every position.
            Set(Rotation * Quaternion.Euler(-pitchSpeed * dt, 0f, -rollSpeed * dt));
            // Too slow: the wings let go and the nose falls into the wind.
            if (Stalling && Speed > 1f) Set(Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Forward, velocity.normalized + Vector3.down * 0.35f), (0.8f - Lift) * 1.6f * dt) * Rotation);
            Aileron = i.roll; Elevator = i.pitch; pulling = 0f; Feel(dt, pitchSpeed * Mathf.Deg2Rad * v / Gravity + (Rotation * Vector3.up).y, ground);
        }
        else
        {
            float toBank = i.roll * numbers.bank + lame * 11f, toPitch = i.pitch * numbers.climb, ease = numbers.ease;
            float over = HeightOver(ground) - ceiling;
            // Pulled in a turn the stick makes the turn tighter; what is left of it lifts the nose.
            Ease(ref pulling, Mathf.Clamp01(i.pitch), dt); float lean = Mathf.Clamp01(Mathf.Abs(bank) / 75f);
            if (toPitch > 0f) toPitch *= Mathf.Cos(bank * Mathf.Deg2Rad);
            if (over > -150f) toPitch = Mathf.Min(toPitch, Mathf.Lerp(numbers.climb, -4f, (over + 150f) / 150f));
            // It never climbs until it falls: with too little speed the nose comes down just as far as it takes to keep flying.
            float spare = (Thrust - Drag(v) - (gearDown ? 1.2f : 0f)) / (Gravity * Weight);
            if (!numbers.hovers || Jets <= 0f) toPitch = Mathf.Min(toPitch, Mathf.Asin(Mathf.Clamp(spare, -0.3f, 1f)) * Mathf.Rad2Deg + (m - 1.06f) * 130f);
            if (Stalling) toPitch = Mathf.Min(toPitch, Mathf.Lerp(-12f, 10f, Lift / 0.8f));             // the nose drops until it is fast again
            else Help(HeightOver(highest), ref toPitch, ref toBank);
            wantRoll = Mathf.Clamp((toBank - bank) * 2.6f * ease, -numbers.rollRate, numbers.rollRate);
            wantPitch = Mathf.Clamp((toPitch - pitch) * 2.4f * ease, -48f * ease, 48f * ease);
            rollSpeed = Mathf.MoveTowards(rollSpeed, wantRoll * air, 420f * ease * ease * dt);          // the wings have weight
            Ease(ref pitchSpeed, wantPitch * air, dt * ease);
            bank += rollSpeed * dt; pitch = Mathf.Clamp(pitch + pitchSpeed * dt, -89f, 89f);
            Aileron = Mathf.Clamp(wantRoll / numbers.rollRate, -1f, 1f); Elevator = Mathf.Clamp(wantPitch / (48f * ease) + 0.55f * pulling * lean, -1f, 1f);
            // Banked wings pull the jet round: the faster, the wider, or the pilot would faint.
            float round = Mathf.Sin(bank * Mathf.Deg2Rad) / Mathf.Sin(numbers.bank * Mathf.Deg2Rad) * Mathf.Min(numbers.turn * (1f + numbers.pull * pulling * lean), most) * air * Mathf.Cos(pitch * Mathf.Deg2Rad);
            heading = Mathf.Repeat(heading + round * dt, 360f);
            float side = round * Mathf.Deg2Rad * v / Gravity, up = Mathf.Cos(pitch * Mathf.Deg2Rad) + pitchSpeed * Mathf.Deg2Rad * v / Gravity;
            Feel(dt, Mathf.Sqrt(side * side + up * up) * (up < 0f && Mathf.Abs(side) < 1f ? -1f : 1f), ground);
        }
    }

    /// What the pilot feels, and how far the nose has to look up for it.
    void Feel(float dt, float load, float ground)
    {
        Load = Mathf.Lerp(Load, grounded || Jets > 0.5f ? 1f : load, 1f - Mathf.Exp(-9f * dt));
        float m = Mathf.Max(0.75f, Speed / numbers.liftOff), want = grounded ? 0f : Mathf.Clamp(Load * 9f / (m * m), -5f, 15f) * (1f - Jets) * (numbers.heavy ? 0.6f : 1f);
        if (HeightOver(ground) < 12f) want = Mathf.Min(want, Mathf.Max(0f, 11f - pitch));                                       // the tail stays off the runway
        Alpha = Mathf.Lerp(Alpha, want, 1f - Mathf.Exp(-(grounded ? 1.8f : 5f) * dt));
    }

    /// The jet cannot be pushed into the ground (real fighters have this too). Wheels up: it pulls out above Low by itself and climbs over what
    /// stands in the way. Wheels down: the lower, the slower it sinks, and the wings stay nearly level, so every landing is soft.
    void Help(float h, ref float toPitch, ref float toBank)
    {
        if (!gearDown)
        {
            // Down: what it can still stop above Low, after the moment it needs to react. Below Low: up again in a good second.
            float pull = 30f * numbers.ease, wait = pull * 0.4f / numbers.ease, over = h - Low;
            float fall = over > 0f ? Mathf.Sqrt(wait * wait + 2f * pull * over) - wait : over / 1.2f;
            toPitch = Mathf.Max(toPitch, Mathf.Min(-Mathf.Asin(Mathf.Clamp(fall / Mathf.Max(20f, Speed), -1f, 1f)) * Mathf.Rad2Deg, numbers.climb * 0.8f));
        }
        else if (h < 60f)
        {
            float sink = 1.5f + 0.18f * Mathf.Max(0f, h), most = Mathf.Min(numbers.bank, Mathf.Lerp(12f, 40f, h / 60f));
            toPitch = Mathf.Max(toPitch, -Mathf.Asin(Mathf.Clamp01(sink / Mathf.Max(20f, Speed))) * Mathf.Rad2Deg);
            toBank = Mathf.Clamp(toBank, -most, most);
        }
    }

    void Taxi(float dt, JetInput i)
    {
        float v = Vector3.Dot(velocity, Forward);
        float steer = Mathf.Lerp(38f, 5f, Mathf.InverseLerp(4f, 60f, v)) * Mathf.Clamp01(Mathf.Abs(v) / 4f) * (Lies ? 0.12f : 1f);
        heading = Mathf.Repeat(heading + i.roll * steer * dt, 360f);
        bank = Mathf.MoveTowards(bank, 0f, 60f * dt); rollSpeed = pulling = 0f; Feel(dt, 1f, position.y - numbers.stand);
        float nose = !Lies && v > numbers.liftOff * 0.72f ? Mathf.Max(0f, i.pitch) * 13f : 0f;
        Aileron = i.roll; Elevator = i.pitch; pitchSpeed = 0f; pitch = Mathf.MoveTowards(pitch, nose, 16f * dt);
    }

    void Push(float dt, JetInput i)
    {
        Vector3 f = Forward;
        float v = velocity.magnitude, along = Vector3.Dot(velocity, f), lift = Lift;
        if (grounded) along = v * Mathf.Sign(along);           // the wheels carry it: a lifted nose takes no speed away
        // The way it flies follows the nose. The speed stays.
        if (v > 0.5f)
        {
            float follow = grounded ? 1f : 1f - Mathf.Exp(-4.2f * lift * dt);
            Vector3 dir = grounded ? (pitch > 0f && lift >= 1f ? f : Flat(f) * Mathf.Sign(along)) : f;
            if (Vector3.Dot(velocity / v, dir) > -0.98f) velocity = Vector3.Slerp(velocity / v, dir, follow).normalized * v;
        }
        float a = Thrust - Drag(Mathf.Abs(along)) * Mathf.Sign(along);
        if (!grounded)
        {
            a -= numbers.bleed * Mathf.Max(0f, Load * Load - 1f) / 48f;                                  // a hard turn costs speed
            if (i.brake) a -= numbers.brakes * Mathf.Clamp01(along / 40f);
            if (gearDown) a -= 1.2f * Mathf.Clamp01(along / 60f);
            a -= f.y * Gravity * Weight * lift;                 // climbing costs speed, diving gives it back
            velocity += Vector3.down * (Gravity * (1f - lift) * dt);
            velocity += f * (a * dt);
        }
        else
        {
            float rub = i.brake ? numbers.brakes : i.throttle < 0.04f && !i.burner ? numbers.heavy ? 1.6f : 3.2f : 0.15f;
            if (Lies) rub = 7.5f;                              // metal on the runway
            float n = along + a * dt;
            n = i.burner || i.throttle >= 0.04f || along < 0f ? Mathf.MoveTowards(n, 0f, rub * dt) : Mathf.Max(0f, n - rub * dt);
            velocity = (velocity.sqrMagnitude > 1f ? velocity.normalized : Flat(f)) * Mathf.Max(0f, n);
        }
    }

    bool Touch(float ground, float dt)
    {
        float low = ground + Foot;
        if (grounded)
        {
            // Rolls over the shape of the ground. Leaves it when the wings lift, or where the ground falls away.
            if (!Lies && velocity.y > 0.6f && Lift >= 1f && position.y > low) { grounded = false; return true; }
            if (position.y - low > 1.2f) { grounded = false; return true; }
            if (low - position.y > 1.6f) { if (Speed < 8f) return true; if (Speed > JetHarm.Ends) return false; Bump = Speed; Lies |= Speed > Legs; dead |= Lies; velocity = Vector3.zero; return true; }     // a wall of earth
            position.y = Mathf.MoveTowards(position.y, low, Mathf.Max(2f, Speed * 0.35f) * dt);
            if (position.y < low) position.y = low;
            if (velocity.y < 0f) velocity.y = 0f;
            return true;
        }
        if (position.y > low) return true;
        bool soft = gearDown && velocity.y > -HardLanding && Mathf.Abs(bank) < 38f && pitch > -14f;
        position.y = low;
        if (!soft) return Crash(low);
        grounded = true; velocity.y = 0f; forcedHeading = float.NaN;
        return true;
    }

    void Set(Quaternion q)
    {
        Vector3 f = q * Vector3.forward, r = q * Vector3.right;
        pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
        if (f.x * f.x + f.z * f.z > 1e-5f) heading = Mathf.Repeat(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 360f);
        Quaternion level = Quaternion.Euler(-pitch, heading, 0f);
        bank = Vector3.SignedAngle(r, level * Vector3.right, f);
    }

    static void Ease(ref float now, float want, float dt) => now = Mathf.Lerp(now, want, 1f - Mathf.Exp(-7f * dt));
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
}
