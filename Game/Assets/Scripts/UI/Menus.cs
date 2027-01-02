using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Start menu, settings, pause, full map and credits. The 3D scene stays visible behind it. The page with the cars: MenusCars.
public partial class Menus : MonoBehaviour
{
    public CarCatalog catalog;
    public Action StartPressed, ToMenuPressed;
    public Action<int> HeroPreview;              // the menu shows this hero, -1 = the car again
    public Action<float> Turned;                 // finger dragged across the car, degrees
    public bool OnCarsPage => page == Page.Cars;
    public bool OnHeroPage => page == Page.Hero;
    public bool Covers => page != Page.None;     // the driving screen is hidden behind a page

    enum Page { None, Home, Cars, Hero, Settings, Credits, Pause, Map, Guns, Pump, Shop, Hangar, Race, RaceEnd, Thieves }
    Page page = Page.None, back = Page.Home;
    readonly Dictionary<Page, GameObject> pages = new Dictionary<Page, GameObject>();
    RectTransform root;
    Image dim;

    Text homeCar, homeBrand, homeMoney;
    MapPage map;

    public bool Open => page != Page.None;

    void Awake()
    {
        Ui.EnsureEventSystem();
        var canvas = Ui.RootCanvas("MenuCanvas", 10);
        canvas.transform.SetParent(transform, false);
        dim = Ui.Pic(Ui.Fill(canvas.transform, "Dim"), "white", new Color(0.01f, 0.02f, 0.03f, 0f), true);
        dim.gameObject.AddComponent<DragArea>().Dragged = d => { if (page == Page.Home || page == Page.Cars || page == Page.Hero || page == Page.Thieves) Turned?.Invoke(d.x * 0.18f); };
        root = Ui.Fill(canvas.transform, "Pages");
        MyCars.Load(catalog); mine = MyCars.Now;
        Current = catalog ? catalog.Find(Settings.CarId) : null;
        BuildHome(); BuildCars(); BuildHero(); BuildSettings(); BuildCredits(); BuildPause(); BuildMap();
        foreach (var p in pages.Values) p.SetActive(false);
        Go(Page.None);
    }

    public void ShowHome() => Go(Page.Home);
    public void ShowPause() { Go(Page.Pause); Game.SetPaused(true); }
    public void ShowMap() { back = page == Page.Pause ? Page.Pause : Page.None; Go(Page.Map); Game.SetPaused(true); map.Open(); }
    public void PickOnMap(TownPlaces.Kind k) => map.Pick(k);
    public void Hide() { Go(Page.None); Game.SetPaused(false); }

#if UNITY_EDITOR
    void GoCars() => OpenCars(Site.Menu, false);             // UiPreview
    void GoShop() => OpenCars(Site.Menu, true);
    void GoTab() { shop = !shop; ShowCar(); }
    void GoLot() => BuyLot(Garages.All[1]);
    void GoYes() => askYes.Tapped();
    void GoSettings() => Go(Page.Settings);
    void GoHero() => Go(Page.Hero);
    void GoHome() => Go(Page.Home);
#endif

    float lastBack = -9f;

    /// Android back button / Escape.
    public void Back()
    {
        switch (page)
        {
            case Page.None:
                if (Game.Mode == PlayerMode.Menu) break;
                // A thumb that slides in from the edge of the screen is "back" for Android. While driving only the second one counts.
                if (Game.Mode == PlayerMode.Driving && Time.unscaledTime > lastBack + 2f) { lastBack = Time.unscaledTime; Toast.Say("Pauza uchun yana bir marta bosing"); break; }
                ShowPause(); break;
            case Page.Pause: Hide(); break;
            case Page.Map: if (back == Page.None) Hide(); else Go(back); break;
            case Page.Home: break;
            case Page.Cars: LeaveCars(); break;
            case Page.Guns: case Page.Shop: case Page.Race: Hide(); break;
            case Page.RaceEnd: LeaveRaceEnd(false); break;
            case Page.Pump: LeavePump(); break;
            case Page.Hangar: LeaveHangar(); break;
            case Page.Thieves: LeaveThieves(); break;
            case Page.Settings: Go(back); break;
            default: Go(Page.Home); break;
        }
    }

    void Go(Page p)
    {
        if (pages.TryGetValue(page, out var old)) old.SetActive(false);
        if (page == Page.Hero && p != Page.Hero) HeroPreview?.Invoke(-1);
        if (page == Page.Pump && p != Page.Pump) pump.Close();
        page = p;
        if (pages.TryGetValue(p, out var now)) now.SetActive(true);
        dim.color = new Color(0.01f, 0.02f, 0.03f, p == Page.Pause ? 0.60f : p == Page.Settings || p == Page.Credits ? 0.55f : p == Page.Map ? 0.92f : 0f);
        dim.raycastTarget = p != Page.None;
        if (p == Page.Home || p == Page.Cars) ShowCar();
        if (p == Page.Hero) { hero = Settings.Hero; ShowHero(); }
    }

    GameObject NewPage(Page p)
    {
        var rt = Ui.Fill(root, p.ToString());
        pages[p] = rt.gameObject;
        return rt.gameObject;
    }

    static void Scrim(Transform t)
    {
        var s = Ui.Box(t, "Scrim", Ui.Left, Vector2.zero, new Vector2(1150, 0), new Vector2(0, 0.5f));
        s.anchorMin = new Vector2(0, 0); s.anchorMax = new Vector2(0, 1); s.sizeDelta = new Vector2(1150, 0);
        Ui.Pic(s, "fade_h", new Color(0.01f, 0.025f, 0.04f, 0.93f));
    }

    static Image Logo(Transform t, Texture2D tex, Vector2 anchor, Vector2 pos, float height)
    {
        var rt = Ui.Box(t, "Logo", anchor, pos, new Vector2(height * (tex ? (float)tex.width / tex.height : 3f), height), new Vector2(anchor.x, 0.5f));
        var i = rt.gameObject.AddComponent<Image>();
        i.sprite = UiSkin.Whole(tex); i.raycastTarget = false;
        return i;
    }

    TapButton BackButton(Transform t, Action a) => Ui.Round(t, "back", Ui.TopLeft, new Vector2(92, -88), 104, a);

    static Text Title(Transform t, string s, float x = 180)
    {
        var shade = t.Find("Scrim");
        if (!shade) { Ui.TopShade(t, 300, 0.60f); t.GetChild(t.childCount - 1).SetAsFirstSibling(); }
        return Ui.Label(Ui.Box(t, "Title", Ui.TopLeft, new Vector2(x, -88), new Vector2(900, 90), new Vector2(0, 0.5f)), s, 72, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
    }

    // ------------------------------------------------------------------ home
    void BuildHome()
    {
        var t = NewPage(Page.Home).transform;
        Scrim(t);
        Logo(t, Ui.Skin.logoStacked, Ui.TopLeft, new Vector2(88, -172), 296);
        Ui.Slant(t, "BOSHLASH", Ui.TopLeft, new Vector2(96, -384), new Vector2(520, 124), () => { Go(Page.None); StartPressed?.Invoke(); }, true, "play", 66);
        var entries = new (string text, string icon, Action act)[]
        {
            ("GARAJ", "garage", () => OpenCars(Site.Menu, false)), ("QAHRAMON", "walk", () => Go(Page.Hero)),
            ("SOZLAMALAR", "settings", () => { back = Page.Home; Go(Page.Settings); }),
            ("MUALLIFLAR", "info", () => Go(Page.Credits)), ("CHIQISH", "exit_game", Application.Quit)
        };
        for (int i = 0; i < entries.Length; i++) Ui.Slant(t, entries[i].text, Ui.TopLeft, new Vector2(96, -514 - i * 104), new Vector2(470, 92), entries[i].act, false, entries[i].icon);
        homeMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(500, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        homeBrand = Ui.Label(Ui.Box(t, "Brand", Ui.BottomRight, new Vector2(-84, 142), new Vector2(500, 40), new Vector2(1, 0.5f)), "", 32, Ui.Accent, TextAnchor.MiddleRight, Ui.Skin.title);
        homeCar = Ui.Label(Ui.Box(t, "Car", Ui.BottomRight, new Vector2(-80, 80), new Vector2(700, 90), new Vector2(1, 0.5f)), "", 70, Color.white, TextAnchor.MiddleRight, Ui.Skin.title);
        Ui.Label(Ui.Box(t, "Version", Ui.BottomLeft, new Vector2(100, 30), new Vector2(400, 30), new Vector2(0, 0.5f)), "v" + Application.version, 24, Ui.Dim, TextAnchor.MiddleLeft);
    }

    // ------------------------------------------------------------------ hero
    int hero;
    Text heroName;

    void BuildHero()
    {
        var t = NewPage(Page.Hero).transform;
        BackButton(t, () => Go(Page.Home));
        Title(t, "QAHRAMON");
        Ui.Round(t, "back", Ui.Left, new Vector2(96, 30), 132, () => { hero = (hero + PlayerOnFoot.HeroNames.Length - 1) % PlayerOnFoot.HeroNames.Length; ShowHero(); });
        Ui.Round(t, "next", Ui.Right, new Vector2(-96, 30), 132, () => { hero = (hero + 1) % PlayerOnFoot.HeroNames.Length; ShowHero(); });
        heroName = Ui.Label(Ui.Box(t, "Name", Ui.BottomLeft, new Vector2(110, 130), new Vector2(900, 120), new Vector2(0, 0.5f)), "", 116, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        Ui.Slant(t, "TANLASH", Ui.BottomRight, new Vector2(-90, 130), new Vector2(430, 124), () => { Settings.Hero = hero; Go(Page.Home); }, true, "check", 62);
    }

    void ShowHero()
    {
        heroName.text = PlayerOnFoot.HeroNames[hero];
        HeroPreview?.Invoke(hero);
    }

    // ------------------------------------------------------------------ settings
    void BuildSettings()
    {
        var t = NewPage(Page.Settings).transform;
        BackButton(t, () => Go(back));
        Title(t, "SOZLAMALAR");
        var p = Ui.Panel(t, "Panel", Ui.Center, new Vector2(0, -50), new Vector2(1420, 800), Ui.GlassDark);
        float y = 332;
        Choice(p, ref y, "Grafika", new[] { "Avto", "Past", "O‘rta", "Yuqori" },
            () => Quality.IsAutomatic ? 0 : (int)Quality.Tier + 1, i => Quality.Choose(i == 0 ? (QualityTier?)null : (QualityTier)(i - 1)));
        Choice(p, ref y, "Boshqaruv", new[] { "Tugmalar", "Rul", "Qiyalik" }, () => (int)Settings.Steer, i => Settings.Steer = (SteerMode)i);
        Choice(p, ref y, "Kamera", new[] { "O‘zi qaytadi", "Erkin" }, () => Settings.FreeCamera ? 1 : 0, i => Settings.FreeCamera = i == 1);
        Range(p, ref y, "Rul sezgirligi", 0.6f, 1.6f, () => Settings.SteerSensitivity, v => Settings.SteerSensitivity = v);
        Range(p, ref y, "Ovoz", 0f, 1f, () => AudioDirector.Master, v => AudioDirector.Master = v);
        Range(p, ref y, "Musiqa", 0f, 1f, () => AudioDirector.Music, v => AudioDirector.Music = v);
        Choice(p, ref y, "FPS ko‘rsatish", new[] { "Yo‘q", "Ha" }, () => Settings.ShowFps ? 1 : 0, i => Settings.ShowFps = i == 1);
        if (Cheats.Open) CodeRow(p, ref y);
    }

    /// Text field for the codes of the test versions.
    static void CodeRow(Transform p, ref float y)
    {
        RowLabel(p, y, "Maxfiy kod");
        var rt = Ui.Box(p, "Code", Ui.Left, new Vector2(490, y), new Vector2(574, 78), new Vector2(0, 0.5f));
        Ui.Pic(rt, "chip", new Color(1, 1, 1, 0.14f), true);
        var hint = Ui.Label(Ui.Fill(rt, "Hint", 34, 0, 20, 0), "kodni yozing", 36, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text, false);
        var text = Ui.Label(Ui.Fill(rt, "Text", 34, 0, 20, 0), "", 40, Color.white, TextAnchor.MiddleLeft, null, false);
        text.supportRichText = false; text.horizontalOverflow = HorizontalWrapMode.Wrap;
        var f = rt.gameObject.AddComponent<InputField>();
        f.transition = Selectable.Transition.None; f.navigation = new Navigation { mode = Navigation.Mode.None };
        f.textComponent = text; f.placeholder = hint; f.characterLimit = 20; f.lineType = InputField.LineType.SingleLine;
        f.customCaretColor = true; f.caretColor = Ui.Warm; f.caretWidth = 3; f.selectionColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.5f);
        void Enter() { if (f.text.Trim() == "") return; string code = f.text; f.text = ""; Cheats.Enter(code); }
        f.onSubmit.AddListener(_ => Enter());                          // "done" on the keyboard of the phone
        var ok = Chip(p, "KIRITISH", Ui.Left, new Vector2(1078, y), new Vector2(280, 78));
        ok.Tapped = Enter;
        y -= 95;
    }

    static void RowLabel(Transform p, float y, string s) =>
        Ui.Label(Ui.Box(p, s, Ui.Left, new Vector2(70, y), new Vector2(420, 60), new Vector2(0, 0.5f)), s, 42, Ui.White, TextAnchor.MiddleLeft);

    static void Choice(Transform p, ref float y, string name, string[] options, Func<int> get, Action<int> set)
    {
        RowLabel(p, y, name);
        var all = new TapButton[options.Length];
        float w = 880f / options.Length;
        void Mark() { int s = get(); for (int i = 0; i < all.Length; i++) all[i].on = i == s; }
        for (int i = 0; i < options.Length; i++)
        {
            int k = i;
            var rt = Ui.Box(p, options[i], Ui.Left, new Vector2(490 + w * i, y), new Vector2(w - 12, 78), new Vector2(0, 0.5f));
            Ui.Pic(rt, "chip", new Color(1, 1, 1, 0.09f), true);
            var b = all[i] = rt.gameObject.AddComponent<TapButton>();
            b.glow = Ui.Pic(Ui.Fill(rt, "Glow"), "chip", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0));
            b.label = Ui.Label(Ui.Fill(rt, "Text"), options[i], 36, Color.white);
            b.Tapped = () => { set(k); Mark(); };
        }
        Mark();
        y -= 95;
    }

    static void Range(Transform p, ref float y, string name, float min, float max, Func<float> get, Action<float> set)
    {
        RowLabel(p, y, name);
        var rt = Ui.Box(p, "Slider", Ui.Left, new Vector2(490, y), new Vector2(868, 80), new Vector2(0, 0.5f));
        Ui.Pic(rt, "white", Color.clear, true);
        var track = Ui.Fill(rt, "Track", 24, 34, 24, 34); Ui.Pic(track, "chip", new Color(1, 1, 1, 0.16f));
        var fillArea = Ui.Fill(rt, "FillArea", 24, 34, 24, 34);
        var fill = Ui.Fill(fillArea, "Fill"); Ui.Pic(fill, "chip", Ui.Accent);
        var area = Ui.Fill(rt, "HandleArea", 36, 0, 36, 0);
        var knob = Ui.Box(area, "Knob", Ui.Center, Vector2.zero, new Vector2(68, 0)); Ui.Pic(knob, "knob", Color.white, true).preserveAspect = true;
        var s = rt.gameObject.AddComponent<Slider>();
        s.transition = Selectable.Transition.None; s.navigation = new Navigation { mode = Navigation.Mode.None };
        s.fillRect = fill; s.handleRect = knob; s.minValue = min; s.maxValue = max; s.value = get();
        s.onValueChanged.AddListener(v => set(v));
        y -= 95;
    }

    // ------------------------------------------------------------------ credits
    void BuildCredits()
    {
        var t = NewPage(Page.Credits).transform;
        BackButton(t, () => Go(Page.Home));
        Title(t, "MUALLIFLAR");
        var p = Ui.Panel(t, "Panel", Ui.Center, new Vector2(0, -50), new Vector2(1500, 820), Ui.GlassDark);
        var view = Ui.Fill(p, "View", 60, 40, 60, 40);
        view.gameObject.AddComponent<RectMask2D>();
        Ui.Pic(view, "white", Color.clear, true);
        var body = Ui.Box(view, "Body", Ui.Top, Vector2.zero, new Vector2(1380, 0), new Vector2(0.5f, 1));
        var txt = Ui.Label(body, Ui.Skin.credits, 30, Ui.White, TextAnchor.UpperLeft, Ui.Skin.text, false);
        txt.horizontalOverflow = HorizontalWrapMode.Wrap; txt.lineSpacing = 1.12f;
        body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        var sc = view.gameObject.AddComponent<ScrollRect>();
        sc.content = body; sc.horizontal = false; sc.viewport = view; sc.scrollSensitivity = 40;
    }

    // ------------------------------------------------------------------ pause and map
    void BuildPause()
    {
        var t = NewPage(Page.Pause).transform;
        Scrim(t);
        Title(t, "PAUZA", 110).fontSize = 110;
        Ui.Slant(t, "DAVOM ETISH", Ui.TopLeft, new Vector2(96, -300), new Vector2(560, 124), Hide, true, "play", 60);
        Ui.Slant(t, "XARITA", Ui.TopLeft, new Vector2(96, -446), new Vector2(500, 104), ShowMap, false, "map");
        Ui.Slant(t, "SOZLAMALAR", Ui.TopLeft, new Vector2(96, -566), new Vector2(500, 104), () => { back = Page.Pause; Go(Page.Settings); }, false, "settings");
        Ui.Slant(t, "BOSH MENYU", Ui.TopLeft, new Vector2(96, -686), new Vector2(500, 104), () => { Hide(); ToMenuPressed?.Invoke(); Go(Page.Home); }, false, "car");
    }

    void BuildMap() => map = MapPage.Create((RectTransform)NewPage(Page.Map).transform, Back, Hide);
}

/// Reports finger movement in reference pixels.
public class DragArea : MonoBehaviour, IDragHandler
{
    public Action<Vector2> Dragged;
    public void OnDrag(PointerEventData e) => Dragged?.Invoke(e.delta * (1080f / Mathf.Max(1, Screen.height)));
}
