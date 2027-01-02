using UnityEngine;

/// How strong somebody is when two people pull at each other. 1 = an ordinary man. Most women are weaker than most men, old people weaker than young ones, and
/// everybody has their own strength: a strong woman beats a weak man. The same person is always as strong.
public static class Might
{
    public const float Officer = 1.12f;

    static float Dice(int look, uint what) { uint n = ((uint)look + what) * 2654435761u; n ^= n >> 15; n = n * 2246822519u >> 8; return n % 1000u / 999f; }

    public static float Of(int look, bool female, float pace)
    {
        float luck = Dice(look, 1117u) + Dice(look, 5503u) - 1f;                // -1..1, mostly near 0
        float m = female ? 0.72f + 0.24f * luck : 1f + 0.28f * luck;
        return Mathf.Max(0.35f, pace < 1.05f ? m - 0.22f : m);
    }

    public static float Of(Person p, int look) => p ? Of(look, p.female, p.pace) : 1f;

    /// The heroes are used to trouble.
    public static float Hero(Person p) => p && p.female ? 0.92f : 1.12f;
}
