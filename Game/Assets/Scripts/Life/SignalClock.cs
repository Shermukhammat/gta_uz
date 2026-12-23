using UnityEngine;

/// The timing of every junction with lights: green, 3 s yellow, 1.5 s all red, next phase.
/// A group that is green in this phase and in the next one stays green in between.
public class SignalClock
{
    public const float Yellow = 3f, AllRed = 1.5f;

    readonly RoadNetwork net;
    readonly int[] phase;
    readonly float[] left;       // seconds until the next phase starts (green rest + yellow + all red)

    public SignalClock(RoadNetwork net)
    {
        this.net = net;
        phase = new int[net.junctions.Length];
        left = new float[net.junctions.Length];
        for (int j = 0; j < phase.Length; j++)
        {
            var p = net.junctions[j].phases;
            if (p.Length == 0) continue;
            phase[j] = (j * 7) % p.Length;                      // neighbours do not switch together
            left[j] = Length(p[phase[j]]) * (0.35f + 0.6f * ((j * 13) % 10) / 10f);
        }
    }

    static float Length(RoadNetwork.SignalPhase p) => Mathf.Max(4f, p.seconds) + Yellow + AllRed;

    public void Step(float dt)
    {
        for (int j = 0; j < phase.Length; j++)
        {
            var p = net.junctions[j].phases;
            if (p.Length < 2) continue;
            left[j] -= dt;
            int guard = 0;
            while (left[j] <= 0f && guard++ < 8) { phase[j] = (phase[j] + 1) % p.Length; left[j] += Length(p[phase[j]]); }
            if (left[j] <= 0f) left[j] = Length(p[phase[j]]);    // after a very long pause
        }
    }

    static bool Has(int[] list, int g)
    {
        for (int i = 0; i < list.Length; i++) if (list[i] == g) return true;
        return false;
    }

    public bool HasLights(int junction) => junction >= 0 && junction < phase.Length && net.junctions[junction].phases.Length > 0;
    public int Phase(int junction) => phase[junction];

    /// Light a driver sees. Junctions and groups without lights are always green.
    public SignalColor Color(int junction, int group)
    {
        if (group < 0 || !HasLights(junction)) return SignalColor.Green;
        var p = net.junctions[junction].phases;
        if (p.Length == 1) return Has(p[0].green, group) ? SignalColor.Green : SignalColor.Red;
        if (!Has(p[phase[junction]].green, group)) return SignalColor.Red;
        if (left[junction] > Yellow + AllRed || Has(p[(phase[junction] + 1) % p.Length].green, group)) return SignalColor.Green;
        return left[junction] > AllRed ? SignalColor.Yellow : SignalColor.Red;
    }

    /// Seconds people still have on this crossing, 0 when it is red. Counts until crossing cars get green.
    public float WalkTime(int junction, int group)
    {
        if (group < 0 || !HasLights(junction)) return 999f;
        var p = net.junctions[junction].phases;
        if (!Has(p[phase[junction]].walk, group)) return 0f;
        if (p.Length == 1) return 999f;
        return left[junction] > Yellow + AllRed ? left[junction] : 0f;
    }

    /// Green man; Yellow = dark, used to make the last seconds flash.
    public SignalColor WalkColor(int junction, int group, float time)
    {
        float t = WalkTime(junction, group);
        if (t <= 0f) return SignalColor.Red;
        if (t < Yellow + AllRed + 4f && Mathf.Repeat(time, 0.8f) > 0.45f) return SignalColor.Yellow;
        return SignalColor.Green;
    }
}
