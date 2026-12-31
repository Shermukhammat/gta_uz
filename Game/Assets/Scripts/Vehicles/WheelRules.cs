using System;
using UnityEngine;

/// When a crash knocks a wheel off. Plain numbers, no scene. lost = speed the crash takes from the car, m/s (see PieceRules).
/// First the wheel is bent (CarController.Bend). To tear it off, the crushed metal has to reach it: a hit at the corner of the
/// bumper needs about 80 km/h at a wall, one right at the wheel about 40, and the middle of the front only takes it in the worst crash.
public static class WheelRules
{
    const float Skin = 1.8f;                       // m/s that sheet and plastic take before anything behind them moves
    const float Crushed = 0.045f;                  // m that the body is pushed in per m/s
    const float Never = 8f, Surely = 18f;          // speed that is left when the crash has reached the wheel, m/s

    /// Metres from a hit (space of the car) to the tyre, seen from above. A nose is pushed in lengthways: what lies beside the hit is further away
    /// for it, so a hit in the middle leaves the wheels of a narrow car too.
    public static float Gap(Vector3 at, Vector3 wheel, float radius, float width)
    {
        float x = Mathf.Max(0f, Mathf.Abs(at.x - wheel.x) - width * 0.5f) * 1.5f, z = Mathf.Max(0f, Mathf.Abs(at.z - wheel.z) - radius);
        return Mathf.Sqrt(x * x + z * z);
    }

    /// 0 to 1. bent = degrees the wheel leans already: it sits looser.
    public static float Chance(float lost, float gap, float bent) => Mathf.Clamp01((lost - Skin - gap / Crushed + bent * 0.5f - Never) / (Surely - Never));

    /// The wheel next to a hit, -1 = none left. gone = bits of the wheels that are off already.
    public static int Nearest(Vector3 at, Func<int, Vector3> wheel, float radius, float width, int gone)
    {
        int best = -1; float least = float.MaxValue;
        for (int i = 0; i < 4; i++)
        {
            if ((gone & 1 << i) != 0) continue;
            float g = Gap(at, wheel(i), radius, width) + 0.01f * (at - wheel(i)).magnitude;
            if (g < least) { least = g; best = i; }
        }
        return best;
    }
}
