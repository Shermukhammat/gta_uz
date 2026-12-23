using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Gear lever for the manual gearbox. Tap a number, or pull the knob through the H like in a real car.
/// Reverse sits at the end of the last column. Letting go between the gears springs back to neutral.
public class ShifterControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    const float ColumnGap = 92f, RowY = 88f, Engage = 46f;
    class Slot { public int gear; public Vector2 at; public Text label; }

    RectTransform area, plate, knob;
    Text knobText;
    readonly List<Slot> slots = new List<Slot>();
    readonly List<GameObject> parts = new List<GameObject>();
    int columns, builtFor = -1, finger = -100;
    Vector2 hand;

    public static ShifterControl Create(Transform parent)
    {
        var rt = Ui.Box(parent, "Shifter", Ui.BottomRight, new Vector2(-560, 40), new Vector2(330, 316), new Vector2(1, 0));
        Ui.Pic(rt, "white", Color.clear, true);
        var s = rt.gameObject.AddComponent<ShifterControl>();
        s.area = rt;
        s.plate = Ui.Fill(rt, "Plate");
        Ui.Pic(s.plate, "panel", new Color(0.02f, 0.035f, 0.05f, 0.62f));
        Ui.Pic(Ui.Fill(rt, "Edge"), "panel_line", Ui.Line);
        s.knob = Ui.Box(rt, "Knob", Ui.Center, Vector2.zero, new Vector2(104, 104));
        Ui.Pic(s.knob, "disc", new Color(0.05f, 0.07f, 0.09f, 0.96f));
        Ui.Pic(Ui.Fill(s.knob, "Rim"), "ring_thin", new Color(0.85f, 0.90f, 0.93f, 0.9f));
        s.knobText = Ui.Label(Ui.Fill(s.knob, "Text"), "N", 54, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title, false);
        s.Build(5);
        return s;
    }

    void Build(int gears)
    {
        if (gears == builtFor) return;
        builtFor = gears;
        foreach (var g in parts) Destroy(g);
        parts.Clear(); slots.Clear();
        columns = gears / 2 + 1;                                          // reverse is the last place
        area.sizeDelta = new Vector2(146 + (columns - 1) * ColumnGap, 316);
        float x0 = -(columns - 1) * ColumnGap * 0.5f;
        Rail(new Vector2(0, 0), new Vector2((columns - 1) * ColumnGap + 14, 14));
        for (int i = 0; i <= gears; i++)
        {
            int gear = i < gears ? i + 1 : -1, col = i < gears ? i / 2 : columns - 1;
            bool upper = i < gears && i % 2 == 0;
            var at = new Vector2(x0 + col * ColumnGap, upper ? RowY : -RowY);
            Rail(at * new Vector2(1f, 0.5f), new Vector2(14, RowY));
            var t = Ui.Label(Ui.Box(area, "Gear" + gear, Ui.Center, at + new Vector2(0, upper ? 36 : -36), new Vector2(60, 44)), gear < 0 ? "R" : gear.ToString(), 36, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.title);
            parts.Add(t.gameObject);
            slots.Add(new Slot { gear = gear, at = at, label = t });
        }
        knob.SetAsLastSibling();
    }

    void Rail(Vector2 at, Vector2 size)
    {
        var r = Ui.Box(area, "Rail", Ui.Center, at, size);
        Ui.Pic(r, "white", new Color(1f, 1f, 1f, 0.20f));
        parts.Add(r.gameObject);
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e) { if (finger != -100) return; finger = e.pointerId; Move(e); }
    public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Move(e); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) finger = -100; }
    void OnDisable() => finger = -100;

    void Move(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
        p -= area.rect.center;
        float half = (columns - 1) * ColumnGap * 0.5f;
        Slot best = null; float bestX = float.MaxValue;
        if (Mathf.Abs(p.y) > Engage * 0.7f)
            foreach (var s in slots)
            {
                if (s.at.y > 0f != p.y > 0f) continue;
                float d = Mathf.Abs(s.at.x - p.x);
                if (d < bestX) { bestX = d; best = s; }
            }
        hand = best != null ? new Vector2(best.at.x, Mathf.Clamp(p.y, -RowY, RowY)) : new Vector2(Mathf.Clamp(p.x, -half, half), 0f);
        int gear = best != null && Mathf.Abs(p.y) > Engage ? best.gear : 0;
        if (gear != GameInput.Gear) GameInput.SetGear(gear);
    }

    void Update()
    {
        Build(Mathf.Clamp(GameInput.TopGear, 3, 6));
        Vector2 at = Vector2.zero;
        foreach (var s in slots)
        {
            bool on = s.gear == GameInput.Gear;
            if (on) at = s.at;
            var c = on ? Ui.Accent : Ui.White;
            if (s.label.color != c) s.label.color = c;
        }
        if (finger != -100) at = hand;
        knob.anchoredPosition = Vector2.Lerp(knob.anchoredPosition, at, 1f - Mathf.Exp(-26f * Time.unscaledDeltaTime));
        int g = GameInput.Gear;
        string name = g == 0 ? "N" : g < 0 ? "R" : Names[g];
        if (knobText.text != name) knobText.text = name;
    }

    static readonly string[] Names = { "N", "1", "2", "3", "4", "5", "6", "7" };
}

/// Clutch pedal under the left thumb (only when switched on in the settings). Comes back slowly, so a tap gives a soft start.
public class ClutchControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    RectTransform pedal;
    Image glow;
    int finger = -100;
    float push, wanted;

    public static ClutchControl Create(Transform parent)
    {
        var rt = Ui.Box(parent, "Clutch", Ui.BottomLeft, new Vector2(640, 150), new Vector2(250, 270));
        Ui.Pic(rt, "white", Color.clear, true);
        var c = rt.gameObject.AddComponent<ClutchControl>();
        c.pedal = Ui.Box(rt, "Pedal", Ui.Center, new Vector2(0, -8), new Vector2(204, 172));
        Ui.Pic(c.pedal, "pedal_brake", new Color(1, 1, 1, 0.92f));
        c.glow = Ui.Pic(Ui.Fill(c.pedal, "Glow"), "pedal_mask_brake", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0f));
        Ui.Label(Ui.Box(rt, "Name", Ui.Top, new Vector2(0, -16), new Vector2(240, 30)), "SSEPLENIYE", 24, Ui.Dim);
        return c;
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e) { finger = e.pointerId; wanted = 1f; }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) { finger = -100; wanted = 0f; } }

    /// Sliding the finger down lets the pedal come up bit by bit.
    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != finger) return;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(pedal, e.position, e.pressEventCamera, out var p);
        wanted = Mathf.Clamp01(1f + (p.y + 40f) / 170f);
    }

    void OnDisable() { finger = -100; wanted = push = 0f; GameInput.Touch.clutch = 0f; }

    void Update()
    {
        float dt = Time.deltaTime;
        push = Mathf.MoveTowards(push, wanted, dt * (wanted > push ? 9f : finger != -100 ? 5f : 1.7f));
        GameInput.Touch.clutch = push;
        pedal.localScale = new Vector3(1f - 0.03f * push, 1f - 0.08f * push, 1f);
        var c = glow.color; c.a = 0.30f * push; glow.color = c;
    }
}
