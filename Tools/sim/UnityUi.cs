// Screens: the fifth part of the stand-in for Unity (see README.md). Rectangles with anchors, pictures, words, masks and lists: enough to build
// every page of the game and to write down what stands where. Tools/ui/look.py draws that with the game's own pictures and letters.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UnityEngine
{
    public class RectTransform : Transform
    {
        public Vector2 anchorMin = new Vector2(0.5f, 0.5f), anchorMax = new Vector2(0.5f, 0.5f), pivot = new Vector2(0.5f, 0.5f), sizeDelta = new Vector2(100f, 100f), anchoredPosition;
        static Vector2 Mul(Vector2 a, Vector2 b) => new Vector2(a.x * b.x, a.y * b.y);
        public Vector2 offsetMin { get => anchoredPosition - Mul(sizeDelta, pivot); set { var o = value - offsetMin; sizeDelta -= o; anchoredPosition += Mul(o, Vector2.one - pivot); } }
        public Vector2 offsetMax { get => anchoredPosition + Mul(sizeDelta, Vector2.one - pivot); set { var o = value - offsetMax; sizeDelta += o; anchoredPosition += Mul(o, pivot); } }
        internal bool Root => !(parent is RectTransform);
        public Rect rect { get { var s = Root ? Screens.Size : Mul(((RectTransform)parent).rect.size, anchorMax - anchorMin) + sizeDelta; return new Rect(-pivot.x * s.x, -pivot.y * s.y, s.x, s.y); } }
        /// Where the pivot is, seen from the pivot of the parent.
        internal Vector2 Spot { get { if (Root) return Mul(Screens.Size, pivot); var r = ((RectTransform)parent).rect; var a = new Vector2(Mathf.Lerp(anchorMin.x, anchorMax.x, pivot.x), Mathf.Lerp(anchorMin.y, anchorMax.y, pivot.y)); return new Vector2(r.x, r.y) + Mul(r.size, a) + anchoredPosition; } }
        public void GetWorldCorners(Vector3[] c) { var m = Screens.World(this); var r = rect; Vector3 P(float x, float y) { var v = m.Times(x, y); return new Vector3(v.x, v.y, 0f); } c[0] = P(r.xMin, r.yMin); c[1] = P(r.xMin, r.yMax); c[2] = P(r.xMax, r.yMax); c[3] = P(r.xMax, r.yMin); }
    }

    public class Texture : Object { public int width, height; public string file; public TextureWrapMode wrapMode; public FilterMode filterMode; }
    public enum TextureWrapMode { Repeat, Clamp } public enum FilterMode { Point, Bilinear, Trilinear } public enum TextureFormat { RGBA32 } public enum SpriteMeshType { FullRect, Tight }
    public class Texture2D : Texture
    {
        public Texture2D() { } public Texture2D(int w, int h, TextureFormat f = 0, bool mips = false, bool linear = false) { width = w; height = h; }
        /// A picture of the game, by its path under Assets.
        public Texture2D(string path) { file = path; name = Path.GetFileNameWithoutExtension(path); var b = new byte[24]; using (var f = File.OpenRead(Application.dataPath + "/" + path)) f.Read(b, 0, 24); if (b[1] == 'P') { width = b[16] << 24 | b[17] << 16 | b[18] << 8 | b[19]; height = b[20] << 24 | b[21] << 16 | b[22] << 8 | b[23]; } }
    }
    public class Sprite : Object
    {
        public Rect rect; public Vector4 border; public Texture2D texture; public Vector2 pivot; public float pixelsPerUnit = 100f;
        public static Sprite Create(Texture2D t, Rect r, Vector2 pivot, float ppu = 100f, uint extrude = 0, SpriteMeshType m = 0, Vector4 border = default) => new Sprite { texture = t, rect = r, pivot = pivot, pixelsPerUnit = ppu, border = border };
    }
    public class TextAsset : Object { public string text; public TextAsset(string s = "") { text = s; } public byte[] bytes => Encoding.UTF8.GetBytes(text); }
    public static class Resources { public static T GetBuiltinResource<T>(string n) where T : Object => null; public static T Load<T>(string n) where T : Object => null; }

    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum HorizontalWrapMode { Wrap, Overflow } public enum VerticalWrapMode { Truncate, Overflow } public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum TouchScreenKeyboardType { Default, ASCIICapable, NumbersAndPunctuation, URL, NumberPad, PhonePad, NamePhonePad, EmailAddress }

    /// How wide the letters of a .ttf file are.
    public class Font : Object
    {
        public readonly string file; readonly byte[] b; readonly Dictionary<string, int> at = new Dictionary<string, int>(); readonly int per, wide; public readonly float ascent, descent, gap;
        int U(int i) => b[i] << 8 | b[i + 1]; int S(int i) => (short)U(i); int L(int i) => U(i) << 16 | U(i + 2);
        public Font(string path)
        {
            file = path; name = Path.GetFileNameWithoutExtension(path); b = File.ReadAllBytes(Application.dataPath + "/" + path);
            for (int i = 0, n = U(4); i < n; i++) at[Encoding.ASCII.GetString(b, 12 + 16 * i, 4)] = L(12 + 16 * i + 8);
            per = U(at["head"] + 18); int h = at["hhea"]; ascent = S(h + 4) / (float)per; descent = -S(h + 6) / (float)per; gap = S(h + 8) / (float)per; wide = U(h + 34);
        }
        int Glyph(char c)
        {
            int m = at["cmap"];
            for (int i = 0, n = U(m + 2); i < n; i++)
            {
                int t = m + L(m + 4 + 8 * i + 4); if (U(t) != 4) continue;
                int k = U(t + 6) / 2;
                for (int s = 0; s < k; s++)
                {
                    if (U(t + 14 + 2 * s) < c) continue;
                    int first = U(t + 16 + 2 * k + 2 * s); if (first > c) return 0;
                    int delta = U(t + 16 + 4 * k + 2 * s), o = t + 16 + 6 * k + 2 * s, from = U(o);
                    return from == 0 ? c + delta & 0xFFFF : U(o + from + 2 * (c - first)) is int g && g != 0 ? g + delta & 0xFFFF : 0;
                }
            }
            return 0;
        }
        public bool HasCharacter(char c) => Glyph(c) != 0;
        /// In parts of the font size.
        public float Advance(char c) => U(at["hmtx"] + 4 * Mathf.Min(Glyph(c), wide - 1)) / (float)per;
        public float LineHeight => ascent + descent + gap;
    }

    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public class Canvas : Behaviour { public RenderMode renderMode; public int sortingOrder; public bool overrideSorting, pixelPerfect; public Camera worldCamera; public float scaleFactor => Screen.height / 1080f; public static void ForceUpdateCanvases() { } }
    public class CanvasGroup : Behaviour { public float alpha = 1f; public bool interactable = true, blocksRaycasts = true, ignoreParentGroups; }
    public class CanvasRenderer : Component { }
    public struct UIVertex { public Vector3 position; public Color color; public Vector4 uv0; public static UIVertex simpleVert => new UIVertex { color = Color.white }; }
    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform r, Vector2 p, Camera c, out Vector2 local) { local = Screens.World(r).Back(p * (1080f / Screen.height)); return true; }
        public static bool RectangleContainsScreenPoint(RectTransform r, Vector2 p, Camera c = null) { ScreenPointToLocalPointInRectangle(r, p, c, out var l); var q = r.rect; return l.x >= q.xMin && l.x <= q.xMax && l.y >= q.yMin && l.y <= q.yMax; }
    }

    /// Writes down everything that can be seen, from the back to the front.
    static class Screens
    {
        public static Vector2 Size => new Vector2(Screen.width * 1080f / Screen.height, 1080f);

        public struct Flat
        {
            public float a, b, c, d, x, y;                         // (a b) goes right, (c d) goes up
            public Vector2 Times(float u, float v) => new Vector2(a * u + c * v + x, b * u + d * v + y);
            public Vector2 Back(Vector2 p) { float k = a * d - b * c, u = p.x - x, v = p.y - y; return new Vector2((d * u - c * v) / k, (a * v - b * u) / k); }
        }

        static Flat On(Flat m, RectTransform r)
        {
            var at = r.Spot; float t = 2f * MathF.Atan2(r.localRotation.z, r.localRotation.w), cos = MathF.Cos(t), sin = MathF.Sin(t); var s = r.localScale; var o = m.Times(at.x, at.y);
            float a = cos * s.x, b = sin * s.x, c = -sin * s.y, d = cos * s.y;
            return new Flat { a = m.a * a + m.c * b, b = m.b * a + m.d * b, c = m.a * c + m.c * d, d = m.b * c + m.d * d, x = o.x, y = o.y };
        }
        static readonly Flat None = new Flat { a = 1f, d = 1f };
        public static Flat World(RectTransform r) => On(r.parent is RectTransform p ? World(p) : None, r);

        static readonly StringBuilder text = new StringBuilder(); static int count, masks;
        static string N(float v) => float.IsFinite(v) ? v.ToString("0.####", CultureInfo.InvariantCulture) : "0";
        static string A(params float[] v) => "[" + string.Join(",", v.Select(N)) + "]";
        static string Q(string s) => System.Text.Json.JsonSerializer.Serialize(s ?? "");

        public static string Write()
        {
            text.Clear(); count = masks = 0;
            text.Append("{\"size\":" + A(Size.x, Size.y) + ",\"draw\":[");
            foreach (var c in World_()) Walk((RectTransform)c.transform, None, 1f, null, -1, true);
            return text.Append("]}").ToString();
        }
        static IEnumerable<Canvas> World_() => UnityEngine.World.objects.SelectMany(g => g.parts).OfType<Canvas>().Where(c => c.transform is RectTransform r && r.Root && c.gameObject.activeInHierarchy).OrderBy(c => c.sortingOrder);

        static void Walk(RectTransform r, Flat up, float alpha, float[] clip, int mask, bool taps)
        {
            var g = r.gameObject; if (!g.activeSelf) return;
            var canvas = g.GetComponent<Canvas>(); if (canvas && !canvas.enabled) return;
            var group = g.GetComponent<CanvasGroup>(); if (group && group.enabled) { alpha *= group.alpha; taps &= group.blocksRaycasts; }
            var m = On(up, r); var q = r.rect; var over = g.GetComponent<Mask>(); int inner = mask;
            var face = g.GetComponent<Graphic>();
            if (over && over.enabled && face) inner = masks++;
            if (face && face.enabled && (face.color.a * alpha > 0.002f || inner != mask || face.raycastTarget && taps))
            {
                text.Append(count++ > 0 ? ",\n" : "\n").Append($"{{\"n\":{Q(g.name)},\"m\":{A(m.a, m.b, m.c, m.d, m.x, m.y)},\"r\":{A(q.x, q.y, q.width, q.height)},\"c\":{A(face.color.r, face.color.g, face.color.b, face.color.a * alpha)}");
                if (face.raycastTarget && taps) text.Append(",\"tap\":1");
                if (clip != null) text.Append(",\"clip\":" + A(clip)); if (mask >= 0) text.Append(",\"in\":" + mask);
                if (inner != mask) text.Append($",\"mask\":{inner},\"seen\":{(over.showMaskGraphic ? 1 : 0)}");
                foreach (var s in g.parts.OfType<Shadow>()) if (s.enabled) text.Append(",\"shadow\":" + A(s.effectDistance.x, s.effectDistance.y, s.effectColor.r, s.effectColor.g, s.effectColor.b, s.effectColor.a * alpha));
                face.Say(text, q); text.Append($",\"all\":{N(alpha)}}}");
            }
            if (g.GetComponent<RectMask2D>() is RectMask2D cut && cut.enabled)
            {
                Vector2 a = m.Times(q.xMin, q.yMin), b = m.Times(q.xMax, q.yMax);
                clip = clip == null ? new[] { a.x, a.y, b.x, b.y } : new[] { Mathf.Max(a.x, clip[0]), Mathf.Max(a.y, clip[1]), Mathf.Min(b.x, clip[2]), Mathf.Min(b.y, clip[3]) };
            }
            foreach (var c in r.Children.ToArray()) if (c is RectTransform x) Walk(x, m, alpha, clip, inner, taps);
        }

        internal static string Pic(Sprite s) => s is null ? "" : $",\"pic\":{Q(s.texture?.file)},\"cut\":{A(s.rect.x, s.rect.y, s.rect.width, s.rect.height)}";
        internal static string Num(params float[] v) => A(v);
        internal static string Str(string s) => Q(s);
    }
}

namespace UnityEngine.Events
{
    public class UnityEvent { event Action all; public void AddListener(Action a) => all += a; public void RemoveAllListeners() => all = null; public void Invoke() => all?.Invoke(); }
    public class UnityEvent<T> { event Action<T> all; public void AddListener(Action<T> a) => all += a; public void RemoveAllListeners() => all = null; public void Invoke(T v) => all?.Invoke(v); }
}

namespace UnityEngine.EventSystems
{
    public abstract class UIBehaviour : MonoBehaviour { }
    public class EventSystem : UIBehaviour { public static EventSystem current; public int pixelDragThreshold = 10; public GameObject currentSelectedGameObject; public void SetSelectedGameObject(GameObject g) => currentSelectedGameObject = g; public bool IsPointerOverGameObject(int id = -1) => false; }
    public class BaseInputModule : UIBehaviour { } public class StandaloneInputModule : BaseInputModule { }
    public class BaseEventData { public void Use() { } }
    public class PointerEventData : BaseEventData { public enum InputButton { Left, Right, Middle } public InputButton button; public int pointerId, clickCount; public Vector2 position, delta, pressPosition, scrollDelta; public bool useDragThreshold = true, dragging; public Camera pressEventCamera, enterEventCamera; public GameObject pointerPress; public PointerEventData(EventSystem s) { } }
    public interface IEventSystemHandler { }
    public interface IPointerDownHandler : IEventSystemHandler { void OnPointerDown(PointerEventData e); } public interface IPointerUpHandler : IEventSystemHandler { void OnPointerUp(PointerEventData e); } public interface IPointerClickHandler : IEventSystemHandler { void OnPointerClick(PointerEventData e); }
    public interface IPointerEnterHandler : IEventSystemHandler { void OnPointerEnter(PointerEventData e); } public interface IPointerExitHandler : IEventSystemHandler { void OnPointerExit(PointerEventData e); }
    public interface IInitializePotentialDragHandler : IEventSystemHandler { void OnInitializePotentialDrag(PointerEventData e); } public interface IBeginDragHandler : IEventSystemHandler { void OnBeginDrag(PointerEventData e); } public interface IDragHandler : IEventSystemHandler { void OnDrag(PointerEventData e); } public interface IEndDragHandler : IEventSystemHandler { void OnEndDrag(PointerEventData e); } public interface IScrollHandler : IEventSystemHandler { void OnScroll(PointerEventData e); }
}

namespace UnityEngine.UI
{
    public class CanvasScaler : Behaviour { public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize } public ScaleMode uiScaleMode; public Vector2 referenceResolution; public float matchWidthOrHeight; }
    public class GraphicRaycaster : Behaviour { }
    public class Mask : Behaviour { public bool showMaskGraphic = true; } public class RectMask2D : Behaviour { public Vector2Int softness; }
    public class Shadow : Behaviour { public Color effectColor = new Color(0f, 0f, 0f, 0.5f); public Vector2 effectDistance = new Vector2(1f, -1f); public bool useGraphicAlpha = true; } public class Outline : Shadow { }

    public abstract class Graphic : UIBehaviour
    {
        public Color color = Color.white; public bool raycastTarget = true; public Material material; public RectTransform rectTransform => (RectTransform)transform;
        public void SetVerticesDirty() { } public void SetAllDirty() { } public void SetMaterialDirty() { } public void SetLayoutDirty() { } protected virtual void OnPopulateMesh(VertexHelper vh) { }
        /// What look.py has to know to draw it.
        internal virtual void Say(StringBuilder t, Rect r)
        {
            var v = new VertexHelper(); OnPopulateMesh(v);
            t.Append(",\"mesh\":[" + string.Join(",", v.spots.Select(p => Screens.Num(p.at.x, p.at.y, p.color.r, p.color.g, p.color.b, p.color.a))) + "],\"tris\":[" + string.Join(",", v.tris) + "]");
        }
    }
    public class MaskableGraphic : Graphic { public bool maskable = true; }
    public class VertexHelper { internal List<(Vector3 at, Color color)> spots = new List<(Vector3, Color)>(); internal List<int> tris = new List<int>(); public int currentVertCount => spots.Count; public void Clear() { spots.Clear(); tris.Clear(); } public void AddVert(Vector3 p, Color c, Vector2 uv) => spots.Add((p, c)); public void AddVert(UIVertex v) => spots.Add((v.position, v.color)); public void AddTriangle(int a, int b, int c) { tris.Add(a); tris.Add(b); tris.Add(c); } }

    public class Image : MaskableGraphic
    {
        public enum Type { Simple, Sliced, Tiled, Filled } public enum FillMethod { Horizontal, Vertical, Radial90, Radial180, Radial360 } public enum Origin360 { Bottom, Right, Top, Left }
        public Sprite sprite; public Type type; public FillMethod fillMethod = FillMethod.Radial360; public float fillAmount = 1f, pixelsPerUnitMultiplier = 1f; public int fillOrigin; public bool fillClockwise = true, preserveAspect;
        internal override void Say(StringBuilder t, Rect r)
        {
            t.Append(Screens.Pic(sprite));
            if (sprite is object && type == Type.Sliced) t.Append(",\"slice\":" + Screens.Num(sprite.border.x, sprite.border.y, sprite.border.z, sprite.border.w));
            if (type == Type.Filled) t.Append($",\"fill\":[{(int)fillMethod},{fillOrigin},{Screens.Num(fillAmount).Trim('[', ']')},{(fillClockwise ? 1 : 0)}]");
            if (preserveAspect && type != Type.Sliced) t.Append(",\"keep\":1");
        }
    }
    public class RawImage : MaskableGraphic { public Texture texture; public Rect uvRect = new Rect(0f, 0f, 1f, 1f); internal override void Say(StringBuilder t, Rect r) => t.Append($",\"pic\":{Screens.Str(texture?.file)},\"uv\":{Screens.Num(uvRect.x, uvRect.y, uvRect.width, uvRect.height)}"); }

    public class Text : MaskableGraphic
    {
        public Font font; public string text = ""; public int fontSize = 14, resizeTextMinSize = 10, resizeTextMaxSize = 40; public TextAnchor alignment; public HorizontalWrapMode horizontalOverflow; public VerticalWrapMode verticalOverflow; public float lineSpacing = 1f; public FontStyle fontStyle; public bool supportRichText = true, resizeTextForBestFit, alignByGeometry;
        // One piece of a line with the same size and colour: <size=22>, <color=#ff8800>, <b> as in Unity.
        struct Run { public string text; public int px; public Color? color; }
        static readonly System.Text.RegularExpressions.Regex Tag = new System.Text.RegularExpressions.Regex(@"</?(?:size|color|b|i)(?:=[^>]*)?>");
        IEnumerable<Run> Runs()
        {
            string s = text ?? ""; if (!supportRichText || s.IndexOf('<') < 0) { yield return new Run { text = s, px = fontSize }; yield break; }
            var px = new Stack<int>(); var ink = new Stack<Color?>(); px.Push(fontSize); ink.Push(null); int at = 0;
            foreach (System.Text.RegularExpressions.Match m in Tag.Matches(s))
            {
                if (m.Index > at) yield return new Run { text = s.Substring(at, m.Index - at), px = px.Peek(), color = ink.Peek() };
                at = m.Index + m.Length; string t = m.Value;
                if (t.StartsWith("<size=")) px.Push(int.Parse(t.Substring(6).TrimEnd('>'))); else if (t == "</size>") px.Pop();
                else if (t.StartsWith("<color=#")) { int v = Convert.ToInt32(t.Substring(8, 6), 16); ink.Push(new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f)); } else if (t == "</color>") ink.Pop();
            }
            if (at < s.Length) yield return new Run { text = s.Substring(at), px = px.Peek(), color = ink.Peek() };
        }
        float Wide(Run r) { float w = 0f; if (font is object) foreach (char c in r.text) w += MathF.Round(font.Advance(c) * r.px); return w; }
        float Wide(List<Run> line) { float w = 0f; foreach (var r in line) w += Wide(r); return w; }
        List<List<Run>> Lines(float width)
        {
            var all = new List<List<Run>> { new List<Run>() };
            foreach (var r in Runs())
            {
                var parts = r.text.Split('\n');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (i > 0) all.Add(new List<Run>());
                    if (horizontalOverflow == HorizontalWrapMode.Overflow) { if (parts[i] != "") all[all.Count - 1].Add(new Run { text = parts[i], px = r.px, color = r.color }); continue; }
                    string piece = ""; float before = Wide(all[all.Count - 1]); var words = parts[i].Split(' ');
                    void Put() { if (piece != "") all[all.Count - 1].Add(new Run { text = piece, px = r.px, color = r.color }); }
                    for (int k = 0; k < words.Length; k++)
                    {
                        string more = k == 0 ? words[k] : piece + " " + words[k];
                        if ((piece != "" || before > 0f && k > 0) && before + Wide(new Run { text = more, px = r.px }) > width) { Put(); all.Add(new List<Run>()); before = 0f; piece = words[k]; } else piece = more;
                    }
                    Put();
                }
            }
            return all;
        }
        public float preferredWidth { get { var h = horizontalOverflow; horizontalOverflow = HorizontalWrapMode.Overflow; float w = Lines(0f).Max(Wide); horizontalOverflow = h; return w; } }
        public float preferredHeight => Lines(rectTransform.rect.width).Count * LineHigh;
        float LineHigh => (font is object ? font.LineHeight : 1.2f) * fontSize * lineSpacing;
        internal override void Say(StringBuilder t, Rect r)
        {
            string One(Run x) => $"[{Screens.Str(x.text)},{x.px}{(x.color is Color c ? "," + Screens.Num(c.r, c.g, c.b) : "")}]";
            t.Append($",\"font\":{Screens.Str(font?.file)},\"px\":{fontSize},\"align\":{(int)alignment},\"lines\":[{string.Join(",", Lines(r.width).Select(l => "[" + string.Join(",", l.Select(One)) + "]"))}],\"high\":{Screens.Num(LineHigh, font is object ? font.ascent * fontSize : fontSize)}");
        }
    }

    public struct Navigation { public enum Mode { None, Automatic } public Mode mode; }
    public class Selectable : UIBehaviour { public enum Transition { None, ColorTint } public Transition transition; public Navigation navigation; public bool interactable = true; public Graphic targetGraphic; }
    public class Slider : Selectable
    {
        public enum Direction { LeftToRight } public Direction direction; public RectTransform fillRect, handleRect; public float minValue, maxValue = 1f; public bool wholeNumbers; public Events.UnityEvent<float> onValueChanged = new Events.UnityEvent<float>();
        float v; public float value { get => v; set { v = Mathf.Clamp(value, minValue, maxValue); Show(); onValueChanged.Invoke(v); } } public void SetValueWithoutNotify(float f) { v = Mathf.Clamp(f, minValue, maxValue); Show(); }
        void Show() { float k = Mathf.InverseLerp(minValue, maxValue, v); if (fillRect) { fillRect.anchorMin = Vector2.zero; fillRect.anchorMax = new Vector2(k, 1f); } if (handleRect) { handleRect.anchorMin = new Vector2(k, 0f); handleRect.anchorMax = new Vector2(k, 1f); } }
    }
    public class InputField : Selectable
    {
        public enum ContentType { Standard, Alphanumeric } public enum LineType { SingleLine } public enum CharacterValidation { None, Alphanumeric } public delegate char OnValidateInput(string text, int at, char c);
        public string text = ""; public Text textComponent; public Graphic placeholder; public int characterLimit; public ContentType contentType; public LineType lineType; public CharacterValidation characterValidation; public TouchScreenKeyboardType keyboardType; public bool shouldHideMobileInput, isFocused; public Color caretColor, selectionColor; public int caretWidth, caretPosition; public bool customCaretColor; public OnValidateInput onValidateInput;
        public Events.UnityEvent<string> onValueChanged = new Events.UnityEvent<string>(), onEndEdit = new Events.UnityEvent<string>(), onSubmit = new Events.UnityEvent<string>(); public void ActivateInputField() { } public void DeactivateInputField() { } public void SetTextWithoutNotify(string s) => text = s; public void ForceLabelUpdate() { }
    }
    public class ScrollRect : UIBehaviour
    {
        public enum MovementType { Unrestricted, Elastic, Clamped } public MovementType movementType = MovementType.Elastic;
        public RectTransform content, viewport; public bool horizontal = true, vertical = true, inertia = true; public float decelerationRate = 0.135f, elasticity = 0.1f, scrollSensitivity = 1f; public Vector2 velocity; public Events.UnityEvent<Vector2> onValueChanged = new Events.UnityEvent<Vector2>();
        float Free => Mathf.Max(0f, content.rect.height - (viewport ? viewport : (RectTransform)transform).rect.height);
        public float verticalNormalizedPosition { get => Free > 0f ? 1f - content.anchoredPosition.y / Free : 1f; set => content.anchoredPosition = new Vector2(content.anchoredPosition.x, (1f - value) * Free); }
        Vector2 last; void LateUpdate() { if (content && (content.anchoredPosition - last).sqrMagnitude > 0f) { last = content.anchoredPosition; onValueChanged.Invoke(last); } }
    }
    public class ContentSizeFitter : UIBehaviour { public enum FitMode { Unconstrained, MinSize, PreferredSize } public FitMode horizontalFit, verticalFit; void LateUpdate() { if (verticalFit == FitMode.PreferredSize && TryGetComponent<Text>(out var t)) t.rectTransform.sizeDelta = new Vector2(t.rectTransform.sizeDelta.x, t.preferredHeight); } }
}
