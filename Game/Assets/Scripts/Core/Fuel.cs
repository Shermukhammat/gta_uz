using System;
using UnityEngine;

/// What an engine can run on. Petrol stands for whatever goes into the tank: the bus takes diesel (CarSpec.grade).
public enum Fuel : byte { None, Petrol, Power, Propane, Methane }

/// What is used up in one car, and its gas equipment. Saved with the garage (Unity's JSON: plain fields, a missing one is 0), so an empty
/// sheet is a full car.
[Serializable]
public class FuelSheet
{
    public float petrol, power, gas;         // used up: litres, kWh, litres of propane or m3 of methane
    public int kit;                          // gas equipment: 0 = none, Fuel.Propane or Fuel.Methane
    public bool onPetrol;                    // the driver switched the gas off
}

/// Tanks, batteries and gas bottles: how much fits in, how fast it goes, what it costs. Real sizes and prices; only the driving is quicker
/// than in life: a full car lasts 20 minutes at most (the user's wish), the others less in proportion to how far the real ones go.
///   Prices in Tashkent: petrol and diesel uz.kursiv.media 21 December 2026, propane spot.uz 11 December 2026, methane uzgid.uz December 2026,
///   charging kun.uz 23 October 2026. Gas equipment: no source found, our guess.
public static class Fuels
{
    const int Ai92 = 12900, Ai95 = 19500, Diesel = 16500, PropaneLitre = 8000, MethaneCube = 5750, KiloWattHour = 2500;
    const float PropaneBottle = 42f, MethaneBottle = 17f;                       // l that go into a 50 l bottle, m3 in one of 85 l at 200 bar
    const float PropaneMore = 1.17f, MethaneMore = 1.02f;                       // l and m3 for one litre of petrol
    const float Town = 17f, Usual = 620f, Longest = 18.8f, Shortest = 6f;        // min for a car that goes this many km in life; the others a little more and less

    public static long KitPrice(Fuel f) => f == Fuel.Methane ? 8000000 : f == Fuel.Propane ? 3500000 : 0;
    public static bool IsGas(Fuel f) => f == Fuel.Propane || f == Fuel.Methane;

    // ------------------------------------------------------------------ how much
    public static float Full(CarSpec s, FuelSheet t, Fuel f)
    {
        switch (f)
        {
            case Fuel.Petrol: return s.tank;
            case Fuel.Power: return s.battery;
            case Fuel.Propane: return t != null && t.kit == (int)f ? PropaneBottle : 0f;
            case Fuel.Methane: return t != null && t.kit == (int)f ? MethaneBottle : 0f;
            default: return 0f;
        }
    }

    static float Gone(FuelSheet t, Fuel f) => t == null ? 0f : f == Fuel.Petrol ? t.petrol : f == Fuel.Power ? t.power : t.gas;
    static void SetGone(FuelSheet t, Fuel f, float gone) { if (f == Fuel.Petrol) t.petrol = gone; else if (f == Fuel.Power) t.power = gone; else t.gas = gone; }

    public static float Left(CarSpec s, FuelSheet t, Fuel f) => Mathf.Max(0f, Full(s, t, f) - Mathf.Max(0f, Gone(t, f)));
    public static float Room(CarSpec s, FuelSheet t, Fuel f) => Full(s, t, f) - Left(s, t, f);
    public static float Share(CarSpec s, FuelSheet t, Fuel f) { float full = Full(s, t, f); return full > 0f ? Left(s, t, f) / full : 0f; }

    /// What it runs on now: the battery of a hybrid and the gas come first, then what is left. None = the car stands.
    public static Fuel Now(CarSpec s, FuelSheet t)
    {
        if (Left(s, t, Fuel.Power) > 0f) return Fuel.Power;
        var gas = Gas(t); bool any = Left(s, t, gas) > 0f, petrol = Left(s, t, Fuel.Petrol) > 0f;
        return any && !(t.onPetrol && petrol) ? gas : petrol ? Fuel.Petrol : Fuel.None;
    }

    /// The kind of gas it is fitted for.
    public static Fuel Gas(FuelSheet t) => t != null && IsGas((Fuel)t.kit) ? (Fuel)t.kit : Fuel.None;

    /// 0..1 of the store it runs on now.
    public static float Level(CarSpec s, FuelSheet t) => Share(s, t, Now(s, t));

    // ------------------------------------------------------------------ how long
    /// Minutes of normal driving with this store full.
    public static float Minutes(CarSpec s, FuelSheet t, Fuel f)
    {
        float full = Full(s, t, f); if (full <= 0f) return 0f;
        float per100 = f == Fuel.Power ? s.draw : f == Fuel.Propane ? s.thirst * PropaneMore : f == Fuel.Methane ? s.thirst * MethaneMore : s.thirst;
        bool hybrid = s.battery > 0f && s.tank > 0f;
        if (hybrid && f == Fuel.Petrol) return Longest * 0.9f - Minutes(s, t, Fuel.Power);              // both together: the longest way, its motor drinks nothing while it stands
        return Mathf.Clamp(Town * (hybrid ? 0.7f : 1f) * Mathf.Pow(full / per100 * 100f / Usual, 0.35f), Shortest, Longest);
    }

    /// Minutes of normal driving that are left in all stores.
    public static float Rest(CarSpec s, FuelSheet t)
    {
        float m = 0f;
        for (var f = Fuel.Petrol; f <= Fuel.Methane; f++) m += Share(s, t, f) * Minutes(s, t, f);
        return m;
    }

    /// How fast it goes, 1 = normal driving. An engine drinks while it stands, a motor does not.
    static float Thirst(bool motor, float speed, float load)
    {
        float v = Mathf.Abs(speed), stands = motor ? 0f : 0.2f;
        return Mathf.Lerp(stands, 0.75f, v / 6f) + 0.2f * Mathf.Min(v / 25f, 1.7f) + 0.7f * Mathf.Clamp01(load);
    }

    /// Time passes with the engine on. speed in m/s, load 0..1.
    public static void Burn(CarSpec s, FuelSheet t, float speed, float load, float dt)
    {
        var f = Now(s, t); if (f == Fuel.None) return;
        float full = Full(s, t, f), used = full * Thirst(s.electric, speed, load) * dt / (Minutes(s, t, f) * 60f);
        SetGone(t, f, Mathf.Min(full, Mathf.Max(0f, Gone(t, f)) + used));
    }

    /// Share of its power an engine gives on this.
    public static float Strength(Fuel f) => f == Fuel.Methane ? 0.9f : f == Fuel.Propane ? 0.97f : 1f;

    // ------------------------------------------------------------------ what it costs
    /// so'm for one litre, kWh or m3.
    public static int Price(CarSpec s, Fuel f)
    {
        switch (f)
        {
            case Fuel.Petrol: return s.grade == "Dizel" ? Diesel : s.grade == "AI-95" ? Ai95 : Ai92;
            case Fuel.Power: return KiloWattHour;
            case Fuel.Propane: return PropaneLitre;
            case Fuel.Methane: return MethaneCube;
            default: return 0;
        }
    }

    public static string Name(CarSpec s, Fuel f) => f switch { Fuel.Petrol => s.grade, Fuel.Power => "Elektr", Fuel.Propane => "Propan", Fuel.Methane => "Metan", _ => "" };
    public static string Unit(Fuel f) => f switch { Fuel.Power => "kVt·s", Fuel.Methane => "m³", _ => "l" };

    public static long Cost(CarSpec s, Fuel f, float amount) => amount <= 0f ? 0 : (long)Math.Ceiling(Math.Round((double)amount * Price(s, f), 1) / 100.0) * 100;
    /// How much this money buys.
    public static float For(CarSpec s, Fuel f, long som) => som < 100 || Price(s, f) <= 0 ? 0f : som / 100 * 100 / (float)Price(s, f);

    /// Returns how much really went in.
    public static float Fill(CarSpec s, FuelSheet t, Fuel f, float amount)
    {
        float room = Room(s, t, f), k = Mathf.Clamp(amount, 0f, room);
        if (k > 0f) SetGone(t, f, room - k < 0.01f ? 0f : room - k);
        return k;
    }

    /// Takes this share of a full store away.
    public static void Spill(CarSpec s, FuelSheet t, Fuel f, float share)
    {
        float full = Full(s, t, f);
        if (full > 0f) SetGone(t, f, Mathf.Min(full, Mathf.Max(0f, Gone(t, f)) + full * share));
    }

    // ------------------------------------------------------------------ the cars of the city
    /// What a car of the city has in it. Most of them that can have gas do. dice gives 0..1.
    public static FuelSheet Street(CarSpec s, Func<float> dice)
    {
        var t = new FuelSheet();
        if (dice() < s.gasShare) t.kit = (int)(dice() < s.methaneShare ? Fuel.Methane : Fuel.Propane);
        t.petrol = s.tank * Used(dice()); t.power = s.battery * Used(dice()); t.gas = Full(s, t, Gas(t)) * Used(dice());
        return t;
    }
    static float Used(float k) => Mathf.Lerp(0.75f, 0.05f, k);

    // ------------------------------------------------------------------ gas equipment
    /// Can this car get it? Not the electric ones and not those whose engines do not take it.
    public static bool CanFit(CarSpec s) => s.tank > 0f && s.gasShare > 0f;

    /// The new bottle comes half full. What was in the old one stays in the shop.
    public static void Fit(CarSpec s, FuelSheet t, Fuel gas) { t.kit = (int)gas; t.gas = Full(s, t, gas) * 0.5f; t.onPetrol = false; }

    /// What one minute of normal driving costs, so'm.
    public static float MinuteCost(CarSpec s, FuelSheet t, Fuel f) => Minutes(s, t, f) <= 0f ? 0f : Full(s, t, f) * Price(s, f) / Minutes(s, t, f);

    /// How big it goes up compared to a car with a full tank of petrol.
    public static float Blast(CarSpec s, FuelSheet t)
    {
        float burst = s.battery > 0f && s.tank <= 0f ? 0.75f : Mathf.Lerp(0.7f, 1f, Share(s, t, Fuel.Petrol) * 2f);
        var gas = Gas(t); float k = Share(s, t, gas);
        return k > 0f ? Mathf.Max(burst, (gas == Fuel.Methane ? 1.6f : 1.35f) * Mathf.Lerp(0.85f, 1f, k * 2f)) : burst;
    }
}
