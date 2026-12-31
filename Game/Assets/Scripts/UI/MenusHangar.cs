using UnityEngine;
using UnityEngine.UI;

/// The page of his own hangar: its floor from above with the three places and the jets that stand there, all at one scale. Below the jets that he can
/// buy; before the hangar is his, what it has and what it costs.
public partial class Menus
{
    const float Wide = 1560f, Bay = Wide / 3f, Scale = 0.62f;                       // Scale = size of the jets for sale, share of the ones on the floor

    class Stand { public Image jet; public Text name, papers, empty; public TapButton sell; }
    class JetCard { public MyJets.Kind kind; public TapButton buy; public Text price; }
    readonly Stand[] stands = new Stand[MyJets.Places];
    readonly JetCard[] jetCards = new JetCard[MyJets.Kinds.Length];
    GameObject jetShop, jetOffer;
    Text hangarMoney, hangarCars, offerPrice;
    TapButton offerBuy;

    /// His hangar, or the one that is for sale.
    public void ShowHangar()
    {
        if (!jetShop) BuildHangar();
        askPage.SetActive(false);
        MarkHangar();
        back = Page.None;
        Go(Page.Hangar); Game.SetPaused(true);
    }

    void LeaveHangar() { if (askPage.activeSelf && askPage.transform.parent == pages[Page.Hangar].transform) askPage.SetActive(false); else Hide(); }

    // ------------------------------------------------------------------ building
    void BuildHangar()
    {
        var t = NewPage(Page.Hangar).transform;
        t.gameObject.SetActive(false);
        Ui.Pic(Ui.Fill(t, "Shade"), "white", new Color(0.01f, 0.02f, 0.03f, 0.62f));
        BackButton(t, LeaveHangar);
        Title(t, "SHAXSIY ANGAR");
        hangarMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-80, -84), new Vector2(700, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);

        var floor = Ui.Panel(t, "Floor", Ui.Top, new Vector2(0, -394), new Vector2(Wide, 468), Ui.GlassDark);
        Ui.Pic(Ui.Box(floor, "Doors", Ui.Top, new Vector2(0, -20), new Vector2(Wide - 64, 6)), "white", Ui.Accent);      // the line in front of the doors, as on the real floor
        for (int i = 0; i < stands.Length; i++)
        {
            float x = (i - 1) * Bay;
            if (i > 0) Ui.Pic(Ui.Box(floor, "Line", Ui.Center, new Vector2(x - Bay * 0.5f, -10), new Vector2(3, 384)), "white", Ui.Line);
            Ui.Label(Ui.Box(floor, "Number", Ui.TopLeft, new Vector2(Bay * i + 34, -82), new Vector2(90, 90), new Vector2(0, 0.5f)), (i + 1).ToString(), 92, new Color(Ui.Warm.r, Ui.Warm.g, Ui.Warm.b, 0.42f), TextAnchor.MiddleLeft, Ui.Skin.title, false);
            var s = stands[i] = new Stand { jet = Ui.Pic(Ui.Box(floor, "Jet", Ui.Center, new Vector2(x - 96, -14), new Vector2(256, 384)), "white", Color.white) };
            float text = x + 34;
            s.name = Ui.Label(Ui.Box(floor, "Name", Ui.Center, new Vector2(text, 48), new Vector2(220, 64), new Vector2(0, 0.5f)), "", 56, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
            s.papers = Ui.Label(Ui.Box(floor, "Papers", Ui.Center, new Vector2(text, 2), new Vector2(220, 40), new Vector2(0, 0.5f)), "", 30, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
            s.empty = Ui.Label(Ui.Box(floor, "Empty", Ui.Center, new Vector2(text, 26), new Vector2(220, 50), new Vector2(0, 0.5f)), "Bo‘sh joy", 38, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
            s.sell = Chip(floor, "SOTISH", Ui.Center, new Vector2(text + 107, -164), new Vector2(214, 74)); s.sell.label.fontSize = 30;
            int place = i; s.sell.Tapped = () => AskToSellJet(place);
        }

        jetShop = Ui.Fill(t, "Shop").gameObject;
        for (int i = 0; i < jetCards.Length; i++)
        {
            var k = MyJets.Kinds[i]; const float W = 372f, Gap = (Wide - 4f * W) / 3f;
            var p = Ui.Panel(jetShop.transform, k.id, Ui.Top, new Vector2((i - 1.5f) * (W + Gap), -790), new Vector2(W, 268), Ui.GlassDark);
            var pic = Ui.Pic(Ui.Box(p, "Jet", Ui.Left, new Vector2(94, 0), new Vector2(256, 384) * Scale), "white", Color.white); pic.sprite = Ui.Skin.Jet(k.id); pic.enabled = pic.sprite;
            Ui.Label(Ui.Box(p, "Name", Ui.TopLeft, new Vector2(182, -56), new Vector2(180, 56), new Vector2(0, 0.5f)), k.name, 48, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
            var c = jetCards[i] = new JetCard { kind = k };
            c.price = Ui.Label(Ui.Box(p, "Price", Ui.TopLeft, new Vector2(182, -106), new Vector2(180, 44), new Vector2(0, 0.5f)), Wallet.Short(k.price), 36, Ui.Warm, TextAnchor.MiddleLeft, Ui.Skin.title);
            c.buy = Ui.Slant(p, "OLISH", Ui.BottomRight, new Vector2(-18, 62), new Vector2(180, 84), () => BuyJet(k.id), true, "key", 38);
        }

        jetOffer = Ui.Panel(t, "Offer", Ui.Top, new Vector2(0, -790), new Vector2(Wide, 268), Ui.GlassDark).gameObject;
        var o = jetOffer.transform;
        (string number, string word)[] facts = { (MyJets.Places.ToString(), "ta samolyot joyi"), (Garages.Hangar.places.ToString(), "ta mashina joyi"), ("900 m", "uchish yo‘lagi") };
        for (int i = 0; i < facts.Length; i++)
        {
            Ui.Label(Ui.Box(o, "Number", Ui.Left, new Vector2(56 + i * 300, 26), new Vector2(280, 100), new Vector2(0, 0.5f)), facts[i].number, 96, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
            Ui.Label(Ui.Box(o, "Word", Ui.Left, new Vector2(60 + i * 300, -52), new Vector2(280, 44), new Vector2(0, 0.5f)), facts[i].word, 34, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
        }
        offerPrice = Ui.Label(Ui.Box(o, "Price", Ui.Right, new Vector2(-60, 70), new Vector2(560, 64), new Vector2(1, 0.5f)), "", 56, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        offerBuy = Ui.Slant(o, "SOTIB OLISH", Ui.Right, new Vector2(-56, -38), new Vector2(500, 120), BuyHangar, true, "key", 54);

        hangarCars = Ui.Label(Ui.Box(t, "Cars", Ui.Top, new Vector2(0, -972), new Vector2(Wide, 44)), "", 32, Ui.Dim, TextAnchor.MiddleCenter, Ui.Skin.text);
    }

    // ------------------------------------------------------------------ what is shown
    void MarkHangar()
    {
        bool his = MyJets.Open; var lot = Garages.Hangar;
        hangarMoney.text = Wallet.Som(Wallet.Money);
        for (int i = 0; i < stands.Length; i++)
        {
            var s = stands[i]; var o = his ? MyJets.At(i) : null; bool gift = !his && i == 0;
            var kind = MyJets.Of(o != null ? o.jet : MyJets.First); bool there = o != null || gift;
            s.jet.sprite = Ui.Skin.Jet(kind.id); s.jet.enabled = s.jet.sprite;
            s.jet.color = there ? Color.white : new Color(0f, 0f, 0f, 0.42f);          // a free place: only the shadow of a jet
            s.name.text = there ? kind.name : ""; s.papers.text = gift ? "angar bilan birga" : o == null ? "" : o.stolen ? "hujjatsiz" : "hujjati bor";
            s.empty.enabled = !there;
            s.sell.gameObject.SetActive(o != null);
            if (o != null) s.sell.label.text = "SOTISH: " + Wallet.Short(MyJets.Worth(o));
        }
        jetShop.SetActive(his); jetOffer.SetActive(!his);
        foreach (var c in jetCards) Say(c.buy, "OLISH", 38, MyJets.Full || Wallet.Money < c.kind.price ? "lock" : "key");
        offerPrice.text = Wallet.Som(lot.price);
        Say(offerBuy, "SOTIB OLISH", 54, Wallet.Money < lot.price ? "lock" : "key");
        int cars = 0; foreach (var o in MyCars.All) if (Garages.Of(o.place) == lot) cars++;
        hangarCars.text = !his ? "Eshiklar mashinada yoki samolyotda yaqinlashganda o‘zi ochiladi" : cars == 0 ? $"Mashinalar uchun {lot.places} ta joy bo‘sh" : $"Mashinalar uchun {lot.places} ta joy, {(cars == lot.places ? "hammasi" : cars + " tasi")} band";
    }

    // ------------------------------------------------------------------ buttons
    void BuyHangar()
    {
        var l = Garages.Hangar;
        if (MyJets.Open) { MarkHangar(); return; }
        if (!MyCars.BuyLot(l)) { Poor(l.price); return; }
        Sfx.Play2D("cash"); Toast.Say(Got(l));
        MarkHangar();
    }

    void BuyJet(string id)
    {
        var k = MyJets.Of(id);
        switch (MyJets.Buy(id, out var got))
        {
            case MyJets.Deal.Full: Sfx.Play2D("ui_back"); Toast.Say($"Angarda joy yo‘q ({MyJets.All.Count}/{MyJets.Places}). Avval bitta samolyotni soting"); return;
            case MyJets.Deal.Poor: Poor(k.price); return;
        }
        Sfx.Play2D("cash"); Toast.Say($"Tabriklaymiz! {k.name} endi sizniki, {got.place + 1}-joyda turibdi");
        MarkHangar();
    }

    void AskToSellJet(int place)
    {
        var o = MyJets.At(place); if (o == null) return;
        var k = MyJets.Of(o.jet);
        Ask("SOTASIZMI?", $"{k.name} uchun {Wallet.Som(MyJets.Worth(o))} olasiz", "SOTISH", () =>
        {
            long som = MyJets.Sell(o);
            if (som > 0) { Sfx.Play2D("cash"); Toast.Say($"{k.name} sotildi: +{Wallet.Som(som)}"); }
            MarkHangar();
        });
    }
}
