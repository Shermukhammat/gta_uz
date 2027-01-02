using System;
using System.Collections.Generic;
using UnityEngine;

/// The thieves' garage: nobody there asks for papers. It buys cars that he took in the street, or gives them a new number and another colour, and then
/// the police know them no longer. Here is what the page shows and what the money does; the yards are built by ThievesBuilder.
public static class Thieves
{
    public const int Most = 3;                                     // cars a game day: more would be noticed
    const string Pref = "thieves";
    static int day = -1, took;                                     // -1 = not read yet

    public const string Name = "Yashirin garaj";

    /// Where a car stands in front of them, where the doors look, and the floor in the middle door: two yards behind the houses, one near his home,
    /// one in the east. Measured on the ground of the city, between the lawn and the paved way (see ThievesBuilder).
    public static readonly (Vector3 at, float yaw, Vector3 house)[] Places =
    {
        (new Vector3(-656.43f, -1.86f, 128.14f), 258f, new Vector3(-650.48f, -1.74f, 130.43f)),
        (new Vector3(583.0f, -2.22f, -163.9f), 0f, new Vector3(582.4f, -2.14f, -169.8f)),
    };

    /// The yard that is nearer to him.
    public static Vector3 Nearest(Vector3 from)
    {
        Vector3 best = Places[0].at;
        foreach (var p in Places) if ((p.at - from).sqrMagnitude < (best - from).sqrMagnitude) best = p.at;
        return best;
    }

    public enum Answer : byte { Yes, NoCar, Papers, Police, Burning }
    public enum Deal : byte { No, Poor, Done, Kept }               // Done = it stays a car of the street, Kept = it is his now

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] public static void Reset() => day = -1;
    public static void Forget() { PlayerPrefs.DeleteKey(Pref); Reset(); }

    /// So many cars they still take today.
    public static int Left { get { Today(); return Mathf.Max(0, Most - took); } }

    static void Today()
    {
        if (day < 0)
        {
            var s = PlayerPrefs.GetString(Pref, "").Split(' '); day = took = 0;
            if (s.Length == 2 && int.TryParse(s[0], out int d) && int.TryParse(s[1], out int n)) { day = d; took = n; }
        }
        if (day != DayClock.Day) { day = DayClock.Day; took = 0; }
    }

    public static void Took() { Today(); took++; PlayerPrefs.SetString(Pref, day + " " + took); PlayerPrefs.Save(); }

    // ------------------------------------------------------------------ what they say to a car
    public static Answer Takes(ICar c)
    {
        if (!c.Alive()) return Answer.NoCar;
        var harm = CarDamage.Of(c); if (harm && (harm.Burning || harm.Exploded)) return Answer.Burning;
        var p = CarPapers.Of(c); if (p.police) return Answer.Police;
        return !p.mine || Own(c) is OwnCar o && o.stolen ? Answer.Yes : Answer.Papers;
    }

    public static string Words(Answer a) => a == Answer.Police ? "Posbon mashinasini olmaymiz, uni hamma taniydi" : a == Answer.Papers ? "Hujjatli mashina bizga kerak emas"
                                          : a == Answer.Burning ? "Yonayotgan mashinani olmaymiz" : a == Answer.NoCar ? "Mashinada keling" : "";

    /// Has he something for them: the car he sits in, or one of his own that has no papers? Only then the maps show where they are.
    public static bool Calls
    {
        get
        {
            if (Takes(Game.PlayerCar) == Answer.Yes) return true;
            for (int i = 0; i < MyCars.All.Count; i++) if (MyCars.All[i].stolen) return true;
            return false;
        }
    }

    /// Which one of his own cars this is, null = one from the street.
    public static OwnCar Own(ICar c) => HomeGarage.Instance ? HomeGarage.Instance.Own(c) : null;

    /// For the car as it stands there, so'm.
    public static long Pays(ICar c) { var harm = CarDamage.Of(c); return CarWorth.Street(c.Spec.price, harm ? harm.Save() : null, CarWorth.PartsOf(c.Spec)); }

    /// So much more it would bring without its dents.
    public static long Harm(ICar c) => Math.Max(0, CarWorth.Street(c.Spec.price, null, CarWorth.PartsOf(c.Spec)) - Pays(c));

    /// For a new number and the paint, so'm. price = what such a car costs new.
    public static long Asks(long price) => 1000000 + (long)Math.Round(price * 0.03 / 100000.0) * 100000;

    static readonly Color[] Loud = { new Color(0.95f, 0.72f, 0.02f), new Color(0.91f, 0.30f, 0.04f), new Color(0.29f, 0.12f, 0.47f) };

    /// The colours in their cans: those of the model, each one once, and three that no factory sells it in.
    public static List<Color> Paints(CarSpec s)
    {
        var all = new List<Color>(s.paints.Length + Loud.Length);
        void Add(Color p) { foreach (var x in all) if (Mathf.Abs(x.r - p.r) + Mathf.Abs(x.g - p.g) + Mathf.Abs(x.b - p.b) < 0.02f) return; all.Add(p); }
        foreach (var p in s.paints) Add(p); foreach (var p in Loud) Add(p);
        return all;
    }

    // ------------------------------------------------------------------ deals
    /// He gets the money, the car leaves the city. He must not sit in it any more. 0 = they did not take it.
    public static long Sell(ICar c)
    {
        if (Left == 0 || Takes(c) != Answer.Yes) return 0;
        long som = Pays(c); string number = CarPapers.Number(c);
        Took(); HotPlates.Drop(number);
        const string Who = Name + ": ";
        if (Own(c) is OwnCar o) return MyCars.Sell(o, som, Who);
        Wallet.Add(som, Who + c.Spec.displayName);
        if (TrafficManager.Instance) TrafficManager.Instance.Remove(c); else UnityEngine.Object.Destroy(c.transform.gameObject);
        return som;
    }

    /// A new number and this colour. With a free place in his garages the car is his from now on, still without papers.
    public static Deal Mask(ICar c, Color paint)
    {
        if (Takes(c) != Answer.Yes) return Deal.No;
        if (!Wallet.Pay(Asks(c.Spec.price), "Yangi raqam: " + c.Spec.displayName)) return Deal.Poor;
        string old = CarPapers.Number(c), number = Plates.New();
        HotPlates.Drop(old);
        if (Own(c) is OwnCar o) { Plates.Free(number); MyCars.SetPlate(o, number); MyCars.SetPaint(o, paint); return Deal.Kept; }
        CarPapers.SetNumber(c, number); if (c.Rig) c.Rig.SetPaint(paint);
        var harm = CarDamage.Of(c);
        o = HomeGarage.Instance ? MyCars.Keep(c.Spec.id, number, paint, harm ? harm.Save() : null, -1, CarFuel.Of(c).sheet) : null;
        if (o == null) return Deal.Done;
        HomeGarage.Instance.Take(o, c); MyCars.Now = o;
        return Deal.Kept;
    }
}
