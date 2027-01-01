using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Round map in the corner: turns with the camera, zooms out with speed, shows places, the GPS line and its target.
public class Radar : MonoBehaviour
{
    public static readonly Gps Gps = new Gps();
    const float Size = 268f;

    class Blip { public RectTransform rt; public Vector3 pos; public bool target, always; }

    RectTransform turn, move, me;
    UiLine line;
    Blip target;
    readonly List<Blip> blips = new List<Blip>();
    readonly List<RectTransform> racers = new List<RectTransform>();      // the others in a street race
    float pxPerMetre = 0.95f;
    int version = -1;
    RoadNetwork builtFor;
    readonly List<Vector2> tmp = new List<Vector2>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetGps() => Gps.Clear();

    public static Radar Create(Transform parent, System.Action open)
    {
        var rt = Ui.Box(parent, "Radar", Ui.TopLeft, new Vector2(172, -166), new Vector2(Size, Size));
        var r = rt.gameObject.AddComponent<Radar>();
        r.Build(rt, open);
        return r;
    }

    void Build(RectTransform rt, System.Action open)
    {
        Ui.Pic(Ui.Box(rt, "Shade", Ui.Center, new Vector2(0, -3), new Vector2(Size + 26, Size + 26)), "disc", new Color(0, 0, 0, 0.35f));
        var hole = Ui.Fill(rt, "Hole");
        Ui.Pic(hole, "disc", new Color(0.20f, 0.24f, 0.25f), true);
        hole.gameObject.AddComponent<Mask>().showMaskGraphic = true;
        var tap = hole.gameObject.AddComponent<TapButton>();
        tap.Tapped = open;
        turn = Ui.Box(hole, "Turn", Ui.Center, Vector2.zero, Vector2.zero);
        move = Ui.Box(turn, "Move", Ui.Center, Vector2.zero, Vector2.zero);
        var world = Ui.Skin.radarWorld;
        var map = Ui.Box(move, "Map", Ui.Center, world.center, world.size);
        var raw = map.gameObject.AddComponent<RawImage>();
        raw.texture = Ui.Skin.radarMap; raw.raycastTarget = false;
        raw.color = Ui.Skin.radarMap ? Color.white : new Color(0.2f, 0.24f, 0.25f);
        line = Ui.Box(move, "Route", Ui.Center, Vector2.zero, Vector2.zero).gameObject.AddComponent<UiLine>();
        line.color = Ui.Route; line.width = 9f; line.raycastTarget = false;
        me = Ui.Box(rt, "Me", Ui.Center, Vector2.zero, new Vector2(46, 46));
        Ui.Pic(me, "arrow_me", Color.white);
        Ui.Pic(Ui.Box(rt, "Rim", Ui.Center, Vector2.zero, new Vector2(Size + 14, Size + 14)), "ring", new Color(0.93f, 0.96f, 0.98f, 0.85f));
        var north = Ui.Box(rt, "Target", Ui.Center, Vector2.zero, new Vector2(44, 44));
        Ui.Pic(north, "pin", Ui.Route);
        target = new Blip { rt = north, target = true };
        north.gameObject.SetActive(false);
    }

    public static string IconFor(PoiType t)
    {
        switch (t)
        {
            case PoiType.Fuel: return "poi_fuel";
            case PoiType.Food: return "poi_food";
            case PoiType.Shop: return "poi_shop";
            case PoiType.Bazaar: return "poi_bazaar";
            case PoiType.Mosque: return "poi_mosque";
            case PoiType.Metro: return "poi_metro";
            case PoiType.BusStop: return "poi_bus";
            case PoiType.Park: return "poi_park";
            case PoiType.Station: return "poi_station";
            case PoiType.Garage: return "home";               // the player's own home
            case PoiType.Service: return "poi_service";
            case PoiType.GunShop: return "poi_guns";
            case PoiType.CarDealer: return "poi_dealer";
            case PoiType.Police: return "poi_police";
            case PoiType.Hospital: return "poi_hospital";
            case PoiType.Repair: return "poi_service";
            case PoiType.CarPark: return "garage";
            case PoiType.Charge: return "poi_charge";
            case PoiType.Hangar: case PoiType.Airport: case PoiType.AirBase: return "poi_jet";
            case PoiType.Race: return "poi_race";
            default: return "star";
        }
    }

    public static Color ColorFor(PoiType t)
    {
        switch (t)
        {
            case PoiType.Fuel: return new Color(1f, 0.55f, 0.25f);
            case PoiType.GunShop: return new Color(1f, 0.42f, 0.20f);
            case PoiType.CarDealer: return new Color(1f, 0.74f, 0.24f);
            case PoiType.Police: return new Color(0.45f, 0.65f, 1f);
            case PoiType.Hospital: return new Color(0.45f, 0.95f, 0.60f);
            case PoiType.Garage: case PoiType.CarPark: return new Color(0.35f, 0.92f, 0.90f);
            case PoiType.Repair: case PoiType.Hangar: return new Color(1f, 0.60f, 0.30f);
            case PoiType.Charge: return new Color(0.16f, 0.88f, 0.80f);
            case PoiType.Race: return new Color(1f, 0.45f, 0.66f);
            case PoiType.Food: case PoiType.Bazaar: return new Color(1f, 0.78f, 0.32f);
            case PoiType.Mosque: return new Color(0.45f, 0.90f, 0.85f);
            case PoiType.Park: return new Color(0.55f, 0.88f, 0.45f);
            case PoiType.Metro: case PoiType.Station: case PoiType.BusStop: return new Color(0.55f, 0.75f, 1f);
            default: return new Color(1f, 1f, 1f, 0.95f);
        }
    }

    void MakeBlips(RoadNetwork net)
    {
        builtFor = net;
        PlaneMark.Fields(move, net);
        foreach (var b in blips) Destroy(b.rt.gameObject);
        blips.Clear();
        foreach (var p in net.pois)
        {
            if (p.type == PoiType.BusStop || p.type == PoiType.Shop) continue;      // too many for the small map
            var rt = Ui.Box(turn, p.name, Ui.Center, Vector2.zero, new Vector2(34, 34));
            Ui.Pic(rt, "disc", new Color(0.04f, 0.07f, 0.09f, 0.85f));
            if (!PlaneMark.On(rt, p.type, 26)) Ui.Icon(rt, IconFor(p.type), Vector2.zero, 24, ColorFor(p.type));
            blips.Add(new Blip { rt = rt, pos = p.pos, always = p.type == PoiType.Garage || p.type == PoiType.AirBase || p.type == PoiType.Airport });
        }
    }

    void LateUpdate()
    {
        var f = Game.Focus;
        if (!f) return;
        if (Game.Roads && builtFor != Game.Roads) MakeBlips(Game.Roads);
        var cam = Camera.main;
        float yaw = cam ? cam.transform.eulerAngles.y : f.eulerAngles.y;
        Vector3 p = f.position;
        if (Gps.Tick(Game.Roads, p, f.forward)) { Toast.Say("Manzilga yetib keldingiz"); Sfx.Play2D("ui_ok"); }

        float kmh = Game.PlayerCar != null ? Game.PlayerCar.SpeedKmh : 0f;
        float want = Mathf.Lerp(1.05f, 0.52f, Mathf.Clamp01(kmh / 110f));
        if (Game.Mode == PlayerMode.Flying) want = 0.2f;
        pxPerMetre = Mathf.Lerp(pxPerMetre, want, 1f - Mathf.Exp(-1.2f * Time.unscaledDeltaTime));
        turn.localRotation = Quaternion.Euler(0, 0, yaw);
        move.localScale = Vector3.one * pxPerMetre;
        move.anchoredPosition = new Vector2(-p.x, -p.z) * pxPerMetre;
        me.localRotation = Quaternion.Euler(0, 0, yaw - f.eulerAngles.y);

        Quaternion back = Quaternion.Euler(0, 0, -yaw);
        float rim = Size * 0.5f;
        foreach (var b in blips)
        {
            Vector2 d = new Vector2(b.pos.x - p.x, b.pos.z - p.z) * pxPerMetre;
            if (b.always) d = Vector2.ClampMagnitude(d, rim - 14f);                 // home stays on the edge
            bool show = d.sqrMagnitude < (rim + 12f) * (rim + 12f);
            if (b.rt.gameObject.activeSelf != show) b.rt.gameObject.SetActive(show);
            if (!show) continue;
            b.rt.anchoredPosition = d;
            b.rt.localRotation = back;
        }

        Racers(p, rim);

        if (target.rt.gameObject.activeSelf != Gps.Active) target.rt.gameObject.SetActive(Gps.Active);
        if (Gps.Active)
        {
            Vector2 d = new Vector2(Gps.Target.x - p.x, Gps.Target.z - p.z) * pxPerMetre;
            d = Quaternion.Euler(0, 0, yaw) * d;
            target.rt.anchoredPosition = Vector2.ClampMagnitude(d, rim - 6f) + new Vector2(0, 14);
        }
        if (version != Gps.Version)
        {
            version = Gps.Version;
            tmp.Clear();
            foreach (var q in Gps.path) tmp.Add(new Vector2(q.x, q.z));
            line.SetPoints(tmp);
        }
        line.width = 9f / Mathf.Max(0.3f, pxPerMetre);
    }

    /// Who is before him and who behind: dots that stay on the edge of the map.
    void Racers(Vector3 p, float rim)
    {
        var race = StreetRace.Busy ? StreetRace.Instance : null; int n = 0;
        if (race) foreach (var r in race.field)
        {
            if (r.racer.gone || !r.car.Alive()) continue;
            if (n == racers.Count) { var rt = Ui.Box(turn, "Racer", Ui.Center, Vector2.zero, new Vector2(24, 24)); Ui.Pic(rt, "disc", new Color(0.02f, 0.05f, 0.07f)); Ui.Pic(Ui.Fill(rt, "Dot", 4, 4, 4, 4), "disc", new Color(0.10f, 0.90f, 0.82f)); racers.Add(rt); }
            Vector3 at = r.car.transform.position; racers[n++].anchoredPosition = Vector2.ClampMagnitude(new Vector2(at.x - p.x, at.z - p.z) * pxPerMetre, rim - 9f);
        }
        for (int i = 0; i < racers.Count; i++) if (racers[i].gameObject.activeSelf != i < n) racers[i].gameObject.SetActive(i < n);
    }
}
