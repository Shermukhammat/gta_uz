using UnityEngine;
using UnityEngine.UI;

/// The fuel beside the speed: eight cells that go out one after the other, and the number. The thin bar is the other store on board (the petrol of
/// a hybrid or of a car with gas). A tap shows the way to the nearest place that has something for this car. A car with gas has a button above it
/// that changes between gas and petrol, a hybrid one that starts its generator.
public class FuelGauge : MonoBehaviour
{
    static readonly Color Out = new Color(1f, 1f, 1f, 0.13f), Filling = new Color(0.10f, 0.83f, 0.77f);
    readonly Image[] cells = new Image[FuelWatch.Cells];
    FuelWatch watch = new FuelWatch();
    Image icon;
    Text amount, kind;
    RectTransform thin;
    GameObject second, change, generator;
    Image plate, sign; Text word;                                 // of the generator's button
    ICar car; CarFuel fuel;
    Fuel shown; int lit = -1, number = -1; float beside = -1f, quiet;
    Color colour;
    Stations.Station way;

    public static FuelGauge Create(Transform speed)
    {
        var box = Ui.Box(speed, "Fuel", Ui.Right, new Vector2(8, 0), new Vector2(112, 150), new Vector2(0, 0.5f));
        var g = box.gameObject.AddComponent<FuelGauge>();
        g.Build(box);
        return g;
    }

    void Build(RectTransform box)
    {
        Ui.Pic(Ui.Fill(box, "Back"), "panel", new Color(0.02f, 0.035f, 0.05f, 0.45f), true);
        gameObject.AddComponent<TapButton>().Tapped = ShowWay;
        for (int i = 0; i < cells.Length; i++) cells[i] = Ui.Pic(Ui.Box(box, "Cell", Ui.BottomLeft, new Vector2(16, 17 + i * 14.8f), new Vector2(26, 11.5f), new Vector2(0, 0)), "white", Out);
        var bar = Ui.Box(box, "Second", Ui.BottomLeft, new Vector2(46, 17), new Vector2(5, 115), new Vector2(0, 0));
        Ui.Pic(bar, "white", Out); second = bar.gameObject;
        thin = Ui.Fill(bar, "Fill"); thin.pivot = new Vector2(0.5f, 0f); Ui.Pic(thin, "white", Ui.Dim);
        icon = Ui.Icon(box, "poi_fuel", new Vector2(24, 34), 46, Ui.White);
        amount = Ui.Label(Ui.Box(box, "Amount", Ui.Center, new Vector2(24, -24), new Vector2(64, 44)), "", 38, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        kind = null;
        var chip = Ui.Box(box, "Change", Ui.Top, new Vector2(0, 7), new Vector2(112, 52), new Vector2(0.5f, 0));
        Ui.Pic(chip, "chip", new Color(0.02f, 0.035f, 0.05f, 0.62f), true);
        chip.gameObject.AddComponent<TapButton>().Tapped = Change;
        Ui.Icon(chip, "swap", new Vector2(-37, 0), 26, Ui.Dim);
        kind = Ui.Label(Ui.Fill(chip, "Text", 34, 0, 6, 0), "", 26, Color.white, TextAnchor.MiddleCenter);
        change = chip.gameObject;
        var key = Ui.Box(box, "Generator", Ui.TopRight, new Vector2(0, 8), new Vector2(262, 66), new Vector2(1f, 0));
        plate = Ui.Pic(key, "chip", Dark, true); var tap = key.gameObject.AddComponent<TapButton>(); tap.Tapped = Generate; tap.sound = null;
        sign = Ui.Icon(key, "engine", new Vector2(-98, 0), 40, Ui.White);
        word = Ui.Label(Ui.Fill(key, "Text", 62, 0, 10, 0), "GENERATOR", 28, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title); tap.label = word;
        generator = key.gameObject; generator.SetActive(false);
    }
    static readonly Color Dark = new Color(0.02f, 0.035f, 0.05f, 0.62f), Ink = new Color(0.02f, 0.10f, 0.11f), Amber = new Color(1f, 0.66f, 0.16f);

    /// Every frame, for the car the player drives.
    public void Show(ICar c)
    {
        if (c != car || !fuel)
        {
            car = c; fuel = CarFuel.Of(c);
            watch = new FuelWatch(); quiet = Time.unscaledTime + 3.5f;              // first the name of the car
            lit = number = -1; beside = -1f; way = null;
        }
        var s = c.Spec; var t = fuel.sheet;
        var f = FuelWatch.Shown(s, t); var other = FuelWatch.Beside(s, t);
        if (f != shown || lit < 0)
        {
            shown = f; number = -1;
            icon.sprite = Ui.Skin.Get(f == Fuel.Power ? "bolt" : f == Fuel.Petrol ? "poi_fuel" : "gas_bottle");
            amount.fontSize = f == Fuel.Methane ? 31 : 38;              // its unit is longer
        }
        if (Time.unscaledTime > quiet) Tell(watch.Step(FuelWatch.Until(s, t)));

        bool hybrid = Fuels.Hybrid(s), fills = Chargers.Fills(c) || hybrid && fuel.Generator;
        var now = fills ? Filling : watch.Low ? Ui.Red : Ui.White;
        if (fills || watch.VeryLow) now.a = 0.62f + 0.38f * Mathf.Sin(Time.unscaledTime * (fills ? 4f : 9f));
        int n = FuelWatch.Lit(Fuels.Share(s, t, f));
        if (n != lit || now != colour)
        {
            lit = n; colour = now; icon.color = fills || watch.Low ? now : Ui.White;
            for (int i = 0; i < cells.Length; i++) cells[i].color = i < n ? now : Out;
        }
        int k = FuelWatch.Amount(s, t, f);
        if (k != number) { number = k; amount.text = k + (f == Fuel.Methane ? "<size=20>" : "<size=22>") + (f == Fuel.Power ? "%" : " " + FuelWatch.Unit(f)) + "</size>"; }

        if (second.activeSelf != (other != Fuel.None)) second.SetActive(other != Fuel.None);
        if (other != Fuel.None) { float share = Fuels.Share(s, t, other); if (Mathf.Abs(share - beside) > 0.004f) { beside = share; thin.localScale = new Vector3(1f, share, 1f); } }
        bool gas = Fuels.Gas(t) != Fuel.None;
        if (change.activeSelf != gas) change.SetActive(gas);
        if (gas) { string word = f == Fuel.Petrol ? "Benzin" : Fuels.Name(s, f); if (kind.text != word) kind.text = word; }

        if (generator.activeSelf != hybrid) generator.SetActive(hybrid);
        if (hybrid)
        {
            // Lit while it runs; it asks to be pressed when the battery is low.
            bool on = fuel.Generator, asks = !on && watch.Low && Fuels.Left(s, t, Fuel.Petrol) > 0f && Mathf.Repeat(Time.unscaledTime, 0.9f) < 0.5f;
            plate.color = on ? Filling : asks ? Amber : Dark; sign.color = word.color = on || asks ? Ink : Ui.White;
            if (fuel.Stopped != CarFuel.Halt.None) { Toast.Say(fuel.Stopped == CarFuel.Halt.Full ? "Batareya to‘ldi, generator o‘chdi" : "Benzin tugadi, generator o‘chdi"); fuel.Stopped = CarFuel.Halt.None; }
        }

        if (way != null && Radar.Gps.Active && (way.at - c.transform.position).sqrMagnitude < 22f * 22f) { Radar.Gps.Clear(); way = null; }      // the taxi sets its own way again
    }

    void Tell(FuelWatch.Note what) { string say = FuelWatch.Words(what, car.Spec, fuel.sheet); if (say != null) Toast.Say(say); }

    void Generate()
    {
        if (!fuel) return;
        string say = fuel.Toggle(); if (say == null) return;
        Sfx.Play2D(fuel.Generator ? "ui_ok" : "ui_back"); Toast.Say(say);
    }

    void ShowWay()
    {
        if (!fuel) return;
        way = Stations.Nearest(car.transform.position, car.Spec, fuel.sheet);
        if (way == null) return;
        Radar.Gps.SetTarget(way.at);
        Toast.Say(way.Title + "ga yo‘l");
    }

    /// Gas or petrol: only while the other one is not empty.
    void Change()
    {
        if (!fuel) return;
        var s = car.Spec; var t = fuel.sheet; bool to = !t.onPetrol;
        if (Fuels.Left(s, t, to ? Fuel.Petrol : Fuels.Gas(t)) <= 0f) { Toast.Say(to ? "Benzin tugagan" : "Gaz tugagan"); return; }
        t.onPetrol = to; fuel.Look();
    }
}
