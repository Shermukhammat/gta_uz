using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Start menu, car choice, settings, pause, full map and credits. The 3D scene stays visible behind it.
public partial class Menus : MonoBehaviour
{
    public CarCatalog catalog;
    public Action StartPressed, ToMenuPressed;
    public Action<CarSpec, int> CarPreview;      // the menu shows this car in this colour
    public Action<int> HeroPreview;              // the menu shows this hero, -1 = the car again
    public Action<float> Turned;                 // finger dragged across the car, degrees
    public bool OnCarsPage => page == Page.Cars;
    public bool OnHeroPage => page == Page.Hero;
    public bool Covers => page != Page.None;     // the driving screen is hidden behind a page
    public CarSpec Current { get; private set; }

    enum Page { None, Home, Cars, Hero, Settings, Credits, Pause, Map, Guns }
    Page page = Page.None, back = Page.Home;
    readonly Dictionary<Page, GameObject> pages = new Dictionary<Page, GameObject>();
    RectTransform root;
    Image dim;

    Text carName, carBrand, carBlurb, carBags, homeCar, homeBrand, homeMoney;
    readonly RectTransform[] stat = new RectTransform[4];
    RectTransform paintRow;
    TapButton pick;
    MapPage map;

    public bool Open => page != Page.None;

    void Awake()
    {
        Ui.EnsureEventSystem();
        var canvas = Ui.RootCanvas("MenuCanvas", 10);
        canvas.transform.SetParent(transform, false);
        dim = Ui.Pic(Ui.Fill(canvas.transform, "Dim"), "white", new Color(0.01f, 0.02f, 0.03f, 0f), true);
        dim.gameObject.AddComponent<DragArea>().Dragged = d => { if (page == Page.Home || page == Page.Cars || page == Page.Hero) Turned?.Invoke(d.x * 0.18f); };
        root = Ui.Fill(canvas.transform, "Pages");
        Current = catalog ? catalog.Find(Settings.CarId) : null;
        BuildHome(); BuildCars(); BuildHero(); BuildSettings(); BuildCredits(); BuildPause(); BuildMap();
        foreach (var p in pages.Values) p.SetActive(false);
        Go(Page.None);
    }

    public void ShowHome() => Go(Page.Home);
    public void ShowPause() { Go(Page.Pause); Game.SetPaused(true); }
    public void ShowMap() { back = page == Page.Pause ? Page.Pause : Page.None; Go(Page.Map); Game.SetPaused(true); map.Open(); }
    public void Hide() { Go(Page.None); Game.SetPaused(false); }

#if UNITY_EDITOR
    void GoCars() => Go(Page.Cars);             // UiPreview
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
            case Page.Guns: Hide(); break;
            case Page.Settings: Go(back); break;
            default: Go(Page.Home); break;
        }
    }

    void Go(Page p)
    {
        if (pages.TryGetValue(page, out var old)) old.SetActive(false);
        if (page == Page.Hero && p != Page.Hero) HeroPreview?.Invoke(-1);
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
            ("MASHINALAR", "car", () => Go(Page.Cars)), ("QAHRAMON", "walk", () => Go(Page.Hero)),
            ("SOZLAMALAR", "settings", () => { back = Page.Home; Go(Page.Settings); }),
            ("MUALLIFLAR", "info", () => Go(Page.Credits)), ("CHIQISH", "exit_game", Application.Quit)
        };
        for (int i = 0; i < entries.Length; i++) Ui.Slant(t, entries[i].text, Ui.TopLeft, new Vector2(96, -514 - i * 104), new Vector2(470, 92), entries[i].act, false, entries[i].icon);
        homeMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(500, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        homeBrand = Ui.Label(Ui.Box(t, "Brand", Ui.BottomRight, new Vector2(-84, 142), new Vector2(500, 40), new Vector2(1, 0.5f)), "", 32, Ui.Accent, TextAnchor.MiddleRight, Ui.Skin.title);
        homeCar = Ui.Label(Ui.Box(t, "Car", Ui.BottomRight, new Vector2(-80, 80), new Vector2(700, 90), new Vector2(1, 0.5f)), "", 70, Color.white, TextAnchor.MiddleRight, Ui.Skin.title);
        Ui.Label(Ui.Box(t, "Version", Ui.BottomLeft, new Vector2(100, 30), new Vector2(400, 30), new Vector2(0, 0.5f)), "v" + Application.version, 24, Ui.Dim, TextAnchor.MiddleLeft);
    }

    // ------------------------------------------------------------------ cars
    void BuildCars()
    {
        var t = NewPage(Page.Cars).transform;
        var bottom = Ui.Box(t, "Shade", Ui.Bottom, Vector2.zero, new Vector2(0, 520), new Vector2(0.5f, 0));
        bottom.anchorMin = new Vector2(0, 0); bottom.anchorMax = new Vector2(1, 0); bottom.sizeDelta = new Vector2(0, 520);
        var up = Ui.Pic(bottom, "fade_v", new Color(0.01f, 0.025f, 0.04f, 0.88f)); up.rectTransform.localScale = new Vector3(1, -1, 1); up.rectTransform.pivot = new Vector2(0.5f, 1);
        BackButton(t, LeaveCars);
        carsTitle = Title(t, "MASHINALAR");
        Ui.Round(t, "back", Ui.Left, new Vector2(96, 30), 132, () => StepCar(-1));
        Ui.Round(t, "next", Ui.Right, new Vector2(-96, 30), 132, () => StepCar(1));
        carName = Ui.Label(Ui.Box(t, "Name", Ui.BottomLeft, new Vector2(110, 268), new Vector2(900, 100), new Vector2(0, 0.5f)), "", 96, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        carBrand = Ui.Label(Ui.Box(t, "Brand", Ui.BottomLeft, new Vector2(114, 340), new Vector2(600, 40), new Vector2(0, 0.5f)), "", 38, Ui.Accent, TextAnchor.MiddleLeft, Ui.Skin.title);
        carBlurb = Ui.Label(Ui.Box(t, "Blurb", Ui.BottomLeft, new Vector2(114, 196), new Vector2(760, 40), new Vector2(0, 0.5f)), "", 32, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
        paintRow = Ui.Box(t, "Paints", Ui.BottomLeft, new Vector2(110, 96), new Vector2(760, 90), new Vector2(0, 0.5f));
        string[] names = { "Tezlik", "Tezlanish", "Boshqaruv", "Tormoz" };
        for (int i = 0; i < 4; i++)
        {
            float y = 262 - i * 52;
            Ui.Label(Ui.Box(t, names[i], Ui.Bottom, new Vector2(120, y), new Vector2(180, 40), new Vector2(1, 0.5f)), names[i], 32, Ui.Dim, TextAnchor.MiddleRight, Ui.Skin.text);
            var bar = Ui.Box(t, "Bar", Ui.Bottom, new Vector2(140, y - 1), new Vector2(330, 14), new Vector2(0, 0.5f));
            Ui.Pic(bar, "white", new Color(1, 1, 1, 0.15f));
            stat[i] = Ui.Box(bar, "Fill", Ui.Left, Vector2.zero, new Vector2(330, 14), new Vector2(0, 0.5f));
            Ui.Pic(stat[i], "white", Ui.Accent);
        }
        Ui.Label(Ui.Box(t, "Airbag", Ui.Bottom, new Vector2(120, 54), new Vector2(180, 40), new Vector2(1, 0.5f)), "Airbag", 32, Ui.Dim, TextAnchor.MiddleRight, Ui.Skin.text);
        carBags = Ui.Label(Ui.Box(t, "Airbags", Ui.Bottom, new Vector2(140, 54), new Vector2(330, 40), new Vector2(0, 0.5f)), "", 32, Color.white, TextAnchor.MiddleLeft, Ui.Skin.text);
        pick = Ui.Slant(t, "TANLASH", Ui.BottomRight, new Vector2(-90, 130), new Vector2(430, 124), PickCar, true, "check", 62);
        BuildPrice(t);
    }

    static TapButton Chip(Transform p, string text, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = Ui.Box(p, text, anchor, pos, size, new Vector2(anchor.x, 0.5f));
        Ui.Pic(rt, "chip", new Color(0.05f, 0.08f, 0.11f, 0.80f), true);
        var b = rt.gameObject.AddComponent<TapButton>();
        b.glow = Ui.Pic(Ui.Fill(rt, "Glow"), "chip", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0));
        b.label = Ui.Label(Ui.Fill(rt, "Text"), text, 36, Color.white);
        return b;
    }

    void StepCar(int d)
    {
        if (!catalog || !Current) return;
        Current = catalog.Step(Current, d);
        ShowCar();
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

    // ------------------------------------------------------------------ cars, continued
    /// Bars compare the cars of the game with each other, from the real numbers in the specs.
    static float[] Stats(CarSpec s)
    {
        float peak = 0f;
        for (float r = s.idleRpm; r <= s.redlineRpm; r += 200f) peak = Mathf.Max(peak, s.torque.Evaluate(r) * r / 9549f);      // kW
        float top = Mathf.Pow(peak * 1000f * s.efficiency / (0.5f * 1.2f * s.dragCd * s.frontalArea), 1f / 3f) * 3.6f;
        float perTon = peak / (s.mass / 1000f);
        return new[]
        {
            Mathf.InverseLerp(80f, 200f, top), Mathf.InverseLerp(15f, 95f, perTon),
            Mathf.InverseLerp(0.70f, 1.0f, s.grip - (s.cogHeight - 0.5f) * 0.5f), Mathf.InverseLerp(6f, 10.5f, s.brakeForce / s.mass)
        };
    }

    void ShowCar()
    {
        if (!Current) return;
        homeCar.text = carName.text = Current.displayName;
        homeBrand.text = carBrand.text = Current.brand;
        homeMoney.text = Wallet.Money > 0 ? TaxiJob.Som(Wallet.Money) : "";
        carBlurb.text = Current.blurb;
        carBags.text = Current.airbags > 0 ? Current.airbags + " ta" : "yo‘q";
        var v = Stats(Current);
        for (int i = 0; i < 4; i++) stat[i].localScale = new Vector3(Mathf.Clamp(v[i], 0.06f, 1f), 1, 1);
        foreach (Transform c in paintRow) Destroy(c.gameObject);
        int paint = Mathf.Clamp(Settings.PaintOf(Current.id), 0, Mathf.Max(0, Current.paints.Length - 1));
        for (int i = 0; i < Current.paints.Length; i++)
        {
            int k = i;
            var b = Ui.Box(paintRow, "Paint", Ui.Left, new Vector2(42 + i * 92, 0), new Vector2(76, 76));
            Ui.Pic(b, "disc", Color.white, true);
            var dot = Current.paints[i]; dot.a = 1f;
            Ui.Pic(Ui.Fill(b, "Colour", 5, 5, 5, 5), "disc", dot.gamma.maxColorComponent < 0.02f ? new Color(0.05f, 0.05f, 0.05f) : dot);
            if (i == paint) Ui.Pic(Ui.Fill(b, "Chosen", -10, -10, -10, -10), "ring", Ui.Warm);
            var tap = b.gameObject.AddComponent<TapButton>();
            tap.Tapped = () => { Settings.SetPaint(Current.id, k); ShowCar(); };
        }
        MarkPrice();
        CarPreview?.Invoke(Current, paint);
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
        Choice(p, ref y, "Kamera", new[] { "Erkin", "O‘zi qaytadi" }, () => Settings.FreeCamera ? 0 : 1, i => Settings.FreeCamera = i == 0);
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

    void BuildMap()
    {
        var t = NewPage(Page.Map);
        map = t.AddComponent<MapPage>();
        map.Build((RectTransform)t.transform);
        BackButton(t.transform, Back);
        Title(t.transform, "XARITA");
        Ui.Slant(t.transform, "YO‘LNI O‘CHIRISH", Ui.TopRight, new Vector2(-70, -88), new Vector2(430, 90), () => { Radar.Gps.Clear(); map.Redraw(); }, false, "close");
        Ui.Label(Ui.Box(t.transform, "Hint", Ui.Bottom, new Vector2(0, 40), new Vector2(1000, 40)), "Boradigan joyni bosing", 32, Ui.Dim, TextAnchor.MiddleCenter, Ui.Skin.text);
    }
}

/// Reports finger movement in reference pixels.
public class DragArea : MonoBehaviour, IDragHandler
{
    public Action<Vector2> Dragged;
    public void OnDrag(PointerEventData e) => Dragged?.Invoke(e.delta * (1080f / Mathf.Max(1, Screen.height)));
}

/// Full city map: drag to move, pinch or wheel to zoom, tap to set the GPS target.
public class MapPage : MonoBehaviour, IDragHandler, IPointerClickHandler, IScrollHandler, IPointerDownHandler, IPointerUpHandler
{
    RectTransform view, world, me, pin;
    UiLine line;
    float zoom = 0.55f;
    readonly List<RectTransform> marks = new List<RectTransform>();
    readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
    float pinch = -1f;
    bool moved;
    RoadNetwork built;
    readonly List<Vector2> tmp = new List<Vector2>();

    public void Build(RectTransform page)
    {
        view = Ui.Fill(page, "View");
        Ui.Pic(view, "white", Color.clear, true);
        view.gameObject.AddComponent<RectMask2D>();
        world = Ui.Box(view, "World", Ui.Center, Vector2.zero, Vector2.zero);
        var r = Ui.Skin.radarWorld;
        var m = Ui.Box(world, "Map", Ui.Center, r.center, r.size);
        var raw = m.gameObject.AddComponent<RawImage>(); raw.texture = Ui.Skin.radarMap; raw.raycastTarget = false;
        line = Ui.Box(world, "Route", Ui.Center, Vector2.zero, Vector2.zero).gameObject.AddComponent<UiLine>();
        line.color = Ui.Route; line.raycastTarget = false;
        me = Ui.Box(world, "Me", Ui.Center, Vector2.zero, new Vector2(64, 64)); Ui.Pic(me, "arrow_me", Ui.Accent);
        pin = Ui.Box(world, "Pin", Ui.Center, Vector2.zero, new Vector2(64, 64), new Vector2(0.5f, 0.1f)); Ui.Pic(pin, "pin", Ui.Route);
    }

    public void Open()
    {
        if (Game.Roads && built != Game.Roads)
        {
            built = Game.Roads; PlaneMark.Fields(world, built);
            foreach (var m in marks) Destroy(m.gameObject);
            marks.Clear();
            foreach (var p in built.pois)
            {
                var rt = Ui.Box(world, p.name, Ui.Center, new Vector2(p.pos.x, p.pos.z), new Vector2(46, 46));
                Ui.Pic(rt, "disc", new Color(0.03f, 0.06f, 0.08f, 0.92f));
                if (!PlaneMark.On(rt, p.type, 34)) Ui.Icon(rt, Radar.IconFor(p.type), Vector2.zero, 32, Radar.ColorFor(p.type));
                if (p.type != PoiType.BusStop && p.type != PoiType.Shop)
                    Ui.Label(Ui.Box(rt, "Name", Ui.Bottom, new Vector2(0, -18), new Vector2(300, 30)), p.name, 25, Color.white, TextAnchor.MiddleCenter);
                marks.Add(rt);
            }
            me.SetAsLastSibling(); pin.SetAsLastSibling();
        }
        if (Game.Focus) world.anchoredPosition = -new Vector2(Game.Focus.position.x, Game.Focus.position.z) * zoom;
        Redraw();
    }

    public void Redraw()
    {
        world.localScale = Vector3.one * zoom;
        Vector3 inv = Vector3.one / zoom;
        foreach (var m in marks) m.localScale = inv * Mathf.Clamp(zoom / 0.55f, 0.75f, 1.15f);
        me.localScale = pin.localScale = inv;
        if (Game.Focus)
        {
            me.anchoredPosition = new Vector2(Game.Focus.position.x, Game.Focus.position.z);
            me.localRotation = Quaternion.Euler(0, 0, -Game.Focus.eulerAngles.y);
        }
        pin.gameObject.SetActive(Radar.Gps.Active);
        pin.anchoredPosition = new Vector2(Radar.Gps.Target.x, Radar.Gps.Target.z);
        tmp.Clear();
        foreach (var q in Radar.Gps.path) tmp.Add(new Vector2(q.x, q.z));
        line.width = 11f / zoom;
        line.SetPoints(tmp);
    }

    void Clamp()
    {
        var r = Ui.Skin.radarWorld;
        Vector2 half = r.size * 0.5f * zoom, c = r.center * zoom, p = world.anchoredPosition + c;
        p.x = Mathf.Clamp(p.x, -half.x, half.x); p.y = Mathf.Clamp(p.y, -half.y, half.y);
        world.anchoredPosition = p - c;
    }

    void Zoom(float f, Vector2 at)
    {
        float z = Mathf.Clamp(zoom * f, 0.36f, 2.2f); f = z / zoom; zoom = z;
        world.anchoredPosition = at + (world.anchoredPosition - at) * f;
        Clamp(); Redraw();
    }

    Vector2 Local(Vector2 screen) { RectTransformUtility.ScreenPointToLocalPointInRectangle(view, screen, null, out var p); return p; }

    public void OnPointerDown(PointerEventData e) { fingers[e.pointerId] = e.position; pinch = -1f; if (fingers.Count == 1) moved = false; }
    public void OnPointerUp(PointerEventData e) { fingers.Remove(e.pointerId); pinch = -1f; }

    public void OnDrag(PointerEventData e)
    {
        fingers[e.pointerId] = e.position;
        moved = true;
        if (fingers.Count >= 2)
        {
            var it = fingers.Values.GetEnumerator();
            it.MoveNext(); Vector2 a = it.Current; it.MoveNext(); Vector2 b = it.Current;
            float d = Vector2.Distance(a, b);
            if (pinch > 1f) Zoom(d / pinch, Local((a + b) * 0.5f));
            pinch = d;
        }
        else { world.anchoredPosition += e.delta / view.lossyScale.x; Clamp(); }
    }

    public void OnScroll(PointerEventData e) => Zoom(e.scrollDelta.y > 0 ? 1.15f : 0.87f, Local(e.position));

    public void OnPointerClick(PointerEventData e)
    {
        if (moved || !Game.Roads) return;
        Vector2 w = (Local(e.position) - world.anchoredPosition) / zoom;
        var target = new Vector3(w.x, 0, w.y);
        foreach (var p in Game.Roads.pois) if ((new Vector2(p.pos.x, p.pos.z) - w).magnitude < 38f / zoom * 0.7f) target = p.pos;
        int l = Game.Roads.NearestLane(target, 250f, out float s);
        if (l < 0) return;
        Game.Roads.lanes[l].Sample(s, out var on, out _);
        Radar.Gps.SetTarget(on);
        if (Game.Focus) Radar.Gps.Tick(Game.Roads, Game.Focus.position, Game.Focus.forward);
        Sfx.Play2D("ui_ok", 0.7f);
        Redraw();
    }
}
