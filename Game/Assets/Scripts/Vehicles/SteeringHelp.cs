using UnityEngine;

/// What the steering help needs to know about the car. Angles in degrees, + = right.
public struct SteerView
{
    public float speed;          // forward, m/s
    public float frontDrift;     // direction in which the front axle really travels, seen from the car
    public float rearDrift;      // the same for the rear axle: big = the tail is sliding
    public float wheelbase, maxSteer, grip, bestSlip;     // metres, degrees, friction, degrees
    public bool handbrake, loose;
}

/// Turns left / right buttons into the way a good driver turns the wheel:
/// quick at walking pace, small and calm at speed, back to the middle when let go, and a bit of opposite lock in a skid.
/// A short press steers gently, holding the button goes on to the limit of the tyres. The front tyres are never turned
/// much further than the slip they can use, so the car does not plough straight on with squealing tyres.
/// A real wheel, stick or tilt is followed directly. Plain class, no scene.
public class SteeringHelp
{
    public float quickShare = 0.6f, quickCalm = 0.42f;    // part of the steering that comes at once, in town and on a fast road ...
    public float quickSlow = 0.08f, quickFast = 0.12f;    // ... in this time (s), standing and at 120 km/h
    public float restSlow = 0.16f, restFast = 0.40f;      // s for the rest while the button is held
    public float backSlow = 0.20f, backFast = 0.15f;      // s from full steering back to the middle
    public float driftStart = 2.4f, driftHelp = 0.85f;     // degrees of tail slide that need no help, and how much of the rest is met
    public float deadzone = 0.03f, analogCurve = 1.2f;
    public float sensitivity = 1f;                        // from the settings menu: quicker and a little more

    public float calm = 0.02f;                            // s, takes the corners off every movement of buttons
    /// Part of the best grip a held button asks for on firm ground: the tyres hum in a bend, they do not scream.
    public const float Ease = 0.72f, EaseFast = 0.74f;
    /// How much of the slip with the best grip the front tyres get on top. Little on a fast road: a short tap is then a small
    /// correction and does not throw the car into the next lane (research/vehicle_feel.md, measured with the bench).
    const float Slip = 0.25f, SlipFast = 0.10f;
    /// 0 below 40 km/h, 1 above 100.
    static float Road(float speed) => Mathf.InverseLerp(11f, 28f, Mathf.Abs(speed));

    float push, help, soft;
    public float Angle { get; private set; }
    /// The part of Angle that the player asks for, without the opposite lock of the help.
    public float Asked { get; private set; }

    public void Reset() { push = help = soft = Angle = Asked = 0f; }

    /// Front wheel angle (degrees) that uses all the grip in a steady corner at this speed.
    public static float Limit(in SteerView v)
    {
        float s = Mathf.Max(2f, Mathf.Abs(v.speed)), road = Road(v.speed);
        float bend = Mathf.Atan(v.wheelbase * v.grip * (v.loose ? 9.3f : 9.3f * Mathf.Lerp(Ease, EaseFast, road)) / (s * s)) * Mathf.Rad2Deg;
        return Mathf.Min(v.maxSteer, bend + v.bestSlip * (v.loose ? 0.95f : Mathf.Lerp(Slip, SlipFast, road)));
    }

    public float Step(float wish, bool analog, in SteerView v, float dt)
    {
        float speed = Mathf.Abs(v.speed), fast = Mathf.Clamp01(speed / 33f);
        float limit = Mathf.Min(v.maxSteer, Limit(v) * (0.6f + 0.4f * sensitivity));

        // Opposite lock when the tail steps out.
        float want = 0f, slide = Mathf.Abs(v.rearDrift);
        if (v.speed > 4f && slide > driftStart)
            want = Mathf.Sign(v.rearDrift) * Mathf.Min((slide - driftStart) * driftHelp, 24f) * (v.handbrake ? 0.35f : 1f) * Mathf.Clamp01((v.speed - 4f) / 4f);
        help += (want - help) * (1f - Mathf.Exp(-dt / 0.07f));

        float asked;
        if (analog)
        {
            float m = Mathf.Clamp01((Mathf.Abs(wish) - deadzone) / (1f - deadzone));
            push = Mathf.Sign(wish) * Mathf.Pow(m, analogCurve);
            asked = push * limit * 1.1f;
        }
        else
        {
            bool back = wish == 0f || wish * push < 0f;
            float a = Mathf.Abs(push), quick = Mathf.Lerp(quickShare, quickCalm, Road(v.speed)), rate;
            if (back) rate = 1f / Mathf.Lerp(backSlow, backFast, fast * 1.5f);
            else if (a < quick) rate = quick / Mathf.Lerp(quickSlow, quickFast, fast);
            else rate = (1f - quick) / Mathf.Lerp(restSlow, restFast, fast);
            push = Mathf.MoveTowards(push, back ? 0f : wish, rate * sensitivity * dt);
            soft += (push - soft) * (1f - Mathf.Exp(-dt / calm));
            if (push == 0f && Mathf.Abs(soft) < 0.01f) soft = 0f;
            asked = soft * limit;
        }

        // Not further than the slip the front tyres can use (counted from where the front axle is going).
        if (v.speed > 2f && asked != 0f)
        {
            float side = Mathf.Sign(asked), room = v.bestSlip * (v.loose ? 1.9f : 1.0f) + 40f * Mathf.Clamp01((4.5f - v.speed) / 2.5f);
            float most = Mathf.Max(v.frontDrift * side + room, limit * 0.4f);
            asked = side * Mathf.Min(Mathf.Abs(asked), most);
        }
        Asked = asked;
        Angle = Mathf.Clamp(asked + help * (analog ? 0.7f : 1f), -v.maxSteer, v.maxSteer);
        return Angle;
    }
}
