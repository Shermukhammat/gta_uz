using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The page with the cars. GARAJIM: his own ones, with repair, sale, colour and number. AVTOSALON: every model, to buy. The same page opens from the
/// start menu, at the desk of his garage and in a showroom; GameFlow puts the car that is chosen here in front of the camera.
public partial class Menus
{
    enum Site : byte { Menu, Garage, Showroom }

    /// This car of his shall be seen.
    public Action<OwnCar> OwnPreview;
    /// A new car shall be seen, in this colour and with this number.
    public Action<CarSpec, Color, string> NewPreview;
    /// The new car that is seen was paid.
    public Action<OwnCar> Bought;
    /// He gets into this car of his and drives away.
    public Action<OwnCar> DroveOff;
    /// He goes back into the game without a car from here.
    public Action LeftCars;

    /// The new car that is shown on the page.
    public CarSpec Current { get; private set; }

    Site site;
    bool shop;                                   // new cars, else his own
    OwnCar mine;                                 // the one of his that is shown
    string fresh;                                // the number of the new one
    static readonly HashSet<string> noParts = new HashSet<string>();

    class Tab { public Text text; public Image line; }
    Tab tabMine, tabShop;
    GameObject statBox, stateBox;
    readonly RectTransform[] stat = new RectTransform[4];
    readonly RectTransform[] state = new RectTransform[3];
    readonly Text[] percent = new Text[3];
    Text carName, carBrand, carBlurb, carBags, carPrice, carMoney, carFaults, carFuel;
    RectTransform paintRow;
    TapButton pick, sell, mend, before, after;

    // ------------------------------------------------------------------ building
    void BuildCars()
    {
        var t = NewPage(Page.Cars).transform;
        BottomShade(t, 520f);
        Ui.TopShade(t, 300, 0.60f); t.GetChild(t.childCount - 1).SetAsFirstSibling();
        BackButton(t, LeaveCars);
        tabMine = NewTab(t, 180, 470, false); tabShop = NewTab(t, 690, 390, true); tabShop.text.text = "AVTOSALON";
        carMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        Chip(t, "YANGI GARAJ", Ui.TopRight, new Vector2(-80, -172), new Vector2(320, 76)).Tapped = OpenLots;
        before = Ui.Round(t, "back", Ui.Left, new Vector2(96, 30), 132, () => StepCar(-1));
        after = Ui.Round(t, "next", Ui.Right, new Vector2(-96, 30), 132, () => StepCar(1));

        // left: which car
        carBrand = Ui.Label(Ui.Box(t, "Brand", Ui.BottomLeft, new Vector2(114, 340), new Vector2(600, 40), new Vector2(0, 0.5f)), "", 38, Ui.Accent, TextAnchor.MiddleLeft, Ui.Skin.title);
        carName = Ui.Label(Ui.Box(t, "Name", Ui.BottomLeft, new Vector2(110, 268), new Vector2(740, 100), new Vector2(0, 0.5f)), "", 96, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        carBlurb = Ui.Label(Ui.Box(t, "Blurb", Ui.BottomLeft, new Vector2(114, 196), new Vector2(740, 40), new Vector2(0, 0.5f)), "", 32, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
        paintRow = Ui.Box(t, "Paints", Ui.BottomLeft, new Vector2(110, 96), new Vector2(740, 90), new Vector2(0, 0.5f));

        // middle: how it drives, or how it is
        statBox = Ui.Fill(t, "Stats").gameObject; stateBox = Ui.Fill(t, "State").gameObject;
        string[] names = { "Tezlik", "Tezlanish", "Boshqaruv", "Tormoz" };
        for (int i = 0; i < 4; i++) stat[i] = Meter(statBox.transform, names[i], 262 - i * 52, 290, out _);
        Side(statBox.transform, "Airbag", 54);
        carBags = Ui.Label(Ui.Box(statBox.transform, "Airbags", Ui.Bottom, new Vector2(110, 54), new Vector2(290, 40), new Vector2(0, 0.5f)), "", 32, Color.white, TextAnchor.MiddleLeft, Ui.Skin.text);
        state[0] = Meter(stateBox.transform, "Holati", 310, 200, out percent[0]); state[1] = Meter(stateBox.transform, "Dvigatel", 262, 200, out percent[1]);
        state[2] = Meter(stateBox.transform, null, 214, 200, out percent[2]); carFuel = Side(stateBox.transform, "Yoqilg‘i", 214);
        carFaults = Ui.Label(Ui.Box(stateBox.transform, "Faults", Ui.Bottom, new Vector2(155, 152), new Vector2(490, 84)), "", 30, Color.white, TextAnchor.MiddleLeft, Ui.Skin.text);
        carFaults.horizontalOverflow = HorizontalWrapMode.Wrap; carFaults.lineSpacing = 0.95f;
        mend = Ui.Slant(stateBox.transform, "TA’MIRLASH", Ui.Bottom, new Vector2(155, 62), new Vector2(500, 88), MendCar, false, "poi_service", 40);

        // right: price and buttons
        carPrice = Ui.Label(Ui.Box(t, "Price", Ui.BottomRight, new Vector2(-94, 378), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 54, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        sell = Chip(t, "SOTISH", Ui.BottomRight, new Vector2(-94, 378), new Vector2(420, 78)); sell.Tapped = AskToSell;
        pick = Ui.Slant(t, "TANLASH", Ui.BottomRight, new Vector2(-90, 130), new Vector2(430, 124), PickCar, true, "check", 62);
        BuildPlate(t); BuildLots(t); BuildAsk(t);
    }

    /// Dark from below, so that words read well in front of the car.
    static void BottomShade(Transform t, float high)
    {
        var bottom = Ui.Box(t, "Shade", Ui.Bottom, Vector2.zero, new Vector2(0, high), new Vector2(0.5f, 0));
        bottom.anchorMin = new Vector2(0, 0); bottom.anchorMax = new Vector2(1, 0); bottom.sizeDelta = new Vector2(0, high);
        var up = Ui.Pic(bottom, "fade_v", new Color(0.01f, 0.025f, 0.04f, 0.88f)); up.rectTransform.localScale = new Vector3(1, -1, 1); up.rectTransform.pivot = new Vector2(0.5f, 1);
    }

    Tab NewTab(Transform t, float x, float width, bool forShop)
    {
        var rt = Ui.Box(t, forShop ? "TabShop" : "TabMine", Ui.TopLeft, new Vector2(x, -88), new Vector2(width, 110), new Vector2(0, 0.5f));
        Ui.Pic(rt, "white", Color.clear, true);
        var tab = new Tab
        {
            text = Ui.Label(Ui.Fill(rt, "Text"), "", 72, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title),
            line = Ui.Pic(Ui.Box(rt, "Line", Ui.BottomLeft, new Vector2(2, 4), new Vector2(110, 7), new Vector2(0, 0.5f)), "white", Ui.Accent)
        };
        rt.gameObject.AddComponent<TapButton>().Tapped = () => { if (shop == forShop) return; shop = forShop; ShowCar(); };
        return tab;
    }

    static Text Side(Transform t, string name, float y) =>
        Ui.Label(Ui.Box(t, name, Ui.Bottom, new Vector2(90, y), new Vector2(180, 40), new Vector2(1, 0.5f)), name, 32, Ui.Dim, TextAnchor.MiddleRight, Ui.Skin.text);

    static RectTransform Meter(Transform t, string name, float y, float width, out Text value)
    {
        if (name != null) Side(t, name, y);
        var bar = Ui.Box(t, "Bar", Ui.Bottom, new Vector2(110, y - 1), new Vector2(width, 14), new Vector2(0, 0.5f));
        Ui.Pic(bar, "white", new Color(1, 1, 1, 0.15f));
        var fill = Ui.Box(bar, "Fill", Ui.Left, Vector2.zero, new Vector2(width, 14), new Vector2(0, 0.5f));
        Ui.Pic(fill, "white", Ui.Accent);
        value = Ui.Label(Ui.Box(t, "Value", Ui.Bottom, new Vector2(124 + width, y), new Vector2(90, 40), new Vector2(0, 0.5f)), "", 32, Color.white, TextAnchor.MiddleLeft, Ui.Skin.text);
        return fill;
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

    // ------------------------------------------------------------------ opening and closing
    /// The desk in his garage. car = the one he came with, null = the one he drove last.
    public void ShowGarage(OwnCar car) { mine = car; OpenCars(Site.Garage, false); }

    /// The door of a showroom.
    public void ShowShowroom() => OpenCars(Site.Showroom, true);

    void OpenCars(Site where, bool atShop)
    {
        site = where; shop = atShop;
        if (where == Site.Menu) mine = MyCars.Now;
        CloseSheets();
        Go(Page.Cars);
    }

    void CloseSheets() { ClosePlate(); if (lotPage) lotPage.SetActive(false); if (askPage) askPage.SetActive(false); }

    void LeaveCars()
    {
        if (PlateOpen || lotPage.activeSelf || askPage.activeSelf) { CloseSheets(); return; }
        if (site == Site.Menu) { Go(Page.Home); return; }
        Go(Page.None); LeftCars?.Invoke();
    }

    void StepCar(int d)
    {
        if (shop) { Current = catalog.Step(Current, d); fresh = null; }
        else
        {
            int n = MyCars.All.Count, i = 0;
            for (int k = 0; k < n; k++) if (MyCars.All[k] == mine) i = k;
            mine = MyCars.All[(i + d + n) % n];
        }
        ShowCar();
    }

    // ------------------------------------------------------------------ what is shown
    static Color PaintOf(CarSpec s) => s.paints.Length == 0 ? Color.white : s.paints[Mathf.Clamp(Settings.PaintOf(s.id), 0, s.paints.Length - 1)];

    /// The car in front of the camera and everything that is said about it.
    void ShowCar()
    {
        if (!catalog) return;
        if (page == Page.Home) { OwnPreview?.Invoke(MyCars.Now); MarkHome(); return; }
        bool his = false;
        foreach (var o in MyCars.All) his |= o == mine;
        if (!his) mine = MyCars.Now;
        if (fresh == null) { fresh = Plates.New(); Plates.Free(fresh); }
        if (shop) NewPreview?.Invoke(Current, PaintOf(Current), fresh); else OwnPreview?.Invoke(mine);
        MarkCars();
    }

    void MarkHome()
    {
        var s = MyCars.Spec(MyCars.Now);
        homeCar.text = s ? s.displayName : ""; homeBrand.text = s ? s.brand : "";
        homeMoney.text = Wallet.Money > 0 ? Wallet.Som(Wallet.Money) : "";
    }

    void MarkCars()
    {
        var s = shop ? Current : MyCars.Spec(mine);
        if (!s) return;
        tabMine.text.text = $"GARAJIM {MyCars.All.Count}/{MyCars.Places}";
        tabMine.text.color = shop ? Ui.Dim : Color.white; tabShop.text.color = shop ? Color.white : Ui.Dim;
        tabMine.line.enabled = !shop; tabShop.line.enabled = shop;
        carMoney.text = Wallet.Som(Wallet.Money);
        carName.text = s.displayName; carBrand.text = s.brand; carBlurb.text = shop ? s.blurb : Where(mine);
        carName.fontSize = s.displayName.Length > 13 ? 80 : 96;
        bool more = shop || MyCars.All.Count > 1;
        before.gameObject.SetActive(more); after.gameObject.SetActive(more);
        statBox.SetActive(shop); stateBox.SetActive(!shop);
        carPrice.gameObject.SetActive(shop); sell.gameObject.SetActive(!shop);
        if (shop) MarkNew(s); else MarkMine(s);
        MarkPaints(s);
        carPlate.Show(PlateNow);
    }

    void MarkNew(CarSpec s)
    {
        carBags.text = s.airbags > 0 ? s.airbags + " ta" : "yo‘q";
        var v = Stats(s);
        for (int i = 0; i < 4; i++) stat[i].localScale = new Vector3(Mathf.Clamp(v[i], 0.06f, 1f), 1, 1);
        carPrice.text = Wallet.Som(s.price);
        pick.gameObject.SetActive(true);
        Say(pick, "SOTIB OLISH", 50, MyCars.Full || Wallet.Money < s.price ? "lock" : "key");
    }

    void MarkMine(CarSpec s)
    {
        var h = mine.damage;
        for (int i = 0; i < 2; i++)
        {
            float k = Mathf.Clamp01((i == 0 ? h.health : h.engine) / 100f);
            state[i].localScale = new Vector3(Mathf.Max(0.02f, k), 1, 1);
            state[i].GetComponent<Image>().color = k < 0.35f ? Ui.Red : Ui.Accent;
            percent[i].text = Mathf.RoundToInt(k * 100f) + "%";
        }
        var f = FuelWatch.Shown(s, mine.fuel); float full = Mathf.Clamp01(Fuels.Share(s, mine.fuel, f));
        carFuel.text = f == Fuel.Power ? "Quvvat" : f == Fuel.Petrol ? "Yoqilg‘i" : Fuels.Name(s, f);
        state[2].localScale = new Vector3(Mathf.Max(0.02f, full), 1, 1); state[2].GetComponent<Image>().color = full < 0.15f ? Ui.Red : Ui.Accent;
        percent[2].text = FuelWatch.Amount(s, mine.fuel, f) + (f == Fuel.Power ? "%" : " " + FuelWatch.Unit(f));
        long bill = MyCars.Bill(mine);
        string faults = CarWorth.Faults(h, CarWorth.PartsOf(s));
        carFaults.text = bill == 0 ? "Hammasi joyida" : faults == "" ? "Mayda shikastlar bor" : "Almashtirish kerak: " + faults;
        mend.gameObject.SetActive(bill > 0);
        if (bill > 0) Say(mend, "TA’MIRLASH: " + Wallet.Short(CarWorth.Called(bill)), 40, Wallet.Money < CarWorth.Called(bill) ? "lock" : "poi_service");
        sell.label.text = mine.gift ? "BEPUL TOPSHIRISH" : "SOTISH: " + Wallet.Short(MyCars.Worth(mine));
        sell.label.color = MyCars.CanSell(mine) ? Color.white : Ui.Dim;
        pick.gameObject.SetActive(site != Site.Showroom);
        Say(pick, site == Site.Menu ? "TANLASH" : "HAYDASH", 62, site == Site.Menu ? "check" : "key");
    }

    static void Say(TapButton b, string text, int size, string icon) { b.label.text = text; b.label.fontSize = size; b.icon.sprite = Ui.Skin.Get(icon); }

    /// "Uyim, 2-joy"
    static string Where(OwnCar o)
    {
        return PlaceName(o.place) + (o.stolen ? HotPlates.Hot(o.plate) ? ". Hujjatsiz, qidiruvda" : ". Hujjatsiz" : "");
    }
    static string PlaceName(int place) { var l = Garages.Of(place); return l == null ? "Garajda joyi yo‘q" : $"{l.name}, {place - l.first + 1}-joy"; }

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

    void MarkPaints(CarSpec s) => Spots(paintRow, s.paints, shop ? PaintOf(s) : mine.paint, k => { if (shop) Settings.SetPaint(s.id, k); else MyCars.SetPaint(mine, s.paints[k]); ShowCar(); });

    /// The colours as round spots in this row, a ring around the one that is on the car now.
    static void Spots(RectTransform row, IReadOnlyList<Color> paints, Color now, Action<int> tap)
    {
        foreach (Transform c in row) Destroy(c.gameObject);
        int chosen = -1; float off = 0.02f;
        for (int i = 0; i < paints.Count; i++) { float d = Mathf.Abs(paints[i].r - now.r) + Mathf.Abs(paints[i].g - now.g) + Mathf.Abs(paints[i].b - now.b); if (d < off) { off = d; chosen = i; } }
        for (int i = 0; i < paints.Count; i++)
        {
            int k = i;
            var b = Ui.Box(row, "Paint", Ui.Left, new Vector2(42 + i * 92, 0), new Vector2(76, 76));
            Ui.Pic(b, "disc", Color.white, true);
            var dot = paints[i]; dot.a = 1f;
            Ui.Pic(Ui.Fill(b, "Colour", 5, 5, 5, 5), "disc", dot.gamma.maxColorComponent < 0.02f ? new Color(0.05f, 0.05f, 0.05f) : dot);
            if (i == chosen) Ui.Pic(Ui.Fill(b, "Chosen", -10, -10, -10, -10), "ring", Ui.Warm);
            b.gameObject.AddComponent<TapButton>().Tapped = () => tap(k);
        }
    }

    // ------------------------------------------------------------------ buttons
    void PickCar()
    {
        if (shop) { BuyCar(); return; }
        MyCars.Now = mine;
        if (site == Site.Menu) { Go(Page.Home); return; }
        Go(Page.None); DroveOff?.Invoke(mine);
    }

    void BuyCar()
    {
        var s = Current;
        switch (MyCars.Buy(s, PaintOf(s), fresh, out var got))
        {
            case MyCars.Deal.Full:
                Sfx.Play2D("ui_back"); Toast.Say($"Garaj to‘la ({MyCars.All.Count}/{MyCars.Places}). Mashina soting yoki yangi garaj oling"); OpenLots(); return;
            case MyCars.Deal.Poor: Poor(s.price); return;
        }
        Sfx.Play2D("cash");
        Toast.Say("Tabriklaymiz! " + s.displayName + " endi sizniki");
        Settings.CarId = s.id; fresh = null; mine = got;
        Bought?.Invoke(got);
        if (site == Site.Showroom) { Go(Page.None); DroveOff?.Invoke(got); return; }
        shop = false; ShowCar();
    }

    static void Poor(long price) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + Wallet.Som(price - Wallet.Money) + " kerak"); }

    void MendCar()
    {
        long som = CarWorth.Called(MyCars.Bill(mine));
        if (som <= 0) return;
        if (!MyCars.Mend(mine, som)) { Poor(som); return; }
        Sfx.Play2D("cash"); Toast.Say(carName.text + " ta’mirlandi");
        ShowCar();
    }

    void AskToSell()
    {
        if (!MyCars.CanSell(mine)) { Sfx.Play2D("ui_back"); Toast.Say("Bu yagona mashinangiz, uni sotib bo‘lmaydi"); return; }
        var o = mine; long som = MyCars.Worth(o);
        Ask(o.gift ? "TOPSHIRASIZMI?" : "SOTASIZMI?", o.gift ? $"{carName.text} ({Plates.Pretty(o.plate)}) garajdan ketadi, puli to‘lanmaydi" : $"{carName.text} ({Plates.Pretty(o.plate)}) uchun {Wallet.Som(som)} olasiz", o.gift ? "TOPSHIRISH" : "SOTISH", () =>
        {
            int at = 0;
            for (int i = 0; i < MyCars.All.Count; i++) if (MyCars.All[i] == o) at = i;
            string name = MyCars.Spec(o).displayName;
            som = MyCars.Sell(o);
            if (som > 0) Sfx.Play2D("cash");
            Toast.Say(som > 0 ? $"{name} sotildi: +{Wallet.Som(som)}" : name + " topshirildi");
            mine = MyCars.All[Mathf.Min(at, MyCars.All.Count - 1)];
            ShowCar();
        });
    }

    // ------------------------------------------------------------------ a question
    GameObject askPage;
    Text askTitle, askText;
    TapButton askYes;

    static Transform Sheet(Transform t, string name, Vector2 size, out GameObject page)
    {
        var all = Ui.Fill(t, name); page = all.gameObject;
        Ui.Pic(all, "white", new Color(0.01f, 0.02f, 0.03f, 0.72f), true);
        page.SetActive(false);
        return Ui.Panel(all, "Panel", Ui.Center, Vector2.zero, size, Ui.GlassDark);
    }

    void BuildAsk(Transform t)
    {
        var p = Sheet(t, "AskPage", new Vector2(1000, 420), out askPage);
        askTitle = Ui.Label(Ui.Box(p, "Title", Ui.Top, new Vector2(0, -72), new Vector2(900, 70)), "", 62, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        askText = Ui.Label(Ui.Box(p, "Text", Ui.Top, new Vector2(0, -186), new Vector2(880, 110)), "", 38, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.text);
        askText.horizontalOverflow = HorizontalWrapMode.Wrap;
        Ui.Slant(p, "ORQAGA", Ui.BottomLeft, new Vector2(60, 84), new Vector2(340, 108), CloseSheets, false, null, 48);
        askYes = Ui.Slant(p, "HA", Ui.BottomRight, new Vector2(-60, 84), new Vector2(430, 108), null, true, "check", 48);
    }

    void Ask(string title, string text, string yes, Action act)
    {
        askTitle.text = title; askText.text = text; askYes.label.text = yes;
        askYes.Tapped = () => { askPage.SetActive(false); act(); };
        askPage.transform.SetParent(pages[page].transform, false);                   // over the page that asks
        askPage.SetActive(true); askPage.transform.SetAsLastSibling();
    }

    // ------------------------------------------------------------------ garages to buy
    GameObject lotPage;
    readonly List<(Garages.Lot lot, Text places, TapButton buy, Text his)> lotRows = new List<(Garages.Lot, Text, TapButton, Text)>();

    void BuildLots(Transform t)
    {
        const float Row = 136f;
        var p = Sheet(t, "LotPage", new Vector2(1240, 240 + Row * Garages.All.Length), out lotPage);
        Ui.Label(Ui.Box(p, "Title", Ui.TopLeft, new Vector2(60, -76), new Vector2(700, 70), new Vector2(0, 0.5f)), "GARAJLAR", 62, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        Ui.Round(p, "close", Ui.TopRight, new Vector2(-76, -76), 92, CloseSheets);
        for (int i = 0; i < Garages.All.Length; i++)
        {
            var l = Garages.All[i]; float y = -194 - i * Row;
            Ui.Pic(Ui.Box(p, "Line", Ui.Top, new Vector2(0, y + Row * 0.5f), new Vector2(1120, 2)), "white", Ui.Line);
            Ui.Icon(Ui.Box(p, "IconSpot", Ui.TopLeft, new Vector2(98, y), Vector2.zero), l.price > 0 ? "garage" : "home", Vector2.zero, 60, Ui.White);
            Ui.Label(Ui.Box(p, "Name", Ui.TopLeft, new Vector2(156, y + 22), new Vector2(600, 50), new Vector2(0, 0.5f)), l.name, 44, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
            var places = Ui.Label(Ui.Box(p, "Places", Ui.TopLeft, new Vector2(156, y - 26), new Vector2(600, 40), new Vector2(0, 0.5f)), "", 32, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
            var buy = Ui.Slant(p, "OLISH", Ui.TopRight, new Vector2(-60, y), new Vector2(330, 98), () => BuyLot(l), true, "key", 44);
            var his = Ui.Label(Ui.Box(p, "His", Ui.TopRight, new Vector2(-76, y), new Vector2(330, 50), new Vector2(1, 0.5f)), "SIZNIKI", 40, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
            lotRows.Add((l, places, buy, his));
        }
    }

    void OpenLots() { lotPage.SetActive(true); lotPage.transform.SetAsLastSibling(); MarkLots(); }

    void MarkLots()
    {
        foreach (var r in lotRows)
        {
            bool own = MyCars.Owns(r.lot); int cars = 0;
            foreach (var o in MyCars.All) if (Garages.Of(o.place) == r.lot) cars++;
            r.places.text = own ? $"{r.lot.places} ta joy, {(cars == 0 ? "bo‘sh" : cars == r.lot.places ? "to‘la" : cars + " tasi band")}" : r.lot.hangar ? $"{r.lot.places} ta mashina va {MyJets.Places} ta samolyot, uchish yo‘lagi" : $"{r.lot.places} ta joy";
            r.buy.gameObject.SetActive(!own); r.his.gameObject.SetActive(own);
            if (!own) Say(r.buy, Wallet.Short(r.lot.price), 44, Wallet.Money < r.lot.price ? "lock" : "key");
        }
    }

    static string Got(Garages.Lot l) => l.hangar ? $"{l.name} endi sizniki! Ichida J-10 turibdi" : $"{l.name} endi sizniki: yana {l.places} ta mashina sig‘adi";

    void BuyLot(Garages.Lot l)
    {
        if (!MyCars.BuyLot(l)) { Poor(l.price); return; }
        Sfx.Play2D("cash"); Toast.Say(Got(l));
        MarkLots(); MarkCars();
    }
}
