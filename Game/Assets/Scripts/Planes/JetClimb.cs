using UnityEngine;

/// How somebody gets into a fighter from its left: up its own ladder, or where there is none by himself (he jumps, hangs on an edge of the hull, pulls himself up and gets his feet
/// onto it), then the right leg first over the sill like onto a horse, down onto the seat. It is a table of the whole way: where his hips, hands and feet are after so many seconds.
/// Read backwards it is the way out. Everything in the space of the plane.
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
    readonly float size, seatHip, ground, side, z, outer;                   // the sill is so far from the middle and so far ahead; outer = x that his feet go up at
    readonly Vector3[] hips = new Vector3[4]; static readonly float[] when = { 0f, RightIn, LeftIn, Sits };
    readonly Vector3 rightOn, leftOn, rightFrom, leftFrom;                  // ankles on the seat, and where they stand before the sill

    /// The rung he stands on before he gets over the sill.
    public readonly int last;
    /// There is no ladder: he climbs up by himself.
    public readonly bool free;
    /// Seconds: until he stands below the sill, and all of it.
    public readonly float climb, time;
    /// From then on his hands hold the ladder, or the edge he jumped for.
    public float Holds => free ? Hangs : Lead;
    /// From then on they are at stick and lever.
    public float Grab => climb + Grabs;
    /// The point on the ground where he stands before the ladder.
    public Vector3 Foot { get; }

    /// size, seatHip: of the person (Person.scale, Person.seatHip).
    public JetClimb(JetRoof of, float size, float seatHip)
    {
        roof = of.roof; ladder = of.ladder; this.size = size; this.seatHip = seatHip; ground = ladder.foot.y; side = -ladder.edge.x; z = ladder.edge.z; free = !ladder.There;
        if (free) { Plan(); climb = Top; outer = ladder.ledge.x - 0.13f * size; rightFrom = onRight; leftFrom = onLeft; hips[0] = line[line.Length - 1]; Foot = new Vector3(line[0].x, ground, z); }
        else
        {
            last = Mathf.FloorToInt((ladder.edge.y - ground - 0.5f) / ladder.rung); climb = Lead + (last + 1) * PerRung; outer = ladder.top.x - 0.18f * size;
            rightFrom = On(last, 0); leftFrom = On(last, 1); hips[0] = HipsOn(last); Foot = new Vector3(HipsOn(-1f).x, ground, z);
        }
        time = climb + Over;
        float soft = roof.seat.y - Seat * size + Ankle * size;
        rightOn = new Vector3(0.07f * size, soft, roof.seat.z + 0.08f); leftOn = new Vector3(-0.10f * size, soft, roof.seat.z + 0.10f);
        hips[3] = roof.seat; hips[2] = new Vector3(-0.02f, soft + 0.50f * size, roof.seat.z - 0.04f);
        // Across the sill one leg stands on the seat and the other still on its rung: so high as both allow, and not so high that his hands lose the sill.
        Vector3 mid = new Vector3(-side - 0.06f, 0f, (z + roof.seat.z) * 0.5f), rung = leftFrom + Vector3.up * (0.06f * size);
        mid.y = Mathf.Max(ladder.edge.y + 0.12f * size, Mathf.Min(ladder.edge.y + 0.30f * size, Mathf.Min(Above(rightOn, mid), Above(rung, mid)))); hips[1] = mid;
    }

    /// The height of hips over this place when the leg to the ankle is nearly straight.
    float Above(Vector3 ankle, Vector3 at) { float x = at.x - ankle.x, z = at.z - ankle.z, l = Leg * size * 0.985f; return ankle.y + Mathf.Sqrt(Mathf.Max(0.01f, l * l - x * x - z * z)); }

    static float S(float a, float b, float t) { float x = Mathf.Clamp01((t - a) / (b - a)); return x * x * (3f - 2f * x); }

    public Pose At(float seconds) => seconds >= climb ? Inside(seconds - climb) : free ? Free(seconds) : OnLadder((seconds - Lead) / PerRung - 1f, Mathf.Clamp01(seconds / Lead));
    /// How many times a hand or a foot has touched something by then. The first one of who climbs by himself is his jump.
    public int Touches(float seconds)
    {
        if (!free) return Mathf.Clamp((int)((seconds - Lead) / PerRung), 0, last);
        int n = 0; foreach (float t in beats) if (seconds >= t) n++; return n;
    }
    /// Which animation lies below on the way in, and on the way out.
    public bool SitsIn(float seconds) => seconds >= climb + LeftIn;
    public bool SitsOut(float seconds) => seconds > climb + LeftIn + Fade;
    /// Seconds to blend them.
    public float Blend => Fade;

    // ------------------------------------------------------------------ the ladder
    float X(float y) => ladder.foot.x + (y - ground) * (ladder.top.x - ladder.foot.x) / (ladder.top.y - ground);

    /// u = rungs he has gone up: -1 he stands before it, 0 the first foot is on it. At the top he does not stand up straight: his hands have to reach the sill.
    Vector3 HipsOn(float u)
    {
        float y = ground + ladder.rung * Mathf.Clamp(u, 0f, last) + Stance * size, most = ladder.edge.y + 0.16f * size, over = (y - most) / 0.3f;
        if (over > -1f) y = over > 1f ? most : y - (over + 1f) * (over + 1f) * 0.25f * 0.3f;
        return new Vector3(X(y) - Mathf.Lerp(0.33f, 0.52f, Mathf.Clamp01(-u)) * size, y, z);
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
        float at = z + (o == 0 ? -0.095f : 0.095f) * size;
        if (rung <= 0) return new Vector3(HipsOn(-1f).x, ground + 0.095f * size, at);
        float y = ground + rung * ladder.rung; return new Vector3(X(y) - 0.10f * size, y + Ankle * size, at);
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

    /// Each hand goes with the foot of the other side, four rungs above it. In the end they hold the sill.
    void Hand(int hand, float u, out Vector3 at, out Quaternion turn)
    {
        Step(hand, u, out int a, out float k); a += 4;
        Vector3 p = Rung(a, hand, out var tp), q = Rung(a + 2, hand, out var tq); float e = S(0f, 1f, k), arc = Mathf.Sin(k * Mathf.PI) * Mathf.Clamp01((q - p).magnitude * 4f);
        at = Vector3.Lerp(p, q, e) + new Vector3(-0.08f, 0.04f, 0f) * (arc * size); turn = Quaternion.Slerp(tp, tq, e);
    }

    static readonly Quaternion Grip = Quaternion.LookRotation(new Vector3(0.74f, 0.67f, 0f), new Vector3(0.67f, -0.74f, 0f));
    static Quaternion Flat(float yaw) => Quaternion.LookRotation(Quaternion.Euler(0f, yaw, 0f) * Vector3.forward, Vector3.down);
    Vector3 Sill(float s, float at) => new Vector3(s * side, ladder.edge.y + 0.03f, at);

    Vector3 Rung(int i, int hand, out Quaternion turn)
    {
        float y = ground + i * ladder.rung, s = hand == 1 ? -1f : 1f;
        if (i > ladder.rungs || y > ladder.top.y - 0.04f) { turn = Flat(90f); return Sill(-1f, z + s * 0.17f); }
        turn = Grip; return new Vector3(X(y), y + 0.01f, z + s * 0.11f);
    }

    // ------------------------------------------------------------------ without a ladder
    /// Seconds: down into his knees, hanging on the edge, pulled up to it, his weight over it, the first foot on it, and he stands on it.
    const float Down = 0.26f, Hangs = 0.54f, Pulled = 1.08f, Above1 = 1.44f, Squats = 1.82f, Top = 2.38f, Leaves = 0.37f;
    static readonly float[] moments = { 0f, Down, Hangs, Pulled, Above1, Squats, Top }, backs = { 0f, 22f, 2f, 14f, 34f, 44f, Leant }, eyes = { -8f, -26f, -34f, -14f, 4f, 14f, 20f };
    readonly Vector3[] line = new Vector3[7]; readonly float[] beats = new float[4];
    Vector3 onRight, onLeft, push; bool pushes, wall, high; float rightHand, takes;

    void Plan()
    {
        Vector3 e = ladder.ledge; Vector3 P(float away, float y) => new Vector3(e.x - away * size, y, z);
        wall = ladder.Hull(e.y + 0.12f) < e.x + 0.03f;                         // the hull goes on straight up: his fingers and toes are in a slot
        high = ladder.edge.y - e.y > 0.75f;                                    // his hands get to the sill only when he stands on the edge with one foot
        float toes = wall ? 0.15f : 0.10f; rightHand = high ? 1.60f : Pulled; takes = high ? 0.32f : 0.24f;
        onRight = P(toes, e.y + Ankle * size); onRight.z = z - 0.24f * size; onLeft = onRight; onLeft.z = z + 0.10f * size;
        if (ladder.step != Vector3.zero) onLeft = new Vector3(ladder.step.x - 0.10f * size, ladder.step.y + Ankle * size, z + 0.12f * size);
        float low = e.y - 0.50f * size, hull = ladder.Hull(low); pushes = hull < -0.3f; push = new Vector3(hull - 0.17f * size, low, z + 0.10f * size);
        line[0] = P(0.44f, ground + Stance * size); line[1] = P(0.42f, ground + 0.79f * size); line[2] = P(0.34f, Mathf.Max(ground + (Stance + 0.03f) * size, e.y - 0.99f * size));
        line[3] = P(0.32f, e.y - 0.40f * size); line[4] = P(high ? 0.22f : 0.30f, e.y + 0.04f * size); line[5] = P(0.30f, e.y + (high ? 0.27f : 0.40f) * size);
        line[6] = P(0.26f, 0f); line[6].y = Mathf.Min(ladder.edge.y + 0.16f * size, Above(onRight, line[6]));
        beats[0] = Leaves; beats[1] = Hangs; beats[2] = high ? 1.58f : Squats - 0.06f; beats[3] = Top - 0.12f;
    }

    /// A smooth way through these values that never goes beyond them.
    static float Smooth(float[] v, float t)
    {
        int i = 0; while (i < moments.Length - 2 && t >= moments[i + 1]) i++;
        float d = moments[i + 1] - moments[i], k = Mathf.Clamp01((t - moments[i]) / d), k2 = k * k, k3 = k2 * k;
        float Speed(int n)
        {
            if (n == 0 || n == moments.Length - 1) return 0f;
            float a = (v[n] - v[n - 1]) / (moments[n] - moments[n - 1]), b = (v[n + 1] - v[n]) / (moments[n + 1] - moments[n]); return a * b <= 0f ? 0f : 2f * a * b / (a + b);
        }
        return v[i] * (2f * k3 - 3f * k2 + 1f) + Speed(i) * d * (k3 - 2f * k2 + k) + v[i + 1] * (3f * k2 - 2f * k3) + Speed(i + 1) * d * (k3 - k2);
    }
    static readonly float[] xs = new float[7], ys = new float[7];

    static void Go(ref Vector3 at, Vector3 to, float a, float b, float t, Vector3 round)
    {
        float k = Mathf.Clamp01((t - a) / (b - a)); if (k > 0f) at = Vector3.Lerp(at, to, S(0f, 1f, k)) + round * Mathf.Sin(k * Mathf.PI);
    }

    /// His feet stand until his hips are too high for that, then his legs hang, a little bent.
    Vector3 Hang(int o, Vector3 h, float t) => new Vector3(Mathf.Lerp(Foot.x, h.x - 0.06f * size, S(Leaves, 0.75f, t)), Mathf.Max(ground + 0.095f * size, h.y - Mathf.Lerp(0.862f, 0.72f, S(Hangs - 0.05f, 1f, t)) * size), z + (o == 0 ? -0.095f : 0.095f) * size);

    static readonly Quaternion Reach = Quaternion.LookRotation(new Vector3(0.50f, 0.87f, 0f), new Vector3(0.87f, -0.50f, 0f)), Slot = Quaternion.LookRotation(new Vector3(0.94f, 0.34f, 0f), new Vector3(0.34f, -0.94f, 0f));

    Pose Free(float t)
    {
        for (int i = 0; i < line.Length; i++) { xs[i] = line[i].x; ys[i] = line[i].y; }
        float on = S(0f, 0.2f, t); Vector3 h = new Vector3(Smooth(xs, t), Smooth(ys, t), z), round = new Vector3(-0.20f, 0.03f, 0f) * size;
        var p = new Pose { hips = h, yaw = 90f, held = on, legs = on, arms = S(0.06f, 0.46f, t), bend = Smooth(backs, t) * on, look = Smooth(eyes, t) * on };
        p.root = new Vector3(h.x, Mathf.Max(ground, h.y - Stance * size), z);
        p.footR = Hang(0, h, t); Go(ref p.footR, onRight, Pulled + (high ? 0.02f : 0.06f), beats[2], t, round);
        p.footL = Hang(1, h, t); if (pushes) Go(ref p.footL, push, 0.66f, 1.02f, t, Vector3.zero); Go(ref p.footL, onLeft, Squats - 0.14f, beats[3], t, round);
        Vector3 hold = ladder.ledge + (wall ? new Vector3(-0.035f, 0.005f, 0f) : new Vector3(0.02f, 0.04f, 0f)); Quaternion turn = Quaternion.Slerp(Reach, wall ? Slot : Flat(90f), S(Hangs, Pulled, t));
        p.handL = hold + Vector3.forward * (0.20f * size); p.handR = hold - Vector3.forward * (0.20f * size); p.turnL = p.turnR = turn;
        Move(ref p.handR, ref p.turnR, Sill(-1f, z - 0.17f), Flat(90f), rightHand, rightHand + takes, t, 0.06f);
        Move(ref p.handL, ref p.turnL, Sill(-1f, z + 0.17f), Flat(90f), rightHand + takes + 0.02f, rightHand + 2f * takes + 0.02f, t, 0.06f);
        return p;
    }

    // ------------------------------------------------------------------ over the sill
    /// A foot goes from where it stands up, over the sill and down onto the seat: a smooth line through four points.
    Vector3 Over4(Vector3 from, Vector3 to, float ahead, float k)
    {
        Vector3 up = new Vector3(outer, ladder.edge.y + 0.10f * size, Mathf.Lerp(from.z, to.z, 0.15f) + ahead), sill = new Vector3(-side, ladder.edge.y + 0.23f * size, Mathf.Lerp(from.z, to.z, 0.55f) + ahead);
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
        p.footR = Over4(rightFrom, rightOn, 0f, S(0.06f, RightIn, t)); p.footL = Over4(leftFrom, leftOn, 0f, S(RightIn + 0.03f, LeftIn, t));
        float beside = roof.seat.z + 0.20f;
        p.handL = Sill(-1f, z + 0.17f); p.turnL = Flat(90f); p.handR = Sill(-1f, z - 0.17f); p.turnR = Flat(90f);
        Move(ref p.handR, ref p.turnR, Sill(-1f, z + 0.08f), Flat(75f), 0.02f, 0.22f, t, 0.05f);
        Move(ref p.handL, ref p.turnL, Sill(-1f, z + 0.30f), Flat(60f), 0.22f, 0.48f, t, 0.05f);
        Move(ref p.handR, ref p.turnR, Sill(1f, beside), Flat(-15f), 0.74f, 1.30f, t, 0.10f);
        Move(ref p.handL, ref p.turnL, Sill(-1f, beside), Flat(15f), 1.12f, 1.40f, t, 0.05f);
        return p;
    }
}
