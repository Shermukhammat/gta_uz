using UnityEngine;

/// Presses the pedals like a quick foot: a first bite at once, then the rest. The buttons on the screen know only on and off,
/// so a short tap is a light touch, and holding the brake for a sixth of a second is a full stop.
/// Like a good driver it lifts a little when the driven wheels spin. The brakes never lock: the player's car has ABS.
/// Plain class, no scene.
public class PedalFoot
{
    public float gasBite = 0.4f, gasTime = 0.30f;         // the first bite, and s from there to the floor
    public float brakeBite = 0.5f, brakeTime = 0.12f;
    public float spinSlip = 0.09f;                        // slip where the foot starts to lift

    float gas, brake, gasLift = 1f;
    public float Gas => gas * gasLift;
    public float Brake => brake;

    public void Reset() { gas = brake = 0f; gasLift = 1f; }

    public void Step(float wantGas, float wantBrake, float speed, float spin, float dt)
    {
        gas = Press(gas, wantGas, gasBite, gasTime, dt);
        brake = Press(brake, wantBrake, brakeBite, brakeTime, dt);

        // Without this the front wheels spin all the way through first gear and the tyres squeal as if something rubs on them.
        // The more they slip, the more the foot lifts: the car pulls away at its best grip.
        float lift = Mathf.Lerp(1f, 0.3f, (spin - spinSlip) / 0.16f);
        gasLift = Mathf.MoveTowards(gasLift, lift, dt * (lift < gasLift ? 6f : 1.8f));
    }

    static float Press(float now, float want, float bite, float time, float dt)
    {
        if (want <= now) return Mathf.MoveTowards(now, want, dt * 12f);
        float first = Mathf.Min(want, bite);
        return now < first ? Mathf.MoveTowards(now, first, dt * 14f) : Mathf.MoveTowards(now, want, dt * (1f - bite) / time);
    }
}
