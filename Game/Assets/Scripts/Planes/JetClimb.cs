using UnityEngine;

/// How somebody gets into a fighter: up the ladder in its left side, the right leg first over the sill like onto a horse, down onto the seat. It is a table of
/// the whole way: where his hips, hands and feet are after so many seconds. Read backwards it is the way out. Everything in the space of the plane.
public class JetClimb
{
    public struct Pose
    {
        public Vector3 root; public float yaw;                               // the person: below his hips, and where he looks (degrees, 0 = to the nose)
        public Vector3 hips; public float held;                             // the middle of his hips, and how much that counts against the animation
        public float bend, look;                                             // degrees: his back forwards, his eyes down
        public Vector3 footL, footR; public float legs;                     // ankles
        public Vector3 handL, handR; public Quaternion turnL, turnR; public float arms;      // middle of the palms; +Z to the knuckles, +Y out of the palm
        public bool sits;                                                    // the animation that lies below
    }

    public const float PerRung = 0.27f, Lead = 0.3f;                        // s; the lead: his hands go to the ladder
    const float Over = 2.1f, Stance = 0.945f, Leg = 0.845f, Ankle = 0.09f, Seat = 0.11f;      // s; then metres of somebody of size 1
    const float RightIn = 0.74f, LeftIn = 1.28f, Sits = 1.8f, Grabs = 1.7f, Fade = 0.35f, Leant = 42f;

    readonly JetRoof.Roof roof; readonly JetRoof.Ladder ladder;
    readonly float size, seatHip, ground, side;
    readonly Vector3[] hips = new Vector3[4]; static readonly float[] when = { 0f, RightIn, LeftIn, Sits };
    readonly Vector3 rightOn, leftOn;

    /// The rung he stands on before he gets over the sill.
    public readonly int last;
    /// Seconds: the ladder, and all of it.
    public readonly float climb, time;
    /// From then on his hands are at stick and lever.
    public float Grab => climb + Grabs;
    /// The point on the ground where he stands before the ladder.
    public Vector3 Foot { get; }

    /// size, seatHip: of the person (Person.scale, Person.seatHip).
    public JetClimb(JetRoof of, float size, float seatHip)
    {
        roof = of.roof; ladder = of.ladder; this.size = size; this.seatHip = seatHip; ground = ladder.foot.y; side = -ladder.edge.x;
        last = Mathf.FloorToInt((ladder.edge.y - ground - 0.5f) / ladder.rung); climb = Lead + (last + 1) * PerRung; time = climb + Over;
        Foot = new Vector3(HipsOn(-1f).x, ground, ladder.top.z);
        float soft = roof.seat.y - Seat * size + Ankle * size;
        rightOn = new Vector3(0.07f * size, soft, roof.seat.z + 0.08f); leftOn = new Vector3(-0.10f * size, soft, roof.seat.z + 0.10f);
        hips[0] = HipsOn(last); hips[3] = roof.seat; hips[2] = new Vector3(-0.02f, soft + 0.50f * size, roof.seat.z - 0.04f);
        // Across the sill one leg stands on the seat and the other still on its rung: so high as both allow, and not so high that his hands lose the sill.
        Vector3 mid = new Vector3(-side - 0.06f, 0f, (ladder.top.z + roof.seat.z) * 0.5f), rung = On(last, 1) + Vector3.up * (0.06f * size);
        mid.y = Mathf.Max(ladder.edge.y + 0.12f * size, Mathf.Min(ladder.edge.y + 0.30f * size, Mathf.Min(Above(rightOn, mid), Above(rung, mid)))); hips[1] = mid;
    }

    /// The height of hips over this place when the leg to the ankle is nearly straight.
    float Above(Vector3 ankle, Vector3 at) { float x = at.x - ankle.x, z = at.z - ankle.z, l = Leg * size * 0.985f; return ankle.y + Mathf.Sqrt(Mathf.Max(0.01f, l * l - x * x - z * z)); }

    static float S(float a, float b, float t) { float x = Mathf.Clamp01((t - a) / (b - a)); return x * x * (3f - 2f * x); }

    public Pose At(float seconds) => seconds < climb ? OnLadder((seconds - Lead) / PerRung - 1f, Mathf.Clamp01(seconds / Lead)) : Inside(seconds - climb);
    /// Which animation lies below on the way in, and on the way out.
    public bool SitsIn(float seconds) => seconds >= climb + LeftIn;
    public bool SitsOut(float seconds) => seconds > climb + LeftIn + Fade;
    /// Seconds to blend them.
    public float Blend => Fade;

    // ------------------------------------------------------------------ the ladder
    float X(float y) => ladder.foot.x + (y - ground) * (ladder.top.x - ladder.foot.x) / (ladder.top.y - ground);

    /// u = rungs he has gone up: -1 he stands before it, 0 the first foot is on it. At the top he does not stand up straight: his hands have to reach the end of
    /// the ladder.
    Vector3 HipsOn(float u)
    {
        float y = ground + ladder.rung * Mathf.Clamp(u, 0f, last) + Stance * size, most = ladder.top.y + 0.16f * size, over = (y - most) / 0.3f;
        if (over > -1f) y = over > 1f ? most : y - (over + 1f) * (over + 1f) * 0.25f * 0.3f;
        return new Vector3(X(y) - Mathf.Lerp(0.33f, 0.52f, Mathf.Clamp01(-u)) * size, y, ladder.top.z);
    }

    /// lead = 0 he only stands there, 1 his hands are at the ladder.
    Pose OnLadder(float u, float lead)
    {
        float on = S(0f, 1f, lead), lean = Mathf.Lerp(11f, Leant, S(last - 3f, last, u)); u = Mathf.Max(-1f, u);
        var p = new Pose { hips = HipsOn(u), yaw = 90f, held = on, legs = on, arms = on, bend = lean * on, look = Mathf.Lerp(-10f, 20f, S(last - 2.5f, last, u)) * on, footR = Foot2(0, u), footL = Foot2(1, u) };
        p.root = p.hips - Vector3.up * (Stance * size);
        Hand(0, u, out p.handL, out p.turnL); Hand(1, u, out p.handR, out p.turnR);
        return p;
    }

    /// An ankle on this rung, 0 = on the ground. o: 0 right, 1 left.
    Vector3 On(int rung, int o)
    {
        float z = ladder.top.z + (o == 0 ? -0.095f : 0.095f) * size;
        if (rung <= 0) return new Vector3(HipsOn(-1f).x, ground + 0.095f * size, z);
        float y = ground + rung * ladder.rung; return new Vector3(X(y) - 0.10f * size, y + Ankle * size, z);
    }

    /// Every foot goes up two rungs while the other one stands. part = how far it is on its way.
    static void Step(int o, float u, out int from, out float part)
    {
        float c = (u + o) * 0.5f, f = Mathf.Floor(c); from = (int)(2f * f) - o; part = Mathf.Clamp01((c - f) / 0.46f);
    }

    Vector3 Foot2(int o, float u)
    {
        Step(o, u, out int a, out float k); int b = Mathf.Clamp(a + 2, 0, last); a = Mathf.Clamp(a, 0, last);
        Vector3 p = Vector3.Lerp(On(a, o), On(b, o), S(0f, 1f, k));
        return a == b ? p : p + new Vector3(-0.13f, 0.02f, 0f) * (Mathf.Sin(k * Mathf.PI) * size);                // round the rung between them
    }

    /// Each hand goes with the foot of the other side, four rungs above it. In the end they hold the end of the ladder.
    void Hand(int hand, float u, out Vector3 at, out Quaternion turn)
    {
        Step(hand, u, out int a, out float k); a += 4;
        Vector3 p = Rung(a, hand, out var tp), q = Rung(a + 2, hand, out var tq); float e = S(0f, 1f, k), arc = Mathf.Sin(k * Mathf.PI) * Mathf.Clamp01((q - p).magnitude * 4f);
        at = Vector3.Lerp(p, q, e) + new Vector3(-0.08f, 0.04f, 0f) * (arc * size); turn = Quaternion.Slerp(tp, tq, e);
    }

    static readonly Quaternion Grip = Quaternion.LookRotation(new Vector3(0.74f, 0.67f, 0f), new Vector3(0.67f, -0.74f, 0f));
    static Quaternion Flat(float yaw) => Quaternion.LookRotation(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Vector3.down);
    Vector3 End(float aside) => ladder.top + new Vector3(0.02f, 0.03f, aside);
    Vector3 Sill(float s, float z) => new Vector3(s * side, ladder.edge.y + 0.03f, z);

    Vector3 Rung(int i, int hand, out Quaternion turn)
    {
        float y = ground + i * ladder.rung, s = hand == 1 ? -1f : 1f;
        if (i > ladder.rungs || y > ladder.top.y - 0.14f) { turn = Flat(90f); return End(s * 0.17f); }
        turn = Grip; return new Vector3(X(y), y + 0.01f, ladder.top.z + s * 0.13f);
    }

    // ------------------------------------------------------------------ over the sill
    /// A foot goes from the ladder up, over the sill and down onto the seat: a smooth line through four points.
    Vector3 Over4(Vector3 from, Vector3 to, float ahead, float k)
    {
        Vector3 up = new Vector3(ladder.top.x - 0.13f * size, ladder.edge.y + 0.10f * size, Mathf.Lerp(from.z, to.z, 0.15f) + ahead), sill = new Vector3(-side, ladder.edge.y + 0.23f * size, Mathf.Lerp(from.z, to.z, 0.55f) + ahead);
        k *= 3f; int i = Mathf.Min(2, (int)k); k -= i; float k2 = k * k, k3 = k2 * k;
        Vector3 a = i == 0 ? from : i == 1 ? up : sill, b = i == 0 ? up : i == 1 ? sill : to, da = i == 0 ? (up - from) : i == 1 ? (sill - from) * 0.5f : (to - up) * 0.5f, db = i == 0 ? (sill - from) * 0.5f : i == 1 ? (to - up) * 0.5f : (to - sill) * 0.6f;
        return a * (2f * k3 - 3f * k2 + 1f) + da * (k3 - 2f * k2 + k) + b * (3f * k2 - 2f * k3) + db * (k3 - k2);
    }

    /// A smooth way through the four places of his hips.
    Vector3 Hips(float t)
    {
        int i = t < when[1] ? 0 : t < when[2] ? 1 : 2; if (t >= when[3]) return hips[3];
        float d = when[i + 1] - when[i], k = Mathf.Clamp01((t - when[i]) / d), k2 = k * k, k3 = k2 * k;
        Vector3 Speed(int n) => n == 0 || n == 3 ? Vector3.zero : (hips[n + 1] - hips[n - 1]) / (when[n + 1] - when[n - 1]);
        return hips[i] * (2f * k3 - 3f * k2 + 1f) + Speed(i) * (d * (k3 - 2f * k2 + k)) + hips[i + 1] * (3f * k2 - 2f * k3) + Speed(i + 1) * (d * (k3 - k2));
    }

    static void Move(ref Vector3 at, ref Quaternion turn, Vector3 to, Quaternion way, float a, float b, float t, float up)
    {
        float k = Mathf.Clamp01((t - a) / (b - a)); if (k <= 0f) return;
        float e = S(0f, 1f, k); at = Vector3.Lerp(at, to, e) + Vector3.up * (up * Mathf.Sin(k * Mathf.PI)); turn = Quaternion.Slerp(turn, way, e);
    }

    Pose Inside(float t)
    {
        var p = new Pose { sits = t >= LeftIn, yaw = 90f * (1f - S(0.14f, 1.18f, t)), hips = Hips(t), held = 1f - S(1.42f, Sits, t), legs = 1f - S(1.30f, 1.75f, t), arms = 1f - S(Grabs, Over, t) };
        float down = S(1.32f, Sits, t);
        p.bend = Leant * (1f - down); p.look = Mathf.Lerp(20f, 30f, S(0.05f, 0.45f, t)) * (1f - down);
        p.root = p.sits ? roof.seat - Vector3.up * (seatHip * size) : p.hips - Vector3.up * (Stance * size);
        p.footR = Over4(On(last, 0), rightOn, 0f, S(0.06f, RightIn, t)); p.footL = Over4(On(last, 1), leftOn, 0f, S(RightIn + 0.03f, LeftIn, t));
        float z = ladder.top.z, beside = roof.seat.z + 0.20f;
        p.handL = End(0.17f); p.turnL = Flat(90f); p.handR = End(-0.17f); p.turnR = Flat(90f);
        Move(ref p.handR, ref p.turnR, Sill(-1f, z + 0.08f), Flat(75f), 0.02f, 0.22f, t, 0.05f);
        Move(ref p.handL, ref p.turnL, Sill(-1f, z + 0.30f), Flat(60f), 0.22f, 0.48f, t, 0.05f);
        Move(ref p.handR, ref p.turnR, Sill(1f, beside), Flat(-15f), 0.74f, 1.30f, t, 0.10f);
        Move(ref p.handL, ref p.turnL, Sill(-1f, beside), Flat(15f), 1.12f, 1.40f, t, 0.05f);
        return p;
    }
}
