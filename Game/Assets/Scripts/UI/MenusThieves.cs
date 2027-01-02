using System;
using UnityEngine;
using UnityEngine.UI;

/// The page of the thieves' garage (Thieves). The car he came with stands behind it. Its number hangs there with a stamp over it that says what is wrong
/// with it, and there are two ways out: they take the car, or it gets another number and the colour he picks here. The colour is seen on the car at once
/// and goes back when he leaves without paying. The deal itself is done by GameFlow while nothing can be seen.
public partial class Menus
{
    /// They take this car.
    public Action<ICar> ThievesBuy;
    /// This car gets a new number and this colour.
    public Action<ICar, Color> ThievesMask;
    /// He drives away as he came.
    public Action ThievesLeft;
    public bool OnThievesPage => page == Page.Thieves;

    const float StampWaits = 0.30f, StampFalls = 0.12f;                        // seconds after the page has come
    static readonly Color Red = new Color(0.90f, 0.13f, 0.11f), Violet = new Color(0.50f, 0.46f, 0.98f);

    ICar caught; Color wore, wants;                                            // the car, the colour it came with, the one he looks at
    PlateView caughtPlate; RectTransform stamp, cans; Image ink;
    Text thiefMoney, thiefSays, thiefBrand, thiefName, buyGives, buySays, maskCosts, maskSays;
    TapButton buy, mask;
    float pressed; bool landed;

    void BuildThieves()
    {
        var t = NewPage(Page.Thieves).transform; t.gameObject.SetActive(false);
        BottomShade(t, 600f);
        BackButton(t, LeaveThieves); Title(t, "YASHIRIN GARAJ");
        thiefSays = Ui.Label(Ui.Box(t, "Says", Ui.TopLeft, new Vector2(184, -160), new Vector2(1100, 44), new Vector2(0, 0.5f)), "", 34, Ui.White, TextAnchor.MiddleLeft, Ui.Skin.text);
        thiefMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);

        // left: the car, its number and the colours they have
        thiefBrand = Ui.Label(Ui.Box(t, "Brand", Ui.BottomLeft, new Vector2(114, 440), new Vector2(600, 40), new Vector2(0, 0.5f)), "", 38, Ui.Accent, TextAnchor.MiddleLeft, Ui.Skin.title);
        thiefName = Ui.Label(Ui.Box(t, "Name", Ui.BottomLeft, new Vector2(110, 370), new Vector2(740, 100), new Vector2(0, 0.5f)), "", 96, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        var plate = Ui.Box(t, "Plate", Ui.BottomLeft, new Vector2(114, 240), new Vector2(470, 104), new Vector2(0, 0.5f)); caughtPlate = new PlateView(plate);
        stamp = Ui.Box(t, "Stamp", Ui.BottomLeft, new Vector2(654, 226), new Vector2(352, 100)); ink = Ui.Pic(stamp, "stamp_hot", Red); stamp.localRotation = Quaternion.Euler(0f, 0f, -7f);
        cans = Ui.Box(t, "Paints", Ui.BottomLeft, new Vector2(110, 92), new Vector2(840, 90), new Vector2(0, 0.5f));

        // right: what they can do for him
        buy = Deal(t, "SOTISH", "notes", 334f, true, SellCaught, out buyGives, out buySays);
        mask = Deal(t, "YANGI RAQAM VA RANG", "plates", 150f, false, MaskCaught, out maskCosts, out maskSays);
    }

    /// A wide button with the money at its right end, and under it a line that says what comes of it.
    static TapButton Deal(Transform t, string name, string icon, float y, bool main, Action tap, out Text som, out Text says)
    {
        const float Wide = 740f;
        var b = Ui.Slant(t, name, Ui.BottomRight, new Vector2(-90, y), new Vector2(Wide, 112), tap, main, icon, 50);
        som = Ui.Label(Ui.Box(b.transform, "Som", Ui.Right, new Vector2(-40, 2), new Vector2(200, 70), new Vector2(1, 0.5f)), "", 46, main ? Color.white : Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title, !main);
        says = Ui.Label(Ui.Box(t, name + " izoh", Ui.BottomRight, new Vector2(-90 - Wide + 26, y - 80), new Vector2(Wide - 20, 40), new Vector2(0, 0.5f)), "", 30, Ui.White, TextAnchor.MiddleLeft, Ui.Skin.text);
        return b;
    }

    /// He stands in the yard with a car that they take (Thieves.Takes).
    public void ShowThieves(ICar c)
    {
        if (!pages.ContainsKey(Page.Thieves)) BuildThieves();
        CloseSheets();
        caught = c; wore = wants = c.Rig ? c.Rig.Paint : Color.white; pressed = 0f; landed = false;
        back = Page.None; Go(Page.Thieves); Game.SetPaused(true); MarkThieves(); Press();
    }

    void MarkThieves()
    {
        var s = caught.Spec; string number = CarPapers.Number(caught); bool hot = HotPlates.Hot(number); var his = Thieves.Own(caught);
        thiefMoney.text = Wallet.Som(Wallet.Money);
        thiefSays.text = hot ? "Bu raqamni hamma posbon biladi. Tezroq hal qilaylik" : his != null ? "Eski tanish mashina. Yana nima qilamiz?" : "Hujjatini so‘ramaymiz. Sotasizmi, raqamini almashtiramizmi?";
        thiefBrand.text = s.brand; thiefName.text = s.displayName; thiefName.fontSize = s.displayName.Length > 13 ? 80 : 96;
        caughtPlate.Show(number); ink.sprite = Ui.Skin.Get(hot ? "stamp_hot" : "stamp_papers"); ink.color = hot ? Red : Violet;
        var all = Thieves.Paints(s); Spots(cans, all, wants, i => { wants = all[i]; if (caught.Rig) caught.Rig.SetPaint(wants); MarkThieves(); });

        int left = Thieves.Left; long gives = Thieves.Pays(caught), less = Thieves.Harm(caught), asks = Thieves.Asks(s.price); bool enough = Wallet.Money >= asks;
        Say(buy, "SOTISH", 50, left > 0 ? "notes" : "lock"); buyGives.text = left > 0 ? "+" + Wallet.Short(gives) : "";
        buySays.text = left == 0 ? "Bugunga yetarli, ertaga keling" : (less > 0 ? $"Shikasti uchun {Wallet.Short(less)} kam. " : "") + $"Bugun yana {left} ta mashina olishadi";
        Say(mask, "YANGI RAQAM VA RANG", 50, enough ? "plates" : "lock"); maskCosts.text = Wallet.Short(asks); maskCosts.color = enough ? Ui.Warm : Ui.Red;
        int place = his != null ? his.place : MyCars.FreePlace();
        maskSays.text = his != null ? "Mashina garajingizda qoladi" : MyCars.Full || place < 0 ? "Garajingiz to‘la: mashina ko‘chada qoladi" : "Mashina sizniki bo‘ladi: " + PlaceName(place);
    }

    /// The stamp comes down on the number.
    void Press()
    {
        if (landed) return;
        pressed += Mathf.Min(0.05f, Time.unscaledDeltaTime); float k = Mathf.Clamp01((pressed - StampWaits) / StampFalls);
        stamp.localScale = Vector3.one * Mathf.Lerp(1.9f, 1f, k * k); var c = ink.color; c.a = 0.94f * k; ink.color = c;
        if (k < 1f) return;
        landed = true; Sfx.Play2D("car_lock", 0.9f);
    }

    // ------------------------------------------------------------------ buttons
    void SellCaught()
    {
        if (Thieves.Left == 0) { Sfx.Play2D("ui_back"); Toast.Say("Bugunga yetarli, ertaga keling"); return; }
        var his = Thieves.Own(caught);
        if (his == null) { Leave(() => ThievesBuy?.Invoke(caught)); return; }
        Ask("SOTASIZMI?", $"{thiefName.text} ({Plates.Pretty(his.plate)}) garajingizdan ketadi, {Wallet.Som(Thieves.Pays(caught))} olasiz", "SOTISH", () => Leave(() => ThievesBuy?.Invoke(caught)));
    }

    void MaskCaught()
    {
        long asks = Thieves.Asks(caught.Spec.price); if (Wallet.Money < asks) { Poor(asks); return; }
        Leave(() => ThievesMask?.Invoke(caught, wants));
    }

    void LeaveThieves()
    {
        if (askPage.activeSelf) { CloseSheets(); return; }
        Leave(() => ThievesLeft?.Invoke());
    }

    /// The colour he only looked at is not on the car any more: what he pays for comes with the deal.
    void Leave(Action then) { if (caught.Alive() && caught.Rig) caught.Rig.SetPaint(wore); Hide(); then(); }
}
