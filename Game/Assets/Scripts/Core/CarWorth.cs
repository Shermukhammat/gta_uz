using System;
using System.Collections.Generic;
using UnityEngine;

/// What damage and used cars are worth, so'm. The price of the car decides: a bumper of a Zeekr is dearer than one of a Tico.
/// Plain numbers, no scene. The repair shop, the garage page and the thieves use the same ones.
public static class CarWorth
{
    public const long Least = 50000;                 // nobody lifts a hammer for less
    const float Used = 0.75f;                        // a buyer pays this share of the new price for a car without damage
    const long Cheap = 60000000;                     // thieves sell so much of a car in parts easily, the rest of a dear one hardly
    const double Easy = 0.30, Hard = 0.08;           // the shares they pay for both
    const float Scrap = 0.05f;                       // what the worst wreck still brings
    const float Way = 1.2f;                          // a mechanic who comes home is dearer than the shop

    /// Share of the car's price for a new part, painted and fitted.
    static float New(CarPart p)
    {
        switch (p)
        {
            case CarPart.BumperF: case CarPart.BumperR: return 0.012f;
            case CarPart.Hood: case CarPart.Boot: return 0.015f;
            case CarPart.DoorL: case CarPart.DoorR: return 0.020f;
            case CarPart.WindF: return 0.008f;
            case CarPart.WindB: return 0.005f;
            default: return 0.003f;                  // mirrors and side windows
        }
    }

    static bool Window(CarPart p) => p >= CarPart.WindB && p <= CarPart.WindDR;

    /// Which share of its price a car needs to be whole again. parts = the part that every number of the sheet's stress belongs to.
    public static float Share(DamageSheet s, IReadOnlyList<CarPart> parts)
    {
        if (s == null || s.Clean) return 0f;
        float k = 0f;
        bool screen = false, hood = false;                                                              // new ones anyway
        for (int i = 0; s.stress != null && parts != null && i < s.stress.Length && i < parts.Count; i++)
        {
            if (Window(parts[i])) continue;                                                             // counted by the bits of the broken windows
            var state = PieceRules.State(parts[i], s.stress[i]);
            if (state == PieceState.Off) { screen |= parts[i] == CarPart.WindF; hood |= parts[i] == CarPart.Hood; }
            k += New(parts[i]) * (state == PieceState.Off ? 1f : state == PieceState.Hanging ? 0.75f : state == PieceState.Loose ? 0.5f : s.stress[i] >= 0.5f ? 0.1f : 0f);
        }
        for (var p = CarPart.WindB; p <= CarPart.WindDR; p++) if ((s.glass & 1 << (int)p) != 0) k += New(p);
        if ((s.glass & 1 << (int)CarPart.DoorL) != 0) k += New(CarPart.WindL);                          // the driver's window
        if (s.crack.w > 0f && !screen) k += New(CarPart.WindF);
        for (int i = 0; i < 4; i++)
        {
            if ((s.wheels & 1 << i) != 0) k += 0.010f;
            else if (s.bent != null && i < s.bent.Length && Mathf.Abs(s.bent[i]) > 1f) k += 0.004f;
            if (s.dead[i] > 0.5f) k += 0.003f;
        }
        if ((s.bags & 3) != 0) k += 0.030f;                                                             // new bags, a new dashboard cover
        if ((s.bags & 12) != 0) k += 0.020f;
        if (!hood) k += 0.012f * Mathf.Clamp01(s.fold);
        k += 0.060f * Mathf.Clamp01(1f - s.engine / 100f) + 0.030f * Mathf.Clamp01(1f - s.health / 100f);
        for (int i = 0; s.pushes != null && i < s.pushes.Length; i++) k += 0.001f + 0.006f * Mathf.Clamp01(s.pushes[i].magnitude / 0.45f);
        return k;
    }

    static string NameOf(CarPart p)
    {
        switch (p)
        {
            case CarPart.BumperF: return "old bamper";
            case CarPart.BumperR: return "orqa bamper";
            case CarPart.Hood: return "kapot";
            case CarPart.Boot: return "yukxona";
            case CarPart.DoorL: return "chap eshik";
            case CarPart.DoorR: return "o‘ng eshik";
            case CarPart.MirrorL: case CarPart.MirrorR: return "ko‘zgu";
            case CarPart.WindF: return "old oyna";
            case CarPart.WindB: return "orqa oyna";
            default: return "yon oyna";
        }
    }

    /// What is broken, for the player: "old bamper, kapot, yana 2 ta". The dear things come first. "" = nothing, or only dents.
    public static string Faults(DamageSheet s, IReadOnlyList<CarPart> parts, int most = 3)
    {
        if (s == null || s.Clean) return "";
        var all = new List<string>();
        void Name(string n) { if (!all.Contains(n)) all.Add(n); }
        if (s.engine < 60f) Name("dvigatel");
        for (int i = 0; i < 4; i++) if ((s.wheels & 1 << i) != 0 || s.bent != null && i < s.bent.Length && Mathf.Abs(s.bent[i]) > 1f) Name("g‘ildirak");
        if (s.bags != 0) Name("airbag");
        for (int i = 0; s.stress != null && parts != null && i < s.stress.Length && i < parts.Count; i++)
            if (!Window(parts[i]) && PieceRules.State(parts[i], s.stress[i]) != PieceState.Fixed) Name(NameOf(parts[i]));
        if (s.crack.w > 0f) Name(NameOf(CarPart.WindF));
        if (s.dead[0] + s.dead[1] + s.dead[2] + s.dead[3] > 0.5f) Name("chiroq");
        if ((s.glass & 1 << (int)CarPart.WindB) != 0) Name(NameOf(CarPart.WindB));
        if ((s.glass & (1 << (int)CarPart.DoorL | 1 << (int)CarPart.WindL | 1 << (int)CarPart.WindR | 1 << (int)CarPart.WindDR)) != 0) Name(NameOf(CarPart.WindL));
        int more = all.Count - most;
        return more <= 0 ? string.Join(", ", all) : string.Join(", ", all.GetRange(0, most)) + $", yana {more} ta";
    }

    static long Round(double som) => (long)Math.Ceiling(som / 10000.0 - 0.001) * 10000;

    /// What the shop asks for making a car of this price whole again. 0 = nothing to do.
    public static long Repair(long price, DamageSheet s, IReadOnlyList<CarPart> parts)
    {
        double k = Share(s, parts);
        return k <= 0.0 ? 0 : Math.Max(Least, Round(price * k));
    }

    /// The same when the mechanic comes to the garage.
    public static long Called(long repair) => Round(repair * (double)Way);

    /// What a buyer pays. stolen = without papers: a dealer who comes for such a car gives half of what the thieves pay in their garage.
    public static long Value(long price, DamageSheet s, IReadOnlyList<CarPart> parts, bool stolen) => Pay(price, stolen ? Hot(price) * 0.5 : price * (double)Used, s, parts);

    /// What the thieves' garage pays for a car without papers.
    public static long Street(long price, DamageSheet s, IReadOnlyList<CarPart> parts) => Pay(price, Hot(price), s, parts);

    static double Hot(long price) => Math.Min(price, Cheap) * Easy + Math.Max(0, price - Cheap) * Hard;

    /// full = what it brings without damage. The repair is taken off it, by as much as this buyer pays less than others.
    static long Pay(long price, double full, DamageSheet s, IReadOnlyList<CarPart> parts)
    {
        double k = full / Math.Max(1.0, price * (double)Used);
        return Math.Max(10000, (long)(Math.Max(full - Repair(price, s, parts) * k, price * Scrap * k) / 10000.0 + 0.001) * 10000);
    }

    /// The parts of a car model in the order of its sheet.
    public static CarPart[] PartsOf(CarSpec s)
    {
        if (!s || !s.prefab || !s.prefab.TryGetComponent<CarRig>(out var rig) || rig.pieces == null) return Array.Empty<CarPart>();
        var p = new CarPart[rig.pieces.Length];
        for (int i = 0; i < p.Length; i++) p[i] = rig.pieces[i].part;
        return p;
    }
}
