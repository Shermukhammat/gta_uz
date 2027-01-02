using UnityEngine;
using UnityEngine.UI;

/// The doors, the bonnet and the boot of his car. While everything is shut there is one small button; it unfolds the car seen from above, and
/// a tap on a part opens or shuts it. Only while the car stands: it is there in the seat and when he stands beside his own car. Driving off shuts all of it.
public class PartsPanel : MonoBehaviour
{
    const float S = 0.92f, Slow = 6f, Fast = 10f, Reach = 2.4f;       // size of the picture; km/h: the button comes and goes; metres on foot
    static readonly Color Shut = Color.white, Opened = new Color(1f, 0.45f, 0.20f), Bent = new Color(0.62f, 0.34f, 0.34f);

    class Part { public CarPart part; public RectTransform pic; public Image skin; public TapButton word; public Image back; public Vector3 flip = Vector3.one; public float turn, low; public int shown = -1; }

    TapButton button, all; CanvasGroup seen; GameObject sheet; Part[] parts;
    ICar car; bool open, away; float look;
    /// Kept shut by others: the phone is out, a race is on.
    public bool Blocked { get => away; set { away = value; if (value) Fold(); } }
    public bool IsOpen => open;

    public static PartsPanel Create(Transform parent)
    {
        var p = Ui.Fill(parent, "PartsPanel").gameObject.AddComponent<PartsPanel>(); p.Build(); return p;
    }

    void Build()
    {
        var t = transform;
        button = Ui.Round(t, "doors", Ui.TopRight, Vector2.zero, 96f, Toggle, 0.72f);
        seen = button.gameObject.AddComponent<CanvasGroup>(); seen.alpha = 0f; button.gameObject.SetActive(false);

        var s = Ui.Panel(t, "Sheet", Ui.TopRight, new Vector2(-384, -34), new Vector2(360, 592), Ui.GlassDark, new Vector2(1, 1)); sheet = s.gameObject;
        foreach (var g in s.GetComponentsInChildren<Graphic>()) g.raycastTarget = true;                     // a finger beside a part does not turn the camera
        var c = Ui.Box(s, "Car", Ui.Top, new Vector2(0, -(72 + 200f * S)), new Vector2(200, 400)); c.localScale = Vector3.one * S;
        Ui.Pic(c, "top_car", Color.white);
        parts = new[]
        {
            Make(CarPart.Hood, s, c, "top_hood", new Vector2(0, 75), new Vector2(140, 96), new Vector2(0.5f, 0f), new Vector2(0, -40), 150, 0f, 0.38f),
            Make(CarPart.Boot, s, c, "top_boot", new Vector2(0, -117), new Vector2(140, 74), new Vector2(0.5f, 1f), new Vector2(0, -(72 + 400f * S + 32)), 150, 0f, 0.36f),
            Make(CarPart.DoorL, s, c, "top_door", new Vector2(-76, 54), new Vector2(44, 106), new Vector2(31f / 44f, 1f - 4f / 106f), new Vector2(-121, -(72 + 268f * S)), 96, -60f, 1f),
            Make(CarPart.DoorR, s, c, "top_door", new Vector2(76, 54), new Vector2(44, 106), new Vector2(31f / 44f, 1f - 4f / 106f), new Vector2(121, -(72 + 268f * S)), 96, 60f, 1f),
        };
        parts[3].flip = new Vector3(-1f, 1f, 1f);
        // the whole part is the button, wider than it looks
        Zone(c, parts[0], new Vector2(0, 124), new Vector2(190, 130)); Zone(c, parts[1], new Vector2(0, -158), new Vector2(190, 110));
        Zone(c, parts[2], new Vector2(-120, 18), new Vector2(110, 130)); Zone(c, parts[3], new Vector2(120, 18), new Vector2(110, 130));
        all = Word(s, "All", new Vector2(0, -(592 - 46)), new Vector2(324, 64), () => { CarDoors.SetAll(car, !CarDoors.Any(car)); });
        sheet.SetActive(false);
    }

    Part Make(CarPart part, RectTransform s, RectTransform c, string pic, Vector2 at, Vector2 size, Vector2 pivot, Vector2 word, float wide, float turn, float low)
    {
        var p = new Part { part = part, turn = turn, low = low };
        p.pic = Ui.Box(c, part.ToString(), Ui.Center, at, size, pivot); p.skin = Ui.Pic(p.pic, pic, Shut);
        p.word = Word(s, part + "Word", word, new Vector2(wide, 52), () => Tap(p)); p.back = p.word.GetComponentInChildren<Image>();
        return p;
    }

    static TapButton Word(RectTransform s, string name, Vector2 at, Vector2 size, System.Action tap)
    {
        var b = Ui.Box(s, name, Ui.Top, at, size); Ui.Pic(b, "chip", new Color(1f, 1f, 1f, 0.10f), true);
        var k = b.gameObject.AddComponent<TapButton>(); k.Tapped = tap; k.sound = null;
        k.label = Ui.Label(Ui.Fill(b, "Text"), "", 32, Color.white, TextAnchor.MiddleCenter, null, false);
        return k;
    }

    void Zone(RectTransform c, Part p, Vector2 at, Vector2 size)
    {
        var z = Ui.Box(c, p.part + "Zone", Ui.Center, at, size); Ui.Pic(z, "white", Color.clear, true);
        var k = z.gameObject.AddComponent<TapButton>(); k.sound = null; k.Tapped = () => Tap(p);
    }

    void Tap(Part p)
    {
        if (!CarDoors.Set(car, p.part, !CarDoors.Opened(car, p.part)) && CarDoors.Has(car, p.part)) Toast.Say("Ishlamaydi: avval ustaxonada tuzating");
    }

    void Toggle() { if (open) Fold(); else if (car.Alive()) { open = true; sheet.SetActive(true); Draw(true); } Key(); }
    void Fold() { if (!open) return; open = false; sheet.SetActive(false); Key(); }
    void Key() { button.icon.sprite = Ui.Skin.Get(open ? "close" : "doors"); button.icon.rectTransform.sizeDelta = Vector2.one * (open ? 46f : 70f); }

    /// The car he sits in, or his own one beside him. null = nothing to open here.
    ICar Mine()
    {
        if (away || StreetRace.Busy || Autopilot.On) return null;
        if (Game.Mode == PlayerMode.Driving)
        {
            var c = Game.PlayerCar; if (!c.Alive()) return null;
            float v = Mathf.Abs(c.SpeedKmh); return v < (ReferenceEquals(c, car) ? Fast : Slow) ? c : null;
        }
        return Game.Mode == PlayerMode.OnFoot && Game.Focus ? CarDoors.Beside(Game.Focus.position, PlayerOnFoot.Last, car.Alive() ? Reach + 0.5f : Reach) : null;
    }

    static bool Useful(ICar c) { foreach (var p in CarDoors.All) if (CarDoors.Has(c, p)) return true; return false; }

    void Update()
    {
        look -= Time.unscaledDeltaTime;
        if (look <= 0f || car != null && !car.Alive())
        {
            look = 0.15f; var now = Mine(); if (now != null && !Useful(now)) now = null;
            if (!ReferenceEquals(now, car)) { car = now; if (car == null) Fold(); else if (open) Draw(true); }
        }
        bool there = car != null;
        if (there && !button.gameObject.activeSelf) button.gameObject.SetActive(true);
        if (button.gameObject.activeSelf)
        {
            ((RectTransform)button.transform).anchoredPosition = Game.Mode == PlayerMode.OnFoot ? new Vector2(-196f, -206f) : new Vector2(-312f, -322f);
            seen.alpha = Mathf.MoveTowards(seen.alpha, there ? 1f : 0f, Time.unscaledDeltaTime * 6f); seen.blocksRaycasts = there;
            if (!there && seen.alpha <= 0f) button.gameObject.SetActive(false);
            button.on = there && CarDoors.Any(car);
        }
        if (open) Draw(false);
    }

    void Draw(bool fresh)
    {
        if (!car.Alive()) return;
        bool any = false;
        foreach (var p in parts)
        {
            var state = CarDoors.State(car, p.part); bool has = CarDoors.Has(car, p.part), on = has && CarDoors.Opened(car, p.part); any |= on;
            float k = CarDoors.HowFar(car, p.part);
            p.pic.localScale = Vector3.Scale(p.flip, new Vector3(1f, Mathf.Lerp(1f, p.low, k), 1f)); p.pic.localRotation = Quaternion.Euler(0f, 0f, p.turn * k);
            p.skin.color = state != PieceState.Fixed ? Bent : Color.Lerp(Shut, Opened, k * 1.6f);
            int now = (int)state * 4 + (on ? 2 : 0) + (has ? 1 : 0); if (now == p.shown && !fresh) continue;
            p.shown = now; p.skin.enabled = state != PieceState.Off; p.word.gameObject.SetActive(has);
            p.word.label.text = state != PieceState.Fixed ? "Singan" : on ? "Yopish" : CarDoors.Name(p.part);
            p.word.label.color = state != PieceState.Fixed ? Ui.Dim : on ? new Color(0.10f, 0.05f, 0.02f) : Color.white; p.back.color = on ? Opened : new Color(1f, 1f, 1f, 0.10f);
        }
        string words = any ? "Hammasini yopish" : "Hammasini ochish"; if (all.label.text != words) all.label.text = words;
    }
}
