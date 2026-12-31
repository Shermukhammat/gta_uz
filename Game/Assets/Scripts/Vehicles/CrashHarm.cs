using System;
using UnityEngine;

[Flags]
public enum Bags : byte { None = 0, Driver = 1, Passenger = 2, CurtainL = 4, CurtainR = 8 }

/// What a crash does to the person at the wheel and which airbags open. Plain numbers, no scene.
/// lost = speed the crash takes from the car, m/s: about the whole speed at a wall. into = direction of the push in the space of the car.
public static class CrashHarm
{
    /// Front bags open from about 25 km/h against a wall, curtains at a side hit, sooner when it is a pole.
    public const float Front = 7f, Side = 8f, SidePole = 3.6f;
    /// Without an airbag the windscreen lets somebody through: never below 60 km/h into a wall, always from 90 on.
    public const float FliesFrom = 17f, FliesSurely = 25f;
    /// Nobody lives through this: about 110 km/h into a wall.
    public const float Deadly = 30f;

    static bool IsFront(Vector3 into) => into.z < -0.6f;
    static bool IsRear(Vector3 into) => into.z > 0.6f;
    static bool IsSide(Vector3 into) => Mathf.Abs(into.x) > 0.6f;

    /// airbags = how many the car was built with (CarSpec). used = those that are open already.
    public static Bags Opens(int airbags, Bags used, Vector3 into, float lost, bool pole)
    {
        Bags b = Bags.None;
        if (airbags > 0 && IsFront(into) && lost >= Front) b = airbags > 1 ? Bags.Driver | Bags.Passenger : Bags.Driver;
        else if (airbags >= 6 && IsSide(into) && lost >= (pole ? SidePole : Side)) b = into.x > 0f ? Bags.CurtainL : Bags.CurtainR;
        return b & ~used;
    }

    /// Health of 100 that the driver loses. open = the bags that opened in this crash; one that has hung there since the last crash helps nobody.
    /// A wall at 50 km/h: 15 without an airbag, 7 with one. At 80: 47 and 34. At 100: 76 and 60.
    public static float Of(float lost, Vector3 into, Bags open)
    {
        float from = 7f;
        if (IsFront(into)) from = (open & Bags.Driver) != 0 ? 9f : 6f;
        else if (IsRear(into)) from = 10f;                                                 // the seat catches him
        else if (IsSide(into)) from = (open & (into.x > 0f ? Bags.CurtainL : Bags.CurtainR)) != 0 ? 8f : into.x > 0f ? 5f : 7f;     // he sits on the left
        return lost <= from ? 0f : Mathf.Pow(lost - from, 1.6f) * 0.55f;
    }

    /// Chance, 0 to 1, that he goes through the windscreen.
    public static float Flies(float lost, Vector3 into, Bags open)
        => IsFront(into) && (open & Bags.Driver) == 0 ? Mathf.Clamp01((lost - FliesFrom) / (FliesSurely - FliesFrom)) : 0f;

    /// Health that is left to somebody who flew out: bad, but he lives as long as the crash was not deadly.
    public static float AfterFlight(float health, float lost)
        => lost >= Deadly ? 0f : Mathf.Max(Mathf.Min(health, 10f), health - 30f);
}
