using System;
using UnityEngine;

/// The tow truck: comes when nothing is left in the car and takes it, with him, to the nearest place where it can be filled.
public static class Evacuator
{
    public const long Price = 250000;
    const float Litres = 5f, Part = 0.1f;                         // what the driver gives him when he has no money at all

    /// He stands somewhere with an empty car.
    public static bool Needed(ICar c)
    {
        if (!c.Alive() || c != Game.PlayerCar || c.SpeedKmh > 3f || Wanted.Stars > 0 || Health.Down) return false;
        var f = CarFuel.Of(c); var harm = CarDamage.Of(c);
        return f.Now == Fuel.None && !(harm && (harm.Burning || harm.Exploded)) && !Chargers.Fills(c);
    }

    /// Who has less pays what he has.
    public static long Cost => Math.Min(Price, Wallet.Money);

    /// Where it would take this car.
    public static Stations.Station Where(ICar c) => Stations.Nearest(c.transform.position, c.Spec, CarFuel.Of(c).sheet);

    /// Pays and puts the car on a free place there. Returns what he is told.
    public static string Bring(ICar c)
    {
        var s = Where(c); if (s == null) return null;
        Wallet.Pay(Cost);
        var bay = Stations.Free(s, Game.Roads, c, c.transform.position);
        if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(bay.pos, 2.6f, true);
        c.Teleport(bay.pos, Quaternion.Euler(0f, bay.yaw, 0f));
        return Gift(c) ?? s.Title;
    }

    /// Without money for the first litres he would stand there for ever.
    static string Gift(ICar c)
    {
        var f = CarFuel.Of(c); var spec = c.Spec; bool power = spec.tank <= 0f;
        var fuel = power ? Fuel.Power : Fuel.Petrol; float some = power ? spec.battery * Part : Litres;
        if (Wallet.Money >= Fuels.Cost(spec, fuel, some)) return null;
        Fuels.Fill(spec, f.sheet, fuel, some); f.Look();
        return power ? "Pulingiz yo‘q ekan: haydovchi 10% quvvat berdi" : "Pulingiz yo‘q ekan: haydovchi 5 l yoqilg‘i berdi";
    }
}
