using UnityEngine;
using UnityEngine.UI;

/// The pages at the pumps and in the repair shop.
public partial class Menus
{
    // ------------------------------------------------------------------ pumps
    PumpPage pump;

    public void ShowPump(Stations.Station s, ICar c)
    {
        if (!pump)
        {
            var t = NewPage(Page.Pump); t.SetActive(false);
            BackButton(t.transform, LeavePump);
            pump = t.AddComponent<PumpPage>(); pump.Build((RectTransform)t.transform); pump.Leave = LeavePump;
        }
        Go(Page.Pump); pump.Open(s, c);
    }

    void LeavePump() => Go(Page.None);                       // Go closes it

    // ------------------------------------------------------------------ repair shop: whole again, or on gas
    class WorkCard { public RectTransform box; public Text name, about, price; public TapButton act; public readonly Text[] fact = new Text[3], value = new Text[3]; public CanvasGroup group; }
    WorkCard mendCard; readonly WorkCard[] gasCards = new WorkCard[2];
    Text workMoney, workCar;
    ICar worked;

    public void ShowWorkshop(ICar c)
    {
        if (mendCard == null) BuildWorkshop();
        worked = c; MarkWork();
        back = Page.None;
        Go(Page.Shop); Game.SetPaused(true);
    }

    void BuildWorkshop()
    {
        var t = NewPage(Page.Shop).transform;
        t.gameObject.SetActive(false);
        Ui.Pic(Ui.Fill(t, "Shade"), "white", new Color(0.01f, 0.02f, 0.03f, 0.55f));
        BackButton(t, Hide);
        workCar = Title(t, "USTAXONA");
        workMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        mendCard = NewWork(t, -1, "poi_service", "TA’MIRLASH", MendHere);
        gasCards[0] = NewWork(t, 0, "gas_bottle", "PROPAN", () => FitGas(Fuel.Propane));
        gasCards[1] = NewWork(t, 1, "gas_bottle", "METAN", () => FitGas(Fuel.Methane));
    }

    static WorkCard NewWork(Transform t, int place, string icon, string name, System.Action tap)
    {
        var c = new WorkCard();
        var p = c.box = Ui.Panel(t, name, Ui.Center, new Vector2(place * 536f, -50), new Vector2(510, 740), Ui.GlassDark);
        c.group = p.gameObject.AddComponent<CanvasGroup>();
        Ui.Pic(Ui.Box(p, "Icon", Ui.Top, new Vector2(0, -98), new Vector2(116, 116)), icon, Ui.White).preserveAspect = true;
        c.name = Ui.Label(Ui.Box(p, "Name", Ui.Top, new Vector2(0, -198), new Vector2(470, 64)), name, 54, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        c.about = Ui.Label(Ui.Box(p, "About", Ui.Top, new Vector2(0, -288), new Vector2(430, 96)), "", 29, Ui.Dim, TextAnchor.MiddleCenter, Ui.Skin.text);
        c.about.horizontalOverflow = HorizontalWrapMode.Wrap;
        for (int i = 0; i < 3; i++)
        {
            float y = -384 - i * 50;
            c.fact[i] = Ui.Label(Ui.Box(p, "Fact", Ui.TopLeft, new Vector2(42, y), new Vector2(230, 40), new Vector2(0, 0.5f)), "", 31, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
            c.value[i] = Ui.Label(Ui.Box(p, "Value", Ui.TopRight, new Vector2(-42, y), new Vector2(230, 40), new Vector2(1, 0.5f)), "", 34, Color.white, TextAnchor.MiddleRight);
        }
        c.price = Ui.Label(Ui.Box(p, "Price", Ui.Bottom, new Vector2(0, 160), new Vector2(470, 56)), "", 46, Ui.Warm, TextAnchor.MiddleCenter, Ui.Skin.title);
        c.act = Ui.Slant(p, name, Ui.Bottom, new Vector2(0, 74), new Vector2(446, 108), tap, true, icon, 44);
        return c;
    }

    void MarkWork()
    {
        var s = worked.Spec; var fuel = CarFuel.Of(worked); var harm = CarDamage.Of(worked).Save(); long bill = RepairShop.Bill(worked);
        workMoney.text = Wallet.Som(Wallet.Money);
        workCar.text = "USTAXONA: " + s.displayName.ToUpperInvariant();
        string faults = CarWorth.Faults(harm, CarWorth.PartsOf(s));
        mendCard.about.text = bill == 0 ? "Mashina butun, ta’mir shart emas" : faults == "" ? "Mayda shikastlar bor" : "Almashtirish kerak: " + faults;
        Fact(mendCard, 0, "Holati", Mathf.RoundToInt(harm.health) + "%"); Fact(mendCard, 1, "Dvigatel", Mathf.RoundToInt(harm.engine) + "%"); Fact(mendCard, 2, "", "");
        mendCard.price.text = bill > 0 ? Wallet.Som(bill) : "";
        Say(mendCard.act, bill == 0 ? "MASHINA SOZ" : "TA’MIRLASH", 44, bill == 0 ? "check" : Wallet.Money < bill ? "lock" : "poi_service");
        mendCard.group.alpha = bill == 0 ? 0.55f : 1f;
        for (int i = 0; i < 2; i++)
        {
            var gas = i == 0 ? Fuel.Propane : Fuel.Methane; var c = gasCards[i]; bool may = Fuels.CanFit(s), has = fuel.sheet.kit == (int)gas;
            var with = new FuelSheet { kit = (int)gas };
            c.about.text = !may ? s.tank <= 0f ? "Elektromobilga gaz kerak emas" : "Bu dvigatelga gaz qo‘yib bo‘lmaydi" : gas == Fuel.Propane ? "42 litrli ballon yukxonada turadi. Benzin baki ham qoladi" : "Eng arzon yo‘l. Dvigatel biroz kuchsizroq. Benzin baki ham qoladi";
            Fact(c, 0, "Bir daqiqa yurish", may ? Wallet.Short(Round(Fuels.MinuteCost(s, with, gas))) : ""); Fact(c, 1, "Benzinda", may ? Wallet.Short(Round(Fuels.MinuteCost(s, with, Fuel.Petrol))) : "");
            Fact(c, 2, "To‘la ballonda", may ? $"+{Fuels.Minutes(s, with, gas):0} daqiqa" : "");
            c.price.text = may && !has ? Wallet.Som(Fuels.KitPrice(gas)) : "";
            Say(c.act, has ? "O‘RNATILGAN" : may ? "O‘RNATISH" : "MUMKIN EMAS", 44, has ? "check" : may && Wallet.Money >= Fuels.KitPrice(gas) ? "key" : "lock");
            c.group.alpha = may ? 1f : 0.45f;
        }
    }

    static long Round(float som) => (long)(som / 100f) * 100;
    static void Fact(WorkCard c, int i, string name, string value) { c.fact[i].text = name; c.value[i].text = value; }

    void MendHere()
    {
        if (!worked.Alive()) return;
        long bill = RepairShop.Bill(worked); if (bill == 0) return;
        if (!RepairShop.Mend(worked)) { Lack(bill); return; }
        Done(worked.Spec.displayName + " ta’mirlandi");
    }

    void FitGas(Fuel gas)
    {
        if (!worked.Alive() || !Fuels.CanFit(worked.Spec) || CarFuel.Of(worked).sheet.kit == (int)gas) return;
        if (!RepairShop.Fit(worked, gas)) { Lack(Fuels.KitPrice(gas)); return; }
        Done(gas == Fuel.Propane ? "Propan o‘rnatildi, ballon yarim to‘la" : "Metan o‘rnatildi, ballon yarim to‘la");
    }

    static void Lack(long som) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + Wallet.Som(som - Wallet.Money) + " kerak"); }
    void Done(string what) { Sfx.Play2D("wrench"); Sfx.Play2D("cash", 0.7f); Toast.Say(what); MarkWork(); }
}
