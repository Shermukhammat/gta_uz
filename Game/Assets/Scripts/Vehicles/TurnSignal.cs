using UnityEngine;

/// The turn lights of one car: the lever for left and right, and the button for the hazard lights. It blinks the moment it is switched on,
/// and the lever springs back after the turn like in a real car. Plain numbers, no scene.
public class TurnSignal
{
    public const float Beats = 1.45f;             // per second
    const float Lit = 0.55f;                      // part of a beat with light
    const float Turned = 32f, Shifted = 2.5f;     // degrees to the signalled side that are a real turn, and the least of a change of lanes
    const float Calm = 4f;                        // degrees per second: he drives straight on again
    const float AfterTurn = 0.35f, AfterShift = 0.9f;      // s straight on until the lever springs back
    const float Forgotten = 220f;                 // m straight on with the lever still out

    /// Where the lever is: -1 left, 0 middle, 1 right.
    public int Lever { get; private set; }
    public bool Hazard { get; private set; }
    public bool On => Hazard || Lever != 0;
    /// Inside the bright half of the blinking.
    public bool Bright => On && Mathf.Repeat(beat, 1f) < Lit;

    float beat, gone, most, calm, metres;         // gone = degrees turned to the signalled side since the lever is out, most = the farthest of it

    public void Left() => Move(-1);
    public void Right() => Move(1);
    public void Warn(bool on) { if (on && !On) beat = 0f; Hazard = on; }
    public void Off() { Lever = 0; Hazard = false; beat = 0f; }

    void Move(int to)
    {
        if (!On) beat = 0f;
        Lever = Lever == to ? 0 : to;
        gone = most = calm = metres = 0f;
    }

    /// turn = degrees per second the car turns to the right, speed in m/s.
    public void Step(float dt, float turn, float speed)
    {
        if (!On) return;
        beat += dt * Beats;
        if (Lever == 0) return;
        gone += turn * Lever * dt; most = Mathf.Max(most, gone);
        bool straight = Mathf.Abs(turn) < Calm;
        calm = straight ? calm + (speed > 1f ? dt : 0f) : 0f;
        metres = straight && speed > 8f ? metres + speed * dt : straight ? metres : 0f;
        bool round = most > Turned && calm > AfterTurn, shifted = most > Shifted && gone < most * 0.45f && calm > AfterShift;
        if (round || shifted || metres > Forgotten) { Lever = 0; if (!Hazard) beat = 0f; }
    }

    /// For CarRig.SetLamps. While a signal is on, its lamp stays orange in the dark half too: white daytime lights wait there.
    public Lamps Lamps
    {
        get
        {
            if (!On) return Lamps.None;
            Lamps l = Hazard ? Lamps.SignalL | Lamps.SignalR : Lever < 0 ? Lamps.SignalL : Lamps.SignalR;
            if (Bright) l |= Hazard ? Lamps.Left | Lamps.Right : Lever < 0 ? Lamps.Left : Lamps.Right;
            return l;
        }
    }
}
