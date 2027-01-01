using UnityEngine;

/// The parking brake as the player works it: a hand lever in older cars, a button with a P in newer ones. Held while the car drives it is the
/// handbrake for a sharp turn. Let go at a standstill it stays on. The next press lets it off again, and the electric one opens by itself
/// when he gives gas. Plain numbers, no scene.
public class ParkingBrake
{
    const float Stands = 1.2f;                    // m/s
    const float Gas = 0.12f;

    /// Stays on without anybody's hand.
    public bool On { get; private set; }
    /// Brakes right now.
    public bool Pulls => On || acts;
    /// He gives gas against the lever: s.
    public float Fights { get; private set; }

    bool acts, was;

    public void Off() { On = acts = was = false; Fights = 0f; }

    public void Step(bool electric, bool pressed, float gas, float speed, float dt)
    {
        if (pressed && !was) { if (On) On = false; else acts = true; }
        if (!pressed && acts) { acts = false; On = Mathf.Abs(speed) < Stands && gas < Gas; }
        if (electric && On && gas > Gas) On = false;
        was = pressed;
        Fights = On && gas > Gas ? Fights + dt : 0f;
    }
}
