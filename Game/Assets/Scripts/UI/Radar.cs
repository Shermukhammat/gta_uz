using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Round map in the corner: turns with the camera, zooms out with speed, shows places, the GPS line and its target.
public class Radar : MonoBehaviour
{
    public static readonly Gps Gps = new Gps();
    const float Size = 268f;

    class Blip { public RectTransform rt; public Vector3 pos; public TownPlaces.Kind kind; }

    RectTransform turn, move, me;
    UiLine line;
    RectTransform target, caller;
    readonly List<Blip> blips = new List<Blip>();
    readonly bool[] use = new bool[(int)TownPlaces.Kind.None], stays = new bool[(int)TownPlaces.Kind.None];      // of each kind
    float nextLook;
    readonly List<RectTransform> racers = new List<RectTransform>();      // the others in a street race
    readonly List<RectTransform> police = new List<RectTransform>(); readonly List<Image> lamps = new List<Image>();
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
        target = Ui.Box(rt, "Target", Ui.Center, Vector2.zero, new Vector2(44, 44));
        Ui.Pic(target, "pin", Ui.Route);
        target.gameObject.SetActive(false);
        caller = Ui.Box(rt, "Caller", Ui.Center, Vector2.zero, new Vector2(42, 42));
        Ui.Pic(caller, "disc", Color.white); Ui.Pic(Ui.Fill(caller, "Colour", 3, 3, 3, 3), "disc", Ui.Red); Ui.Icon(caller, "phone", Vector2.zero, 28, Color.white);
        caller.gameObject.SetActive(false);
    }

    /// Only what is of use to him, see TownPlaces: a coloured disc with a white picture, the same as on the big map.
    void MakeBlips(RoadNetwork net)
    {
        builtFor = net;
        PlaneMark.Fields(move, net);
        foreach (var b in blips) Destroy(b.rt.gameObject);
        blips.Clear();
        foreach (var p in TownPlaces.All(net))
        {
            var look = TownPlaces.Of(p.kind); var rt = Ui.Box(turn, look.name, Ui.Center, Vector2.zero, new Vector2(36, 36));
            Ui.Pic(rt, "disc", Color.white); Ui.Pic(Ui.Fill(rt, "Colour", 2.5f, 2.5f, 2.5f, 2.5f), "disc", look.colour);
            Ui.Icon(rt, look.icon, Vector2.zero, 23, Color.white);
            blips.Add(new Blip { rt = rt, pos = p.poi.pos, kind = p.kind });
        }
        nextLook = 0f;
    }

    /// What is of use changes with his car, his health and the hour.
    void LookAround()
    {
        if (Time.unscaledTime < nextLook) return;
        nextLook = Time.unscaledTime + 0.5f;
        bool flies = Game.Mode == PlayerMode.Flying;
        for (int k = 0; k < use.Length; k++) { use[k] = TownPlaces.Now((TownPlaces.Kind)k); stays[k] = TownPlaces.Stays((TownPlaces.Kind)k, flies); }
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
        LookAround();
        foreach (var b in blips)
        {
            Vector2 d = new Vector2(b.pos.x - p.x, b.pos.z - p.z) * pxPerMetre;
            if (stays[(int)b.kind]) d = Vector2.ClampMagnitude(d, rim - 14f);
            bool show = use[(int)b.kind] && d.sqrMagnitude < (rim + 12f) * (rim + 12f);
            if (b.rt.gameObject.activeSelf != show) b.rt.gameObject.SetActive(show);
            if (!show) continue;
            b.rt.anchoredPosition = d;
            b.rt.localRotation = back;
        }

        Racers(p, rim); Police(p, rim);
        if (caller.gameObject.activeSelf != Witness.On) caller.gameObject.SetActive(Witness.On);
        if (Witness.On)
        {
            Vector2 d = Quaternion.Euler(0, 0, yaw) * (new Vector2(Witness.Head.x - p.x, Witness.Head.z - p.z) * pxPerMetre);
            caller.anchoredPosition = Vector2.ClampMagnitude(d, rim - 12f);
            caller.localScale = Vector3.one * (1f + (Witness.Phones ? 0.12f * Mathf.Sin(Time.unscaledTime * 9f) : 0f));
        }

        if (target.gameObject.activeSelf != Gps.Active) target.gameObject.SetActive(Gps.Active);
        if (Gps.Active)
        {
            Vector2 d = new Vector2(Gps.Target.x - p.x, Gps.Target.z - p.z) * pxPerMetre;
            d = Quaternion.Euler(0, 0, yaw) * d;
            target.anchoredPosition = Vector2.ClampMagnitude(d, rim - 6f) + new Vector2(0, 14);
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

    /// Police cars: the near ones while the number of his car is known, blue; all around him while they are after him, blue and red in turn.
    void Police(Vector3 p, float rim)
    {
        bool chase = Wanted.Stars > 0; float far = chase ? 260f : HotPlates.Here != null ? 150f : 0f; int n = 0;
        for (int i = 0; far > 0f && i < Squad.Cars.Count; i++)
        {
            var c = Squad.Cars[i]; if (!c) continue;
            Vector3 off = c.position - p; off.y = 0f; if (off.sqrMagnitude > far * far) continue;
            if (n == police.Count) { var rt = Ui.Box(turn, "Police", Ui.Center, Vector2.zero, new Vector2(26, 26)); Ui.Pic(rt, "disc", Color.white); lamps.Add(Ui.Pic(Ui.Fill(rt, "Lamp", 4, 4, 4, 4), "disc", Blue)); police.Add(rt); }
            lamps[n].color = chase && Mathf.Repeat(Time.unscaledTime * 2.4f + n * 0.37f, 1f) < 0.5f ? Ui.Red : Blue;
            police[n++].anchoredPosition = Vector2.ClampMagnitude(new Vector2(off.x, off.z) * pxPerMetre, rim - 13f);
        }
        for (int i = 0; i < police.Count; i++) if (police[i].gameObject.activeSelf != i < n) police[i].gameObject.SetActive(i < n);
    }
    static readonly Color Blue = new Color(0.14f, 0.40f, 0.95f);
}
