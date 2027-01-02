using System;
using System.Collections.Generic;
using UnityEngine;

/// The places one can use. On foot: gun shops, the car showroom, hospital, pharmacy, kiosks, the police station and the desk in his garage. In the car:
/// repair shops, the thieves' garage, pumps and charging places, and the tow truck, which comes wherever he stands with an empty car. Both: the car parks that are for sale
/// and the hangar outside the city, and the starts of the street races. During a race all of them are shut.
/// A ring of light shows where, a button with the price comes when he stands there. What they do for him: TownHelp, RepairShop, MyCars, Chargers, Evacuator.
public class ShopDoors : MonoBehaviour
{
    public Material markerMaterial, hoseMaterial;
    public Hud hud;
    public Chargers chargers;
    /// The player pressed the button of a shop that has a page of its own.
    public Action<RoadNetwork.Poi> Opened;
    /// The same at a pump.
    public Action<Stations.Station> Pumps;

    class Door
    {
        public RoadNetwork.Poi poi; public Garages.Lot lot; public Stations.Station station;
        public Vector3 at; public List<Stations.Bay> bays;          // at = the free one of the bays that is nearest to him
        public float ring = 0.7f, foot = 1.6f, car;                 // foot, car = how close he has to be, m; 0 = not this way
        public bool own;                                            // only for the owner
        public Marker mark;
    }
    readonly List<Door> doors = new List<Door>();
    readonly Door tow = new Door { poi = new RoadNetwork.Poi { name = "Evakuator" } }, plug = new Door { poi = new RoadNetwork.Poi { name = "Kabel" } },
                  tanker = new Door { poi = new RoadNetwork.Poi { name = "Samolyot" } };
    static Jet thirsty;                        // his jet that he stands beside, when the fuel truck has something to do there
    static ICar plugged;                       // the car whose cable he can pull, when he stands beside it
    RoadNetwork from;
    Door here;
    TownHelp.What does;
    long cost = -1;
    float next;

    void Start() { hud.DoorPressed = Press; Hose.Rubber = hoseMaterial; }

    public static Vector3 Place(RoadNetwork.Poi p) => TownPlaces.Spot(p);

    string IconOf(Door d) => d == tow ? "tow" : d == plug ? "poi_charge" : d == tanker ? "poi_fuel" : d.station != null ? d.station.charges ? "poi_charge" : "poi_fuel"
                           : TownPlaces.Icon(d.poi);

    static Color ColourOf(RoadNetwork.Poi p) => p.type == PoiType.Hospital || p.name == "Dorixona" ? new Color(0.30f, 0.95f, 0.55f, 0.75f)
                                              : p.type == PoiType.Police ? new Color(0.35f, 0.60f, 1f, 0.80f) : p.type == PoiType.Race ? new Color(1f, 0.20f, 0.48f, 0.85f)
                                              : p.type == PoiType.Thieves ? new Color(0.66f, 0.36f, 1f, 0.85f) : new Color(1f, 0.55f, 0.22f, 0.75f);

    void Collect()
    {
        from = Game.Roads;
        foreach (var d in doors) if (d.mark) Destroy(d.mark.gameObject);
        doors.Clear();
        var home = HomeGarage.Instance;
        if (home && home.desk) doors.Add(new Door { poi = new RoadNetwork.Poi { name = "Garaj", type = PoiType.Garage, pos = home.desk.position, yaw = home.desk.eulerAngles.y }, at = home.desk.position });
        var hangar = Hangar.Instance;
        for (int i = 0; hangar && i < hangar.desks.Length; i++)          // the first one behind the hall, the others inside
        {
            var desk = hangar.desks[i];
            doors.Add(new Door { poi = new RoadNetwork.Poi { name = Garages.Hangar.name, type = PoiType.Hangar, pos = desk.position, yaw = desk.eulerAngles.y }, lot = Garages.Hangar, at = desk.position, ring = i == 0 ? 1.6f : 1f, foot = i == 0 ? 2.2f : 1.7f, car = i == 0 ? 3f : 0f, own = i > 0 });
        }
        if (!from) return;
        foreach (var s in Stations.All)
        {
            var d = new Door { poi = new RoadNetwork.Poi { name = s.name, type = PoiType.Fuel, pos = s.at, yaw = s.yaw }, station = s, bays = Stations.Bays(s, from), at = s.at, ring = 1.9f, foot = 0f, car = 2.4f };
            foreach (var b in d.bays) if (b.spot >= 0 && TrafficManager.Instance) TrafficManager.Instance.Reserve(b.spot);
            doors.Add(d);
        }
        foreach (var p in from.pois)
        {
            if (TownPlaces.HasDoor(p)) doors.Add(new Door { poi = p, at = Place(p) });
            if (p.type == PoiType.Race) doors.Add(new Door { poi = p, at = p.pos, ring = 3.2f, foot = 3.4f, car = 4.5f });
            if (p.type == PoiType.Thieves) doors.Add(new Door { poi = p, at = p.pos, ring = 1.9f, foot = 0f, car = 2.3f });
            if (p.type == PoiType.CarPark) foreach (var l in Garages.All) if (l.name == p.name) doors.Add(new Door { poi = p, lot = l, at = p.pos, ring = 1.6f, foot = 2.2f, car = 3f });
            int bay = p.type == PoiType.Repair ? RepairShop.Bay(from, p) : -1;
            if (bay < 0) continue;
            if (TrafficManager.Instance) TrafficManager.Instance.Reserve(bay);
            doors.Add(new Door { poi = p, at = from.parking[bay].pos, ring = 1.9f, foot = 0f, car = 2.3f });
        }
    }

    /// What this place has for him now. None = shut, or nothing to do for it.
    static TownHelp.What Offer(Door d)
    {
        if (d.station != null) return Filling(d.station, Game.PlayerCar);
        switch (d.poi.type)
        {
            case PoiType.Repair: return Wanted.Stars > 0 ? TownHelp.What.None : TownHelp.What.Workshop;
            case PoiType.Race: return Wanted.Stars > 0 ? TownHelp.What.None : TownHelp.What.Race;
            case PoiType.Thieves: return Wanted.Stars > 0 ? TownHelp.What.None : TownHelp.What.Thieves;
            case PoiType.CarPark: return Wanted.Stars > 0 || MyCars.Owns(d.lot) ? TownHelp.What.None : TownHelp.What.Lot;
            case PoiType.Garage: return Wanted.Stars > 0 ? TownHelp.What.None : TownHelp.What.Garage;
            case PoiType.Hangar: return Wanted.Stars > 0 || d.own && !MyJets.Open ? TownHelp.What.None : TownHelp.What.Hangar;
            default: return TownHelp.At(d.poi.type, d.poi.name);
        }
    }

    /// A station has something for him only in a car that can take what it sells.
    static TownHelp.What Filling(Stations.Station s, ICar c)
    {
        if (Game.Mode != PlayerMode.Driving || !c.Alive() || Wanted.Stars > 0) return TownHelp.What.None;
        var f = CarFuel.Of(c);
        if (!Stations.Fits(s, c.Spec, f.sheet)) return TownHelp.What.None;
        if (!s.charges) return TownHelp.What.Pump;
        return Chargers.Holds(c) ? TownHelp.What.Unplug : Fuels.Share(c.Spec, f.sheet, Fuel.Power) > 0.985f ? TownHelp.What.Charged : TownHelp.What.Plug;
    }

    /// What it costs. For a car at the plug how full it is: the words on the button follow it.
    static long Price(Door d, TownHelp.What w)
    {
        switch (w)
        {
            case TownHelp.What.Lot: return d.lot.price;
            case TownHelp.What.Hangar: return MyJets.Open ? 0 : d.lot.price;       // so the words change as soon as it is his
            case TownHelp.What.Plug: return Chargers.Price(Game.PlayerCar, out _);
            case TownHelp.What.Unplug: return Chargers.Percent(plugged ?? Game.PlayerCar);
            case TownHelp.What.Tow: return Evacuator.Cost;
            case TownHelp.What.Jet: return thirsty && FuelTruck.Instance ? FuelTruck.Instance.Count(thirsty) : 0;
            default: return TownHelp.Cost(w);
        }
    }

    static string Words(Door d, TownHelp.What w)
    {
        switch (w)
        {
            case TownHelp.What.Shop: return d.poi.type == PoiType.GunShop ? "Ovchi do‘koni" : "Avtosalon";
            case TownHelp.What.Garage: return "Garaj";
            case TownHelp.What.Hangar: return MyJets.Open ? "Angar" : "Angar sotiladi: " + Wallet.Short(d.lot.price);
            case TownHelp.What.Workshop: return "Ustaxona";
            case TownHelp.What.Race: return "Poyga: " + d.poi.name;
            case TownHelp.What.Thieves: return Thieves.Name;
            case TownHelp.What.Pump: return "Yoqilg‘i quyish";
            case TownHelp.What.Plug: long som = Chargers.Price(Game.PlayerCar, out int minutes); return som == 0 ? "Zaryadga pul yetmaydi" : $"Zaryadlash: {Wallet.Som(som)}, {minutes} daqiqa";
            case TownHelp.What.Unplug: return Chargers.Fills(plugged ?? Game.PlayerCar) ? $"Zaryad {Price(d, w)}%. To‘xtatish" : "Kabelni uzish";
            case TownHelp.What.Charged: return "Batareya to‘la";
            case TownHelp.What.Tow: return "Evakuator: " + (Evacuator.Cost > 0 ? Wallet.Som(Evacuator.Cost) : "bepul");
            case TownHelp.What.Jet: return thirsty && FuelTruck.Instance ? FuelTruck.Instance.Words(thirsty) : "";
            case TownHelp.What.Lot: return $"Garaj olish: {Wallet.Short(d.lot.price)} ({d.lot.places} joy)";
            default: return TownHelp.Words(w);
        }
    }

    /// Does he stand where he can use it?
    static bool At(Door d, float away)
    {
        if (Health.Down || EndScene.Playing) return false;
        if (Game.Mode == PlayerMode.OnFoot) return away < d.foot * d.foot;
        var c = Game.PlayerCar;
        if (Game.Mode != PlayerMode.Driving || c == null || c.SpeedKmh > 8f) return false;
        if (d.station != null) return away < d.car * d.car;
        return d.poi.type == PoiType.Garage ? HomeGarage.Instance && HomeGarage.Instance.AtHome(c) : away < d.car * d.car && (d.poi.type != PoiType.Repair || RepairShop.Takes(c));
    }

    void Show(Door d, bool on)
    {
        if (!d.mark)
        {
            if (!on) return;
            d.mark = Marker.Make(transform, markerMaterial, d.ring, d.poi.type == PoiType.Race ? 2.6f : d.ring > 1f ? 0.8f : 1.1f, d.station != null && d.station.charges ? new Color(0.10f, 0.83f, 0.77f, 0.75f) : ColourOf(d.poi));
        }
        if (on) d.mark.transform.position = d.at + Vector3.up * 0.05f;
        d.mark.Show(on);
    }

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.2f;
        if (Game.Roads != from) Collect();
        Door now = null; var what = TownHelp.What.None;
        foreach (var d in doors)
        {
            float away = Game.Focus ? (Game.Focus.position - d.at).sqrMagnitude : 1e9f;
            bool near = Game.Mode != PlayerMode.Menu && !StreetRace.Busy && !Fuelling.Playing && !Autopilot.On && away < (d.poi.type == PoiType.Race ? 22500f : 4900f);
            var w = near ? Offer(d) : TownHelp.What.None;
            if (w != TownHelp.What.None && d.station != null)
            {
                d.at = Stations.Free(d.station, d.bays, Game.PlayerCar, Game.Focus.position).pos;
                away = (Game.Focus.position - d.at).sqrMagnitude;
            }
            bool on = w != TownHelp.What.None && At(d, away);
            Show(d, w != TownHelp.What.None && !(on && d.station != null));
            if (on) { now = d; what = w; }
            if (on && w == TownHelp.What.Pump) Fuelling.Expect(d.station, Game.PlayerCar);
        }
        plugged = now == null && Game.Mode == PlayerMode.OnFoot && !Fuelling.Playing && !EndScene.Playing && Wanted.Stars == 0 ? Beside() : null;
        if (plugged != null) { now = plug; what = TownHelp.What.Unplug; }
        var truck = FuelTruck.Instance; thirsty = truck && now == null && Game.Mode == PlayerMode.OnFoot && Game.Focus && !EndScene.Playing && !Health.Down && Wanted.Stars == 0 ? truck.Nearest(Game.Focus.position) : null;
        if (thirsty && truck.Has(thirsty)) { now = tanker; what = TownHelp.What.Jet; }
        if (now == null && Game.Mode == PlayerMode.Driving && !EndScene.Playing && Evacuator.Needed(Game.PlayerCar)) { now = tow; what = TownHelp.What.Tow; }
        long price = now == null ? 0 : Price(now, what);
        if (now == here && what == does && price == cost) return;
        here = now; does = what; cost = price;
        if (now == null) hud.ShowDoor(null, null); else hud.ShowDoor(IconOf(now), Words(now, what));
    }

    /// The charging car at whose plug he stands.
    ICar Beside()
    {
        if (chargers && Game.Focus) foreach (var k in chargers.All)
        {
            if (!k.car.Alive() || !Fuelling.Socket(k.car, out var at)) continue;
            Vector3 off = at - Game.Focus.position; off.y *= 0.5f; if (off.sqrMagnitude < 1.5f * 1.5f) return k.car;
        }
        return null;
    }

    void Press()
    {
        if (here == null) return;
        if (does == TownHelp.What.Shop || does == TownHelp.What.Garage || does == TownHelp.What.Workshop || does == TownHelp.What.Hangar || does == TownHelp.What.Race || does == TownHelp.What.Thieves) { Opened?.Invoke(here.poi); return; }
        next = 0f;
        var car = Game.PlayerCar;
        if (does == TownHelp.What.Jet) { if (thirsty && FuelTruck.Instance) FuelTruck.Instance.Press(thirsty); return; }
        if (does == TownHelp.What.Tow) { if (Evacuator.Needed(car)) Tow(car); return; }
        if (does == TownHelp.What.Unplug)
        {
            var c = plugged ?? car; if (c.Alive() && Chargers.Holds(c) && !Fuelling.Unplug(c)) chargers.Stop(c);
            return;
        }
        var what = Offer(here);                                             // stars, health or fuel may have changed since the button came
        long price = Price(here, what);
        if (what != does || what == TownHelp.What.None) return;
        switch (what)
        {
            case TownHelp.What.Pump: Pumps?.Invoke(here.station); return;
            case TownHelp.What.Plug: if (!Chargers.Can(car)) Chargers.Say(false); else if (!Fuelling.Plug(car)) Chargers.Say(chargers.Begin(car)); return;
            case TownHelp.What.Charged: Toast.Say("Batareya to‘la, ketavering"); return;
        }
        bool done = what == TownHelp.What.Lot ? MyCars.BuyLot(here.lot) : TownHelp.Take(what);
        if (!done) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + Wallet.Som(price - Wallet.Money) + " kerak"); return; }
        if (price > 0) Sfx.Play2D("cash");
        if (what == TownHelp.What.Doctor || what == TownHelp.What.Surrender) hud.Blink();
        Toast.Say(what == TownHelp.What.Lot ? $"{here.lot.name} endi sizniki: yana {here.lot.places} ta mashina sig‘adi" : TownHelp.Thanks(what));
    }

    /// The tow truck: the way there is not shown.
    void Tow(ICar car)
    {
        hud.Curtain("tow", "Evakuator yo‘lda", () =>
        {
            if (!car.Alive() || car != Game.PlayerCar) return;
            string word = Evacuator.Bring(car); if (word == null) return;
            Sfx.Play2D("cash"); Toast.Say(word); next = 0f;
        });
    }
}
