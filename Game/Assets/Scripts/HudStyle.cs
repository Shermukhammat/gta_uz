using UnityEngine;
using UnityEngine.UI;

/// Turns the plain prototype buttons into a game-like HUD at startup:
/// metal pedals (GAZ / TORMOZ), round glass steering buttons, a handbrake button,
/// a round reset button and an analog speedometer with digital readout and gear.
/// All art comes from HudArt (generated in code), so nothing needs importing.
public class HudStyle : MonoBehaviour
{
    public CarController car;
    public Color accent = new Color(0.25f, 0.85f, 1f);

    RectTransform root;
    Text speedNum, gearText;
    int lastSpeed = -1;
    string lastGear;

    class Btn { public TouchButton b; public RectTransform rt; public Image glow; public float scale = 1f; public Color glowColor; }
    readonly System.Collections.Generic.List<Btn> btns = new System.Collections.Generic.List<Btn>();

    static Font UiFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    public void Build()
    {
        root = (RectTransform)transform;

        var glass = HudArt.GlassCircle(220);
        var disc = HudArt.Disc(220);

        if (car)
        {
            StyleRound(car.leftButton, new Vector2(0, 0), new Vector2(170, 170), 200, glass, disc, HudArt.Arrow(96, -1));
            StyleRound(car.rightButton, new Vector2(0, 0), new Vector2(400, 170), 200, glass, disc, HudArt.Arrow(96, 1));
            StylePedal(car.gasButton, new Vector2(-150, 215), new Vector2(170, 300), new Color(0.3f, 0.95f, 0.45f));
            StylePedal(car.brakeButton, new Vector2(-385, 160), new Vector2(240, 190), new Color(1f, 0.3f, 0.25f));
            car.handbrakeButton = MakeHandbrake(glass, disc);
        }
        StyleReset(glass, disc);
        BuildSpeedReadout();
        TidyCredit();
    }

    /// Small, quiet speed readout at the top centre: "72 km/soat" plus a gear tag.
    void BuildSpeedReadout()
    {
        var go = new GameObject("Speed", typeof(RectTransform));
        var g = (RectTransform)go.transform;
        g.SetParent(root, false);
        g.anchorMin = g.anchorMax = new Vector2(0.5f, 1f);
        g.pivot = new Vector2(0.5f, 1f);
        g.sizeDelta = new Vector2(320, 110);
        g.anchoredPosition = new Vector2(0, -18);

        speedNum = MakeText(g, "0", 64, Color.white, new Vector2(0, -38), new Vector2(200, 72));
        speedNum.fontStyle = FontStyle.Bold;
        MakeText(g, "km/soat", 20, new Color(1, 1, 1, 0.65f), new Vector2(0, -84), new Vector2(160, 24));

        var tag = Child(g, "GearTag", HudArt.PedalGlow(44, 44), new Vector2(40, 40), new Color(0, 0, 0, 0.45f));
        tag.rectTransform.anchoredPosition = new Vector2(-92, -38);
        gearText = MakeText(tag.rectTransform, "N", 26, accent, Vector2.zero, new Vector2(40, 40));
        gearText.fontStyle = FontStyle.Bold;
    }

    /// Model credit (required by CC BY) moved to a small line at the bottom centre.
    void TidyCredit()
    {
        foreach (var t in root.GetComponentsInChildren<Text>(true))
        {
            if (!t.text.StartsWith("Nexia 2 model")) continue;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0, 8);
            t.fontSize = 16;
            t.alignment = TextAnchor.LowerCenter;
            t.color = new Color(1, 1, 1, 0.4f);
        }
    }

    // ---- buttons --------------------------------------------------------------------------
    RectTransform Place(TouchButton b, Vector2 anchor, Vector2 center, Vector2 size)
    {
        var rt = (RectTransform)b.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = center;
        foreach (var t in b.GetComponentsInChildren<Text>(true)) Destroy(t.gameObject);   // old labels
        b.tintOnPress = false;
        return rt;
    }

    Image Child(RectTransform parent, string name, Sprite s, Vector2 size, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = size;
        var img = go.AddComponent<Image>();
        img.sprite = s;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    void Track(TouchButton b, RectTransform rt, Image glow, Color glowColor)
    {
        btns.Add(new Btn { b = b, rt = rt, glow = glow, glowColor = glowColor });
    }

    void StyleRound(TouchButton b, Vector2 anchor, Vector2 center, float size, Sprite glass, Sprite disc, Sprite icon)
    {
        if (!b) return;
        var rt = Place(b, anchor, center, new Vector2(size, size));
        var img = b.GetComponent<Image>();
        img.sprite = glass; img.type = Image.Type.Simple; img.color = Color.white;
        var glow = Child(rt, "Glow", disc, new Vector2(size, size), new Color(accent.r, accent.g, accent.b, 0f));
        Child(rt, "Icon", icon, new Vector2(size * 0.45f, size * 0.45f), new Color(1, 1, 1, 0.92f));
        Track(b, rt, glow, new Color(accent.r, accent.g, accent.b, 0.35f));
    }

    void StylePedal(TouchButton b, Vector2 center, Vector2 size, Color capColor)
    {
        if (!b) return;
        var rt = Place(b, new Vector2(1, 0), center, size);
        var img = b.GetComponent<Image>();
        img.sprite = HudArt.Pedal((int)size.x, (int)size.y, capColor);
        img.type = Image.Type.Simple; img.color = Color.white;
        var glow = Child(rt, "Glow", HudArt.PedalGlow((int)size.x, (int)size.y), size, new Color(capColor.r, capColor.g, capColor.b, 0f));
        Track(b, rt, glow, new Color(capColor.r, capColor.g, capColor.b, 0.35f));
    }

    TouchButton MakeHandbrake(Sprite glass, Sprite disc)
    {
        var go = new GameObject("Handbrake", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(root, false);
        rt.anchorMin = rt.anchorMax = new Vector2(1, 0);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(130, 130);
        rt.anchoredPosition = new Vector2(-385, 345);
        var img = go.AddComponent<Image>();
        img.sprite = glass;
        var b = go.AddComponent<TouchButton>();
        b.tintOnPress = false;
        var glow = Child(rt, "Glow", disc, rt.sizeDelta, new Color(1f, 0.6f, 0.1f, 0f));
        var t = MakeText(rt, "P", 56, new Color(1f, 0.75f, 0.3f), Vector2.zero, new Vector2(130, 130));
        t.fontStyle = FontStyle.Bold;
        var cap = MakeText(rt, "QO'L", 18, new Color(1, 1, 1, 0.7f), new Vector2(0, -48), new Vector2(130, 30));
        cap.fontStyle = FontStyle.Bold;
        Track(b, rt, glow, new Color(1f, 0.6f, 0.1f, 0.4f));
        return b;
    }

    void StyleReset(Sprite glass, Sprite disc)
    {
        var resetGo = root.Find("Reset");
        if (!resetGo) return;
        var rt = (RectTransform)resetGo;
        rt.anchorMin = rt.anchorMax = new Vector2(1, 1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(110, 110);
        rt.anchoredPosition = new Vector2(-90, -90);
        foreach (var t in rt.GetComponentsInChildren<Text>(true)) Destroy(t.gameObject);
        var img = rt.GetComponent<Image>();
        img.sprite = glass; img.type = Image.Type.Simple; img.color = Color.white;
        Child(rt, "Icon", HudArt.ResetIcon(96), new Vector2(64, 64), new Color(1, 1, 1, 0.9f));
    }

    // ---- speedometer ----------------------------------------------------------------------
    Text MakeText(RectTransform parent, string s, int size, Color c, Vector2 pos, Vector2 box)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.AddComponent<Text>();
        t.font = UiFont;
        t.text = s;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = c;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        var sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.7f);
        sh.effectDistance = new Vector2(1.5f, -1.5f);
        return t;
    }

    // ---- per frame ------------------------------------------------------------------------
    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        foreach (var x in btns)
        {
            bool p = x.b && x.b.IsPressed;
            x.scale = Mathf.Lerp(x.scale, p ? 0.92f : 1f, 1f - Mathf.Exp(-20f * dt));
            x.rt.localScale = Vector3.one * x.scale;
            if (x.glow)
            {
                var c = x.glowColor;
                c.a = Mathf.Lerp(x.glow.color.a, p ? x.glowColor.a : 0f, 1f - Mathf.Exp(-18f * dt));
                x.glow.color = c;
            }
        }

        if (!car) return;
        float kmh = car.SpeedKmh;
        int s = Mathf.RoundToInt(kmh);
        if (s != lastSpeed && speedNum) { speedNum.text = s.ToString(); lastSpeed = s; }

        string gear = car.ForwardSpeed < -0.4f ? "R" : (kmh < 1f ? "N" : "D");
        if (car.HandbrakeOn) gear = "P";
        if (gear != lastGear && gearText)
        {
            gearText.text = gear;
            gearText.color = gear == "R" ? new Color(1f, 0.4f, 0.3f) : gear == "P" ? new Color(1f, 0.7f, 0.2f) : accent;
            lastGear = gear;
        }
    }
}
