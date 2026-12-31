using System;

/// Plays an engine out of single turns of real, recorded engines (made by the scripts in Tools/audio/engines).
///
/// A bank holds many real turns (720 degrees of the crank) for each of about thirty engine speeds: heard from outside and from
/// the driver's seat, with the pedal down and with the foot off it. The voice runs a crank of its own at the speed the game
/// wants. After every turn it goes on with the one that came next in the recording, now and then with another one that fits as
/// well, and it blends the neighbouring speeds in step: nothing repeats, nothing beats, and the tone stays as clear as it was.
/// It knows nothing of Unity (Fill runs on the sound thread), so tests and Tools/sim play it too.
public sealed class EngineVoice
{
    public const int Layers = 2, Sides = 2;                // outside, inside; foot off, pedal down
    public const int Outside = 0, Inside = 1, Off = 0, On = 1;
    public const int Start = 0, Stop = 1;                  // recorded moments: the starter turns and the engine catches; it runs out

    [Serializable]
    public struct Part
    {
        public int layer, side;                            // see above
        public float rpm;                                  // engine speed of these turns
        public int length, span, count, start;             // samples per turn, from one turn to the next, number, first sample
        public float gain;
        public int link;                                   // place of the first turn in the list of links
    }

    /// A recorded start or switch-off, heard from one place.
    [Serializable]
    public struct Clip { public int kind, layer, start, length; public float rate, gain; }

    /// All turns of one kind of engine.
    public sealed class Bank
    {
        public readonly short[] data; public readonly float margin, first, step; public readonly int speeds;
        internal readonly Clip[] clip = new Clip[2 * Layers];              // kind, layer
        /// The engine catches this many seconds after the starter began.
        public const float Catch = 0.62f;
        /// Five for every turn: three turns that can follow it (best first, as a rule the one that really came next), and the
        /// turns that are most like it at the next higher and the next lower speed.
        public readonly byte[] links;
        internal readonly Part[] part;                     // layer, side, speed
        internal readonly bool[] has = new bool[Layers];

        public const int Links = 5;

        public Bank(short[] data, Part[] parts, byte[] links, float margin, Clip[] clips = null)
        {
            this.data = data; this.links = links; this.margin = margin;
            if (clips != null) foreach (var c in clips)
            {
                if (c.start < 0 || c.start + c.length + 2 > data.Length) throw new ArgumentException("engine bank: a start or stop outside the sound");
                clip[c.kind * Layers + c.layer] = c;
            }
            int n = 0; float lo = float.MaxValue, hi = 0f;
            foreach (var p in parts) { if (p.layer == 0 && p.side == 0) n++; lo = Math.Min(lo, p.rpm); hi = Math.Max(hi, p.rpm); }
            speeds = n; first = lo; step = n > 1 ? (float)Math.Log(hi / lo) / (n - 1) : 1f;
            part = new Part[Layers * Sides * n];
            foreach (var p in parts)
            {
                int k = (int)Math.Round(Math.Log(p.rpm / lo) / step);
                part[(p.layer * Sides + p.side) * n + k] = p; has[p.layer] = true;
                if (p.start < 0 || p.start + p.span * (p.count - 1) + p.length * (1f + margin) + 2f > data.Length) throw new ArgumentException("engine bank: turns outside the sound");
                if (p.count > 255 || p.link < 0 || (p.link + p.count) * Links > links.Length) throw new ArgumentException("engine bank: links are missing");
            }
            foreach (var p in part) if (p.count == 0 && has[0]) { if (!has[1]) break; throw new ArgumentException("engine bank: a speed is missing"); }
        }

        public bool Has(int kind) => clip[kind * Layers].length > 0;
        public bool Complete { get { for (int i = 0; i < speeds * Sides; i++) if (part[i].count == 0) return false; return true; } }
        public float Top => first * (float)Math.Exp(step * (speeds - 1));
        public Part At(int layer, int side, int speed) => part[(layer * Sides + side) * speeds + speed];
    }

    // ---- what the game wants (written by the game, read by the sound thread) ----
    public volatile float Rpm = 800f;                      // engine speed
    public volatile float Pull;                            // 0 foot off .. 1 full gas
    public volatile float Gain;                            // loudness, 1 = as recorded
    public volatile float Cabin;                           // 0 heard from outside .. 1 from the driver's seat
    public volatile float Size = 1f;                       // below 1 a smaller engine and pipe (brighter), above 1 a larger one (deeper)
    public volatile float Bass = 1f, Treble = 1f;          // tone of this car
    public volatile float Loud = 1f;                       // loudness of the start and the switch-off
    volatile Bank next;
    volatile int asked;                                    // number of the last start or stop asked for, and which of the two

    volatile Bank bank;
    float rpm = 800f, pull, gain, cabin;
    double turn;                                           // place in the turn, 0..1
    int number;                                            // turns so far
    float shake = 1f;                                      // no turn takes exactly as long as the one before
    int[] now = new int[0], before = new int[0], stamp = new int[0];
    readonly int[] lead = new int[Layers * Sides]; readonly uint[] last = new uint[Layers * Sides];
    float low, mid;                                        // tone filters
    uint dice = 0x9E3779B9;
    readonly float[] mix = new float[Block], moment = new float[Block];
    const int Block = 64;
    int answered, playing = -1, leaving = -1; double spot, spotLeaving; float leave;       // the start or stop that is heard now, and one it cuts off

    /// Another engine. It takes over at once, so change it while the car is silent.
    public void Use(Bank b) { next = b; }
    public Bank Current => next;
    /// The bank the sound thread reads. It takes over Current when it plays the next time.
    public Bank Heard => bank;
    public bool Silent => gain < 1e-4f && playing < 0 && asked == answered;
    /// Plays a recorded start or switch-off once.
    public void Say(int kind) { asked = ((asked >> 1) + 1) << 1 | kind; }

    float Dice() { dice ^= dice << 13; dice ^= dice >> 17; dice ^= dice << 5; return (dice & 0xFFFFFF) / 16777216f; }

    void Take(Bank b)
    {
        bank = b; int n = b == null ? 0 : b.part.Length; playing = leaving = -1;
        if (now.Length < n) { now = new int[n]; before = new int[n]; stamp = new int[n]; }
        for (int i = 0; i < now.Length; i++) { stamp[i] = -9; before[i] = -1; }
        for (int i = 0; i < lead.Length; i++) { lead[i] = -1; last[i] = 0xFFFFFFFF; }
    }

    /// Adds the engine to a buffer that already holds the loudness of each sample (Unity: a source that plays a constant 1).
    public void Fill(float[] buffer, int channels, float rate)
    {
        int frames = buffer.Length / channels;
        if (bank != next) Take(next);
        if (bank == null || !bank.Complete) { answered = asked; Array.Clear(buffer, 0, buffer.Length); return; }
        int ask = asked;
        if (ask != answered)
        {
            answered = ask; leaving = playing; spotLeaving = spot; leave = 1f;
            playing = bank.Has(ask & 1) ? ask & 1 : -1; spot = 0.0;
        }
        float r0 = rpm, p0 = pull, g0 = gain, c0 = cabin;
        float r1 = Clamp(Rpm, 60f, 12000f), p1 = Clamp(Pull, 0f, 1f), g1 = Math.Max(0f, Gain), c1 = Clamp(Cabin, 0f, 1f);
        if (g0 <= 1e-5f && g1 <= 1e-5f && playing < 0 && leaving < 0) { rpm = r1; pull = p1; gain = g1; cabin = c1; Array.Clear(buffer, 0, buffer.Length); return; }
        float kLow = 1f - (float)Math.Exp(-2.0 * Math.PI * 180.0 / rate), kMid = 1f - (float)Math.Exp(-2.0 * Math.PI * 1600.0 / rate);
        float bass = Bass - 1f, treble = Treble - 1f, size = Clamp(Size, 0.5f, 2f);
        int at = 0;
        while (at < frames)
        {
            float a = (float)at / frames, speed = r0 + (r1 - r0) * a;
            double d = speed / 120.0 / rate * shake;
            int n = (int)Math.Min(Math.Min(Block, frames - at), Math.Max(1.0, Math.Ceiling((1.0 - turn) / d)));
            float b = (float)(at + n) / frames;
            Array.Clear(mix, 0, n);
            Strands(n, d, speed * size, (r0 + (r1 - r0) * b) * size, p0 + (p1 - p0) * a, p0 + (p1 - p0) * b, c0 + (c1 - c0) * a, c0 + (c1 - c0) * b);
            float ga = g0 + (g1 - g0) * a, gs = (g1 - g0) * (b - a) / n;
            bool extra = playing >= 0 || leaving >= 0;
            if (extra) Moments(n, c0 + (c1 - c0) * a, size, rate);
            for (int i = 0; i < n; i++)
            {
                float x = mix[i] * (ga + gs * i); if (extra) x += moment[i];
                low += (x - low) * kLow; mid += (x - mid) * kMid;
                x += low * bass + (x - mid) * treble;
                if (x > 0.7f) x = 0.7f + (x - 0.7f) / (1f + (x - 0.7f) * 3.3f); else if (x < -0.7f) x = -0.7f + (x + 0.7f) / (1f - (x + 0.7f) * 3.3f);
                int o = (at + i) * channels;
                for (int c = 0; c < channels; c++) buffer[o + c] *= x;
            }
            turn += d * n; at += n;
            if (turn >= 1.0)
            {
                turn -= Math.Floor(turn); number++;
                float loose = 0.010f * Clamp(1400f / Math.Max(speed, 300f), 0.12f, 1.2f);    // an idling engine is never quite even
                shake = 1f + loose * (Dice() + Dice() - 1f);
            }
        }
        rpm = r1; pull = p1; gain = g1; cabin = c1;
        if (Math.Abs(low) < 1e-12f) low = 0f; if (Math.Abs(mid) < 1e-12f) mid = 0f;
    }

    // One block of the recorded start or stop, and the end of one that was cut off by it.
    void Moments(int n, float seat, float size, float rate)
    {
        Array.Clear(moment, 0, n); float loud = Loud;
        if (playing >= 0 && !Moment(playing, n, ref spot, loud, 0f, seat, size, rate)) playing = -1;
        if (leaving >= 0)
        {
            float fall = loud / (0.02f * rate);
            if (!Moment(leaving, n, ref spotLeaving, loud * leave, fall, seat, size, rate)) leaving = -1;
            leave -= n / (0.02f * rate); if (leave <= 0f) leaving = -1;
        }
    }

    bool Moment(int kind, int n, ref double from, float loud, float fall, float seat, float size, float rate)
    {
        double end = 0.0; var data = bank.data;
        for (int layer = 0; layer < Layers; layer++)
        {
            Clip c = bank.clip[kind * Layers + layer]; if (c.length == 0) continue;
            float w = (layer == Inside ? seat : 1f - seat) * c.gain / 32768f; double step = c.rate / rate / size, at = from * c.rate;
            end = Math.Max(end, c.length / c.rate);
            if (w <= 0f) continue;
            for (int i = 0; i < n; i++, at += step)
            {
                int s = (int)at; if (s >= c.length) break;
                float f = (float)(at - s), v = loud - fall * i; if (v <= 0f) break;
                moment[i] += (data[c.start + s] + (data[c.start + s + 1] - data[c.start + s]) * f) * w * v;
            }
        }
        from += n / rate / size; return from < end;
    }

    // One block: every speed, side and place that can be heard, in step with the crank.
    void Strands(int n, double d, float ra, float rb, float pa, float pb, float ca, float cb)
    {
        int S = bank.speeds; float ua = Place(ra), ub = Place(rb);
        int j0 = (int)Math.Min(ua, ub), j1 = Math.Min(S - 1, (int)Math.Max(ua, ub) + 1);
        bool cabinToo = bank.has[Inside];
        for (int layer = 0; layer < Layers; layer++)
        {
            float la = !cabinToo ? 1f - layer : layer == Inside ? ca : 1f - ca, lb = !cabinToo ? 1f - layer : layer == Inside ? cb : 1f - cb;
            if (la <= 0f && lb <= 0f) continue;
            for (int side = 0; side < Sides; side++)
            {
                float sa = side == On ? pa : 1f - pa, sb = side == On ? pb : 1f - pb;
                if (sa <= 0f && sb <= 0f) continue;
                for (int j = j0; j <= j1; j++)
                {
                    float wa = Math.Max(0f, 1f - Math.Abs(ua - j)) * la * sa, wb = Math.Max(0f, 1f - Math.Abs(ub - j)) * lb * sb;
                    if (wa <= 0f && wb <= 0f) continue;
                    Strand((layer * Sides + side) * S + j, n, d, wa, wb);
                }
            }
        }
    }

    float Place(float r) => Clamp((float)Math.Log(Math.Max(r, 1f) / bank.first) / bank.step, 0f, bank.speeds - 1.0001f);

    // A new turn for this place in the bank. The first one asked for in a turn (the speed the engine has) follows what was heard
    // before; the speeds beside it take the turn that is most like it, so that they blend without cancelling each other.
    void Pick(int k)
    {
        int S = bank.speeds, row = k / S, j = k - row * S; ref Part p = ref bank.part[k]; var links = bank.links; int pick = -1;
        if (lead[row] >= 0 && stamp[row * S + lead[row]] == number)
        {
            int at = lead[row]; pick = now[row * S + at];
            while (at < j) { pick = links[(bank.part[row * S + at].link + pick) * Bank.Links + 3]; at++; }
            while (at > j) { pick = links[(bank.part[row * S + at].link + pick) * Bank.Links + 4]; at--; }
        }
        else
        {
            int old = -1;
            if (stamp[k] == number - 1) old = now[k];
            else if (j > 0 && stamp[k - 1] == number - 1) old = links[(bank.part[k - 1].link + now[k - 1]) * Bank.Links + 3];
            else if (j < S - 1 && stamp[k + 1] == number - 1) old = links[(bank.part[k + 1].link + now[k + 1]) * Bank.Links + 4];
            if (old < 0) pick = Math.Min(p.count - 1, (int)(Dice() * p.count));
            else
            {
                uint h = last[row]; float dice = Dice(); int first = dice < 0.66f ? 0 : dice < 0.88f ? 1 : 2;
                for (int tries = 0; tries < 3; tries++)
                {
                    pick = links[(p.link + old) * Bank.Links + (first + tries) % 3];
                    bool heard = false; for (int i = 0; i < 4 && i < p.count - 2; i++) if ((h >> (8 * i) & 255) == pick) heard = true;
                    if (!heard) break;
                }
            }
            lead[row] = j; last[row] = last[row] << 8 | (uint)pick;
        }
        if (pick >= p.count) pick = p.count - 1;
        before[k] = stamp[k] == number - 1 ? now[k] : -1;      // this speed was heard until now: the old turn runs out under the new one
        now[k] = pick; stamp[k] = number;
    }

    void Strand(int k, int n, double d, float wa, float wb)
    {
        ref Part p = ref bank.part[k];
        if (stamp[k] != number) Pick(k);
        var data = bank.data; float g = p.gain / 32768f, w = wa * g, ws = (wb - wa) * g / n;
        double pos = turn * p.length, step = d * p.length; int a0 = p.start + p.span * now[k];
        int i0 = 0; double edge = p.length * bank.margin;
        if (before[k] >= 0 && pos < edge)
        {
            int b0 = p.start + p.span * before[k]; double inv = 1.0 / edge;
            for (; i0 < n && pos < edge; i0++, pos += step, w += ws)
            {
                int s = (int)pos; float f = (float)(pos - s); int s2 = s; double q = pos + p.length; int t = (int)q; float e = (float)(q - t);
                float x = data[a0 + s2] + (data[a0 + s2 + 1] - data[a0 + s2]) * f, y = data[b0 + t] + (data[b0 + t + 1] - data[b0 + t]) * e;
                float v = (float)(pos * inv); v = v * v * (3f - 2f * v);
                mix[i0] += (y + (x - y) * v) * w;
            }
        }
        int end = p.length + 1;
        for (; i0 < n; i0++, pos += step, w += ws)
        {
            int s = (int)pos; if (s > end) s = end; float f = (float)(pos - s); if (f > 1f) f = 1f;
            mix[i0] += (data[a0 + s] + (data[a0 + s + 1] - data[a0 + s]) * f) * w;
        }
    }

    static float Clamp(float x, float a, float b) => x < a ? a : x > b ? b : x;
}
