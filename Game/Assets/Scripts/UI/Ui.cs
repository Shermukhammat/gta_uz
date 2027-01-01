using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Small helpers to build the interface in code: one look for every screen. Sizes are for a 1080 high screen.
public static class Ui
{
    public static UiSkin Skin;

    public static readonly Color Accent = new Color(1f, 0.36f, 0.12f);         // the orange of the logo
    public static readonly Color Warm = new Color(1f, 0.74f, 0.24f);           // money
    public static readonly Color Route = new Color(0.45f, 0.16f, 1f);          // the way on the map: no road, water or park has this colour
    public static readonly Color Red = new Color(0.98f, 0.33f, 0.25f);
    public static readonly Color Glass = new Color(0.03f, 0.05f, 0.075f, 0.62f);
    public static readonly Color GlassDark = new Color(0.02f, 0.035f, 0.055f, 0.88f);
    public static readonly Color Line = new Color(1f, 1f, 1f, 0.16f);
    public static readonly Color White = new Color(1f, 1f, 1f, 0.96f);
    public static readonly Color Dim = new Color(1f, 1f, 1f, 0.62f);

    public static readonly Vector2 TopLeft = new Vector2(0, 1), Top = new Vector2(0.5f, 1), TopRight = new Vector2(1, 1);
    public static readonly Vector2 Left = new Vector2(0, 0.5f), Center = new Vector2(0.5f, 0.5f), Right = new Vector2(1, 0.5f);
    public static readonly Vector2 BottomLeft = new Vector2(0, 0), Bottom = new Vector2(0.5f, 0), BottomRight = new Vector2(1, 0);

    public static RectTransform Box(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var rt = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rt.gameObject.layer = 5;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = pos;
        return rt;
    }

    public static RectTransform Fill(Transform parent, string name, float left = 0, float bottom = 0, float right = 0, float top = 0)
    {
        var rt = Box(parent, name, Center, Vector2.zero, Vector2.zero);
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom); rt.offsetMax = new Vector2(-right, -top);
        return rt;
    }

    public static Image Pic(RectTransform on, string sprite, Color c, bool touch = false)
    {
        var i = on.gameObject.AddComponent<Image>();
        i.sprite = Skin ? Skin.Get(sprite) : null;
        i.type = i.sprite && i.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        i.color = c;
        i.raycastTarget = touch;
        return i;
    }

    public static Image Icon(Transform parent, string sprite, Vector2 pos, float size, Color c) =>
        Pic(Box(parent, sprite, Center, pos, new Vector2(size, size)), sprite, c);

    public static Text Label(RectTransform on, string text, int size, Color c, TextAnchor align = TextAnchor.MiddleCenter, Font font = null, bool shadow = true)
    {
        var t = on.gameObject.AddComponent<Text>();
        t.font = font ? font : Skin && Skin.bold ? Skin.bold : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = c;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        if (shadow)
        {
            var s = on.gameObject.AddComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, 0.55f);
            s.effectDistance = new Vector2(1.5f, -2f);
        }
        return t;
    }

    /// Puts the words in; when they are too long for this width they end with dots.
    public static void Fit(Text t, string s, float width)
    {
        t.text = s;
        if (t.preferredWidth <= width) return;
        int a = 0, b = s.Length;                                   // a letters fit, b do not
        while (b - a > 1) { int m = (a + b) / 2; t.text = s.Substring(0, m).TrimEnd() + "…"; if (t.preferredWidth <= width) a = m; else b = m; }
        t.text = s.Substring(0, a).TrimEnd() + "…";
    }

    /// Panel with a thin light edge.
    public static RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color c, Vector2? pivot = null)
    {
        var rt = Box(parent, name, anchor, pos, size, pivot);
        Pic(rt, "panel", c, true);
        Pic(Fill(rt, "Edge"), "panel_line", Line);
        return rt;
    }

    /// Round glass button with an icon.
    public static TapButton Round(Transform parent, string icon, Vector2 anchor, Vector2 pos, float size, Action tap, float iconScale = 0.52f)
    {
        var rt = Box(parent, icon, anchor, pos, new Vector2(size, size));
        Pic(rt, "glass", Color.white, true);
        Pic(Fill(rt, "Back"), "disc", new Color(0.02f, 0.03f, 0.04f, 0.34f));      // readable in front of a bright sky
        var b = rt.gameObject.AddComponent<TapButton>();
        b.glow = Pic(Fill(rt, "Glow"), "disc", new Color(Accent.r, Accent.g, Accent.b, 0f));
        b.icon = Icon(rt, icon, Vector2.zero, size * iconScale, White);
        b.Tapped = tap;
        return b;
    }

    /// Slanted text button used in the menus.
    public static TapButton Slant(Transform parent, string text, Vector2 anchor, Vector2 pos, Vector2 size, Action tap, bool main = false, string icon = null, int font = 0)
    {
        var rt = Box(parent, text, anchor, pos, size, new Vector2(anchor.x, 0.5f));
        Pic(rt, "slant", main ? Accent : new Color(0.05f, 0.08f, 0.11f, 0.80f), true);
        var b = rt.gameObject.AddComponent<TapButton>();
        b.glow = Pic(Fill(rt, "Glow"), "slant", new Color(Accent.r, Accent.g, Accent.b, 0f));
        float left = icon != null ? size.y * 0.95f : size.y * 0.45f;
        if (icon != null) b.icon = Pic(Box(rt, icon, Left, new Vector2(size.y * 0.62f, 0), Vector2.one * size.y * 0.5f), icon, White);
        b.label = Label(Fill(rt, "Text", left, 0, 20, 2), text, font > 0 ? font : Mathf.RoundToInt(size.y * 0.50f), White, TextAnchor.MiddleLeft, Skin ? Skin.title : null, !main);
        b.Tapped = tap;
        return b;
    }

    /// Soft dark band along the top of the screen, so that white text reads well in front of the sky.
    public static void TopShade(Transform parent, float height, float alpha)
    {
        var rt = Box(parent, "TopShade", Top, Vector2.zero, new Vector2(0, height), new Vector2(0.5f, 1f));
        rt.anchorMin = new Vector2(0, 1); rt.anchorMax = new Vector2(1, 1); rt.sizeDelta = new Vector2(0, height);
        Pic(rt, "fade_v", new Color(0.01f, 0.02f, 0.03f, alpha));
    }

    /// Which part of the screen's width is free of the camera hole, from 0 to 1. Only the sides count: the game is held lengthwise.
    public static Vector2 Free
    {
        get
        {
            if (Hole > 0f) return new Vector2(Hole, 1f);
            var a = Screen.safeArea; float w = Mathf.Max(1, Screen.width);
            return new Vector2(Mathf.Clamp01(a.xMin / w), Mathf.Clamp01(a.xMax / w));
        }
    }
    /// Films pretend a phone with a hole at the left: how much of the width it takes.
    public static float Hole;

    public static Canvas Layer(Transform parent, string name, bool touch)
    {
        var rt = Fill(parent, name);
        var c = rt.gameObject.AddComponent<Canvas>();
        if (touch) rt.gameObject.AddComponent<GraphicRaycaster>();
        return c;
    }

    public static Canvas RootCanvas(string name, int order)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        var c = go.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = order;
        var s = go.AddComponent<CanvasScaler>();
        s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        s.referenceResolution = new Vector2(1920, 1080);
        s.matchWidthOrHeight = 1f;
        go.AddComponent<GraphicRaycaster>();
        return c;
    }

    public static void EnsureEventSystem()
    {
        if (EventSystem.current || UnityEngine.Object.FindAnyObjectByType<EventSystem>()) return;
        var go = new GameObject("EventSystem", typeof(EventSystem));
        // A finger is never still. With Unity's 10 points a tap in a list would often count as the beginning of a pull.
        go.GetComponent<EventSystem>().pixelDragThreshold = Mathf.Max(10, Mathf.RoundToInt(Screen.dpi * 0.06f));
#if ENABLE_INPUT_SYSTEM
        go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }
}

/// Button with a short press animation and a click sound.
public class TapButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
{
    public Image glow, icon;
    public Text label;
    public Action Tapped;
    public string sound = "ui_tap";
    public bool on;                       // stays lit (toggles, selected tab)
    bool down;
    float press;

    public void OnPointerDown(PointerEventData e) => down = true;
    public void OnPointerUp(PointerEventData e) => down = false;
    public void OnPointerClick(PointerEventData e)
    {
        if (!string.IsNullOrEmpty(sound)) Sfx.Play2D(sound, 0.6f);
        Tapped?.Invoke();
    }

    void OnDisable() { down = false; press = 0f; transform.localScale = Vector3.one; }

    void Update()
    {
        float target = down ? 1f : 0f;
        if (Mathf.Approximately(press, target) && glow && Mathf.Abs(glow.color.a - (on ? 0.55f : 0f)) < 0.01f && target == 0f) return;
        press = Mathf.MoveTowards(press, target, Time.unscaledDeltaTime * 9f);
        transform.localScale = Vector3.one * (1f - 0.06f * press);
        if (!glow) return;
        var c = glow.color;
        c.a = Mathf.MoveTowards(c.a, down ? 0.45f : on ? 0.55f : 0f, Time.unscaledDeltaTime * 5f);
        glow.color = c;
    }
}
