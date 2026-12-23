using UnityEngine;

/// Spring, damper and rubber stops of one wheel. Plain maths, no scene.
/// x = metres the wheel is above its rest position (+ = compressed), v = how fast it is compressing (m/s).
public struct SuspensionCorner
{
    public float load;                 // N carried when the car stands still
    public float spring;               // N/m
    public float bumpDamp, reboundDamp;// N per m/s, compressing and extending
    public float bump, droop;          // m of travel above and below the rest position
    public float stopDamp;             // N per m/s in the bump stop: catches a hard landing within a few centimetres

    const float BumpKnee = 0.30f, ReboundKnee = 0.55f;    // m/s: above this the damper gets softer, like a real one
    const float StopStart = 0.55f;     // the rubber stop begins at this part of the bump travel

    /// Spring from its frequency in Hz and damping ratio, for the mass this wheel carries.
    public static SuspensionCorner Create(float load, float hz, float damping, float travel)
    {
        float mass = load / 9.81f, w = 2f * Mathf.PI * hz, k = mass * w * w;
        float c = 2f * damping * Mathf.Sqrt(k * mass);
        return new SuspensionCorner
        {
            load = load, spring = k, bumpDamp = c * 0.8f, reboundDamp = c * 1.2f,
            bump = travel * 0.5f, droop = travel * 0.5f, stopDamp = 1.7f * Mathf.Sqrt(k * mass)
        };
    }

    /// Force that pushes the body up and the tyre down. Never negative: a wheel cannot pull on the road.
    /// fall = the part of v that comes from the body coming down (landing), not from the ground going up (kerb).
    public float Force(float x, float v, float fall = 0f)
    {
        if (x <= -droop) return 0f;
        float a = Mathf.Abs(v), knee = v > 0f ? BumpKnee : ReboundKnee;
        float damper = (v > 0f ? bumpDamp : reboundDamp) * (a < knee ? a : knee + (a - knee) * (v > 0f ? 0.4f : 0.6f));
        float f = load + spring * Mathf.Min(x, bump) + (v > 0f ? damper : -damper);

        float stop = (x / bump - StopStart) / (1f - StopStart);
        if (stop > 0f)
        {
            // The rubber swallows most of the push: coming back it gives only a small part of it. So a kerb does not throw
            // the car up, and a hard landing ends on the ground instead of bouncing.
            stop = Mathf.Min(stop, 2f);
            f += spring * bump * stop * stop * (1.2f + 1.1f * stop) * (v > 0f ? 1f : Mathf.Max(0.12f, 1f + v * 4f));
            if (fall > 0f) f += stopDamp * stop * Mathf.Min(fall, 6f);
        }

        float end = (x + droop) / (0.3f * droop);          // let go softly at the end of the droop
        if (end < 1f) f *= end * end * (3f - 2f * end);
        return Mathf.Clamp(f, 0f, load * 13f);
    }

    /// 0 = hanging, 1 = on the bump stop.
    public float Compression(float x) => Mathf.Clamp01((x + droop) / (bump + droop));
}
