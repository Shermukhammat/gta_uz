using System;
using System.Collections.Generic;
using UnityEngine;

/// The doors one can use on foot: gun shops, the car showroom, hospital, pharmacy, kiosks and the police station. A ring of light at the door, a button
/// with the price when the player stands there. What a place does for him: TownHelp.
public class ShopDoors : MonoBehaviour
{
    public Material markerMaterial;
    public Hud hud;
    /// The player pressed the button of a shop that has a page of its own.
    public Action<RoadNetwork.Poi> Opened;

    class Door { public RoadNetwork.Poi poi; public Vector3 at; public Marker mark; }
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
        if (!from) return;
        foreach (var p in from.pois)
        {
            if (!Usable(p)) continue;
            doors.Add(new Door { poi = p, at = Place(p) });
        }
    }

    void Show(Door d, bool on)
    {
        if (!d.mark)
        {
            if (!on) return;
            d.mark = Marker.Make(transform, markerMaterial, 0.7f, 1.1f, ColourOf(d.poi));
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
        bool walking = Game.Mode == PlayerMode.OnFoot && Game.Focus && !Health.Down && !EndScene.Playing;
        foreach (var d in doors)
        {
            float away = Game.Focus ? (Game.Focus.position - d.at).sqrMagnitude : 1e9f;
            bool shop = d.poi.type == PoiType.GunShop || d.poi.type == PoiType.CarDealer;
            var w = away < 4900f ? TownHelp.At(d.poi.type, d.poi.name) : TownHelp.What.None;
            Show(d, Game.Mode != PlayerMode.Menu && away < 4900f && (w != TownHelp.What.None || shop));
            if (walking && away < 2.56f && w != TownHelp.What.None) { now = d; what = w; }
        }
        long price = TownHelp.Cost(what);
        if (now == here && what == does && price == cost) return;
        here = now; does = what; cost = price;
        if (now == null) hud.ShowDoor(null, null);
        else hud.ShowDoor(IconOf(now.poi), what != TownHelp.What.Shop ? TownHelp.Words(what) : now.poi.type == PoiType.GunShop ? "Ovchi do‘koni" : "Avtosalon");
    }

    void Press()
    {
        if (here == null) return;
        if (does == TownHelp.What.Shop) { Opened?.Invoke(here.poi); return; }
        var what = TownHelp.At(here.poi.type, here.poi.name);               // stars or health may have changed since the button came
        long price = TownHelp.Cost(what);
        if (what != does || what == TownHelp.What.None) { next = 0f; return; }
        if (!TownHelp.Take(what)) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + Wallet.Som(price - Wallet.Money) + " kerak"); return; }
        if (price > 0) Sfx.Play2D("cash");
        if (what == TownHelp.What.Doctor || what == TownHelp.What.Surrender) hud.Blink();
        Toast.Say(TownHelp.Thanks(what));
        next = 0f;
    }
}
