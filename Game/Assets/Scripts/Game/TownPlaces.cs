using System.Collections.Generic;
using UnityEngine;

/// The places of the town where the player can do something, sorted by what he does there. The big map, its list and the small map show these
/// and nothing else: a bus stop, a school or a monument is not on them.
public static class TownPlaces
{
    /// In the order of the list on the map.
    public enum Kind : byte { Home, Dealer, Guns, Fuel, Charge, Repair, Hospital, Pharmacy, Food, Police, Race, CarPark, Airport, Base, Hangar, Thieves, None }

    public class Look
    {
        public string name, icon; public Color colour;
        public int rank;                                   // where two marks have no room the smaller number stays
    }

    static readonly Look[] Looks =
    {
        L("Uyim", "home", 0x0E9C97, 1),
        L("Avtosalon", "poi_dealer", 0xD98A00, 2),
        L("Qurol do‘koni", "poi_guns", 0x5B6675, 3),
        L("Yoqilg‘i", "poi_fuel", 0xEC5A13, 7),
        L("Zaryadlash", "poi_charge", 0x12964F, 8),
        L("Ustaxona", "poi_service", 0x7A4FD0, 6),
        L("Shifoxona", "poi_hospital", 0xDB2F3B, 4),
        L("Dorixona", "poi_pill", 0x1FA463, 10),
        L("Ovqat", "poi_food", 0xB0692B, 11),
        L("Politsiya", "poi_police", 0x2458C4, 5),
        L("Poyga", "poi_race", 0xE02E74, 5),
        L("Avtoturargoh", "garage", 0x2F7FC1, 9),
        L("Aeroport", "poi_jet", 0x1C93D6, 3),
        L("Harbiy baza", "star", 0x66803A, 3),
        L("Angar", "poi_hangar", 0x8C5A3C, 4),
        L(global::Thieves.Name, "poi_thief", 0x5E3570, 4),
    };
    static Look L(string name, string icon, int rgb, int rank) => new Look { name = name, icon = icon, rank = rank, colour = new Color((rgb >> 16) / 255f, (rgb >> 8 & 255) / 255f, (rgb & 255) / 255f) };

    public static Look Of(Kind k) => Looks[(int)k];

    /// What he can do at this place of the city. None = nothing, it stays off the map.
    public static Kind Of(RoadNetwork.Poi p)
    {
        switch (p.type)
        {
            case PoiType.Garage: return Kind.Home;
            case PoiType.CarDealer: return Kind.Dealer;
            case PoiType.GunShop: return Kind.Guns;
            case PoiType.Fuel: return Kind.Fuel;
            case PoiType.Charge: return Kind.Charge;
            case PoiType.Repair: return Kind.Repair;
            case PoiType.Hospital: return Kind.Hospital;
            case PoiType.Shop: return p.name == "Dorixona" ? Kind.Pharmacy : p.name == "Kiosk" ? Kind.Food : Kind.None;
            case PoiType.Food: return Kind.Food;
            case PoiType.Police: return Kind.Police;
            case PoiType.Race: return Kind.Race;
            case PoiType.CarPark: return Kind.CarPark;
            case PoiType.Airport: return Kind.Airport;
            case PoiType.AirBase: return Kind.Base;
            case PoiType.Hangar: return Kind.Hangar;
            case PoiType.Thieves: return Kind.Thieves;
            default: return Kind.None;
        }
    }

    /// Is it of use to him now? A charger is none for a Nexia, a gas station none for a Tesla, medicine none for somebody who is well, and nobody
    /// races by day. The list on the map shows those too when he asks for them. car = the one he sits in, null = on his feet.
    /// shady = he has something for the thieves' garage.
    public static bool Now(Kind k, CarSpec car, bool hurt, float hour = 22f, bool shady = false)
    {
        switch (k)
        {
            case Kind.Race: return Races.Open(hour);
            case Kind.Fuel: return !car || car.tank > 0f;
            case Kind.Charge: return !car || car.battery > 0f;
            case Kind.Pharmacy: case Kind.Food: return hurt;
            case Kind.Thieves: return shady;
            case Kind.None: return false;
            default: return true;
        }
    }

    public static bool Now(Kind k) => Now(k, Game.PlayerCar != null ? Game.PlayerCar.Spec : null, Health.Now < 99.5f, DayClock.Hour, k == Kind.Thieves && Thieves.Calls);

    /// What the small map never loses: it stays on its edge and shows the direction. In the air those are the places where he can land.
    public static bool Stays(Kind k, bool flies) => k == Kind.Home || flies && (k == Kind.Airport || k == Kind.Base || k == Kind.Hangar);

    public static string Icon(RoadNetwork.Poi p) { var k = Of(p); return k == Kind.None ? "star" : Of(k).icon; }

    public class Place
    {
        public RoadNetwork.Poi poi; public Kind kind;
        public Vector3 at;                                 // where he has to go
        public float metres;                               // by road from where he is, see Gps.Measure
    }

    /// Where he has to stand to use it. A kiosk stands on its point, everything else behind it.
    public static Vector3 Spot(RoadNetwork.Poi p) => p.pos + Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward * (p.name == "Kiosk" ? 2.3f : 0f);

    /// A shop or an office whose door he uses on his feet.
    public static bool HasDoor(RoadNetwork.Poi p) => p.type == PoiType.GunShop || p.type == PoiType.CarDealer || p.type == PoiType.Hospital || p.type == PoiType.Police
                                                  || p.type == PoiType.Food || p.type == PoiType.Shop && (p.name == "Kiosk" || p.name == "Dorixona");

    public static List<Place> All(RoadNetwork net)
    {
        var all = new List<Place>();
        if (net) foreach (var p in net.pois) { var k = Of(p); if (k != Kind.None) all.Add(new Place { poi = p, kind = k, at = Spot(p) }); }
        return all;
    }

    /// All of one kind, the nearest first.
    public static List<Place> Nearest(List<Place> all, Kind k)
    {
        var some = all.FindAll(p => p.kind == k);
        some.Sort((a, b) => a.metres.CompareTo(b.metres));
        return some;
    }

    // ------------------------------------------------------------------ words
    /// Its name on the map. Shops of one kind have no names of their own.
    public static string Title(Place p)
    {
        switch (p.kind)
        {
            case Kind.Guns: return "Ovchi do‘koni";
            case Kind.Food: return p.poi.name == "Kiosk" ? "Kiosk" : "Non do‘koni";
            case Kind.Home: case Kind.Dealer: case Kind.Repair: case Kind.Hospital: case Kind.Pharmacy: case Kind.Police: return Of(p.kind).name;
            case Kind.Hangar: return Garages.Hangar.name;
            default: return p.poi.name;
        }
    }

    /// Under it: what he can do there, and what it costs.
    public static string About(Place p)
    {
        switch (p.kind)
        {
            case Kind.Home: return "garaj, uxlash va saqlash";
            case Kind.Dealer: return "mashina sotib olish";
            case Kind.Guns: return "qurol va o‘q-dori";
            case Kind.Fuel: case Kind.Charge: return Sells(p);
            case Kind.Repair: return "ta’mirlash va gaz uskunasi";
            case Kind.Hospital: return "to‘liq davolanish";
            case Kind.Pharmacy: return "dori, sog‘liqning yarmini qaytaradi";
            case Kind.Food: return "somsa, sog‘liqni biroz tiklaydi";
            case Kind.Police: return "jarima to‘lash, qurolni qaytarib olish";
            case Kind.Race: { var r = Races.At(p.poi); return r == null ? "kechasi poyga" : $"kechasi {Hour(Races.From)} dan {Hour(Races.Until)} gacha, yutuq {Wallet.Short(r.prize)}"; }
            case Kind.CarPark: case Kind.Hangar:
            {
                Garages.Lot l = p.kind == Kind.Hangar ? Garages.Hangar : null;
                foreach (var x in Garages.All) if (l == null && x.name == p.poi.name) l = x;
                if (l == null) return "mashinalar uchun joy";
                string room = l.hangar ? $"{MyJets.Places} samolyot va {l.places} mashinaga joy" : $"{l.places} ta mashinaga joy";
                return (MyCars.Owns(l) ? "sizniki, " + room : room + ", " + Wallet.Short(l.price));
            }
            case Kind.Airport: return "yo‘lovchi samolyotlari";
            case Kind.Base: return "qiruvchi samolyotlar";
            case Kind.Thieves: return "hujjatsiz mashinani oladi, soxta raqam beradi";
            default: return "";
        }
    }

    static string Hour(float h) => (int)h + ":" + ((int)(h % 1f * 60f + 0.5f)).ToString("00");

    static string Sells(Place p)
    {
        Stations.Station s = null; float d = 30f * 30f;
        foreach (var x in Stations.All) { float k = (x.at - p.poi.pos).sqrMagnitude; if (x.charges == (p.kind == Kind.Charge) && k < d) { d = k; s = x; } }
        if (s == null) return p.kind == Kind.Charge ? "elektromobillar uchun" : "benzin";
        if (s.charges) return "elektromobillar uchun tez zaryad";
        return "benzin" + (s.Sells(Fuel.Propane) ? ", propan" : "") + (s.Sells(Fuel.Methane) ? ", metan" : "");
    }

    /// "340 m", "1,4 km"
    public static string Far(float m) => m < 950f ? Mathf.RoundToInt(m / 10f) * 10 + " m" : (m / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " km";
}
