using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// What lies over the picture at the end of a life or of a chase (EndScene): the big word, one line about the money, the light of the police lamps at
/// the edges of the screen, and the black at the end. The word is one picture with the shader UZ/EndWord. A tap hurries on.
public class EndWord : MonoBehaviour, IPointerDownHandler
{
    // Places inside the pictures, printed by Tools/ui/endwords.py.
    static readonly Vector3 Sun = new Vector3(0.6811f, 0.5f, 0.0826f * 0.6f);
    static readonly Vector4 Red = new Vector4(0.078f, 0.7203f, 0f, 0.0703f), Blue = new Vector4(0.2398f, 0.7203f, 0f, 1f);
    const float GroundDown = 0.2514f, GroundCaught = 0.1185f, TurnsPerSecond = 1.3f;
    static readonly Color Ink = new Color(0.09f, 0.04f, 0.2f), Cream = new Color(1f, 0.957f, 0.863f);

    RectTransform word;
    RawImage pic;
    Material look;
    Text line;
    Image shade, flash, black, night, left, right;
    Vector2 rest;
    bool caught;

    /// The player tapped the screen.
    public bool Tapped { get; private set; }

    public static EndWord Make(bool caught, string text)
    {
        var canvas = Ui.RootCanvas("EndCanvas", 50);              // over the driving screen and the menus, under the messages
        var e = canvas.gameObject.AddComponent<EndWord>();
        e.Build((RectTransform)canvas.transform, caught, text);
        return e;
    }

    void Build(RectTransform root, bool police, string text)
    {
        caught = police;
        Ui.Pic(Ui.Fill(root, "Touch"), "white", Color.clear, true);
        if (caught)
        {
            night = Ui.Pic(Ui.Fill(root, "Night"), "white", Color.clear);                     // the word stands on black: for him it is over
            left = Side(root, "Red", 0f, new Color(1f, 0.12f, 0.2f)); right = Side(root, "Blue", 1f, new Color(0.12f, 0.35f, 1f));
        }
        var low = Ui.Box(root, "Shade", Ui.Bottom, Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
        low.anchorMin = Vector2.zero; low.anchorMax = new Vector2(1f, 0f); low.sizeDelta = new Vector2(0f, 760f);
        shade = Ui.Pic(low, "fade_v", Clear(Ink));
        low.localScale = new Vector3(1f, -1f, 1f); low.pivot = new Vector2(0.5f, 1f);
        flash = Ui.Pic(Ui.Fill(root, "Flash"), "white", Clear(Cream));

        var tex = Ui.Skin ? caught ? Ui.Skin.endCaught : Ui.Skin.endDown : null;
        float shape = tex ? (float)tex.width / tex.height : 4f, wide = Mathf.Max(1920f, 1080f * Screen.width / Mathf.Max(1, Screen.height));
        float w = Mathf.Min(caught ? 1640f : 1860f, wide - 240f), edge = 120f + Ui.Free.x * wide;
        rest = new Vector2(edge, 158f);
        word = Ui.Box(root, "Word", Ui.BottomLeft, rest, new Vector2(w, w / shape), Ui.BottomLeft);
        // grows from its middle
        word.pivot = Ui.Center; rest += word.sizeDelta * 0.5f;
        pic = word.gameObject.AddComponent<RawImage>(); pic.raycastTarget = false; pic.texture = tex;
        if (Ui.Skin && Ui.Skin.endWord) { look = new Material(Ui.Skin.endWord); pic.material = look; look.SetVector("_Shape", new Vector4(shape, caught ? GroundCaught : GroundDown, 0f, 0f)); }
        line = Ui.Label(Ui.Box(root, "Line", Ui.BottomLeft, new Vector2(edge + 8f, 90f), new Vector2(1500f, 70f), new Vector2(0f, 0.5f)), text, 54, Clear(Cream), TextAnchor.MiddleLeft);
        black = Ui.Pic(Ui.Fill(root, "Black"), "white", Color.clear);
        Show(-1f, 1f, 0f);
    }

    static Image Side(RectTransform root, string name, float x, Color c)
    {
        var rt = Ui.Box(root, name, new Vector2(x, 0.5f), Vector2.zero, Vector2.zero, new Vector2(x, 0.5f));
        rt.anchorMin = new Vector2(x, 0f); rt.anchorMax = new Vector2(x, 1f); rt.sizeDelta = new Vector2(1300f, 0f);
        var i = Ui.Pic(rt, "fade_h", Clear(c));
        if (x > 0.5f) { rt.pivot = new Vector2(0f, 0.5f); rt.localScale = new Vector3(-1f, 1f, 1f); }
        return i;
    }

    static Color Clear(Color c) { c.a = 0f; return c; }
    static void Alpha(Graphic g, float a) { var c = g.color; c.a = a; g.color = c; }
    static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

    /// t = real seconds since the word came, below 0 = not yet. length = how long it stays. dark 0..1 = the black at the end.
    public void Show(float t, float length, float dark)
    {
        bool on = t >= 0f; t = Mathf.Max(0f, t);
        float hit = on ? Mathf.Exp(-t * 20f) : 0f, a = on ? Mathf.Clamp01(t / 0.05f) : 0f;
        Alpha(pic, a); Alpha(flash, 0.6f * (on ? Mathf.Exp(-t * 13f) : 0f)); Alpha(black, dark);
        Alpha(shade, 0.86f * (on ? Mathf.Clamp01(t / 0.25f) : 0f)); Alpha(line, on ? Mathf.Clamp01((t - 0.55f) / 0.35f) : 0f);
        word.localScale = Vector3.one * (1f + 0.36f * hit + 0.014f * t);
        word.anchoredPosition = rest + new Vector2(Mathf.Sin(t * 95f), Mathf.Cos(t * 77f)) * (9f * Mathf.Exp(-t * 11f));
        if (caught)
        {
            Alpha(night, on ? Mathf.Clamp01(t / 0.3f) : 0f);
            float turn = Mathf.Sin(t * TurnsPerSecond * 2f * Mathf.PI), r = on ? Mathf.Sqrt(Mathf.Max(0f, turn)) : 0f, b = on ? Mathf.Sqrt(Mathf.Max(0f, -turn)) : 0f;
            Alpha(left, 0.16f * r); Alpha(right, 0.16f * b);          // only a breath of the police lamps: the screen stays black
            if (look) { look.SetVector("_Red", new Vector4(Red.x, Red.y, r, Red.w)); look.SetVector("_Blue", new Vector4(Blue.x, Blue.y, b, 1f)); }
        }
        else if (look)
        {
            float k = t / Mathf.Max(0.1f, length);
            look.SetVector("_Sun", new Vector4(Sun.x, Sun.y - 0.6f * Smooth(0.04f, 0.86f, k), Sun.z, Smooth(0.38f, 1.02f, k)));
        }
    }

    public void OnPointerDown(PointerEventData e) => Tapped = true;

    void OnDestroy() { if (look) Destroy(look); }
}
