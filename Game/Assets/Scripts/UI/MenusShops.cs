using UnityEngine;
using UnityEngine.UI;

/// The page of the gun shop.
public partial class Menus
{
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
        if (!Wallet.Pay(cost, "Qurol do‘koni")) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + TaxiJob.Som(cost - Wallet.Money) + " kerak"); return; }
        if (own) Arsenal.AddAmmo(c.gun, c.gun.ammoPack); else Arsenal.Give(c.gun);
        Sfx.Play2D("cash");
        foreach (var x in cards) MarkGun(x);
    }
}
