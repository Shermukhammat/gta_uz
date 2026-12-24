using UnityEngine;

/// What the left hand, the magazine and the slide do during a reload, as plain numbers of the time 0..1.
/// The beats fit the sounds gun_reload_pistol, gun_reload_rifle and gun_shell.
public struct ReloadMoves
{
    /// Places of the left hand: on the gun, on the magazine in the gun, on the pulled out magazine, on the belt, on the slide or bolt.
    public enum Spot : byte { Support, Magazine, Out, Belt, Charge }

    public Spot from, to;
    public float k;                 // 0..1 from one to the other
    public float work;              // 0..1, how far the gun is held for the work
    public bool inHand, inGun;      // where the magazine is seen
    public float slide;             // 0..1 pulled back
    public float jolt;              // 0..1, the push when something locks
    public float grip;              // fingers of the left hand around small things

    const float Click = 0.475f;     // the new magazine locks

    static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

    void Go(Spot a, Spot b, float t0, float t1, float t) { from = a; to = b; k = Ease(t0, t1, t); }

    /// Pistol, small automatic, rifle.
    public static ReloadMoves Magazine(float t)
    {
        var m = new ReloadMoves { work = Ease(0f, 0.10f, t) * (1f - Ease(0.84f, 1f, t)), inGun = t < 0.06f || t >= Click, grip = Ease(0.03f, 0.07f, t) * (1f - Ease(0.86f, 0.95f, t)) };
        m.inHand = !m.inGun && !(t > 0.275f && t < 0.295f);
        if (t < 0.06f) m.Go(Spot.Support, Spot.Magazine, 0f, 0.06f, t);
        else if (t < 0.17f) m.Go(Spot.Magazine, Spot.Out, 0.06f, 0.17f, t);
        else if (t < 0.285f) m.Go(Spot.Out, Spot.Belt, 0.16f, 0.285f, t);
        else if (t < 0.40f) m.Go(Spot.Belt, Spot.Out, 0.285f, 0.405f, t);
        else if (t < 0.53f) m.Go(Spot.Out, Spot.Magazine, 0.395f, Click, t);
        else if (t < 0.74f) m.Go(Spot.Magazine, Spot.Charge, 0.53f, 0.69f, t);
        else m.Go(Spot.Charge, Spot.Support, 0.83f, 0.96f, t);
        m.slide = t < 0.81f ? Ease(0.745f, 0.80f, t) : 1f - Ease(0.81f, 0.83f, t);
        m.jolt = Mathf.Max(Bump(t - Click), Bump(t - 0.82f));
        return m;
    }

    static float Bump(float t) => t < 0f || t > 0.09f ? 0f : Mathf.Sin(t / 0.09f * Mathf.PI) * (1f - t / 0.09f);

    /// When shell i of n is in (0..1), for the sound and the hand.
    public static float ShellIn(int i, int n) => 0.10f + 0.68f * (i + 0.72f) / n;

    /// Pump shotgun: one shell after the other from the belt, then one stroke of the pump.
    public static ReloadMoves Shells(float t, int n)
    {
        var m = new ReloadMoves { work = Ease(0f, 0.09f, t) * (1f - Ease(0.78f, 0.88f, t)), inGun = true };
        const float a = 0.10f, b = 0.78f;
        if (t < a) { m.Go(Spot.Support, Spot.Belt, 0f, a, t); return m; }
        if (t >= b) { m.Go(Spot.Magazine, Spot.Support, b, b + 0.07f, t); m.slide = Pump((t - 0.875f) / 0.11f); return m; }
        float one = (b - a) / n, x = (t - a) / one;
        int i = Mathf.Min(n - 1, (int)x);
        x -= i;
        m.inHand = x < 0.72f;
        m.grip = 1f;
        if (x < 0.5f) m.Go(Spot.Belt, Spot.Out, 0f, 0.5f, x);
        else if (x < 0.76f) m.Go(Spot.Out, Spot.Magazine, 0.5f, 0.72f, x);
        else if (i < n - 1) m.Go(Spot.Magazine, Spot.Belt, 0.76f, 1f, x);
        else m.Go(Spot.Magazine, Spot.Magazine, 0f, 1f, x);
        m.jolt = Bump((x - 0.72f) * 0.4f) * 0.6f;
        return m;
    }

    /// One stroke of the pump, x 0..1: back, a short stop, forward.
    public static float Pump(float x) => x <= 0f || x >= 1f ? 0f : x < 0.62f ? Ease(0f, 0.30f, x) : 1f - Ease(0.66f, 0.96f, x);
}
