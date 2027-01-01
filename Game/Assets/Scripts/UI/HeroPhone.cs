using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The hero's phone: his own music, the bank, the tow truck, his cars, a taxi and the map. The game goes on behind it; while he drives it lies beside
/// the pedals, so that he can still steer and brake. Its home page shows the sky of this hour over the city. The pages with what they do: HeroPhoneMusic
/// and HeroPhoneApps. What can be ordered and for how much: PhoneOrders.
public partial class HeroPhone : MonoBehaviour
{
    public const float Width = 480f, Height = 980f;
    const float Bezel = 13f, Bar = 84f, Slide = 0.26f, PedalsEnd = 640f;

    public Action MapPressed, TaxiPressed;                       // the map page; the work as a taxi driver begins or ends
    public Func<bool> TaxiOn;
    public Action<string, string, Action> Curtain;               // icon, words, what happens behind the dark screen
    public Action<Vector3, float> PutHero;                       // he stands there on his feet
    public Func<Vector3> HomeAt;

    enum App { Home, Music, Bank, Tow, Cars, Taxi, Races }

    static readonly Color Night = Hex(0x170A33), Ink = Hex(0x2A1150), Violet = Hex(0x7A35BD), Pink = Hex(0xF03A78), Orange = Hex(0xFF7D2E), Sun = Hex(0xFFC93C), Cream = Hex(0xFFF4DC), Aqua = Hex(0x19D3C5);
    static Color Hex(int v) => new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f);
    static Color Fade(Color c, float a) { c.a = a; return c; }

    readonly Dictionary<App, RectTransform> pages = new Dictionary<App, RectTransform>();
    Canvas canvas; GraphicRaycaster touch;
    RectTransform body, screen;
    CanvasGroup pageGroup;
    Text barTime, barPower;
    RectTransform barFill;
    string shownTime; float nextPower, nextLook;
    App app = App.Home;
    float slide; bool open;

    public bool Open => open;
    public event Action Changed;

    public static HeroPhone Create(Transform parent)
    {
        var c = Ui.RootCanvas("PhoneCanvas", 12); c.transform.SetParent(parent, false);
        var p = c.gameObject.AddComponent<HeroPhone>();
        p.canvas = c; p.touch = c.GetComponent<GraphicRaycaster>();
        c.enabled = p.touch.enabled = false;
        return p;
    }

    void Awake()
    {
        PhoneOrders.Arrived = Arrived;
        Songs.Changed += MusicChanged; Wallet.Changed += Redraw; Wanted.Changed += Redraw; MyCars.Changed += Redraw; Game.ModeChanged += OnMode;
    }

    void OnDestroy()
    {
        PhoneOrders.Arrived = null;
        Songs.Changed -= MusicChanged; Wallet.Changed -= Redraw; Wanted.Changed -= Redraw; MyCars.Changed -= Redraw; Game.ModeChanged -= OnMode;
    }

    // ------------------------------------------------------------------ out of the pocket and back
    public void Toggle() { if (open) Close(); else Show(App.Home); }
    public void ShowMusic() => Show(App.Music);
    /// One page by its name, for films and pictures.
    public void Page(string name) { if (Enum.TryParse<App>(name, true, out var a)) Show(a); }

    void Show(App a)
    {
        if (Game.Mode != PlayerMode.Driving && Game.Mode != PlayerMode.OnFoot) return;
        if (!body) Build();
        bool fresh = !open;
        open = true; canvas.enabled = touch.enabled = true; body.gameObject.SetActive(true);
        if (fresh) { GameInput.Touch.aim = false; Sfx.Play2D("ui_ok", 0.5f); }
        Place(); Go(a); Changed?.Invoke();
    }

    public void Close(bool atOnce = false)
    {
        if (atOnce) { slide = 0f; if (body) Rest(); }
        if (!open) return;
        open = false; Changed?.Invoke();
        if (!atOnce) Sfx.Play2D("ui_back", 0.5f);
    }

    void Rest() { canvas.enabled = touch.enabled = false; body.gameObject.SetActive(false); }

    /// The back key of the real phone: one page back, then into the pocket.
    public void Back() { if (app == App.Home) Close(); else Go(App.Home); }

    void OnMode(PlayerMode m) { if (m != PlayerMode.Driving && m != PlayerMode.OnFoot) Close(true); else if (open) { Place(); Redraw(); } }

    static float Size(float wide) => wide < 2150f ? 0.84f : 1f;
    /// Where the phone begins while he drives, in the part of the screen without the camera hole: the speed stands beside it (SpeedPlace.cs).
    public static float Left(float wide) => wide - PedalsEnd - (Width + 2f * Bezel) * Size(wide);

    void Place()
    {
        float all = ((RectTransform)canvas.transform).rect.width; var free = Ui.Free; bool drives = Game.Mode == PlayerMode.Driving;
        float k = drives ? Size(all * (free.y - free.x)) : 1f, hole = all * (1f - free.y), half = (Width * 0.5f + Bezel) * k, out_ = 1f - slide * (2f - slide);
        body.localScale = Vector3.one * k;
        body.anchoredPosition = new Vector2(-half - hole - (drives ? PedalsEnd : 36f), -out_ * (Height + 90f));
    }

    void Update()
    {
        PhoneOrders.Tick(Time.deltaTime);
        if (!open && slide <= 0f) return;
        float dt = Time.unscaledDeltaTime;
        if (open && slide < 1f || !open)
        {
            slide = Mathf.Clamp01(slide + (open ? dt : -dt) / Slide); Place();
            if (!open && slide <= 0f) { Rest(); return; }
        }
        if (pageGroup.alpha < 1f) pageGroup.alpha = Mathf.MoveTowards(pageGroup.alpha, 1f, dt * 7f);
        string now = DayClock.Text;
        if (!ReferenceEquals(now, shownTime)) { shownTime = now; barTime.text = now; if (app == App.Home) Look(); }
        if (Time.unscaledTime >= nextPower) { nextPower = Time.unscaledTime + 20f; Power(); }
        if (app == App.Music) TickMusic();
        if (Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + 0.5f; if (app == App.Tow || app == App.Bank || app == App.Cars) Redraw(); }       // he stops, hides, the car comes
    }

    // ------------------------------------------------------------------ the thing itself
    void Build()
    {
        body = Ui.Box(canvas.transform, "Phone", Ui.Right, Vector2.zero, new Vector2(Width + 2 * Bezel, Height + 2 * Bezel));
        Ui.Pic(Ui.Fill(body, "Shade", -10, -16, -10, -4), "handset", new Color(0, 0, 0, 0.35f));
        Ui.Pic(Ui.Fill(body, "Rim", -3, -3, -3, -3), "handset", Hex(0x8A76B4));
        Ui.Pic(Ui.Fill(body, "Case"), "handset", Hex(0x0E0820), true);
        screen = Ui.Fill(body, "Screen", Bezel, Bezel, Bezel, Bezel);
        Ui.Pic(screen, "handset", Night);
        screen.gameObject.AddComponent<Mask>();
        var all = Ui.Fill(screen, "Pages"); pageGroup = all.gameObject.AddComponent<CanvasGroup>();
        foreach (App a in Enum.GetValues(typeof(App)))
        {
            var p = pages[a] = Ui.Fill(all, a.ToString());
            p.gameObject.SetActive(false);
        }
        BuildHome(pages[App.Home]);

        // the line at the top: the hour of the game, and how much power the player's real phone has
        barTime = Ui.Label(Ui.Box(screen, "Time", Ui.TopLeft, new Vector2(40, -30), new Vector2(120, 34), new Vector2(0, 0.5f)), "", 26, Ui.White, TextAnchor.MiddleLeft, null, false);
        barPower = Ui.Label(Ui.Box(screen, "Power", Ui.TopRight, new Vector2(-84, -30), new Vector2(120, 34), new Vector2(1, 0.5f)), "", 24, Ui.White, TextAnchor.MiddleRight, null, false);
        var cell = Ui.Box(screen, "Battery", Ui.TopRight, new Vector2(-58, -30), new Vector2(36, 18));
        Ui.Pic(cell, "white", new Color(1, 1, 1, 0.34f)); Ui.Pic(Ui.Box(cell, "Tip", Ui.Right, new Vector2(3, 0), new Vector2(4, 8)), "white", new Color(1, 1, 1, 0.34f));
        barFill = Ui.Box(cell, "Full", Ui.Left, new Vector2(2, 0), new Vector2(32, 14), new Vector2(0, 0.5f)); Ui.Pic(barFill, "white", Ui.White);

        // the line at the bottom, as on his real phone: back, home, away
        Key("back", -140, 42, Back); Key("ring_thin", 0, 34, () => Go(App.Home)); Key("close", 140, 38, () => Close());
    }

    void Key(string icon, float x, float size, Action act)
    {
        var rt = Ui.Box(screen, "Key " + icon, Ui.Bottom, new Vector2(x, 44), new Vector2(132, 76));
        Ui.Pic(rt, "white", Color.clear, true);
        var b = rt.gameObject.AddComponent<TapButton>(); b.icon = Ui.Icon(rt, icon, Vector2.zero, size, new Color(1, 1, 1, 0.8f)); b.Tapped = act;
    }

    void Power()
    {
        float p = SystemInfo.batteryLevel; if (p < 0f) p = 0.8f;
        barPower.text = Mathf.RoundToInt(p * 100f) + "%"; barFill.localScale = new Vector3(p, 1f, 1f);
    }

    void Go(App a)
    {
        var p = pages[a];
        if (p.childCount == 0)
            switch (a)
            {
                case App.Music: BuildMusic(p); break;
                case App.Bank: BuildBank(p); break;
                case App.Tow: BuildTow(p); break;
                case App.Cars: BuildCars(p); break;
                case App.Taxi: BuildTaxi(p); break;
                case App.Races: BuildRaces(p); break;
            }
        pages[app].gameObject.SetActive(false); p.gameObject.SetActive(true);
        pageGroup.alpha = app == a ? 1f : 0.25f;
        app = a;
        barTime.enabled = a != App.Home;                         // the home page has a large clock
        if (a == App.Music) Songs.Open();
        if (a == App.Cars) picked = null;
        Redraw(true);
    }

    void MusicChanged() { if (open && app == App.Music) LookMusic(false); }
    void Redraw() => Redraw(false);
    void Redraw(bool fresh)
    {
        if (!open) return;
        switch (app)
        {
            case App.Home: Look(); break;
            case App.Music: LookMusic(fresh); break;
            case App.Bank: LookBank(fresh); break;
            case App.Tow: LookTow(); break;
            case App.Cars: LookCars(fresh); break;
            case App.Taxi: LookTaxi(fresh); break;
            case App.Races: LookRaces(fresh); break;
        }
    }

    // ------------------------------------------------------------------ home page
    Image skyTop, skyMiddle, skyBand, ridge, city, disc, halo, fineDot;
    Image[] stars, lit;
    Text bigTime, bigDay, bigMoney;

    void BuildHome(RectTransform t)
    {
        skyMiddle = Ui.Pic(Ui.Fill(t, "Sky"), "white", Color.blue);
        skyTop = Ui.Pic(Ui.Box(t, "High", Ui.Top, Vector2.zero, new Vector2(Width, 470), new Vector2(0.5f, 1f)), "fade_v", Color.blue);
        var low = Ui.Box(t, "Low", Ui.Top, new Vector2(0, -610), new Vector2(Width, 330), new Vector2(0.5f, 1f)); low.localScale = new Vector3(1, -1, 1);      // upside down: strongest at the mountains
        skyBand = Ui.Pic(low, "fade_v", Color.red);
        stars = new Image[22];
        for (int i = 0; i < stars.Length; i++) stars[i] = Ui.Pic(Ui.Box(t, "Star", Ui.TopLeft, new Vector2(20 + i * 131 % 440, -(56 + i * 89 % 330)), Vector2.one * (i % 4 == 0 ? 6 : 4)), "disc", Cream);
        halo = Ui.Pic(Ui.Box(t, "Halo", Ui.TopLeft, Vector2.zero, new Vector2(330, 330)), "glow", Sun);
        disc = Ui.Pic(Ui.Box(t, "Disc", Ui.TopLeft, Vector2.zero, new Vector2(64, 64)), "disc", Cream);
        ridge = Ui.Pic(Ui.Box(t, "Ridge", Ui.Top, new Vector2(0, -478), new Vector2(Width, 110), new Vector2(0.5f, 1f)), "ridge", Ink);
        city = Ui.Pic(Ui.Box(t, "City", Ui.Top, new Vector2(0, -366), new Vector2(Width, 222), new Vector2(0.5f, 1f)), "skyline", Ink);
        lit = new Image[Windows.Length / 2];
        for (int i = 0; i < lit.Length; i++) lit[i] = Ui.Pic(Ui.Box(city.transform, "Window", Ui.BottomLeft, new Vector2(Windows[2 * i], Windows[2 * i + 1]), new Vector2(5, 6)), "white", Sun);
        Ui.Pic(Ui.Fill(t, "Ground", 0, 0, 0, 586), "white", Night);

        bigTime = Ui.Label(Ui.Box(t, "Hour", Ui.Top, new Vector2(0, -138), new Vector2(Width, 130)), "", 136, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        bigDay = Ui.Label(Ui.Box(t, "Day", Ui.Top, new Vector2(0, -226), new Vector2(Width, 40)), "", 34, Ui.White, TextAnchor.MiddleCenter);
        bigMoney = Ui.Label(Ui.Box(t, "Money", Ui.Top, new Vector2(0, -276), new Vector2(Width, 44)), "", 36, Cream, TextAnchor.MiddleCenter);

        Tile(t, 0, "Musiqa", "music", Pink, Color.white, () => Go(App.Music));
        Tile(t, 1, "Bank", "bank", Aqua, Night, () => Go(App.Bank));
        Tile(t, 2, "Evakuator", "tow", Orange, Night, () => Go(App.Tow));
        Tile(t, 3, "Mashinam", "give", Violet, Color.white, () => Go(App.Cars));
        Tile(t, 4, "Taksi", "taxi", Sun, Night, () => Go(App.Taxi));
        Tile(t, 5, "Poyga", "poi_race", Hex(0x2E6BFF), Color.white, () => Go(App.Races));
        Tile(t, 6, "Xarita", "map", Cream, Ink, () => { Close(true); MapPressed?.Invoke(); });
    }

    void Tile(RectTransform t, int i, string name, string icon, Color c, Color on, Action act)
    {
        var rt = Ui.Box(t, name, Ui.Top, new Vector2((i % 4 - 1.5f) * 112, -660 - i / 4 * 150), new Vector2(90, 90));
        Ui.Pic(rt, "tile", c, true);
        var b = rt.gameObject.AddComponent<TapButton>(); b.icon = Ui.Icon(rt, icon, Vector2.zero, 54, on); b.Tapped = act;
        b.label = Ui.Label(Ui.Box(rt, "Name", Ui.Bottom, new Vector2(0, -19), new Vector2(112, 32)), name, 25, Ui.White, TextAnchor.MiddleCenter, null, false);
        if (icon == "bank") fineDot = Ui.Pic(Ui.Box(rt, "Fine", Ui.TopRight, new Vector2(-6, -6), new Vector2(30, 30)), "disc", Ui.Red);
    }

    // where flats, hotel and tower have windows, in the picture of the city
    static readonly float[] Windows = { 12, 40, 24, 30, 46, 33, 60, 33, 122, 52, 134, 40, 122, 28, 180, 34, 322, 40, 338, 30, 356, 72, 366, 60, 356, 48, 390, 78, 402, 66, 414, 78, 390, 54, 414, 42, 402, 30, 448, 62, 462, 50, 448, 38, 474, 62, 277, 97 };

    // hour, and the colours high up, in the middle and at the mountains
    static readonly float[] Hours = { 0f, 5f, 6.4f, 8.5f, 16.5f, 19.2f, 20.7f, 22.3f, 24f };
    static readonly int[] High = { 0x0B0A24, 0x0B0A24, 0x3B3C8F, 0x2F7FD0, 0x2F78C8, 0x46287F, 0x1A1348, 0x0B0A24, 0x0B0A24 };
    static readonly int[] Middle = { 0x1A1446, 0x1D1650, 0xC65F92, 0x74B7EA, 0x7DB4E0, 0xE23F79, 0x55287F, 0x1A1446, 0x1A1446 };
    static readonly int[] Low = { 0x35207A, 0x3D2482, 0xFFB27A, 0xCFE9F5, 0xF3E3C4, 0xFFAE45, 0xE0558A, 0x3B2283, 0x35207A };

    static Color Mix(int[] of, float h)
    {
        int i = 1; while (i < Hours.Length - 1 && h > Hours[i]) i++;
        return Color.Lerp(Hex(of[i - 1]), Hex(of[i]), Mathf.InverseLerp(Hours[i - 1], Hours[i], h));
    }

    void Look()
    {
        float h = DayClock.Hour; bool day = h >= DayLook.Rise && h < DayLook.Fall;
        Color high = Mix(High, h), low = Mix(Low, h);
        skyTop.color = high; skyMiddle.color = Mix(Middle, h); skyBand.color = low;
        ridge.color = Color.Lerp(low, Ink, day ? 0.42f : 0.66f); city.color = Color.Lerp(Ink, Night, day ? 0f : 0.35f);
        float way = day ? Mathf.InverseLerp(DayLook.Rise, DayLook.Fall, h) : Mathf.Repeat(h - DayLook.Fall, 24f) / (24f - DayLook.Fall + DayLook.Rise), up = Mathf.Sin(way * Mathf.PI);
        var at = new Vector2(Mathf.Lerp(50f, 430f, way), Mathf.Lerp(-500f, -322f, up));
        ((RectTransform)disc.transform).anchoredPosition = ((RectTransform)halo.transform).anchoredPosition = at;
        disc.color = day ? Color.Lerp(Hex(0xFFD27A), Color.white, up) : Hex(0xDDE6FF);
        halo.color = day ? Fade(Color.Lerp(Orange, Cream, up), 0.75f) : Fade(Hex(0x9FB2FF), 0.28f);
        float night = h > 12f ? Mathf.InverseLerp(20f, 22f, h) : Mathf.InverseLerp(6f, 4.5f, h);
        for (int i = 0; i < stars.Length; i++) stars[i].color = Fade(Cream, night * (0.45f + 0.5f * (i * 37 % 10) / 10f));
        float lamps = DayClock.IsDark(h) ? 1f : 0f;
        for (int i = 0; i < lit.Length; i++) { bool on = lamps > 0f && (h > 12f || h > 5f || i % 3 == 0); if (lit[i].enabled != on) lit[i].enabled = on; }
        bigTime.text = DayClock.Text; bigDay.text = DayClock.Weekday; bigMoney.text = Wallet.Som(Wallet.Money);
        fineDot.enabled = Wanted.Stars > 0;
    }

    // ------------------------------------------------------------------ for all pages
    /// The top of an app: its colour and its name.
    static void Head(RectTransform t, string name, Color c)
    {
        Ui.Pic(Ui.Fill(t, "Back"), "white", Hex(0x120A26));
        Ui.Pic(Ui.Box(t, "Glow", Ui.Top, Vector2.zero, new Vector2(Width, 420), new Vector2(0.5f, 1f)), "fade_v", Fade(c, 0.5f));
        Ui.Label(Ui.Box(t, "Title", Ui.TopLeft, new Vector2(30, -90), new Vector2(300, 64), new Vector2(0, 0.5f)), name, 54, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title, false);
    }

    static Text Say(RectTransform t, string name, float y, int size, Color c, TextAnchor align = TextAnchor.MiddleLeft, float x = 30, float width = Width - 60, Font font = null) =>
        Ui.Label(Ui.Box(t, name, Ui.TopLeft, new Vector2(x, y), new Vector2(width, size * 1.3f), new Vector2(0, 0.5f)), "", size, c, align, font, false);

    /// A wide button in the colour of the app.
    static TapButton Wide(RectTransform t, float y, Color c, Color words, Action act, float high = 88f)
    {
        var rt = Ui.Box(t, "Wide", Ui.Top, new Vector2(0, y), new Vector2(Width - 56, high));
        Ui.Pic(rt, "panel", c, true);
        var b = rt.gameObject.AddComponent<TapButton>(); b.Tapped = act;
        b.label = Ui.Label(Ui.Fill(rt, "Text", 16, 0, 16, 2), "", 34, words, TextAnchor.MiddleCenter, null, false);
        return b;
    }

    static void Enable(TapButton b, bool on, float off = 0.35f)
    {
        var g = b.GetComponent<CanvasGroup>(); if (!g) g = b.gameObject.AddComponent<CanvasGroup>();
        g.alpha = on ? 1f : off; g.blocksRaycasts = on;
    }

    /// "340 m", "1,4 km"
    static string Far(float m) => m < 950f ? Mathf.RoundToInt(m / 10f) * 10 + " m" : (m / 1000f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " km";

    void Arrived(OwnCar o, Vector3 at)
    {
        var s = MyCars.Spec(o);
        Radar.Gps.SetTarget(at);
        Toast.Say((s ? s.displayName : "Mashina") + " yetib keldi: " + Far(Game.Focus ? Vector3.Distance(Game.Focus.position, at) : 0f));
        Redraw();
    }
}
