using System;
using UnityEngine;
using UnityEngine.UI;

/// Buying: the gun shop, and prices on the car page (the showroom uses the same page).
public partial class Menus
{
    /// A car was bought or chosen in the showroom: GameFlow lets the player drive it away.
    public Action<CarSpec> DroveOff;
    /// The player leaves the showroom without a car.
    public Action LeftShowroom;

    bool showroom;
    Text carsTitle, carPrice, carMoney;

    // ------------------------------------------------------------------ cars
    void BuildPrice(Transform t)
    {
        carPrice = Ui.Label(Ui.Box(t, "Price", Ui.BottomRight, new Vector2(-94, 378), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 54, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        carMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        BuildPlate(t);
    }

    void MarkPrice()
    {
        carPlate.Show(MyCars.Plate(Current));
        bool mine = MyCars.Has(Current);
        carPrice.text = mine ? "" : TaxiJob.Som(Current.price);
        carMoney.text = !mine || showroom ? TaxiJob.Som(Wallet.Money) : "";
        pick.label.text = mine ? showroom ? "HAYDASH" : "TANLASH" : "SOTIB OLISH";
        pick.label.fontSize = mine ? 62 : 50;
        pick.icon.sprite = Ui.Skin.Get(mine ? "check" : Wallet.Money >= Current.price ? "key" : "lock");
    }

    void PickCar()
    {
        if (!MyCars.Has(Current))
        {
            int price = Current.price;
            if (!MyCars.Buy(Current)) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + TaxiJob.Som(price - Wallet.Money) + " kerak"); return; }
            Sfx.Play2D("cash");
            Toast.Say("Tabriklaymiz! " + Current.displayName + " endi sizniki");
        }
        Settings.CarId = Current.id;
        if (showroom) { showroom = false; Go(Page.None); DroveOff?.Invoke(Current); return; }
        ShowCar();
        Go(Page.Home);
    }

    /// The door of the showroom. The world goes on, the car stands on the showroom's place (GameFlow).
    public void ShowShowroom() { showroom = true; carsTitle.text = "AVTOSALON"; Go(Page.Cars); }

    void LeaveCars()
    {
        if (PlateOpen) { ClosePlate(); return; }
        if (!showroom) { Go(Page.Home); return; }
        showroom = false; carsTitle.text = "MASHINALAR";
        Go(Page.None); LeftShowroom?.Invoke();
    }

    // ------------------------------------------------------------------ guns
    class GunCard { public WeaponSpec gun; public Text price; public TapButton buy; }
    GunCard[] cards;
    Text gunMoney;

    public void ShowGuns()
    {
        if (cards == null) BuildGuns();
        foreach (var c in cards) MarkGun(c);
        back = Page.None;
        Go(Page.Guns); Game.SetPaused(true);
    }

    void BuildGuns()
    {
        var t = NewPage(Page.Guns).transform;
        t.gameObject.SetActive(false);
        Ui.Pic(Ui.Fill(t, "Shade"), "white", new Color(0.01f, 0.02f, 0.03f, 0.62f));
        BackButton(t, Hide);
        Title(t, "OVCHI");
        gunMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        var all = Arsenal.All;
        cards = new GunCard[all.Length];
        float hit = 1f, rate = 1f, far = 1f;
        foreach (var w in all) { hit = Mathf.Max(hit, w.damage * w.pellets); rate = Mathf.Max(rate, w.perSecond); far = Mathf.Max(far, w.range); }
        for (int i = 0; i < all.Length; i++)
        {
            var w = all[i];
            var p = Ui.Panel(t, w.id, Ui.Center, new Vector2((i - (all.Length - 1) * 0.5f) * 446f, -50), new Vector2(424, 720), Ui.GlassDark);
            var pic = Ui.Pic(Ui.Box(p, "Icon", Ui.Top, new Vector2(0, -124), new Vector2(340, 150)), "gun_" + w.id, Ui.White);
            if (w.icon) pic.sprite = w.icon;
            pic.preserveAspect = true;
            Ui.Label(Ui.Box(p, "Name", Ui.Top, new Vector2(0, -246), new Vector2(390, 64)), w.displayName, 48, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
            var blurb = Ui.Label(Ui.Box(p, "Blurb", Ui.Top, new Vector2(0, -322), new Vector2(370, 84)), w.blurb, 27, Ui.Dim, TextAnchor.UpperCenter, Ui.Skin.text);
            blurb.horizontalOverflow = HorizontalWrapMode.Wrap;
            Bar(p, "Kuch", -412, w.damage * w.pellets / hit); Bar(p, "Tezlik", -460, w.perSecond / rate); Bar(p, "Masofa", -508, w.range / far);
            var c = cards[i] = new GunCard { gun = w };
            c.price = Ui.Label(Ui.Box(p, "Price", Ui.Bottom, new Vector2(0, 148), new Vector2(390, 50)), "", 38, Ui.Warm, TextAnchor.MiddleCenter, Ui.Skin.title);
            c.buy = Ui.Slant(p, "OLISH", Ui.Bottom, new Vector2(0, 68), new Vector2(372, 100), () => BuyGun(c), true, "key", 44);
        }
    }

    static void Bar(Transform p, string name, float y, float k)
    {
        Ui.Label(Ui.Box(p, name, Ui.Top, new Vector2(-116, y), new Vector2(140, 36)), name, 27, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
        var b = Ui.Box(p, "Bar", Ui.Top, new Vector2(70, y), new Vector2(210, 10));
        Ui.Pic(b, "white", new Color(1, 1, 1, 0.15f));
        var f = Ui.Box(b, "Fill", Ui.Left, Vector2.zero, new Vector2(210, 10), new Vector2(0, 0.5f));
        Ui.Pic(f, "white", Ui.Accent);
        f.localScale = new Vector3(Mathf.Clamp(k, 0.06f, 1f), 1, 1);
    }

    void MarkGun(GunCard c)
    {
        bool own = Arsenal.Owns(c.gun);
        c.price.text = own ? $"{Arsenal.AmmoOf(c.gun)} ta o‘q bor" : TaxiJob.Som(c.gun.price);
        c.buy.label.text = own ? $"+{c.gun.ammoPack} O‘Q  {c.gun.ammoPrice / 1000}K" : "SOTIB OLISH";
        c.buy.icon.sprite = Ui.Skin.Get(own ? "fire" : Wallet.Money >= c.gun.price ? "key" : "lock");
        gunMoney.text = TaxiJob.Som(Wallet.Money);
    }

    void BuyGun(GunCard c)
    {
        bool own = Arsenal.Owns(c.gun);
        int cost = own ? c.gun.ammoPrice : c.gun.price;
        if (own && Arsenal.AmmoOf(c.gun) >= c.gun.maxAmmo + c.gun.magazine) { Toast.Say("Cho‘ntak to‘la"); return; }
        if (!Wallet.Pay(cost)) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + TaxiJob.Som(cost - Wallet.Money) + " kerak"); return; }
        if (own) Arsenal.AddAmmo(c.gun, c.gun.ammoPack); else Arsenal.Give(c.gun);
        Sfx.Play2D("cash");
        foreach (var x in cards) MarkGun(x);
    }
}
