using System;
using UnityEngine;

/// The tow truck: comes when nothing is left in the car and takes it, with him, to the nearest place where it can be filled. With his phone he can
/// call it for every car he sits in, and for his own one beside him, to a repair shop too.
public static class Evacuator
{
    public const long Price = 250000;
    const float Litres = 5f, Part = 0.1f;                         // what the driver gives him when he has no money at all

    /// He stands somewhere with an empty car.
    public static bool Needed(ICar c)
    {
        if (!c.Alive() || c != Game.PlayerCar || c.SpeedKmh > 3f || Wanted.Stars > 0 || Health.Down || Autopilot.On) return false;
        var f = CarFuel.Of(c); var harm = CarDamage.Of(c);
        return Fuels.Stuck(c.Spec, f.sheet) && !(harm && (harm.Burning || harm.Exploded)) && !Chargers.Fills(c);
    }

    /// The car it is called for: the one he sits in, or his own one that stands beside him.
    public static ICar Meant()
    {
        if (Game.PlayerCar.Alive()) return Game.PlayerCar;
        if (Game.Mode != PlayerMode.OnFoot || !Game.Focus || !HomeGarage.Instance) return null;
        ICar best = null; float d = Beside;
        foreach (var o in MyCars.All)
        {
            var c = HomeGarage.Instance.Of(o); if (c == null) continue;
            float k = Vector3.Distance(c.transform.position, Game.Focus.position);
            if (k < d) { d = k; best = c; }
        }
        return best;
    }
    const float Beside = 25f;

    /// Why it does not come for this car. null = it comes.
    public static string No(ICar c)
    {
        if (!c.Alive()) return "Yoningizda mashinangiz yo‘q";
        if (Wanted.Stars > 0) return "Sizni qidirishyapti, evakuator kelmaydi";
        if (Autopilot.On) return "Avval mashinadan chiqing";
        var harm = CarDamage.Of(c);
        if (harm && (harm.Burning || harm.Exploded)) return "Yonayotgan mashinani olib bo‘lmaydi";
        if (Chargers.Fills(c)) return "Mashina zaryadlanmoqda";
        return c.SpeedKmh > 3f ? "Avval to‘xtang" : null;
    }

    /// The nearest repair shop.
    public static RoadNetwork.Poi Shop(Vector3 from)
    {
        RoadNetwork.Poi best = null; float d = float.MaxValue;
        if (Game.Roads) foreach (var p in Game.Roads.pois)
        {
            if (p.type != PoiType.Repair) continue;
            float k = (p.pos - from).sqrMagnitude;
            if (k < d) { d = k; best = p; }
        }
        return best;
    }

    /// Pays and puts the car in front of it.
    public static string ToShop(ICar c)
    {
        var p = Shop(c.transform.position); if (p == null) return null;
        Wallet.Pay(Cost, "Evakuator");
        int i = RepairShop.Bay(Game.Roads, p);
        Put(c, i >= 0 ? Game.Roads.parking[i].pos : p.pos, i >= 0 ? Game.Roads.parking[i].yaw : p.yaw);
        return p.name;
    }

    static void Put(ICar c, Vector3 at, float yaw)
    {
        if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(at, 2.6f, true);
        if (PedestrianManager.Instance) PedestrianManager.Instance.FillNow();                 // the man of the gas station is at work already
        c.Simulated = true;
        c.Teleport(at, Quaternion.Euler(0f, yaw, 0f));
    }

    /// Who has less pays what he has.
    public static long Cost => Math.Min(Price, Wallet.Money);

    /// Where it would take this car.
    public static Stations.Station Where(ICar c) => Stations.Nearest(c.transform.position, c.Spec, CarFuel.Of(c).sheet);

    /// Pays and puts the car on a free place there. Returns what he is told.
    public static string Bring(ICar c)
    {
        var s = Where(c); if (s == null) return null;
        Wallet.Pay(Cost, "Evakuator");
        var bay = Stations.Free(s, Game.Roads, c, c.transform.position);
        Put(c, bay.pos, bay.yaw);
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
