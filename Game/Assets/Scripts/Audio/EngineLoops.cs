using UnityEngine;

/// Which two loops of an engine a car in the traffic plays (TrafficAudio).
public static class EngineLoops
{
    /// The loop below the engine speed, and how far the engine is on the way to the next one. now: the loop it played until now.
    public static int Step(float[] rpm, float r, int now, out float up)
    {
        int i = Mathf.Clamp(now, 0, Mathf.Max(0, rpm.Length - 2));
        while (i > 0 && r < rpm[i]) i--;
        while (i < rpm.Length - 2 && r > rpm[i + 1]) i++;
        up = rpm.Length < 2 ? 0f : Mathf.Clamp01(Mathf.Log(Mathf.Max(r, 1f) / rpm[i]) / Mathf.Log(rpm[i + 1] / rpm[i]));
        return i;
    }
}
