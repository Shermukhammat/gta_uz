using System;
using System.Collections.Generic;
using UnityEngine;

/// Where one can fill up: gas stations and charging places. One table for the game, for the map and for StationBuilder, which puts the new
/// ones into the city.
public static class Stations
{
    public class Station
    {
        public string name;
        public Vector3 at; public float yaw;           // gas: the middle of its yard, its front looks at the street. Charging: the middle one of three parking places
        public bool old;                               // the city was built with it, only its pumps are used
        public Fuel gas = Fuel.None, more = Fuel.None; // sold beside petrol
        public bool charges;
        public bool Sells(Fuel f) => charges ? f == Fuel.Power : f == Fuel.Petrol || f != Fuel.None && (f == gas || f == more);
        public string Title => name + (charges ? " zaryad stansiyasi" : " AYOQSH");
    }

    /// Where a car stands to be filled.
    public struct Bay { public Station of; public Vector3 pos; public float yaw; public int spot; }      // spot = number in RoadNetwork.parking, -1 = at a pump

    public static Station[] All =
    {
        Pumps("Sirk", -626.1f, -1.41f, 263.5f, 12f, Fuel.Propane, Fuel.Methane),                          // 130 m from home: everything for a start
        Pumps("Yunusobod", 74.6f, 1.10f, 758f, 0f, Fuel.Methane),
        Pumps("Vokzal", 180.9f, -2.28f, -742.9f, 180f, Fuel.Propane),
        Pumps("Chilonzor", -883.1f, -2.57f, -319.5f, 266f, Fuel.Propane, Fuel.Methane),
        Pumps("Turkiston", 868.435f, -0.894f, -445.256f, 96.089f, Fuel.Methane, Fuel.None, true),
        Pumps("Bog‘ishamol", 765.467f, 2.873f, 762.104f, -0.132f, Fuel.Propane, Fuel.None, true),
        Plugs("Avtosalon", -643.13f, -2.07f, 102.36f, 77.77f),
        Plugs("Chorsu", -868.96f, 0.06f, 369.93f, 87.14f),
        Plugs("O‘zbekiston mehmonxonasi", 170.5f, 0.17f, 8.6f, 90f),
        Plugs("Vokzal", 120.7f, -2.5f, -597f, 180f),
        Plugs("Buyuk Ipak Yo‘li", 787.52f, 1.68f, 129.74f, 181.65f),
        Plugs("Chilonzor", -560.51f, -3.03f, -539.71f, -45f),
        Plugs("Bodomzor", 30.98f, 1.42f, 608.4f, -90f),
        Plugs("Sharq", 605.22f, -1.35f, -540.66f, -91.47f),
        Plugs("Navoiy teatri", -142.21f, -0.25f, -194.87f, 16.37f),
    };

    static Station Pumps(string name, float x, float y, float z, float yaw, Fuel gas, Fuel more = Fuel.None, bool old = false) => new Station { name = name, at = new Vector3(x, y, z), yaw = yaw, gas = gas, more = more, old = old };
    static Station Plugs(string name, float x, float y, float z, float yaw) => new Station { name = name, at = new Vector3(x, y, z), yaw = yaw, charges = true };

    /// Beside the pumps: x of the lanes in the yard, and z of their middle (the model fuel_station).
    static readonly float[] Lanes = { -4.7f, 4.7f, -8.9f, 8.9f };
    const float LaneZ = 3.6f;
    public const float Yard = 0.02f;                   // the ground under the pumps lies so much higher than the place of the station
    public const float PumpX = 6.8f, PumpZ = LaneZ, PumpApart = 1.5f;             // two islands with two pumps each
    public const float PostX = 0.62f, PostZ = 2.95f;                              // the charging post, seen from the middle of its parking place
    public const float PlugHeight = 0.76f, PlugOut = 0.20f;                       // where its cable leaves it: above the ground, and in front of its middle
    public const int Plugged = 3;                       // cars that can charge side by side

    public static List<Bay> Bays(Station s, RoadNetwork roads)
    {
        var b = new List<Bay>();
        if (!s.charges)
        {
            var q = Quaternion.Euler(0f, s.yaw, 0f);
            foreach (float x in Lanes) b.Add(new Bay { of = s, pos = s.at + q * new Vector3(x, Yard, LaneZ), yaw = s.yaw, spot = -1 });
            return b;
        }
        foreach (int i in Garages.Row(roads, new Vector2(s.at.x, s.at.z), Plugged)) b.Add(new Bay { of = s, pos = roads.parking[i].pos, yaw = roads.parking[i].yaw, spot = i });
        return b;
    }

    /// The place where the next car should stand: free, and near to p. When every one is taken, the nearest.
    public static Bay Free(Station s, RoadNetwork roads, ICar but, Vector3 p) => Free(s, Bays(s, roads), but, p);
    public static Bay Free(Station s, List<Bay> bays, ICar but, Vector3 p)
    {
        Bay best = bays.Count > 0 ? bays[0] : new Bay { of = s, pos = s.at, yaw = s.yaw, spot = -1 }; float d = float.MaxValue;
        foreach (var b in bays)
        {
            float k = Flat(b.pos, p) + (Taken(b.pos, but) ? 1e4f : 0f);
            if (k < d) { d = k; best = b; }
        }
        return best;
    }

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    static bool Taken(Vector3 p, ICar but)
    {
        for (int i = 0; i < CarRegistry.All.Count; i++) { var c = CarRegistry.All[i]; if (c != but && c.Alive() && Flat(c.transform.position, p) < 2.4f) return true; }
        return false;
    }

    /// Does it have something this car can take now? Its gas equipment counts only at a station with that gas.
    public static bool Fits(Station s, CarSpec c, FuelSheet t)
    {
        for (var f = Fuel.Petrol; f <= Fuel.Methane; f++) if (s.Sells(f) && Fuels.Full(c, t, f) > 0f) return true;
        return false;
    }

    /// Does it have something this car has room for?
    static bool Helps(Station s, CarSpec c, FuelSheet t)
    {
        for (var f = Fuel.Petrol; f <= Fuel.Methane; f++) if (s.Sells(f) && Fuels.Full(c, t, f) > 0f && Fuels.Share(c, t, f) < 0.9f) return true;
        return false;
    }

    /// The nearest one for this car, null = none. A store that is full already is no reason to drive there, unless all of them are.
    public static Station Nearest(Vector3 from, CarSpec c, FuelSheet t)
    {
        Station best = null, any = null; float d = float.MaxValue, dAny = float.MaxValue;
        foreach (var s in All)
        {
            float k = new Vector2(s.at.x - from.x, s.at.z - from.z).sqrMagnitude;
            if (k < d && Helps(s, c, t)) { d = k; best = s; }
            if (k < dAny && Fits(s, c, t)) { dAny = k; any = s; }
        }
        return best ?? any;
    }
}

/// One filling: so many litres, m3 or kWh go in one after the other. What went in is what is paid.
public class Pouring
{
    public readonly CarSpec spec; public readonly FuelSheet sheet; public readonly Fuel fuel;
    public readonly float want, perSecond;
    public float Done { get; private set; }
    public bool Over { get; private set; }
    public long Cost => Fuels.Cost(spec, fuel, Done);
    public float Seconds => (want - Done) / perSecond;            // that are left

    Pouring(CarSpec c, FuelSheet t, Fuel f, float amount, float rate) { spec = c; sheet = t; fuel = f; want = Mathf.Min(amount, Fuels.Room(c, t, f)); perSecond = rate; Over = want <= 0f; }

    /// At a pump: a full tank takes seven seconds, a few litres less.
    public static Pouring Pump(CarSpec c, FuelSheet t, Fuel f, float amount) => new Pouring(c, t, f, amount, Mathf.Clamp(amount / 6f, 2f, 9f));

    /// At a charging place: an empty battery takes one to two hours of the game's day, 2 to 4 minutes in life (24 h = 48 min). Large ones charge faster, but not as fast as they are large.
    public static Pouring Plug(CarSpec c, FuelSheet t, long som = long.MaxValue) => new Pouring(c, t, Fuel.Power, Mathf.Min(Fuels.Room(c, t, Fuel.Power), Fuels.For(c, Fuel.Power, som)), c.battery / (60f * Mathf.Clamp(1.2f + c.battery / 36f, 2f, 4f)));

    /// true = it is over: full, as much as he wanted, or stopped.
    public bool Step(float dt)
    {
        if (Over) return true;
        float some = Mathf.Min(perSecond * dt, want - Done), went = Fuels.Fill(spec, sheet, fuel, some);
        Done += went;
        if (went < some - 1e-4f || want - Done < 1e-3f) Over = true;
        return Over;
    }

    public void Stop() => Over = true;
}
