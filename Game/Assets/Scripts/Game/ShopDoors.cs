using System;
using System.Collections.Generic;
using UnityEngine;

/// The doors one can use on foot: gun shops and the car showroom. A ring of light at the door, a button when he stands there.
public class ShopDoors : MonoBehaviour
{
    public Material markerMaterial;
    public Hud hud;
    /// The player pressed the button at this door.
    public Action<RoadNetwork.Poi> Opened;

    class Door { public RoadNetwork.Poi poi; public Marker mark; }
    readonly List<Door> doors = new List<Door>();
    RoadNetwork from;
    Door here;
    float next;

    static bool Usable(PoiType t) => t == PoiType.GunShop || t == PoiType.CarDealer;
    static string IconOf(PoiType t) => t == PoiType.GunShop ? "poi_guns" : "poi_dealer";
    static string WordsOf(PoiType t) => t == PoiType.GunShop ? "Ovchi do‘koni" : "Avtosalon";

    void Start() => hud.DoorPressed = () => { if (here != null) Opened?.Invoke(here.poi); };

    void Collect()
    {
        from = Game.Roads;
        foreach (var d in doors) if (d.mark) Destroy(d.mark.gameObject);
        doors.Clear();
        if (!from) return;
        foreach (var p in from.pois)
        {
            if (!Usable(p.type)) continue;
            var m = Marker.Make(transform, markerMaterial, 0.7f, 1.1f, new Color(1f, 0.55f, 0.22f, 0.75f));
            m.transform.position = p.pos + Vector3.up * 0.05f; m.Show(false);
            doors.Add(new Door { poi = p, mark = m });
        }
    }

    void Update()
    {
        if (Time.unscaledTime < next) return;
        next = Time.unscaledTime + 0.2f;
        if (Game.Roads != from) Collect();
        Door now = null;
        bool walking = Game.Mode == PlayerMode.OnFoot && Game.Focus;
        foreach (var d in doors)
        {
            float away = Game.Focus ? Vector3.Distance(Game.Focus.position, d.poi.pos) : 999f;
            d.mark.Show(Game.Mode != PlayerMode.Menu && away < 70f);
            if (walking && away < 1.6f && Wanted.Stars == 0) now = d;
        }
        if (now == here) return;
        here = now;
        hud.ShowDoor(now != null ? IconOf(now.poi.type) : null, now != null ? WordsOf(now.poi.type) : null);
    }
}
