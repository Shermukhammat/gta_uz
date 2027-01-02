using System;
using UnityEngine;

/// The fuel of a plane. The tank is as large as that of the real one, but a minute here burns as much as many minutes there: a full tank lasts 15 to 20 minutes
/// of flying. Only numbers, no scene.
[Serializable]
public class JetTank
{
    /// so'm a litre. What the airports of Uzbekistan paid for a tonne of Jet A-1 on 24 November 2026, 18.3 million (gazeta.uz), at 0.8 kg a litre.
    public const long Price = 14600;
    public const float Low = 0.25f, Last = 0.10f;              // shares of the tank from which he is warned
    /// What an engine takes, compared with easy flying: standing with no gas, the afterburner, and standing in the air.
    public const float Idle = 0.12f, Burning = 2.5f, Standing = 1.5f;

    public float litres = 6000f;                               // a full tank
    public float minutes = 16f;                                // it lasts so long

    /// 0 = empty, 1 = full.
    public float Share { get; private set; } = 1f;
    public bool Empty => Share <= 0f;
    public float Litres => Share * litres;
    /// Litres that still go in.
    public float Room => (1f - Share) * litres;
    /// Minutes of easy flying that are left.
    public float Minutes => Share * minutes;

    public void Set(float share) { Share = Mathf.Clamp01(share); said = Share > Low ? 0 : Share > Last ? 1 : Share > 0f ? 2 : 3; }

    /// How fast it burns now, 1 = easy flying. In the air never less than that: nobody flies longer than the tank lasts.
    public static float Flow(float power, float burner, float jets, bool grounded)
    {
        float gas = grounded ? Mathf.Lerp(Idle, 1f, power) : Mathf.Max(1f, Mathf.Lerp(0.7f, 1.2f, power));
        return Mathf.Max(Mathf.Lerp(gas, Burning, burner), grounded ? 0f : jets * Standing);
    }

    public void Burn(float dt, float flow) => Share = Mathf.Max(0f, Share - dt * flow / (minutes * 60f));

    /// Puts so many litres in, as far as there is room. Returns how many went in.
    public float Pour(float more)
    {
        more = Mathf.Clamp(more, 0f, Room); Share = Room - more < 0.5f ? 1f : Mathf.Clamp01(Share + more / litres); if (Share > Low) said = 0; else if (Share > Last) said = Mathf.Min(said, 1); else said = Mathf.Min(said, 2);
        return more;
    }

    public static long Cost(float litres) => (long)Math.Round(litres * (double)Price / 1000.0) * 1000;
    /// Litres he can pay for.
    public static float For(long som) => som <= 0 ? 0f : (float)(som / (double)Price);

    int said;
    /// What he has to hear now, each thing once. null = nothing.
    public string News()
    {
        int now = Share > Low ? 0 : Share > Last ? 1 : Share > 0f ? 2 : 3; if (now <= said) return null;
        said = now;
        return now == 3 ? "Yoqilg‘i tugadi, dvigatel o‘chdi! Sirpanib qo‘ning" : now == 2 ? "Yoqilg‘i tugayapti! Tezroq qo‘ning" : $"Yoqilg‘i kam: yana {Mathf.Max(1, Mathf.RoundToInt(Minutes))} daqiqa uchasiz";
    }
}
