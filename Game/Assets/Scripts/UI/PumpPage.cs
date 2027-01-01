using System;
using UnityEngine;
using UnityEngine.UI;

/// The page at the pumps. Its display is that of a real one: the sum and the litres count up while it runs. He chooses what and how much, and pays
/// what went in. The city goes on meanwhile: beside the page one sees how the nozzle is brought (Fuelling), and it runs as soon as it sits in the car.
public class PumpPage : MonoBehaviour
{
    /// He is done here.
    public Action Leave;
    /// Of the picture it covers so much on the right, in the units of the interface.
    public const float Wide = 810f;

    static readonly Color Crystal = new Color(0.66f, 0.74f, 0.62f), Ink = new Color(0.06f, 0.09f, 0.05f, 0.94f), Print = new Color(0.06f, 0.09f, 0.05f, 0.72f);
    const int Kinds = 3, Amounts = 4;                     // Amounts: three steps and "full"
    const float Leash = 2.5f;                             // m: somebody pushed the car away

    /// A number of the display. Every bar that is off is still there, faintly.
    class Digits
    {
        readonly Image[] lit; readonly int decimals; readonly Sprite[] shapes;
        long shown = -1;
        public Digits(Transform p, Sprite[] shapes, float right, float y, float height, int count, int decimals, bool thousands)
        {
            this.shapes = shapes; this.decimals = decimals; lit = new Image[count];
            float w = height * 64f / 104f, x = right;
            for (int i = 0; i < count; i++)                // from the right
            {
                if (i > 0 && i == decimals) { x -= height * 0.05f; Ui.Pic(Ui.Box(p, "Dot", Ui.TopRight, new Vector2(x, y - height * 0.44f), new Vector2(height * 0.09f, height * 0.09f), new Vector2(0.5f, 0.5f)), "white", Ink); x -= height * 0.07f; }
                else if (thousands && i > 0 && i % 3 == 0) x -= height * 0.16f;
                var at = Ui.Box(p, "Digit", Ui.TopRight, new Vector2(x, y), new Vector2(w, height), new Vector2(1f, 0.5f));
                Ui.Pic(at, "lcd8", new Color(Ink.r, Ink.g, Ink.b, 0.07f));
                lit[i] = Ui.Pic(Ui.Fill(at, "Lit"), "lcd0", Ink);
                x -= w + height * 0.015f;
            }
        }
        public void Show(long v)
        {
            if (v == shown) return;
            shown = v;
            for (int i = 0; i < lit.Length; i++, v /= 10)
            {
                bool on = v > 0 || i <= decimals;
                if (lit[i].enabled != on) lit[i].enabled = on;
                if (on) lit[i].sprite = shapes[v % 10];
            }
        }
    }

    class Kind { public GameObject go; public TapButton tap; public Text name, inside; public Fuel fuel; public int left; }

    readonly Kind[] kinds = new Kind[Kinds];
    readonly TapButton[] amounts = new TapButton[Amounts];
    Digits sum, litres, price;
    Text title, money, unit, per;
    TapButton main;
    AudioSource hum;

    Stations.Station at; ICar car; CarFuel tank; Pouring pour; Hose hose;
    Fuel fuel; int step; bool filled, waits;             // waits = the tool is on its way to the car
    Vector3 stood;

    public bool Runs => pour != null && !pour.Over;

    public void Build(RectTransform t)
    {
        var p = Ui.Panel(t, "Pump", Ui.Right, new Vector2(-50, 0), new Vector2(760, 1000), Ui.GlassDark, Ui.Right);
        title = Ui.Label(Ui.Box(p, "Title", Ui.TopLeft, new Vector2(42, -56), new Vector2(400, 60), Ui.Left), "", 46, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        money = Ui.Label(Ui.Box(p, "Money", Ui.TopRight, new Vector2(-42, -56), new Vector2(320, 60), Ui.Right), "", 36, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);

        // the display, let into the panel
        var frame = Ui.Box(p, "Frame", Ui.Top, new Vector2(0, -104), new Vector2(692, 372), Ui.Top);
        Ui.Pic(frame, "panel", new Color(0.01f, 0.012f, 0.014f, 1f));
        var glass = Ui.Fill(frame, "Glass", 14, 14, 14, 14); Ui.Pic(glass, "panel", Crystal);
        var shade = Ui.Box(glass, "Depth", Ui.Top, Vector2.zero, new Vector2(0, 40), Ui.Top); shade.anchorMin = new Vector2(0.02f, 1f); shade.anchorMax = new Vector2(0.98f, 1f); shade.sizeDelta = new Vector2(0, 40);
        Ui.Pic(shade, "fade_v", new Color(0f, 0f, 0f, 0.22f));
        var shapes = new Sprite[10];
        for (int i = 0; i < 10; i++) shapes[i] = Ui.Skin.Get("lcd" + i);
        Word(glass, "SUMMA", -74); Word(glass, "SO‘M", -104, 22);
        sum = new Digits(glass, shapes, -30f, -84f, 104f, 7, 0, true);
        Word(glass, "MIQDOR", -196); unit = Word(glass, "LITR", -226, 22);
        litres = new Digits(glass, shapes, -30f, -206f, 104f, 5, 2, false);
        per = Word(glass, "1 LITR NARXI", -304);
        price = new Digits(glass, shapes, -30f, -304f, 56f, 5, 0, true);

        for (int i = 0; i < Kinds; i++)
        {
            int k = i; var c = kinds[i] = new Kind();
            c.tap = Chip(p, out c.name, 38, 10); c.go = c.tap.gameObject;
            c.inside = Ui.Label(Ui.Fill(c.tap.transform, "Inside", 0, 0, 0, 46), "", 26, Ui.Dim, TextAnchor.MiddleCenter, Ui.Skin.text, false);
            c.tap.Tapped = () => { if (Runs || waits || !c.go.activeSelf) return; fuel = kinds[k].fuel; filled = false; Mark(); };
        }
        for (int i = 0; i < Amounts; i++)
        {
            int k = i; amounts[i] = Chip(p, out _, 40, 0);
            Place(amounts[i].transform, i, Amounts, -654f, 88f);
            amounts[i].Tapped = () => { if (Runs || waits || !May(k)) return; step = k; filled = false; Mark(); };
        }
        main = Ui.Slant(p, "QUYISH", Ui.Bottom, new Vector2(0, 104), new Vector2(676, 124), Press, true, "poi_fuel", 50);
        hum = AudioDirector.NewSource(transform, "PumpHum", 0f, 1f, 10f); hum.loop = true; hum.volume = 0f;
    }

    static Text Word(Transform t, string s, float y, int size = 30) => Ui.Label(Ui.Box(t, s, Ui.TopLeft, new Vector2(30, y), new Vector2(200, 40), Ui.Left), s, size, Print, TextAnchor.MiddleLeft, null, false);

    static void Place(Transform b, int i, int of, float y, float height)
    {
        const float Wide = 692f, Gap = 14f; float w = (Wide - Gap * (of - 1)) / of;
        var rt = (RectTransform)b; rt.sizeDelta = new Vector2(w, height); rt.anchoredPosition = new Vector2(-Wide * 0.5f + w * 0.5f + i * (w + Gap), y);
    }

    static TapButton Chip(Transform p, out Text label, int size, float lift)
    {
        var rt = Ui.Box(p, "Chip", Ui.Top, Vector2.zero, new Vector2(100, 88));
        Ui.Pic(rt, "chip", new Color(1f, 1f, 1f, 0.10f), true);
        var b = rt.gameObject.AddComponent<TapButton>();
        b.glow = Ui.Pic(Ui.Fill(rt, "Glow"), "chip", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0f));
        label = b.label = Ui.Label(Ui.Fill(rt, "Text", 0, lift * 2f, 0, 0), "", size, Color.white);
        return b;
    }

    // ------------------------------------------------------------------ opening and closing
    public void Open(Stations.Station s, ICar c)
    {
        at = s; car = c; tank = CarFuel.Of(c); pour = null; filled = waits = false; Fuelling.Paged = true; step = Amounts - 1; stood = c.transform.position;
        title.text = s.Title;
        int n = 0; fuel = Fuel.None;
        for (var f = Fuel.Petrol; f <= Fuel.Methane; f++)
        {
            if (n == Kinds || !s.Sells(f) || Fuels.Full(c.Spec, tank.sheet, f) <= 0f) continue;
            kinds[n].fuel = f; kinds[n].name.text = Fuels.Name(c.Spec, f);
            if (fuel == Fuel.None || Fuels.Share(c.Spec, tank.sheet, f) < Fuels.Share(c.Spec, tank.sheet, fuel) - 0.05f) fuel = f;      // the emptier one first
            n++;
        }
        for (int i = 0; i < Kinds; i++) { kinds[i].go.SetActive(i < n); if (i < n) Place(kinds[i].tap.transform, i, n, -540f, 112f); }
        if (car.Driver != null) car.Ignition = false;                      // nobody fills a running car
        Mark();
    }

    /// Away from the pump: what went in is paid, the engine starts.
    public void Close()
    {
        End();
        if (hose) Destroy(hose.gameObject);
        hose = null; waits = false; Fuelling.Back();
        if (car.Alive() && car.Driver != null && !Fuelling.Playing) car.Ignition = true;
        car = null;
    }

    // ------------------------------------------------------------------ choosing
    /// 5, 10 and 20 for a car, more for a bus, less for a small bottle.
    static int Step(int i, float full) => full > 100f ? new[] { 20, 50, 100 }[i] : full < 25f ? new[] { 3, 5, 10 }[i] : new[] { 5, 10, 20 }[i];

    float Room => Fuels.Room(car.Spec, tank.sheet, fuel);
    float Can => Fuels.For(car.Spec, fuel, Wallet.Money);
    float Wanted(int i) => i == Amounts - 1 ? Mathf.Min(Room, Can) : Step(i, Fuels.Full(car.Spec, tank.sheet, fuel));
    bool May(int i) { float a = Wanted(i); return a > 0.05f && a <= Room + 0.01f && a <= Can; }

    void Mark()
    {
        if (!May(step)) step = Amounts - 1;
        var s = car.Spec; string u = Fuels.Unit(fuel);
        for (int i = 0; i < Kinds; i++) kinds[i].tap.on = kinds[i].fuel == fuel;
        for (int i = 0; i < Amounts; i++)
        {
            bool may = May(i) && !Runs && !waits;
            amounts[i].on = i == step && May(i); amounts[i].label.color = may ? Color.white : new Color(1f, 1f, 1f, 0.30f);
            amounts[i].label.text = i == Amounts - 1 ? Can < Room ? "PULGA" : "TO‘LA" : Step(i, Fuels.Full(s, tank.sheet, fuel)) + " " + u;
        }
        unit.text = fuel == Fuel.Methane ? "M³" : "LITR"; per.text = fuel == Fuel.Methane ? "1 M³ NARXI" : "1 LITR NARXI";
        price.Show(Fuels.Price(s, fuel));
        money.text = Wallet.Som(Wallet.Money);
        if (Runs) Button("TO‘XTATISH", "close");
        else if (waits) Button("TEZROQ", "next");
        else if (filled) Button("KETDIK", "play");
        else if (May(step)) Button("QUYISH: " + Wallet.Som(Fuels.Cost(s, fuel, Wanted(step))), "poi_fuel");
        else Button(Room <= 0.05f ? "BAK TO‘LA, KETDIK" : "PUL YETMAYDI", Room <= 0.05f ? "play" : "lock");
        Count(true);
    }

    void Button(string text, string icon) { main.label.text = text; main.icon.sprite = Ui.Skin.Get(icon); }

    /// The numbers that run. all: also what is in the other stores.
    void Count(bool all = false)
    {
        sum.Show(pour != null ? pour.Cost : 0); litres.Show(pour != null ? Mathf.RoundToInt(pour.Done * 100f) : 0);
        foreach (var k in kinds)
        {
            if (!k.go.activeSelf || k.fuel != fuel && !all) continue;
            int now = Mathf.RoundToInt(Fuels.Left(car.Spec, tank.sheet, k.fuel));
            if (now == k.left && !all) continue;
            k.left = now; k.inside.text = $"{now} / {Fuels.Full(car.Spec, tank.sheet, k.fuel):0} {Fuels.Unit(k.fuel)}";
        }
    }

    // ------------------------------------------------------------------ filling
    void Press()
    {
        if (Runs) { End(); Mark(); return; }
        if (waits) { Fuelling.Hurry(); return; }
        if (filled || Room <= 0.05f) { Leave?.Invoke(); return; }
        if (!May(step)) { Sfx.Play2D("ui_back"); return; }
        if (!hose && !Fuelling.In(fuel))
        {
            filled = false; if (Fuelling.Bring(at, car, fuel)) { waits = true; Mark(); return; }
            hose = Hose.Pump(at, car);
        }
        Pour();
    }

    void Pour()
    {
        pour = Pouring.Pump(car.Spec, tank.sheet, fuel, Wanted(step));
        filled = false;
        Sfx.Play2D("pump_click", 0.8f);
        var sound = FindAnyObjectByType<AudioDirector>();
        hum.clip = sound && sound.bank ? sound.bank.Pick("pump") : null;
        if (hum.clip) { hum.volume = 0.5f; hum.Play(); }
        Mark();
    }

    /// It stops by itself or he stops it: he pays what went in.
    void End()
    {
        hum.Stop();
        if (pour == null || paid == pour) return;
        paid = pour; pour.Stop(); tank.Look();
        if (pour.Done <= 0f) return;
        Wallet.Pay(Math.Min(pour.Cost, Wallet.Money), "Yoqilg‘i");
        filled = true;
        Sfx.Play2D(Fuelling.In(fuel) ? "pump_stop" : "pump_end", 0.8f); Sfx.Play2D("cash", 0.8f);      // in "pump_end" one hears the nozzle going back too
    }
    Pouring paid;

    void Update()
    {
        if (car == null) return;
        if (!car.Alive() || car != Game.PlayerCar || Health.Down || (car.transform.position - stood).sqrMagnitude > Leash * Leash) { Leave?.Invoke(); return; }
        if (waits && (Fuelling.In(fuel) || !Fuelling.Comes(fuel)))
        {
            waits = false; if (!Fuelling.In(fuel)) hose = Hose.Pump(at, car);           // something came between: then it goes by itself
            Pour();
        }
        if (!Runs) return;
        bool over = pour.Step(Time.deltaTime); tank.Look();
        if (over) { End(); Mark(); } else Count();
    }
}
