using UnityEngine;

/// What the driver sees of his fuel: the lit cells of the gauge, the number beside them, and when he is told that it runs out.
public class FuelWatch
{
    public enum Note : byte { None, Low, VeryLow, Empty }

    public const int Cells = 8;
    const float Little = 3f, Nothing = 1f, Enough = 3.5f;         // minutes of driving that are left

    Note told;
    public bool Low => told != Note.None;
    public bool VeryLow => told >= Note.VeryLow;

    public static int Lit(float share) => share <= 0f ? 0 : Mathf.Clamp(Mathf.CeilToInt(share * Cells - 0.05f), 1, Cells);

    /// The store the gauge shows: what it runs on, and when it stands what it would need.
    public static Fuel Shown(CarSpec s, FuelSheet t)
    {
        if (Fuels.Hybrid(s)) return Fuel.Power;
        var now = Fuels.Now(s, t);
        return now != Fuel.None ? now : s.tank > 0f ? Fuel.Petrol : Fuel.Power;
    }

    /// The other store on board, None = it has only one.
    public static Fuel Beside(CarSpec s, FuelSheet t)
    {
        var shown = Shown(s, t);
        if (shown != Fuel.Petrol) return s.tank > 0f ? Fuel.Petrol : Fuel.None;
        return Fuels.Gas(t) != Fuel.None ? Fuels.Gas(t) : s.battery > 0f ? Fuel.Power : Fuel.None;
    }

    /// Litres and m3 as a number, a battery in percent. Never 0 while there is something left.
    public static int Amount(CarSpec s, FuelSheet t, Fuel f)
    {
        float left = f == Fuel.Power ? Fuels.Share(s, t, f) * 100f : Fuels.Left(s, t, f);
        return left <= 0f ? 0 : Mathf.Max(1, Mathf.RoundToInt(left));
    }
    public static string Unit(Fuel f) => f == Fuel.Power ? "%" : Fuels.Unit(f);

    /// He has to start the generator of this hybrid himself: it has petrol.
    static bool Waits(CarSpec s, FuelSheet t) => Fuels.Hybrid(s) && !t.generator && Fuels.Left(s, t, Fuel.Petrol) > 0f;

    /// Minutes until he has to do something, for Step. The small battery of a hybrid is called low later than a tank: charging it takes one press.
    public static float Until(CarSpec s, FuelSheet t) => Waits(s, t) ? 2f * Fuels.Share(s, t, Fuel.Power) * Fuels.Minutes(s, t, Fuel.Power) : Fuels.Rest(s, t);

    /// What he is told then.
    public static string Words(Note what, CarSpec s, FuelSheet t)
    {
        if (Waits(s, t)) return what switch { Note.Low => "Batareya kam: GENERATOR tugmasini bosing", Note.VeryLow => "Batareya tugayapti: GENERATOR tugmasini bosing", Note.Empty => "Batareya tugadi: GENERATOR tugmasini bosing", _ => null };
        bool power = Shown(s, t) == Fuel.Power && !(Fuels.Hybrid(s) && t.generator); string store = power ? "Quvvat" : Fuels.Hybrid(s) ? "Benzin" : "Yoqilg‘i";
        return what switch
        {
            Note.Low => store + " kam. Ko‘rsatkichni bosing: " + (power ? "zaryadga yo‘l" : "AYOQSHga yo‘l"), Note.VeryLow => store + " bir daqiqaga yetadi",
            Note.Empty => (power ? "Batareya" : store) + " tugadi. Evakuator chaqiring", _ => null
        };
    }

    /// rest = minutes that are left in all stores. Returns what he has to be told now; the same thing only once.
    public Note Step(float rest)
    {
        var state = rest <= 0f ? Note.Empty : rest < Nothing ? Note.VeryLow : rest < Little || told != Note.None && rest < Enough ? Note.Low : Note.None;
        bool worse = state > told;
        told = state;
        return worse ? state : Note.None;
    }
}
