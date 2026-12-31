using System;
using System.Collections.Generic;
using UnityEngine;

/// The places one can use. On foot: gun shops, the car showroom, hospital, pharmacy, kiosks, the police station and the desk in his garage. In the car:
/// the repair shops. Both: the car parks that are for sale. A ring of light shows where, a button with the price comes when he stands there.
/// What they do for him: TownHelp, RepairShop, MyCars.
public class ShopDoors : MonoBehaviour
{
    public Material markerMaterial;
    public Hud hud;
    /// The player pressed the button of a shop that has a page of its own.
    public Action<RoadNetwork.Poi> Opened;

    class Door { public RoadNetwork.Poi poi; public Garages.Lot lot; public Vector3 at; public float ring = 0.7f, foot = 1.6f, car; public Marker mark; }      // foot, car = how close he has to be, m; 0 = not this way
    readonly List<Door> doors = new List<Door>();
    RoadNetwork from;
    Door here;
    TownHelp.What does;
    long cost = -1;
    float next;

    void Start() => hud.DoorPressed = Press;

    static bool Usable(RoadNetwork.Poi p) => p.type == PoiType.GunShop || p.type == PoiType.CarDealer || p.type == PoiType.Hospital || p.type == PoiType.Police
                                          || p.type == PoiType.Food || p.type == PoiType.Shop && (p.name == "Kiosk" || p.name == "Dorixona");

    /// Where one stands to use it. A kiosk stands on its point, everything else behind it.
    public static Vector3 Place(RoadNetwork.Poi p) => p.pos + Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward * (p.name == "Kiosk" ? 2.3f : 0f);

    static string IconOf(RoadNetwork.Poi p) => p.type == PoiType.Shop ? p.name == "Dorixona" ? "poi_hospital" : "poi_food" : Radar.IconFor(p.type);

    static Color ColourOf(RoadNetwork.Poi p) => p.type == PoiType.Hospital || p.name == "Dorixona" ? new Color(0.30f, 0.95f, 0.55f, 0.75f)
                                              : p.type == PoiType.Police ? new Color(0.35f, 0.60f, 1f, 0.80f) : new Color(1f, 0.55f, 0.22f, 0.75f);

    void Collect()
    {
        from = Game.Roads;
        foreach (var d in doors) if (d.mark) Destroy(d.mark.gameObject);
        doors.Clear();
        var home = HomeGarage.Instance;
        if (home && home.desk) doors.Add(new Door { poi = new RoadNetwork.Poi { name = "Garaj", type = PoiType.Garage, pos = home.desk.position, yaw = home.desk.eulerAngles.y }, at = home.desk.position });
        if (!from) return;
        foreach (var p in from.pois)
        {
            if (Usable(p)) doors.Add(new Door { poi = p, at = Place(p) });
            if (p.type == PoiType.CarPark) foreach (var l in Garages.All) if (l.name == p.name) doors.Add(new Door { poi = p, lot = l, at = p.pos, ring = 1.6f, foot = 2.2f, car = 3f });
            int bay = p.type == PoiType.Repair ? RepairShop.Bay(from, p) : -1;
            if (bay < 0) continue;
            if (TrafficManager.Instance) TrafficManager.Instance.Reserve(bay);
            doors.Add(new Door { poi = p, at = from.parking[bay].pos, ring = 1.9f, foot = 0f, car = 2.3f });
        }
    }

    /// What this place has for him now. None = shut, or nothing to do for it.
    static TownHelp.What Offer(Door d, bool here)
    {
        switch (d.poi.type)
        {
            case PoiType.Repair: return Wanted.Stars > 0 ? TownHelp.What.None : here && RepairShop.Takes(Game.PlayerCar) && RepairShop.Bill(Game.PlayerCar) == 0 ? TownHelp.What.Whole : TownHelp.What.Repair;
            case PoiType.CarPark: return Wanted.Stars > 0 || MyCars.Owns(d.lot) ? TownHelp.What.None : TownHelp.What.Lot;
            case PoiType.Garage: return Wanted.Stars > 0 ? TownHelp.What.None : TownHelp.What.Garage;
            default: return TownHelp.At(d.poi.type, d.poi.name);
        }
    }

    static long Price(Door d, TownHelp.What w) => w == TownHelp.What.Repair ? RepairShop.Bill(Game.PlayerCar) : w == TownHelp.What.Lot ? d.lot.price : TownHelp.Cost(w);

    static string Words(Door d, TownHelp.What w)
    {
        switch (w)
        {
            case TownHelp.What.Shop: return d.poi.type == PoiType.GunShop ? "Ovchi do‘koni" : "Avtosalon";
            case TownHelp.What.Garage: return "Garaj";
            case TownHelp.What.Repair: return "Ta’mirlash: " + Wallet.Som(Price(d, w));
            case TownHelp.What.Whole: return "Mashina soz";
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
        return d.poi.type == PoiType.Garage ? HomeGarage.Instance && HomeGarage.Instance.AtHome(c) : away < d.car * d.car && (d.poi.type != PoiType.Repair || RepairShop.Takes(c));
    }

    void Show(Door d, bool on)
    {
        if (!d.mark)
        {
            if (!on) return;
            d.mark = Marker.Make(transform, markerMaterial, d.ring, d.ring > 1f ? 0.8f : 1.1f, ColourOf(d.poi));
            d.mark.transform.position = d.at + Vector3.up * 0.05f;
        }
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
            bool near = Game.Mode != PlayerMode.Menu && away < 4900f, on = near && At(d, away);
            var w = near ? Offer(d, on) : TownHelp.What.None;
            Show(d, w != TownHelp.What.None);
            if (on && w != TownHelp.What.None) { now = d; what = w; }
        }
        long price = now == null ? 0 : Price(now, what);
        if (now == here && what == does && price == cost) return;
        here = now; does = what; cost = price;
        if (now == null) hud.ShowDoor(null, null); else hud.ShowDoor(IconOf(now.poi), Words(now, what));
    }

    void Press()
    {
        if (here == null) return;
        if (does == TownHelp.What.Shop || does == TownHelp.What.Garage) { Opened?.Invoke(here.poi); return; }
        var what = Offer(here, true);                                       // stars, health or damage may have changed since the button came
        long price = Price(here, what);
        if (what != does || what == TownHelp.What.None) { next = 0f; return; }
        bool done = what == TownHelp.What.Repair ? RepairShop.Mend(Game.PlayerCar) : what == TownHelp.What.Lot ? MyCars.BuyLot(here.lot) : TownHelp.Take(what);
        if (!done) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + Wallet.Som(price - Wallet.Money) + " kerak"); return; }
        if (price > 0) Sfx.Play2D("cash");
        if (what == TownHelp.What.Doctor || what == TownHelp.What.Surrender || what == TownHelp.What.Repair) hud.Blink();
        Toast.Say(what == TownHelp.What.Repair ? Game.PlayerCar.Spec.displayName + " ta’mirlandi" : what == TownHelp.What.Whole ? "Mashinangiz butun, ta’mir shart emas"
                  : what == TownHelp.What.Lot ? $"{here.lot.name} endi sizniki: yana {here.lot.places} ta mashina sig‘adi" : TownHelp.Thanks(what));
        next = 0f;
    }
}
