using UnityEngine;

/// Presses the pedals like a foot: a quick first bite, then the rest within a third of a second, so a short tap is a light touch.
/// Like a good driver it lifts a little when the driven wheels spin or the front wheels lock (cars without ABS).
/// Plain class, no scene.
public class PedalFoot
{
    public float gasTime = 0.45f, brakeTime = 0.30f;      // s from the first bite to the floor
    public float spinSlip = 0.09f, lockSlip = 0.24f;      // slip where the foot starts to lift

    float gas, brake, gasLift = 1f, brakeLift = 1f;
    public float Gas => gas * gasLift;
    public float Brake => brake * brakeLift;

    public void Reset() { gas = brake = 0f; gasLift = brakeLift = 1f; }

    public void Step(float wantGas, float wantBrake, float speed, float spin, float locked, float dt)
    {
        gas = Press(gas, wantGas, 0.35f, gasTime, dt);
        brake = Press(brake, wantBrake, 0.3f, brakeTime, dt);

        // The gas button knows only on and off. Without this the front wheels spin all the way through first gear and the tyres
        // squeal as if something rubs on them. The more they slip, the more the foot lifts: the car pulls away at its best grip.
        float lift = Mathf.Lerp(1f, 0.3f, (spin - spinSlip) / 0.16f);
        gasLift = Mathf.MoveTowards(gasLift, lift, dt * (lift < gasLift ? 6f : 1.8f));
        bool locking = locked > lockSlip && Mathf.Abs(speed) > 4f;
        brakeLift = Mathf.MoveTowards(brakeLift, locking ? 0.45f : 1f, dt * (locking ? 3.2f : 1.1f));
    }

    static float Press(float now, float want, float bite, float time, float dt)
    {
        if (want <= now) return Mathf.MoveTowards(now, want, dt * 9f);
        float first = Mathf.Min(want, bite);
        return now < first ? Mathf.MoveTowards(now, first, dt * 6f) : Mathf.MoveTowards(now, want, dt * (1f - bite) / time);
    }
}
