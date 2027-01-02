using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The big map. On the left everything he can look for: one tap leads to the nearest place of that kind, another one to the next. On the map itself
/// a mark or any street can be tapped. It shows only places where he can do something (TownPlaces).
public class MapPage : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler, IScrollHandler
{
    public Action Go;                                                        // he knows his way: back into the game

    const float Panel = 600f, Least = 0.38f, Most = 2.4f;
    static readonly Color Ground = new Color(0.030f, 0.043f, 0.060f), Field = new Color(0.085f, 0.110f, 0.145f), Lit = new Color(0.93f, 0.95f, 0.97f), Ink = new Color(0.06f, 0.08f, 0.11f);

    class Pin { public TownPlaces.Place place; public MapMarks.Mark mark; public RectTransform rt, body; public GameObject icon, name; public bool seen; }
    class Tile { public TownPlaces.Kind kind; public Image back; public Text name, far; }

    RectTransform view, world, me, pin, ring, card, hint;
    UiLine line;
    readonly List<Pin> pins = new List<Pin>();
    readonly List<MapMarks.Mark> shown = new List<MapMarks.Mark>(); readonly List<Pin> shownPins = new List<Pin>();
    readonly List<Tile> tiles = new List<Tile>();
    List<TownPlaces.Place> places = new List<TownPlaces.Place>();
    readonly MapTouch touch = new MapTouch();
    readonly Gps ruler = new Gps();                                          // measures the ways for the list
    RoadNetwork built;
    Rect land;                                                               // as far as the map can be moved, metres
    Vector2 middle; float zoom = 0.62f;                                      // metres in the middle of the view; points per metre
    Vector2 fromMiddle, toMiddle; float fromZoom, toZoom, flies = 1f;
    TownPlaces.Kind kind = TownPlaces.Kind.None; TownPlaces.Place chosen; int number;
    int version = -1; float arranged;
    Text title, about, far; Image badge, badgeIcon; TapButton next;
    readonly List<Vector2> tmp = new List<Vector2>();

    /// The page is made once, on the empty page t of the menu.
    public static MapPage Create(RectTransform t, Action back, Action go)
    {
        float inset = Ui.Free.x * t.rect.width;
        var view = Ui.Fill(t, "View", Panel + inset);
        Ui.Pic(view, "white", new Color(0.80f, 0.79f, 0.73f), true);
        view.gameObject.AddComponent<RectMask2D>();
        var m = view.gameObject.AddComponent<MapPage>(); m.Go = go; m.Build(t, inset, back);
        return m;
    }

    void Build(RectTransform t, float inset, Action back)
    {
        view = (RectTransform)transform;
        world = Ui.Box(view, "World", Ui.Center, Vector2.zero, Vector2.zero);
        var r = Ui.Skin.radarWorld;
        var raw = Ui.Box(world, "Map", Ui.Center, r.center, r.size).gameObject.AddComponent<RawImage>(); raw.texture = Ui.Skin.radarMap; raw.raycastTarget = false;
        line = Ui.Box(world, "Route", Ui.Center, Vector2.zero, Vector2.zero).gameObject.AddComponent<UiLine>(); line.color = Ui.Route; line.raycastTarget = false;
        ring = Ui.Box(world, "Ring", Ui.Center, Vector2.zero, Vector2.one * MapMarks.Disc * 1.62f); Ui.Pic(ring, "disc", Ui.Route);
        me = Ui.Box(world, "Me", Ui.Center, Vector2.zero, new Vector2(84, 84)); Ui.Pic(me, "arrow_me", Ui.Accent);
        pin = Ui.Box(world, "Pin", Ui.Center, Vector2.zero, new Vector2(84, 84), new Vector2(0.5f, 0.1f)); Ui.Pic(pin, "pin", Ui.Route);

        // the list
        var p = Ui.Box(t, "Panel", Ui.Left, Vector2.zero, new Vector2(Panel + inset, 0), new Vector2(0, 0.5f));
        p.anchorMin = Vector2.zero; p.anchorMax = new Vector2(0, 1); p.sizeDelta = new Vector2(Panel + inset, 0); Ui.Pic(p, "white", Ground, true);
        Ui.Round(p, "back", Ui.TopLeft, new Vector2(92 + inset, -84), 104, back);
        Ui.Label(Ui.Box(p, "Title", Ui.TopLeft, new Vector2(172 + inset, -84), new Vector2(400, 90), new Vector2(0, 0.5f)), "XARITA", 68, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title, false);
        const float w = 168f, gap = 10f; int rows = ((int)TownPlaces.Kind.None + 2) / 3; float h = Mathf.Min(166f, 888f / rows - gap);      // all of them in the height of the screen
        for (int i = 0; i < (int)TownPlaces.Kind.None; i++)
        {
            var k = (TownPlaces.Kind)i; var look = TownPlaces.Of(k);
            var b = Ui.Box(p, look.name, Ui.TopLeft, new Vector2(38f + inset + w * 0.5f + (w + gap) * (i % 3), -166f - h * 0.5f - (h + gap) * (i / 3)), new Vector2(w, h));
            var tile = new Tile { kind = k, back = Ui.Pic(b, "panel", Field, true) };
            b.gameObject.AddComponent<TapButton>().Tapped = () => Pick(k);
            Badge(Ui.Box(b, "Badge", Ui.Top, new Vector2(0, -41), new Vector2(66, 66)), look, 41);
            tile.name = Ui.Label(Ui.Box(b, "Name", Ui.Bottom, new Vector2(0, 46), new Vector2(w - 8, 30)), look.name, 27, Ui.White, TextAnchor.MiddleCenter, null, false);
            tile.far = Ui.Label(Ui.Box(b, "Far", Ui.Bottom, new Vector2(0, 18), new Vector2(w - 8, 26)), "", 24, Ui.Dim, TextAnchor.MiddleCenter, Ui.Skin.text, false);
            tiles.Add(tile);
        }

        // closer, farther, back to him
        float right = -84f - (1f - Ui.Free.y) * t.rect.width;
        Key("plus", 150f, () => Fly(middle, zoom * 1.6f)); Key("minus", 26f, () => Fly(middle, zoom / 1.6f)); Key("arrow_me", -122f, () => { if (Game.Focus) Fly(Flat(Game.Focus.position), Mathf.Max(zoom, 0.9f)); });
        void Key(string icon, float y, Action tap)
        {
            var b = Ui.Box(t, icon, Ui.Right, new Vector2(right, y), new Vector2(108, 108)); Ui.Pic(b, "disc", Ground, true);
            var k = b.gameObject.AddComponent<TapButton>(); k.glow = Ui.Pic(Ui.Fill(b, "Glow"), "disc", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0f)); k.icon = Ui.Icon(b, icon, Vector2.zero, 56, Ui.White); k.Tapped = tap;
        }

        // where the way leads
        card = Ui.Box(view, "Card", Ui.Bottom, new Vector2(0, 24), new Vector2(1180, 146), new Vector2(0.5f, 0)); Ui.Pic(card, "panel", Ground, true);
        var at = Ui.Box(card, "Badge", Ui.Left, new Vector2(78, 0), new Vector2(92, 92)); badge = Ui.Pic(at, "disc", Ui.Route); badgeIcon = Ui.Icon(at, "pin", Vector2.zero, 56, Color.white);
        title = Ui.Label(Ui.Box(card, "Name", Ui.Left, new Vector2(144, 27), new Vector2(470, 50), new Vector2(0, 0.5f)), "", 42, Ui.White, TextAnchor.MiddleLeft, null, false);
        far = Ui.Label(Ui.Box(card, "Far", Ui.Left, new Vector2(144, -27), new Vector2(150, 40), new Vector2(0, 0.5f)), "", 32, Ui.Warm, TextAnchor.MiddleLeft, null, false);
        about = Ui.Label(Ui.Box(card, "About", Ui.Left, new Vector2(250, -27), new Vector2(400, 40), new Vector2(0, 0.5f)), "", 27, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text, false);
        Ui.Slant(card, "KETDIK", Ui.Right, new Vector2(-18, 0), new Vector2(226, 104), () => Go?.Invoke(), true, "play", 42);
        next = Ui.Slant(card, "KEYINGISI", Ui.Right, new Vector2(-240, 0), new Vector2(206, 92), () => { if (chosen != null) Pick(chosen.kind); }, false, null, 38);
        next.GetComponent<Image>().color = new Color(0.14f, 0.18f, 0.23f);
        var x = Ui.Box(card, "close", Ui.TopRight, new Vector2(-14, -4), new Vector2(76, 76)); Ui.Pic(x, "disc", Ground, true); Ui.Icon(x, "close", Vector2.zero, 46, Ui.White);
        x.gameObject.AddComponent<TapButton>().Tapped = Forget;
        hint = Ui.Box(view, "Hint", Ui.Bottom, new Vector2(0, 34), new Vector2(760, 68), new Vector2(0.5f, 0)); Ui.Pic(hint, "panel", Ground);
        Ui.Label(Ui.Fill(hint, "Text"), "Ro‘yxatdan tanlang yoki xaritani bosing", 32, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.text, false);

        touch.Moved = d => { flies = 1f; middle -= d / zoom; Put(); };
        touch.Zoomed = (f, p2) => { flies = 1f; Zoom(f, p2); };
        touch.Twice = p2 => { float z = Mathf.Min(Most, zoom * 1.9f); Vector2 w2 = Metres(p2); Fly(w2 + (middle - w2) * (zoom / z), z); };
        touch.OnMark = p2 => MapMarks.Hit(shown, Metres(p2), zoom) >= 0;
        touch.Tapped = Tap;
    }

    static void Badge(RectTransform on, TownPlaces.Look look, float icon) { Ui.Pic(on, "disc", look.colour); Ui.Icon(on, look.icon, Vector2.zero, icon, Color.white); }
    static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

    // ------------------------------------------------------------------ open and close
    public void Open()
    {
        touch.Clear(); flies = 1f;
        if (Game.Roads && built != Game.Roads) Collect();
        if (Game.Focus) { ruler.Measure(Game.Roads, Game.Focus.position, Game.Focus.forward, places); middle = Flat(Game.Focus.position); }
        foreach (var t in tiles) { var l = TownPlaces.Nearest(places, t.kind); t.far.text = l.Count > 0 ? TownPlaces.Far(l[0].metres) : "yo‘q"; }
        chosen = null; kind = TownPlaces.Kind.None; number = 0;
        if (Radar.Gps.Active) { foreach (var p in places) if ((p.at - Radar.Gps.Target).sqrMagnitude < 9f) chosen = p; if (chosen != null) { kind = chosen.kind; number = TownPlaces.Nearest(places, kind).IndexOf(chosen); } }
        zoom = 0.62f; if (Radar.Gps.Active) { Frame(out middle, out zoom); }
        Show();
    }

    void OnDisable() => touch.Clear();

    void Collect()
    {
        built = Game.Roads; PlaneMark.Fields(world, built);
        foreach (var p in pins) if (p.rt) Destroy(p.rt.gameObject);
        pins.Clear(); places = TownPlaces.All(built);
        land = Ui.Skin.radarWorld;
        foreach (var p in places)
        {
            pins.Add(new Pin { place = p, mark = new MapMarks.Mark { at = Flat(p.poi.pos) } });
            float r = p.kind == TownPlaces.Kind.Airport || p.kind == TownPlaces.Kind.Base ? 380f : 200f;          // their runways lie behind the gate
            land = Rect.MinMaxRect(Mathf.Min(land.xMin, p.at.x - r), Mathf.Min(land.yMin, p.at.z - r), Mathf.Max(land.xMax, p.at.x + r), Mathf.Max(land.yMax, p.at.z + r));
        }
    }

    /// The pictures of a mark, when it is seen for the first time.
    void Draw(Pin p)
    {
        var look = TownPlaces.Of(p.place.kind);
        p.rt = Ui.Box(world, look.name, Ui.Center, p.mark.at, Vector2.one * MapMarks.Disc);
        p.body = Ui.Fill(p.rt, "Body"); Ui.Pic(p.body, "disc", Color.white);
        Ui.Pic(Ui.Fill(p.body, "Colour", 4, 4, 4, 4), "disc", look.colour);
        p.icon = Ui.Icon(p.body, look.icon, Vector2.zero, 40, Color.white).gameObject;
        var n = Ui.Label(Ui.Box(p.rt, "Name", Ui.Bottom, new Vector2(0, -17), new Vector2(300, 30)), TownPlaces.Title(p.place), 26, Ink, TextAnchor.MiddleCenter, null, false);
        var o = n.gameObject.AddComponent<Outline>(); o.effectColor = new Color(1f, 1f, 1f, 0.92f); o.effectDistance = new Vector2(2f, -2f); o.useGraphicAlpha = false;
        p.name = n.gameObject; p.mark.name = n.preferredWidth + 8f;
    }

    // ------------------------------------------------------------------ choosing
    /// The nearest place of this kind, and with every further tap the next one.
    public void Pick(TownPlaces.Kind k)
    {
        if (!Free()) return;
        var l = TownPlaces.Nearest(places, k);
        if (l.Count == 0) { Toast.Say(TownPlaces.Of(k).name + ": shaharda yo‘q"); return; }
        number = k == kind && chosen != null && chosen.kind == k ? (number + 1) % l.Count : 0;
        if (l.Count > 1 && Game.Focus && (l[number].at - Game.Focus.position).magnitude < 30f) number = (number + 1) % l.Count;      // he stands in front of it
        Choose(l[number], k);
    }

    void Choose(TownPlaces.Place p, TownPlaces.Kind k) { chosen = p; kind = k; Lead(p.at); }

    /// In a street race the line belongs to the race.
    static bool Free() { if (!StreetRace.Busy) return true; Toast.Say("Avval poygani tugating"); return false; }

    void Lead(Vector3 to)
    {
        Radar.Gps.SetTarget(to, 22f);
        bool here = Game.Focus && Radar.Gps.Tick(Game.Roads, Game.Focus.position, Game.Focus.forward);
        if (here) Toast.Say("Siz shu yerdasiz");
        Sfx.Play2D("ui_ok", 0.7f);
        if (here) Fly(Flat(to), Mathf.Max(zoom, 0.9f)); else { Frame(out var m, out float z); Fly(m, z); }
        Show();
    }

    void Forget() { Radar.Gps.Clear(); chosen = null; kind = TownPlaces.Kind.None; Show(); }

    void Tap(Vector2 p)
    {
        if (!Game.Roads || !Free()) return;
        Vector2 w = Metres(p); int i = MapMarks.Hit(shown, w, zoom);
        if (i >= 0) { var x = shownPins[i].place; number = TownPlaces.Nearest(places, x.kind).IndexOf(x); Choose(x, x.kind); return; }
        int l = Game.Roads.NearestLane(new Vector3(w.x, 0f, w.y), 250f, out float s);
        if (l < 0) { Toast.Say("U yerga yo‘l yo‘q"); return; }
        Game.Roads.lanes[l].Sample(s, out var on, out _);
        chosen = null; kind = TownPlaces.Kind.None; Radar.Gps.SetTarget(on, 22f);
        if (Game.Focus) Radar.Gps.Tick(Game.Roads, Game.Focus.position, Game.Focus.forward);
        Sfx.Play2D("ui_ok", 0.7f); Show();
    }

    // ------------------------------------------------------------------ what is seen
    void Show()
    {
        bool on = Radar.Gps.Active;
        card.gameObject.SetActive(on); hint.gameObject.SetActive(!on);
        foreach (var t in tiles) { bool lit = t.kind == kind; t.back.color = lit ? Lit : Field; t.name.color = lit ? Ink : Ui.White; t.far.color = lit ? new Color(Ink.r, Ink.g, Ink.b, 0.75f) : Ui.Dim; }
        if (on)
        {
            var look = chosen != null ? TownPlaces.Of(chosen.kind) : null;
            badge.color = look != null ? look.colour : Ui.Route; badgeIcon.sprite = Ui.Skin.Get(look != null ? look.icon : "pin");
            bool more = chosen != null && TownPlaces.Nearest(places, chosen.kind).Count > 1; next.gameObject.SetActive(more);
            float room = more ? 560f : 760f;
            Ui.Fit(title, chosen != null ? TownPlaces.Title(chosen) : "Belgilangan joy", room);
            far.text = TownPlaces.Far(Mathf.Max(Radar.Gps.Remaining, Game.Focus ? Vector3.Distance(Game.Focus.position, Radar.Gps.Target) : 0f));
            float gap = far.preferredWidth + 18f; about.rectTransform.anchoredPosition = new Vector2(144f + gap, -27f); Ui.Fit(about, chosen != null ? TownPlaces.About(chosen) : Street(Radar.Gps.Target), room - gap);
        }
        shown.Clear(); shownPins.Clear();
        foreach (var p in pins)
        {
            bool his = p.place == chosen, wants = his || p.place.kind == kind || TownPlaces.Now(p.place.kind);
            if (wants && !p.rt) Draw(p);
            if (p.rt && p.rt.gameObject.activeSelf != wants) p.rt.gameObject.SetActive(wants);
            if (!wants) continue;
            p.mark.rank = his ? -1 : p.place.kind == kind ? 0 : TownPlaces.Of(p.place.kind).rank; shown.Add(p.mark); shownPins.Add(p);
        }
        pin.gameObject.SetActive(on && chosen == null); ring.gameObject.SetActive(on && chosen != null);
        if (on) pin.anchoredPosition = Flat(Radar.Gps.Target); if (chosen != null) ring.anchoredPosition = Flat(chosen.poi.pos);
        ring.SetAsLastSibling(); foreach (var p in shownPins) if (p.place == chosen) p.rt.SetAsLastSibling();
        pin.SetAsLastSibling(); me.SetAsLastSibling();
        arranged = 0f; Put();
    }

    static string Street(Vector3 at)
    {
        int l = Game.Roads ? Game.Roads.NearestLane(at, 60f, out _) : -1; string s = l >= 0 ? Game.Roads.lanes[l].street : "";
        return string.IsNullOrEmpty(s) ? "ko‘cha" : s;
    }

    /// Puts the map where it belongs: middle and zoom may have changed.
    void Put()
    {
        middle = Within(middle, view.rect.size, zoom, land, Centre);
        world.localScale = Vector3.one * zoom; world.anchoredPosition = Centre - middle * zoom;
        Vector3 inv = Vector3.one / zoom;
        if (Game.Focus) { me.anchoredPosition = Flat(Game.Focus.position); me.localRotation = Quaternion.Euler(0, 0, -Game.Focus.eulerAngles.y); }
        me.localScale = pin.localScale = ring.localScale = inv;
        if (Mathf.Abs(zoom - arranged) > 0.005f * zoom)
        {
            arranged = zoom; MapMarks.Arrange(shown, zoom);
            foreach (var p in shownPins)
            {
                bool big = p.mark.large; p.body.localScale = Vector3.one * (big ? p.place == chosen ? 1.25f : 1f : MapMarks.Dot / MapMarks.Disc);
                if (p.icon.activeSelf != big) p.icon.SetActive(big);
                if (p.name.activeSelf != (p.mark.named && p.place != chosen)) p.name.SetActive(p.mark.named && p.place != chosen);
                p.rt.localScale = inv;
            }
        }
        if (version != Radar.Gps.Version) { version = Radar.Gps.Version; tmp.Clear(); foreach (var q in Radar.Gps.path) tmp.Add(Flat(q)); line.SetPoints(tmp); }
        line.width = 13f / zoom;
    }

    /// The middle of the view so that no more than a little empty land is seen behind the last place. land = all places with their surroundings, metres.
    public static Vector2 Within(Vector2 middle, Vector2 view, float zoom, Rect land, Vector2 centre)
    {
        const float Edge = 60f, Below = 200f;                                // points that may be empty: below, where the card lies, more of them
        float x = Mathf.Max(0f, view.x * 0.5f - Edge) / zoom, up = Mathf.Max(0f, view.y * 0.5f - centre.y - Edge) / zoom, down = Mathf.Max(0f, view.y * 0.5f + centre.y - Below) / zoom;
        float Hold(float v, float least, float most) => least > most ? (least + most) * 0.5f : Mathf.Clamp(v, least, most);
        return new Vector2(Hold(middle.x, land.xMin + x, land.xMax - x), Hold(middle.y, land.yMin + down, land.yMax - up));
    }

    /// The middle of what is not covered by the card.
    static Vector2 Centre => new Vector2(0f, 46f);
    Vector2 Metres(Vector2 p) => middle + (p - Centre) / zoom;

    /// Him, the place and the whole way between them.
    void Frame(out Vector2 m, out float z)
    {
        Vector2 a = Flat(Radar.Gps.Target), b = a;
        void Add(Vector2 p) { a = Vector2.Min(a, p); b = Vector2.Max(b, p); }
        if (Game.Focus) Add(Flat(Game.Focus.position)); foreach (var q in Radar.Gps.path) Add(Flat(q));
        Vector2 room = new Vector2(Mathf.Max(600f, view.rect.width - 380f), 1080f - 330f), size = b - a;
        m = (a + b) * 0.5f; z = Mathf.Clamp(Mathf.Min(room.x / Mathf.Max(1f, size.x), room.y / Mathf.Max(1f, size.y)), Least, 1.3f);
    }

    void Zoom(float f, Vector2 at)
    {
        float z = Mathf.Clamp(zoom * f, Least, Most); Vector2 w = Metres(at);
        middle = w + (middle - w) * (zoom / z); zoom = z; Put();
    }

    void Fly(Vector2 m, float z) { fromMiddle = middle; fromZoom = zoom; toMiddle = m; toZoom = Mathf.Clamp(z, Least, Most); flies = 0f; }

    void Update()
    {
        float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);
        touch.Step(Time.unscaledTime, dt);
        if (flies >= 1f) return;
        flies = Mathf.Min(1f, flies + dt / 0.42f); float k = flies * flies * (3f - 2f * flies);
        zoom = Mathf.Exp(Mathf.Lerp(Mathf.Log(fromZoom), Mathf.Log(toZoom), k));
        // moved and made larger at once: the middle goes as fast as it looks, not as the metres do
        float w = Mathf.Abs(toZoom - fromZoom) < 1e-3f ? k : (1f / fromZoom - 1f / zoom) / (1f / fromZoom - 1f / toZoom);
        middle = Vector2.Lerp(fromMiddle, toMiddle, w); Put();
    }

    // ------------------------------------------------------------------ fingers
    Vector2 Point(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(view, e.position, null, out var p); return p - view.rect.center; }
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e) { flies = 1f; touch.Down(e.pointerId, Point(e), Time.unscaledTime); }
    public void OnDrag(PointerEventData e) => touch.Drag(e.pointerId, Point(e));
    public void OnPointerUp(PointerEventData e) => touch.Up(e.pointerId, Time.unscaledTime);
    public void OnScroll(PointerEventData e) => Zoom(e.scrollDelta.y > 0 ? 1.15f : 0.87f, Point(e));
}
