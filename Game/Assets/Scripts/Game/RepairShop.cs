using UnityEngine;

/// The repair shops of the city: what the car in front of them needs and what that costs. Open for every car, also for one from the street.
public static class RepairShop
{
    static ICar of; static int at; static long bill;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => of = null;

    /// The parking place in front of a shop: its number in the road data, -1 = there is none.
    public static int Bay(RoadNetwork roads, RoadNetwork.Poi shop)
    {
        int best = -1; float d = 14f;
        for (int i = 0; roads && i < roads.parking.Length; i++)
        {
            float away = Vector3.Distance(roads.parking[i].pos, shop.pos);
            if (away < d) { d = away; best = i; }
        }
        return best;
    }

    /// Can somebody work on it as it is now?
    public static bool Takes(ICar c) { var harm = c.Alive() ? CarDamage.Of(c) : null; return harm && !harm.Burning && !harm.Exploded; }

    /// So'm, 0 = the car is whole. It is counted again only when the damage has changed.
    public static long Bill(ICar c)
    {
        if (!Takes(c)) return 0;
        var harm = CarDamage.Of(c);
        if (of != c || at != harm.Changes) { of = c; at = harm.Changes; bill = CarWorth.Repair(c.Spec.price, harm.Save(), CarWorth.PartsOf(c.Spec)); }
        return bill;
    }

    /// Whole again. false = not enough money.
    public static bool Mend(ICar c)
    {
        long som = Bill(c);
        var home = HomeGarage.Instance; var own = home ? home.Own(c) : null;
        if (own != null) { home.Note(own); return MyCars.Mend(own, som); }          // the garage makes the car whole with its entry
        if (!Wallet.Pay(som, "Ta’mirlash")) return false;
        CarDamage.Of(c).Repair();
        return true;
    }

    /// Gas equipment. false = this car cannot have it, has it already, or not enough money.
    public static bool Fit(ICar c, Fuel gas)
    {
        if (!Takes(c) || !Fuels.IsGas(gas) || !Fuels.CanFit(c.Spec)) return false;
        var f = CarFuel.Of(c);
        if (f.sheet.kit == (int)gas || !Wallet.Pay(Fuels.KitPrice(gas), "Gaz uskunasi")) return false;
        Fuels.Fit(c.Spec, f.sheet, gas); f.Look();
        if (HomeGarage.Instance && HomeGarage.Instance.Own(c) != null) MyCars.Store();
        return true;
    }
}
