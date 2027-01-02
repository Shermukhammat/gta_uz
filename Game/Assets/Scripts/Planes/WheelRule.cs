using UnityEngine;

/// When the wheels of a plane go up and come down by themselves. The pilot never has to think of them, but there is a button, and what he chose
/// with it stays for a while. Knows nothing of the scene.
public class WheelRule
{
    public const float Hold = 20f;                          // s that his own choice stays
    const float Up = 10f, Low = 102f, LowBig = 128f;         // m over the ground: above Up they go in, below Low they may come out. Those of an airliner need twice the time

    /// Where the lever is. The legs follow in their own time.
    public bool Down { get; private set; } = true;
    /// He wants to land, but the plane is too fast for its wheels.
    public bool TooFast { get; private set; }

    float hand, since, pushing;

    public void Put(bool down) { Down = down; hand = since = pushing = 0f; TooFast = false; }

    /// The button. Returns why it cannot be, or null.
    public string Toggle(JetFlight f)
    {
        if (f.grounded) return "Yerda g‘ildirak yig‘ilmaydi";
        if (f.Hover) return "Vertikal parvozda g‘ildirak yig‘ilmaydi";
        if (!Down && f.Speed > f.numbers.liftOff * 2.2f) return "Tezlik katta, avval sekinlang";
        Down = !Down; hand = Hold; since = 0f;
        return null;
    }

    public void Step(float dt, JetFlight f, float height, JetInput i)
    {
        if (f.grounded) { Put(true); return; }
        // On its jets: out as soon as it is slow enough for them, in again when it flies away.
        if (f.Hover) { if (!Down && f.Speed < f.numbers.liftOff * 1.5f) Down = true; hand = since = pushing = 0f; TooFast = false; return; }
        if (f.Jets > 0f) { since = Down && height > Up ? since + dt : 0f; if (since > 0.25f) { Down = false; since = 0f; } return; }
        hand = Mathf.Max(0f, hand - dt);
        float v = f.Speed, lift = f.numbers.liftOff, rise = f.velocity.y;
        // He wants to go down: the stick says so, or the plane sinks. Level wings, or it is a loop or a turn.
        bool sinks = height < (f.numbers.heavy ? LowBig : Low) && (i.pitch < -0.08f || rise < -2f) && Mathf.Abs(f.bank) < 50f && f.pitch > -35f && f.pitch < 12f;
        pushing = sinks && !Down && v > lift * 1.55f ? pushing + dt : 0f; TooFast = pushing > 1.5f;
        if (hand > 0f) return;
        bool change = Down ? height > Up && rise > Mathf.Max(2.5f, v * 0.045f) || v > lift * 1.9f : sinks && v < lift * 1.55f;
        since = change ? since + dt : 0f;
        if (since > (Down ? 0.25f : 0.5f)) { Down = !Down; since = 0f; }
    }
}
