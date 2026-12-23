using System.Collections.Generic;
using UnityEngine;

/// Height of the ground everywhere in the city: a gentle fall from the north-east to the south-west with long
/// soft waves, flat around Amir Temur square, a little higher along the canal so its bridges are natural humps.
public static class CityHeight
{
    public static PathLine canal;
    public const float CanalHalf = 8.5f;          // top of the canal walls
    public const float WaterHalf = 5.6f;
    public const float BankRise = 0.6f;

    static float Base(float x, float z)
    {
        float tilt = 0.003f * (0.45f * x + 0.9f * z);
        float waves = 0.9f * Mathf.Sin((x * 0.93f + z * 0.36f) * (6.2832f / 780f) + 0.7f)
                    + 0.72f * Mathf.Sin((x * -0.28f + z * 0.96f) * (6.2832f / 660f) + 2.1f)
                    + 0.2f * Mathf.Sin((x * 0.64f - z * 0.77f) * (6.2832f / 360f) + 0.3f);
        return tilt + waves;
    }

    static readonly float Zero = Base(0f, 0f);

    static float Open(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        return (Base(x, z) - Zero) * Plan2.Smooth(80f, 420f, r);
    }

    static float[] padLevel;

    /// Ground level without the canal banks. Big buildings and squares stand on level pads.
    static float Land(float x, float z)
    {
        if (padLevel == null)
        {
            padLevel = new float[CityPlan.pads.Length];
            for (int i = 0; i < padLevel.Length; i++) padLevel[i] = Open(CityPlan.pads[i][0], CityPlan.pads[i][1]);
        }
        float h = Open(x, z), sum = 0f, level = 0f, keep = 1f;
        for (int i = 0; i < padLevel.Length; i++)
        {
            var p = CityPlan.pads[i];
            float dx = x - p[0], dz = z - p[1], d2 = dx * dx + dz * dz;
            if (d2 > p[3] * p[3]) continue;
            float k = 1f - Plan2.Smooth(p[2], p[3], Mathf.Sqrt(d2));
            sum += k; level += k * padLevel[i]; keep *= 1f - k;
        }
        return sum > 0f ? Mathf.Lerp(level / sum, h, keep) : h;
    }

    public static float At(Vector2 p) => At(p.x, p.y);

    public static float At(float x, float z)
    {
        float h = Land(x, z);
        if (canal != null && x < -120f && x > -540f)
        {
            float d = canal.Distance(new Vector2(x, z));
            if (d < 95f) h += BankRise * (1f - Plan2.Smooth(14f, 95f, d));
        }
        return h;
    }

    public static Vector3 On(Vector2 p, float lift = 0f) => new Vector3(p.x, At(p.x, p.y) + lift, p.y);

    public static Vector3 Normal(Vector2 p)
    {
        const float e = 2f;
        float dx = At(p.x + e, p.y) - At(p.x - e, p.y), dz = At(p.x, p.y + e) - At(p.x, p.y - e);
        return new Vector3(-dx / (2f * e), 1f, -dz / (2f * e)).normalized;
    }

    /// Water surface s metres along the canal: follows the land smoothly but never rises downstream.
    static float[] water;
    const float WaterStep = 20f;
    public static float Water(float s)
    {
        if (water == null)
        {
            int n = Mathf.CeilToInt(canal.Length / WaterStep) + 2;
            water = new float[n];
            float level = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                Vector2 q = canal.At(i * WaterStep);
                float low = At(q);
                for (int k = 1; k <= 3; k++) low = Mathf.Min(low, At(canal.At(i * WaterStep + k * 15f)));   // look ahead: no banks under water
                level = Mathf.Min(level, low - 2.3f);
                water[i] = level;
            }
        }
        float f = Mathf.Clamp(s / WaterStep, 0f, water.Length - 1.001f);
        int a = (int)f;
        return Mathf.Lerp(water[a], water[a + 1], f - a);
    }

    public static void Reset() { water = null; canal = null; padLevel = null; }
}
