using UnityEngine;

/// Brings a plane to a runway and lands it: the button "QO‘NISH", and planes without a player. It only moves the stick and the gas, like a thumb
/// would (JetInput), so the plane keeps its weight. Knows nothing of the scene.
/// The way: to a circle that touches the line of the runway at the gate, round it until the nose looks down the line and the height is right,
/// then down the line, the lower the slower, and brakes.
public class Landing
{
    public enum Phase { Toward, Final, Roll, Done }

    public Phase Now { get; private set; }
    public readonly Vector3 touch, dir;                     // where the wheels come down, and the way over the ground
    public readonly float gate;                             // metres from there back to the gate
    /// The wheels have to be out.
    public bool Wheels => Now != Phase.Toward;
    /// Metres of ground that are still to fly.
    public float Left { get; private set; }
    /// How often it had to try again.
    public int Rounds { get; private set; }

    const float Soft = 1.4f, Flare = 0.16f;                 // m/s down at the ground, and how much more each metre higher (JetFlight.Help allows a little more)
    readonly JetNumbers n;
    readonly Vector3 right, middle;                         // middle of the circle
    readonly float slow, round, side, steep;

    /// from = the end of the runway that it comes to first, to = the other end.
    public Landing(JetFlight f, Vector3 from, Vector3 to)
    {
        n = f.numbers;
        dir = Flat(to - from); right = new Vector3(dir.z, 0f, -dir.x);
        float length = Vector3.Distance(from, to);
        touch = from + dir * Mathf.Min(length * 0.12f, 130f);
        slow = n.liftOff * 1.2f; steep = n.heavy ? 0.07f : 0.09f; gate = n.heavy ? 1350f : 1150f;
        round = Radius(n);
        // The circle lies on the side of the city: the land ends three kilometres from its middle.
        Vector3 g = touch - dir * gate;
        side = Vector3.Dot(g, right) > 0f ? -1f : 1f;
        middle = g + right * (side * round);
    }

    static float Look(JetFlight f) => Mathf.Max(170f, f.Speed * 4f);
    static float Radius(JetNumbers n) => n.liftOff * 1.45f / (n.turn * (n.heavy ? 0.76f : 0.62f) * Mathf.Deg2Rad);

    /// About how many metres it has to fly to land in this direction. For choosing one.
    public static float Way(JetFlight f, Vector3 from, Vector3 to)
    {
        Vector3 d = Flat(to - from), g = from - d * (f.numbers.heavy ? 1350f : 1150f), p = f.position; g.y = p.y = 0f;
        Vector3 go = g - p; float far = go.magnitude; if (far < 1f) return 0f;
        float r = Radius(f.numbers);
        return far + (Vector3.Angle(Flat(f.Forward), go) + Vector3.Angle(go, d)) * Mathf.Deg2Rad * r;
    }

    /// How high the wheels should be, s metres before the touch point.
    public float Path(float s)
    {
        if (s <= 0f) return 0f;
        float sink = slow * steep, high = (sink - Soft) / Flare, flat = slow / Flare * Mathf.Log(sink / Soft);      // below "high" the way bends
        return s > flat ? high + (s - flat) * steep : (Soft * Mathf.Exp(s * Flare / slow) - Soft) / Flare;
    }

    /// The commands of this moment. high = height of the wheels over the runway.
    public JetInput Step(JetFlight f)
    {
        float s = Vector3.Dot(touch - f.position, dir), off = Vector3.Dot(f.position - touch, right), high = f.position.y - n.stand - touch.y;
        if (f.grounded && Now != Phase.Done) Now = Phase.Roll;
        switch (Now)
        {
            case Phase.Toward: return Toward(f, s, off, high);
            case Phase.Final: return Final(f, s, off, high);
            default: return Roll(f, off);
        }
    }

    JetInput Toward(JetFlight f, float s, float off, float high)
    {
        Vector3 to = middle - f.position; to.y = 0f;
        float d = to.magnitude, bearing = Yaw(to), lean = d > round ? Mathf.Asin(round / d) * Mathf.Rad2Deg : 90f + Mathf.Min(50f, (round - d) * 0.25f);
        float left = Mathf.Max(0f, d - round), turn = Mathf.DeltaAngle(f.heading, Yaw(dir));
        Left = left + gate;
        // High over the city, down to the gate on the last kilometre.
        float want = Path(gate) + Mathf.Clamp((left - 200f) * 0.11f, 0f, 110f);
        float speed = Mathf.Lerp(n.liftOff * 1.45f, Mathf.Max(n.cruise * 0.95f, n.liftOff * 1.45f), Mathf.InverseLerp(500f, 1500f, left));
        // Early enough to come over the line before the runway begins.
        float need = gate * 0.35f + Look(f) * Mathf.Log(Mathf.Max(1f, Mathf.Abs(off) / 20f)) + f.Speed * 1.2f / n.ease;
        // Further out it may still be too high: it comes down steeper than the line.
        bool ready = Mathf.Abs(turn) < 24f && s > need && s < gate * 1.5f && high < Path(s) + 30f + Mathf.Max(0f, s - gate * 0.5f) * 0.12f;
        if (ready) { Now = Phase.Final; return Final(f, s, off, high); }
        // It cannot get there (pushed away, or the first turn was too wide): the circle law brings it round again by itself.
        return Fly(f, bearing - side * lean, (want - high) * 0.3f, speed, 1f);
    }

    JetInput Final(JetFlight f, float s, float off, float high)
    {
        Left = Mathf.Max(0f, s);
        float want = Path(s), sink = Mathf.Min(slow * steep, Soft + Flare * Mathf.Max(0f, want));
        if (s < gate * 0.35f && (Mathf.Abs(off) > 30f || high > want + 22f)) { Now = Phase.Toward; Rounds++; return Toward(f, s, off, high); }     // once more
        var i = Fly(f, Yaw(dir) - Mathf.Atan2(off, Look(f)) * Mathf.Rad2Deg, (want - high) * 0.5f - sink, slow, 0.75f);
        if (high < 1.2f) i.throttle = 0f;
        return i;
    }

    JetInput Roll(JetFlight f, float off)
    {
        Left = 0f;
        if (f.Speed < 0.5f) { Now = Phase.Done; return new JetInput { brake = true }; }
        float want = Yaw(dir) - Mathf.Atan2(off, 130f) * Mathf.Rad2Deg;
        return new JetInput { brake = true, roll = Mathf.Clamp(Mathf.DeltaAngle(f.heading, want) / 9f, -1f, 1f) };
    }

    /// Nose to this heading, this many m/s up, this fast.
    public static JetInput Fly(JetFlight f, float heading, float rise, float speed, float hard)
    {
        var n = f.numbers; float time = 1.1f / n.ease, v = Mathf.Max(20f, f.Speed);
        float roll = Mathf.DeltaAngle(f.heading, heading) / (time * n.turn), most = Mathf.Sin(n.climb * 0.75f * Mathf.Deg2Rad);
        return new JetInput
        {
            roll = Mathf.Clamp(roll, -hard, hard),
            pitch = Mathf.Clamp(Mathf.Asin(Mathf.Clamp(rise / v, -most, most)) * Mathf.Rad2Deg / n.climb, -1f, 1f),
            throttle = Mathf.Clamp01(f.Hold(speed) + (speed - f.Speed) * 0.12f),
            brake = f.Speed > speed + 25f
        };
    }

    static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.forward; }
}
