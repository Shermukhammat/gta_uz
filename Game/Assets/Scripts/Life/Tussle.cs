using UnityEngine;

/// Two people pull at each other. The bar stands between them: at 1 the player has won, at 0 the other one. Only the rule; Scuffle shows it.
public class Tussle
{
    public const float Quickest = 0.07f;           // s between two taps that count: faster is a machine

    public float Bar { get; private set; }
    float gives, pulls, since;

    /// gives = what one tap of somebody like 1 is worth. pulls = what the other one wins in a second; below 0 the player wins even without a tap.
    public void Begin(float start, float gives, float pulls) { Bar = Mathf.Clamp(start, 0.02f, 0.98f); this.gives = gives; this.pulls = pulls; since = 1f; }

    /// 1 = the player has won, -1 = lost, 0 = it goes on. more = others who help against him.
    public int Step(float dt, bool tap, float more = 0f)
    {
        since += dt;
        if (tap && since >= Quickest) { Bar += gives; since = 0f; }
        Bar = Mathf.Clamp01(Bar - (pulls + more) * dt);
        return Bar >= 1f ? 1 : Bar <= 0f ? -1 : 0;
    }

    // ------------------------------------------------------------------ who against whom
    /// An officer holds him, he stands. Five quick taps a second set an ordinary man free in three to four seconds.
    public void Held(float mine) => Begin(0.45f, 0.085f * mine, 0.27f * Might.Officer);
    /// He lies already, an officer on his back: until the handcuffs click he has a last small chance.
    public void Lying(float mine) => Begin(0.22f, 0.062f * mine, 0.10f * Might.Officer);
    /// Somebody tears at him while he holds on to the steering wheel.
    public void Clings(float mine, float theirs) => Begin(0.5f, 0.085f * mine, 0.26f * theirs);
    /// He pulls a driver out: that goes by itself when he is the stronger one, tapping helps. willing = how much the other one gives in.
    public void Tears(float mine, float theirs, float willing)
    {
        float against = 0.32f * theirs - 0.36f * mine + 0.07f * (1f - willing); if (Mathf.Abs(against) < 0.07f) against = against < 0f ? -0.07f : 0.07f;      // two equal ones do not stand there for ever
        Begin(0.35f + 0.35f * willing, 0.075f * mine, against);
    }
}
