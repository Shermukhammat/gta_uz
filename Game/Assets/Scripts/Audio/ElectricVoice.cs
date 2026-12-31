using System;

/// The sound of an electric car, calculated note by note while it plays: the magnets of the motor and its gears sing at multiples
/// of the motor's speed, louder where the housing rings along and when the motor pulls or brakes; below 30 km/h the car hums
/// softly so that people hear it coming, as the law asks of electric cars. Switching on and off are two soft notes.
/// Like EngineVoice it knows nothing of Unity: Fill runs on the sound thread.
public sealed class ElectricVoice
{
    // ---- what the game wants ----
    public volatile float Rpm;                             // speed of the motor
    public volatile float Pull;                            // 0..1, pulling or braking with the motor
    public volatile float Kmh;
    public volatile float Gain;                            // loudness
    public volatile float Cabin;                           // 0 heard from outside .. 1 from the driver's seat
    public volatile float Size = 1f;                       // below 1 a higher, above 1 a lower voice
    public volatile float Loud = 1f;                       // loudness of the two notes
    volatile int asked;

    public void Say(int kind) { asked = ((asked >> 1) + 1) << 1 | kind; }
    public bool Silent => gain <= 1e-5f && bellTime >= 1.6 && asked == answered;

    // Notes of the motor: multiple of its turns, loudness when it runs along and how much pulling adds, share that comes through to the seat.
    static readonly float[] Order = { 4f, 8f, 16f, 24f, 24.5f, 29f, 48f };
    static readonly float[] Still = { .10f, .16f, .05f, .12f, .03f, .07f, .02f };
    static readonly float[] Work = { .16f, .34f, .12f, .46f, .08f, .20f, .07f };
    static readonly float[] Seat = { .9f, .75f, .5f, .40f, .40f, .38f, .2f };
    // Where the housing and the body ring along: Hz, how far, how much.
    static readonly float[] Ring = { 420f, .22f, .8f, 980f, .16f, 1.3f, 1720f, .13f, .9f, 2900f, .15f, .8f };
    // The hum of a slow car: notes above its ground note, and their loudness.
    static readonly float[] Hum = { 1f, 1.5f, 2.005f, 2.99f, 4.5f }, HumLoud = { .30f, .26f, .20f, .12f, .05f };

    const int Block = 32;
    const float Level = 0.075f;                            // a motor is no engine: clear when it works, never in the way
    static readonly int Motor = Order.Length, All = Order.Length + Hum.Length;
    readonly float[] c = new float[Order.Length + 5], s = new float[Order.Length + 5], amp = new float[Order.Length + 5], drift = new float[Order.Length + 5], drifts = new float[Order.Length + 5];
    float rpm, pull, kmh, gain, cabin, air1, air2, hiss1, hiss2; int answered, wander; uint dice = 0x2545F491;
    double bellTime = 99.0; int bellKind;
    readonly float[] mix = new float[Block];

    public ElectricVoice() { for (int i = 0; i < c.Length; i++) { c[i] = (float)Math.Cos(i * 2.4); s[i] = (float)Math.Sin(i * 2.4); drift[i] = drifts[i] = 1f; } }

    float Dice() { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; return (dice & 0xFFFFFF) / 16777216f; }
    static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
    static float Smooth(float a, float b, float x) { x = Clamp((x - a) / (b - a), 0f, 1f); return x * x * (3f - 2f * x); }

    static float Rings(float hz)
    {
        float r = .35f; if (hz < 1f) return 0f;
        for (int i = 0; i < Ring.Length; i += 3) { float d = (float)Math.Log(hz / Ring[i]) / Ring[i + 1]; r += Ring[i + 2] * (float)Math.Exp(-.5f * d * d); }
        return r * (hz < 4200f ? 1f : 4200f / hz * (4200f / hz)) * Smooth(40f, 220f, hz);
    }

    /// Multiplies a buffer that holds the loudness of each sample (Unity: a source that plays a constant 1) by the car's voice.
    public void Fill(float[] buffer, int channels, float rate)
    {
        int frames = buffer.Length / channels; int ask = asked;
        if (ask != answered) { answered = ask; bellKind = ask & 1; bellTime = 0.0; }
        float r0 = rpm, r1 = Math.Abs(Rpm), p0 = pull, p1 = Clamp(Pull, 0f, 1f), k0 = kmh, k1 = Math.Abs(Kmh), g0 = gain, g1 = Math.Max(0f, Gain), c0 = cabin, c1 = Clamp(Cabin, 0f, 1f);
        rpm = r1; pull = p1; kmh = k1; gain = g1; cabin = c1;
        bool rings = bellTime < 1.6;
        if (g0 <= 1e-5f && g1 <= 1e-5f && !rings) { Array.Clear(buffer, 0, buffer.Length); return; }
        float size = 1f / Clamp(Size, .5f, 2f);
        for (int at = 0; at < frames; at += Block)
        {
            int n = Math.Min(Block, frames - at); float a = (at + n) / (float)frames;
            float r = r0 + (r1 - r0) * a, p = p0 + (p1 - p0) * a, k = k0 + (k1 - k0) * a, seat = c0 + (c1 - c0) * a, turns = r / 60f;
            Array.Clear(mix, 0, n);
            if (--wander < 0) { wander = (int)(rate * .07f / Block); for (int i = 0; i < All; i++) drifts[i] = .82f + .36f * Dice(); }
            float moving = Smooth(120f, 1100f, r), slow = Smooth(.6f, 5f, k) * (1f - Smooth(20f, 33f, k)), ground = (172f + 5.6f * k) * size;
            for (int i = 0; i < All; i++)
            {
                drift[i] += (drifts[i] - drift[i]) * .02f;
                float hz, want;
                if (i < Motor) { hz = Order[i] * turns * size * (1f + (drift[i] - 1f) * .003f); want = (Still[i] + Work[i] * p) * Rings(hz) * moving * drift[i] * (1f + (Seat[i] - 1f) * seat); }
                else { int h = i - Motor; hz = Hum[h] * ground * (1f + (drift[i] - 1f) * .012f); want = HumLoud[h] * slow * drift[i] * (1f - .72f * seat); }
                if (hz > rate * .45f) want = 0f;
                float from = amp[i], to = from + (want - from) * .12f; amp[i] = to;
                if (from < 1e-5f && to < 1e-5f) continue;
                double w = 2.0 * Math.PI * hz / rate; float cw = (float)Math.Cos(w), sw = (float)Math.Sin(w), x = c[i], y = s[i], v = from, dv = (to - from) / n;
                for (int j = 0; j < n; j++) { mix[j] += y * v; v += dv; float t = x * cw - y * sw; y = x * sw + y * cw; x = t; }
                float fix = 1.5f - .5f * (x * x + y * y); c[i] = x * fix; s[i] = y * fix;
            }
            // Air: a breath around the hum of a slow car, and the rush of the motor when it works hard.
            float f = (float)(2.0 * Math.Sin(Math.PI * Math.Min(ground * 3.2f, 4000f) / rate)), f2 = (float)(2.0 * Math.Sin(Math.PI * Clamp(turns * 13f * size, 300f, 5000f) / rate));
            float breath = .035f * slow * (1f - .7f * seat), rush = (.004f + .016f * p) * moving * (1f - .55f * seat);
            for (int j = 0; j < n; j++)
            {
                float white = Dice() * 2f - 1f;
                air1 += f * air2; air2 += f * (white - air1 - .5f * air2);
                hiss1 += f2 * hiss2; hiss2 += f2 * (white - hiss1 - .9f * hiss2);
                mix[j] += air2 * breath + hiss2 * rush;
            }
            float ga = (g0 + (g1 - g0) * (at / (float)frames)) * Level, gs = (g1 - g0) / frames * Level, loud = Loud;
            for (int j = 0; j < n; j++)
            {
                float x = mix[j] * (ga + gs * j);
                if (rings) x += Bell(rate) * loud;
                x = x > .7f ? .7f + (x - .7f) / (1f + (x - .7f) * 3.3f) : x < -.7f ? -.7f + (x + .7f) / (1f - (x + .7f) * 3.3f) : x;
                int o = (at + j) * channels; for (int q = 0; q < channels; q++) buffer[o + q] *= x;
            }
        }
        if (Math.Abs(air1) < 1e-12f) air1 = 0f; if (Math.Abs(hiss1) < 1e-12f) hiss1 = 0f;
    }

    // Two soft notes: rising when the car is ready, falling when it is switched off.
    float Bell(float rate)
    {
        double t = bellTime; bellTime += 1.0 / rate; double x = 0.0;
        for (int i = 0; i < 2; i++)
        {
            double at = t - i * .17; if (at < 0.0) continue;
            double hz = bellKind == 0 ? (i == 0 ? 659.3 : 987.8) : (i == 0 ? 784.0 : 523.3), e = Math.Exp(-at * 4.2) * Math.Min(1.0, at / .008);
            double ph = 2.0 * Math.PI * hz * at;
            x += e * (Math.Sin(ph) + .28 * Math.Sin(2.0 * ph) * Math.Exp(-at * 5.0) + .10 * Math.Sin(3.01 * ph) * Math.Exp(-at * 9.0));
        }
        return (float)(x * .06);
    }
}
