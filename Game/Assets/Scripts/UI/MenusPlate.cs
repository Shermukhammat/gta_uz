using UnityEngine;
using UnityEngine.UI;

/// The number plate on the page with the cars: free to choose for a new car, later a new one costs money (Plates.Price).
public partial class Menus
{
    PlateView carPlate, newPlate;
    GameObject platePage;
    InputField plateField;
    Text plateCost, plateHint;
    TapButton plateTake;
    string wanted;

    void BuildPlate(Transform t)
    {
        var rt = Ui.Box(t, "Plate", Ui.BottomRight, new Vector2(-94, 268), new Vector2(420, 92), new Vector2(1, 0.5f));
        carPlate = new PlateView(rt);
        rt.gameObject.AddComponent<TapButton>().Tapped = OpenPlate;

        var all = Ui.Fill(t, "PlatePage"); platePage = all.gameObject;
        Ui.Pic(all, "white", new Color(0.01f, 0.02f, 0.03f, 0.72f), true);
        // High on the screen: the keyboard of the phone covers the lower half.
        var p = Ui.Panel(all, "Panel", Ui.Top, new Vector2(0, -40), new Vector2(1060, 610), Ui.GlassDark, Ui.Top);
        Ui.Label(Ui.Box(p, "Title", Ui.Top, new Vector2(0, -58), new Vector2(900, 70)), "DAVLAT RAQAMI", 58, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        newPlate = new PlateView(Ui.Box(p, "Number", Ui.Top, new Vector2(0, -186), new Vector2(620, 136)));
        var field = Ui.Box(p, "Field", Ui.Top, new Vector2(-136, -330), new Vector2(560, 84));
        Ui.Pic(field, "chip", new Color(1, 1, 1, 0.14f), true);
        var hint = Ui.Label(Ui.Fill(field, "Hint", 34, 0, 20, 0), "01A777AA", 40, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text, false);
        var text = Ui.Label(Ui.Fill(field, "Text", 34, 0, 20, 0), "", 44, Color.white, TextAnchor.MiddleLeft, null, false);
        text.supportRichText = false; text.horizontalOverflow = HorizontalWrapMode.Wrap;
        var f = plateField = field.gameObject.AddComponent<InputField>();
        f.transition = Selectable.Transition.None; f.navigation = new Navigation { mode = Navigation.Mode.None };
        f.textComponent = text; f.placeholder = hint; f.characterLimit = 8; f.lineType = InputField.LineType.SingleLine;
        f.customCaretColor = true; f.caretColor = Ui.Warm; f.caretWidth = 3; f.selectionColor = new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0.5f);
        f.onValidateInput = (_, __, c) => { string k = Plates.Clean(c.ToString()); return k == "" ? '\0' : k[0]; };
        f.onValueChanged.AddListener(s => { wanted = Plates.Clean(s); MarkPlate(); });
        var dice = Chip(p, "TASODIFIY", Ui.Top, new Vector2(294, -330), new Vector2(270, 84));
        dice.Tapped = () => { string n = Plates.New(); Plates.Free(n); plateField.text = n; };
        plateHint = Ui.Label(Ui.Box(p, "Rule", Ui.Top, new Vector2(0, -410), new Vector2(980, 44)), "", 32, Ui.Dim, TextAnchor.MiddleCenter, Ui.Skin.text);
        plateCost = Ui.Label(Ui.Box(p, "Cost", Ui.BottomLeft, new Vector2(60, 84), new Vector2(420, 60), new Vector2(0, 0.5f)), "", 46, Ui.Warm, TextAnchor.MiddleLeft, Ui.Skin.title);
        Ui.Slant(p, "ORQAGA", Ui.BottomRight, new Vector2(-398, 84), new Vector2(270, 104), ClosePlate, false, null, 44);
        plateTake = Ui.Slant(p, "SAQLASH", Ui.BottomRight, new Vector2(-50, 84), new Vector2(330, 104), TakePlate, true, "check", 44);
        platePage.SetActive(false);
    }

    bool PlateOpen => platePage && platePage.activeSelf;
    string PlateNow => shop ? fresh : mine.plate;

    void OpenPlate()
    {
        // The state gives a number only to a car with papers. For the others there is somebody else.
        if (!shop && mine.stolen) { Sfx.Play2D("ui_back"); Toast.Say("Hujjatsiz mashinaga raqam berilmaydi. Yashirin garajga boring"); return; }
        platePage.SetActive(true);
        platePage.transform.SetAsLastSibling();
        wanted = PlateNow;
        plateField.SetTextWithoutNotify(wanted);
        MarkPlate();
    }

    void ClosePlate() { if (platePage) platePage.SetActive(false); }

    void MarkPlate()
    {
        bool good = Plates.Valid(wanted), same = wanted == PlateNow, used = good && !same && Plates.Taken(wanted), free = shop;
        newPlate.Show(good ? wanted : "");
        int cost = free ? 0 : Plates.Price(wanted);
        plateHint.text = !good ? "Masalan: 01A777AA yoki 01777AAA" : used ? "Bu raqam band, boshqasini tanlang" : free ? "Mashina olguncha raqam tanlash bepul" : same ? "Bu hozirgi raqamingiz" : "Chiroyli raqam qimmatroq";
        plateHint.color = used || !good ? Ui.Red : Ui.Dim;
        plateCost.text = !good || used || same ? "" : free ? "BEPUL" : Wallet.Som(cost);
        plateTake.label.text = free || same ? "SAQLASH" : "TO‘LASH";
        plateTake.icon.sprite = Ui.Skin.Get(good && !used && Wallet.Money >= cost ? "check" : "lock");
    }

    void TakePlate()
    {
        if (wanted == PlateNow) { ClosePlate(); return; }
        if (!Plates.Valid(wanted) || Plates.Taken(wanted)) { Sfx.Play2D("ui_back"); MarkPlate(); return; }
        int cost = shop ? 0 : Plates.Price(wanted);
        if (cost > 0 && !Wallet.Pay(cost, "Davlat raqami")) { Poor(cost); return; }
        if (shop) fresh = wanted; else MyCars.SetPlate(mine, wanted);
        Sfx.Play2D(cost > 0 ? "cash" : "ui_ok");
        Toast.Say("Yangi raqam: " + Plates.Pretty(wanted));
        ClosePlate();
        ShowCar();
    }
}
