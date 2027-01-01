using System;
using System.Collections.Generic;
using UnityEngine;

/// Who drives against the player: cars of about the same class as his own, and their nicknames.
public static class RaceField
{
    public static readonly string[] Names = { "Bobur", "Sanjar", "Kamola", "Jasur", "Dilshod", "Malika", "Aziz", "Otabek", "Nodira", "Sherzod" };
    const float Near = 0.2f, Far = 0.45f;       // ln of the ratio: cars up to a fifth stronger or weaker are the same class; farther away than half as strong again nobody has a chance

    /// Watts for every kilogram: it decides who is in front at the end of a straight.
    public static float Strength(CarSpec c)
    {
        float most = 0f; for (float rpm = 600f; rpm <= c.redlineRpm; rpm += 150f) most = Mathf.Max(most, c.torque.Evaluate(rpm) * rpm);
        return most * Mathf.PI / 30f * c.efficiency / Mathf.Max(1f, c.mass);
    }

    /// n cars of his class, all different as long as there are enough. When the class is small, those that come next, and then some twice.
    public static List<CarSpec> Pick(IReadOnlyList<CarSpec> cars, CarSpec mine, int n, System.Random rnd)
    {
        float his = Mathf.Max(1f, Strength(mine)); var all = new List<(CarSpec car, float off)>();
        foreach (var c in cars) if (c && c.prefab && c.mass < 3500f) all.Add((c, Mathf.Abs(Mathf.Log(Mathf.Max(1f, Strength(c)) / his))));
        all.Sort((a, b) => a.off.CompareTo(b.off));
        int pool = 0; while (pool < all.Count && (all[pool].off < Near || pool < n + 1 && all[pool].off < Far)) pool++;
        if (pool == 0) pool = Mathf.Min(n, all.Count);
        var picked = new List<CarSpec>(n); if (pool == 0) return picked;
        var left = new List<CarSpec>();
        while (picked.Count < n)
        {
            if (left.Count == 0) for (int i = 0; i < pool; i++) left.Add(all[i].car);
            int k = rnd.Next(left.Count); picked.Add(left[k]); left.RemoveAt(k);
        }
        // The slowest stands in front: nobody has to pass through the others on the first metres.
        picked.Sort((a, b) => Strength(a).CompareTo(Strength(b)));
        return picked;
    }

    /// n names, all different.
    public static string[] Call(int n, System.Random rnd)
    {
        var left = new List<string>(Names); var got = new string[n];
        for (int i = 0; i < n; i++) { int k = rnd.Next(left.Count); got[i] = left[k]; left.RemoveAt(k); }
        return got;
    }
}
