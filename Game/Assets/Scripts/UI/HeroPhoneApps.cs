using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The other pages of the hero's phone: bank, tow truck, his cars, taxi, street races.
public partial class HeroPhone
{
    // ------------------------------------------------------------------ bank
    Text bankSom, fineTitle, fineWhy, noPay;
    GameObject fineCard;
    TapButton finePay;
    PhoneList pays;
    int shownPays = -1;

    void BuildBank(RectTransform t)
    {
        Head(t, "Bank", Aqua);
        bankSom = Say(t, "Money", -176, 62, Color.white, TextAnchor.MiddleLeft, 30, Width - 60, Ui.Skin.title);
        var f = Ui.Box(t, "Fine", Ui.Top, new Vector2(0, -322), new Vector2(Width - 56, 188)); fineCard = f.gameObject;
        Ui.Pic(f, "panel", Hex(0x5A1230));
        fineTitle = Ui.Label(Ui.Box(f, "Title", Ui.TopLeft, new Vector2(24, -36), new Vector2(380, 44), new Vector2(0, 0.5f)), "", 34, Color.white, TextAnchor.MiddleLeft, null, false);
        fineWhy = Ui.Label(Ui.Box(f, "Why", Ui.TopLeft, new Vector2(24, -74), new Vector2(380, 34), new Vector2(0, 0.5f)), "", 26, new Color(1, 1, 1, 0.75f), TextAnchor.MiddleLeft, Ui.Skin.text, false);
        finePay = Wide(f, -138, Color.white, Hex(0x5A1230), () => { if (PhoneOrders.PayFine()) { Sfx.Play2D("cash"); Toast.Say("Jarima to‘landi, sizni qidirishmayapti"); } Redraw(); }, 72);
        ((RectTransform)finePay.transform).sizeDelta = new Vector2(Width - 104, 72);
        finePay.label.text = "To‘lash";
        pays = PhoneList.Create(t, Width, Bar, 240, 88, PayRow, null);
        noPay = Say(t, "None", -300, 30, Ui.Dim, TextAnchor.MiddleLeft, 30, Width - 60, Ui.Skin.text); noPay.text = "Hali to‘lovlar yo‘q";
    }

    void LookBank(bool fresh)
    {
        string som = Wallet.Som(Wallet.Money);
        if (bankSom.text != som)                                  // a very rich man's number is smaller, so that all of it can be read
        {
            bankSom.fontSize = 62; bankSom.text = som;
            float w = bankSom.preferredWidth; if (w > Width - 64f) bankSom.fontSize = Mathf.FloorToInt(62f * (Width - 64f) / w);
        }
        bool fine = Wanted.Stars > 0;
        if (fineCard.activeSelf != fine || fresh)
        {
            fineCard.SetActive(fine);
            ((RectTransform)pays.transform).offsetMax = new Vector2(0, fine ? -440 : -240);
            shownPays = -1;
        }
        if (fine)
        {
            string no = PhoneOrders.NoFine();
            fineTitle.text = "Jarima: " + Wallet.Som(PhoneOrders.Fine);
            fineWhy.text = no ?? "To‘lasangiz, sizni qidirishmaydi";
            Enable(finePay, no == null);
        }
        int stamp = Ledger.Changes;
        if (stamp != shownPays) { shownPays = stamp; pays.Show(Ledger.All.Count, fresh); noPay.gameObject.SetActive(Ledger.All.Count == 0 && !fine); }
    }

    static void PayRow(PhoneList.Row r)
    {
        var l = Ledger.All[r.index];
        if (r.icon.gameObject.activeSelf)                         // no pictures in this list: the words begin at the edge
        {
            r.icon.gameObject.SetActive(false);
            ((RectTransform)r.name.transform).anchoredPosition = new Vector2(30, 15); ((RectTransform)r.note.transform).anchoredPosition = new Vector2(30, -19);
        }
        r.value.text = (l.som > 0 ? "+" : "−") + (System.Math.Abs(l.som) < 10000000 ? Wallet.Som(System.Math.Abs(l.som)).Replace(" so‘m", "") : Wallet.Short(System.Math.Abs(l.som)));
        r.value.color = l.som > 0 ? Aqua : Ui.White;
        Ui.Fit(r.name, l.what, Width - 90 - r.value.preferredWidth); r.note.text = Ledger.When(l);
    }

    // ------------------------------------------------------------------ tow truck
    Text towCar, towState, towWhy;
    TapButton towShop, towFuel;
    Text towShopNote, towFuelNote;

    void BuildTow(RectTransform t)
    {
        Head(t, "Evakuator", Orange);
        Ui.Icon(Ui.Box(t, "Spot", Ui.Top, new Vector2(0, -224), Vector2.zero), "tow", Vector2.zero, 190, Color.white);
        towCar = Say(t, "Car", -346, 42, Color.white, TextAnchor.MiddleCenter, 30, Width - 60, Ui.Skin.title);
        towState = Say(t, "State", -390, 30, Ui.Dim, TextAnchor.MiddleCenter, 30, Width - 60, Ui.Skin.text);
        towShop = Choice(t, -484, "poi_service", "Ustaxonaga", out towShopNote, () => Tow(true));
        towFuel = Choice(t, -622, "poi_fuel", "Yoqilg‘i quyishga", out towFuelNote, () => Tow(false));
        towWhy = Say(t, "Why", -742, 30, Cream, TextAnchor.UpperCenter, 38, Width - 76, Ui.Skin.text);
        ((RectTransform)towWhy.transform).pivot = new Vector2(0, 1); towWhy.horizontalOverflow = HorizontalWrapMode.Wrap;
    }

    TapButton Choice(RectTransform t, float y, string icon, string name, out Text note, System.Action act)
    {
        var b = Wide(t, y, Quiet, Color.white, act, 122);
        b.icon = Ui.Icon(Ui.Box(b.transform, "Spot", Ui.Left, new Vector2(60, 0), Vector2.zero), icon, Vector2.zero, 62, Color.white);
        b.label.text = name; b.label.alignment = TextAnchor.MiddleLeft; b.label.fontSize = 36;
        var l = (RectTransform)b.label.transform; l.offsetMin = new Vector2(112, 40); l.offsetMax = new Vector2(-16, -6);
        note = Ui.Label(Ui.Fill(b.transform, "Note", 112, 12, 16, 66), "", 27, Color.white, TextAnchor.MiddleLeft, Ui.Skin.text, false);
        return b;
    }

    static readonly Color Quiet = Hex(0x3B2450);

    /// The choice he needs now stands out.
    static void Need(TapButton b, Text note, bool on)
    {
        b.GetComponent<Image>().color = on ? Orange : Quiet;
        b.label.color = b.icon.color = on ? Night : Color.white; note.color = on ? Hex(0x54200E) : Fade(Color.white, 0.62f);
    }

    void LookTow()
    {
        var c = Evacuator.Meant(); string no = Evacuator.No(c);
        bool there = c.Alive();
        towCar.text = there ? c.Spec.displayName : "Mashina yo‘q"; towState.text = "";
        if (there)
        {
            var f = CarFuel.Of(c); var now = f.Now; var harm = CarDamage.Of(c);
            towState.text = (now == Fuel.None ? Fuels.Stuck(c.Spec, f.sheet) ? "Yoqilg‘i tugagan" : "Batareya tugagan, generatorni yoqing" : Fuels.Name(c.Spec, now) + " " + Mathf.RoundToInt(100f * Fuels.Level(c.Spec, f.sheet)) + "%") + (harm && harm.Pieces && harm.Pieces.Any ? ", shikastlangan" : "");
            var shop = Evacuator.Shop(c.transform.position); var fill = Evacuator.Where(c);
            string price = Evacuator.Cost > 0 ? Wallet.Som(Evacuator.Cost) : "bepul";
            towShopNote.text = shop != null ? Far(Vector3.Distance(shop.pos, c.transform.position)) + ", " + price : "";
            towFuelNote.text = fill != null ? Far(Vector3.Distance(fill.at, c.transform.position)) + ", " + price : "";
            bool dry = Fuels.Stuck(c.Spec, f.sheet) || Fuels.Level(c.Spec, f.sheet) < 0.12f && !(Fuels.Hybrid(c.Spec) && Fuels.Left(c.Spec, f.sheet, Fuel.Petrol) > 0f);
            Need(towFuel, towFuelNote, dry); Need(towShop, towShopNote, !dry && harm && harm.Hurt);
            towFuel.label.text = fill != null && fill.charges ? "Zaryadlashga" : "Yoqilg‘i quyishga"; towFuel.icon.sprite = Ui.Skin.Get(fill != null && fill.charges ? "poi_charge" : "poi_fuel");
        }
        towShop.gameObject.SetActive(there); towFuel.gameObject.SetActive(there);
        Enable(towShop, no == null && there && Evacuator.Shop(c.transform.position) != null); Enable(towFuel, no == null);
        towWhy.text = no ?? "Evakuator mashinangizni ham, sizni ham olib boradi";
    }

    void Tow(bool shop)
    {
        var c = Evacuator.Meant(); if (Evacuator.No(c) != null) { Redraw(); return; }
        bool walks = Game.Mode == PlayerMode.OnFoot;
        Close(true);
        Curtain?.Invoke("tow", "Evakuator yo‘lda", () =>
        {
            if (!c.Alive() || Health.Down || Evacuator.No(c) != null) return;
            string said = shop ? Evacuator.ToShop(c) : Evacuator.Bring(c);
            if (walks) PutHero?.Invoke(c.transform.position - c.transform.right * (c.Spec.size.x * 0.5f + 1.1f), c.transform.eulerAngles.y);
            if (said != null) Toast.Say(said);
        });
    }

    // ------------------------------------------------------------------ his cars
    PhoneList cars;
    OwnCar picked;
    RectTransform carCard;
    Text carWhy;
    TapButton carBring, carShow;

    void BuildCars(RectTransform t)
    {
        Head(t, "Mashinam", Violet);
        cars = PhoneList.Create(t, Width, Bar + 214, 140, 104, CarRow, i => { picked = MyCars.All[i]; Redraw(); });
        carCard = Ui.Fill(t, "Card"); carCard.anchorMax = new Vector2(1, 0); carCard.sizeDelta = new Vector2(0, 214); carCard.pivot = new Vector2(0.5f, 0f); carCard.anchoredPosition = new Vector2(0, Bar);
        Ui.Pic(carCard, "white", Hex(0x24124A), true);
        carWhy = Ui.Label(Ui.Box(carCard, "Why", Ui.Top, new Vector2(0, -30), new Vector2(Width - 60, 36)), "", 28, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.text, false);
        carBring = Wide(carCard, -94, Violet, Color.white, () => { if (PhoneOrders.Order(picked, There(picked))) { Sfx.Play2D("cash"); Toast.Say("Haydovchi mashinangizni olib kelyapti"); } Redraw(); }, 76);
        carShow = Wide(carCard, -172, Hex(0x463070), Color.white, () => { if (Stands(picked, out var at)) { Radar.Gps.SetTarget(at); Toast.Say("Yo‘l xaritada ko‘rsatildi"); } }, 64);
        carShow.label.text = "Yo‘lini ko‘rsatish"; carShow.label.fontSize = 30;
    }

    static ICar There(OwnCar o) => HomeGarage.Instance ? HomeGarage.Instance.Of(o) : null;

    /// Where his car is: in the street, or in its garage.
    static bool Stands(OwnCar o, out Vector3 at)
    {
        var c = There(o); at = c.Alive() ? c.transform.position : Vector3.zero;
        return c.Alive() || o != null && HomeGarage.Instance && HomeGarage.Instance.PlaceOf(o.place, out at, out _);
    }

    void LookCars(bool fresh)
    {
        if (picked == null || MyCars.Spec(picked) == null || !Mine(picked)) picked = MyCars.All.Count > 0 ? MyCars.Now ?? MyCars.All[0] : null;
        cars.Show(MyCars.All.Count, fresh);
        carCard.gameObject.SetActive(picked != null);
        if (picked == null) return;
        var c = There(picked); string no = PhoneOrders.NoFetch(picked, c);
        bool near = c.Alive() && Game.Focus && Vector3.Distance(c.transform.position, Game.Focus.position) < 60f;
        carWhy.text = no ?? (near ? "Mashina yaqin joyda turibdi" : "Haydovchi mashinani yoningizga keltiradi");
        carBring.label.text = "Keltirish: " + Wallet.Som(PhoneOrders.Fetch);
        Enable(carBring, no == null && !near); Enable(carShow, c != Game.PlayerCar && Stands(picked, out _));
    }

    static bool Mine(OwnCar o) { foreach (var c in MyCars.All) if (c == o) return true; return false; }

    void CarRow(PhoneList.Row r)
    {
        var o = MyCars.All[r.index]; var s = MyCars.Spec(o); var c = There(o);
        r.icon.sprite = Ui.Skin.Get("car"); r.icon.color = Color.Lerp(o.paint, Color.white, 0.25f);
        r.back.color = o == picked ? Fade(Violet, 0.42f) : Color.clear;
        string where = PhoneOrders.Coming == o ? "yo‘lda" : !c.Alive() ? "garajda" : c == Game.PlayerCar ? "siz shu mashinadasiz" : Game.Focus ? Far(Vector3.Distance(c.transform.position, Game.Focus.position)) + " narida" : "";
        r.name.text = s ? s.displayName : o.car; r.note.text = Plates.Pretty(o.plate) + ", " + where; r.value.text = "";
    }

    // ------------------------------------------------------------------ taxi
    PhoneList stops;
    List<PhoneOrders.Stop> places = new List<PhoneOrders.Stop>();
    RectTransform work;
    TapButton workKey;
    Text taxiWhy;

    void BuildTaxi(RectTransform t)
    {
        Head(t, "Taksi", Sun);
        taxiWhy = Say(t, "Why", -150, 30, Ui.White, TextAnchor.MiddleLeft, 30, Width - 60, Ui.Skin.text);
        stops = PhoneList.Create(t, Width, Bar, 186, 96, StopRow, i => Ride(places[i]));
        work = Ui.Fill(t, "Work");
        Ui.Icon(Ui.Box(work, "Spot", Ui.Top, new Vector2(0, -300), Vector2.zero), "taxi", Vector2.zero, 190, Sun);
        var words = Ui.Label(Ui.Box(work, "Words", Ui.Top, new Vector2(0, -440), new Vector2(Width - 76, 200), new Vector2(0.5f, 1f)), "Mijozni oling, manziliga eltib qo‘ying va pul ishlang. Ohista haydasangiz, choychaqa ham berishadi", 32, Ui.White, TextAnchor.UpperCenter, Ui.Skin.text, false);
        words.horizontalOverflow = HorizontalWrapMode.Wrap; words.lineSpacing = 1.05f;
        workKey = Wide(work, -700, Sun, Night, () => { Close(); TaxiPressed?.Invoke(); }, 96);
    }

    void LookTaxi(bool fresh)
    {
        bool drives = Game.Mode == PlayerMode.Driving;
        work.gameObject.SetActive(drives); stops.gameObject.SetActive(!drives); taxiWhy.gameObject.SetActive(!drives);
        if (drives) { bool on = TaxiOn != null && TaxiOn(); workKey.label.text = on ? "Ishni tugatish" : "Taksichi bo‘lib ishlash"; return; }
        string no = PhoneOrders.NoRide(0);
        taxiWhy.text = no ?? "Qayerga boramiz?";
        if (fresh) places = Game.Focus ? PhoneOrders.Stops(Game.Roads, Game.Focus.position, HomeAt?.Invoke(), Radar.Gps.Active ? Radar.Gps.Target : (Vector3?)null) : places;
        stops.Show(places.Count, fresh);
    }

    static void StopRowIcon(PhoneList.Row r, PhoneOrders.Stop s) { r.icon.sprite = Ui.Skin.Get(s.mark ? "pin" : TownPlaces.Of(s.kind).icon); r.icon.color = Sun; }

    void StopRow(PhoneList.Row r)
    {
        var s = places[r.index]; StopRowIcon(r, s);
        r.name.text = s.name; r.note.text = (s.place != "" ? s.place + ", " : "") + Far(s.metres);
        r.value.text = Wallet.Som(s.som).Replace(" so‘m", ""); r.value.color = Wallet.Money < s.som ? Ui.Red : Ui.White;
    }

    // ------------------------------------------------------------------ street races
    PhoneList meets; Text meetWhy;
    readonly List<RoadNetwork.Poi> starts = new List<RoadNetwork.Poi>();

    void BuildRaces(RectTransform t)
    {
        Head(t, "Poyga", Hex(0x2E6BFF));
        meetWhy = Say(t, "Why", -150, 30, Ui.White, TextAnchor.MiddleLeft, 30, Width - 60, Ui.Skin.text);
        meets = PhoneList.Create(t, Width, Bar, 186, 132, MeetRow, i => { Radar.Gps.SetTarget(starts[i].pos); Sfx.Play2D("ui_ok", 0.7f); Toast.Say("Start joyi xaritada ko‘rsatildi"); });
    }

    void LookRaces(bool fresh)
    {
        meetWhy.text = Races.Open(DayClock.Hour) ? "Poygachilar yig‘ildi" : "Poygalar 20:00 dan tonggacha";
        starts.Clear(); if (Game.Roads) foreach (var p in Game.Roads.pois) if (Races.At(p) != null) starts.Add(p);
        starts.Sort((a, b) => Races.At(a).fee.CompareTo(Races.At(b).fee)); meets.Show(starts.Count, fresh);
    }

    void MeetRow(PhoneList.Row r)
    {
        var p = starts[r.index]; var race = Races.At(p); bool won = RaceBook.Best(race.id, out int place, out float time);
        r.icon.sprite = Ui.Skin.Get("poi_race"); r.icon.color = won && place == 1 ? Sun : Color.white;
        r.name.text = race.name; r.note.text = (Game.Focus ? Far(Vector3.Distance(p.pos, Game.Focus.position)) + ", " : "") + (won ? $"{place}-o‘rin, {RaceBook.Say(time)}" : "kirish " + Wallet.Short(race.fee));
        r.value.text = Wallet.Short(race.prize); r.value.color = Sun;
    }

    void Ride(PhoneOrders.Stop s)
    {
        string no = PhoneOrders.NoRide(s.som);
        if (no != null) { Sfx.Play2D("ui_back"); Toast.Say(no); return; }
        Close(true);
        Curtain?.Invoke("taxi", "Taksi yo‘lda", () =>
        {
            if (!PhoneOrders.Go(s)) return;
            PutHero?.Invoke(s.at, s.yaw);
            Toast.Say(s.name + ", soat " + DayClock.Text);
        });
    }
}
