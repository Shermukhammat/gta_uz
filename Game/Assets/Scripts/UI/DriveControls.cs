using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// Left thumb: arrows, steering wheel or tilt. The thumb can slide from one arrow to the other without lifting.
public class SteerControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    const float WheelTurn = 80f;          // degrees of finger rotation for full lock
    RectTransform area, wheel;
    Image leftGlow, rightGlow;
    RectTransform leftBtn, rightBtn;
    GameObject arrows, wheelRoot, tiltRoot;
    Image tiltMark;
    readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
    float angle, lastFinger;
    int wheelFinger = -100;
    float tiltZero;

    public static SteerControl Create(Transform parent)
    {
        var rt = Ui.Box(parent, "Steer", Ui.BottomLeft, Vector2.zero, new Vector2(640, 470), Vector2.zero);
        Ui.Pic(rt, "white", Color.clear, true);
        var s = rt.gameObject.AddComponent<SteerControl>();
        s.Build(rt);
        return s;
    }

    void Build(RectTransform rt)
    {
        area = rt;
        arrows = Ui.Fill(rt, "Arrows").gameObject;
        leftBtn = Arrow("left", 150, out leftGlow); rightBtn = Arrow("right", 390, out rightGlow);
        wheelRoot = Ui.Fill(rt, "WheelRoot").gameObject;
        wheel = Ui.Box(wheelRoot.transform, "Wheel", Ui.BottomLeft, new Vector2(262, 232), new Vector2(400, 400));
        Ui.Pic(wheel, "steering_wheel", new Color(1, 1, 1, 0.94f));
        tiltRoot = Ui.Fill(rt, "TiltRoot").gameObject;
        var bar = Ui.Box(tiltRoot.transform, "Bar", Ui.BottomLeft, new Vector2(270, 120), new Vector2(360, 12));
        Ui.Pic(bar, "chip", new Color(1, 1, 1, 0.22f));
        tiltMark = Ui.Icon(bar, "knob", Vector2.zero, 46, Color.white);
        Apply();
        Settings.Changed += Apply;
    }

    RectTransform Arrow(string icon, float x, out Image glow)
    {
        var b = Ui.Box(arrows.transform, icon, Ui.BottomLeft, new Vector2(x, 170), new Vector2(206, 206));
        Ui.Pic(b, "glass", Color.white);
        glow = Ui.Pic(Ui.Fill(b, "Glow"), "disc", new Color(Ui.Accent.r, Ui.Accent.g, Ui.Accent.b, 0));
        Ui.Icon(b, icon, Vector2.zero, 104, Ui.White);
        return b;
    }

    void OnDestroy() => Settings.Changed -= Apply;

    void Apply()
    {
        var m = Settings.Steer;
        arrows.SetActive(m == SteerMode.Buttons); wheelRoot.SetActive(m == SteerMode.Wheel); tiltRoot.SetActive(m == SteerMode.Tilt);
#if ENABLE_INPUT_SYSTEM
        var acc = UnityEngine.InputSystem.Accelerometer.current;
        if (acc != null)
        {
            if (m == SteerMode.Tilt) UnityEngine.InputSystem.InputSystem.EnableDevice(acc);
            else if (acc.enabled) UnityEngine.InputSystem.InputSystem.DisableDevice(acc);
        }
#endif
        tiltZero = 0f;
        angle = 0f;
    }

    void OnDisable()
    {
        fingers.Clear(); wheelFinger = -100; angle = 0f;
        GameInput.Touch.steer = 0f; GameInput.Touch.steerAnalog = false;
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    Vector2 Local(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
        return p;
    }

    public void OnPointerDown(PointerEventData e)
    {
        fingers[e.pointerId] = Local(e);
        if (Settings.Steer == SteerMode.Wheel && wheelFinger == -100) { wheelFinger = e.pointerId; lastFinger = FingerAngle(Local(e)); }
    }

    public void OnPointerUp(PointerEventData e)
    {
        fingers.Remove(e.pointerId);
        if (e.pointerId == wheelFinger) wheelFinger = -100;
    }

    public void OnDrag(PointerEventData e)
    {
        fingers[e.pointerId] = Local(e);
        if (e.pointerId != wheelFinger) return;
        float a = FingerAngle(Local(e));
        angle = Mathf.Clamp(angle - Mathf.DeltaAngle(lastFinger, a), -WheelTurn, WheelTurn);
        lastFinger = a;
    }

    float FingerAngle(Vector2 p) { Vector2 d = p - wheel.anchoredPosition; return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; }

    void Update()
    {
        float steer = 0f; bool analog = false;
        switch (Settings.Steer)
        {
            case SteerMode.Buttons:
                bool l = false, r = false;
                float mid = (leftBtn.anchoredPosition.x + rightBtn.anchoredPosition.x) * 0.5f;
                foreach (var p in fingers.Values) { if (p.x < mid) l = true; else r = true; }
                steer = (r ? 1f : 0f) - (l ? 1f : 0f);
                Press(leftBtn, leftGlow, l); Press(rightBtn, rightGlow, r);
                break;
            case SteerMode.Wheel:
                if (wheelFinger == -100) angle = Mathf.MoveTowards(angle, 0f, (240f + 6f * Mathf.Abs(angle)) * Time.unscaledDeltaTime);
                wheel.localRotation = Quaternion.Euler(0, 0, -angle);
                steer = Mathf.Clamp(angle / WheelTurn * Settings.SteerSensitivity * 1.05f, -1f, 1f); analog = true;
                break;
            case SteerMode.Tilt:
#if ENABLE_INPUT_SYSTEM
                var acc = UnityEngine.InputSystem.Accelerometer.current;
                if (acc != null && acc.enabled) steer = Mathf.Clamp((acc.acceleration.ReadValue().x - tiltZero) / 0.34f * Settings.SteerSensitivity, -1f, 1f);
#endif
                analog = true;
                tiltMark.rectTransform.anchoredPosition = new Vector2(steer * 160f, 0);
                break;
        }
        GameInput.Touch.steer = steer; GameInput.Touch.steerAnalog = analog;
    }

    static void Press(RectTransform rt, Image glow, bool on)
    {
        float k = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
        rt.localScale = Vector3.one * Mathf.Lerp(rt.localScale.x, on ? 0.93f : 1f, k);
        var c = glow.color; c.a = Mathf.Lerp(c.a, on ? 0.42f : 0f, k); glow.color = c;
    }
}

/// Right thumb: gas, brake and the parking brake. The thumb can slide between them.
public class PedalControl : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    class Pedal { public RectTransform rt; public Image glow; public float grow; public bool held; public float push; }
    RectTransform area;
    Pedal gas, brake, hand;
    BrakeHandle handle;
    readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
    readonly HashSet<int> pulling = new HashSet<int>();                    // fingers that came down on the parking brake

    public static PedalControl Create(Transform parent)
    {
        var rt = Ui.Box(parent, "Pedals", Ui.BottomRight, Vector2.zero, new Vector2(SpeedPlace.Pedals, 560), new Vector2(1, 0));
        Ui.Pic(rt, "white", Color.clear, true);
        var p = rt.gameObject.AddComponent<PedalControl>();
        p.area = rt;
        p.gas = p.Make("pedal_gas", "pedal_mask_gas", new Vector2(-150, 218), new Vector2(200, 330), new Color(0.3f, 0.95f, 0.5f), 34);
        p.brake = p.Make("pedal_brake", "pedal_mask_brake", new Vector2(-405, 163), new Vector2(260, 220), new Color(1f, 0.35f, 0.28f), 24);
        p.handle = BrakeHandle.Create(rt, new Vector2(-405, 370)); p.hand = new Pedal { rt = p.handle.Box };
        return p;
    }

    Pedal Make(string pic, string mask, Vector2 pos, Vector2 size, Color glow, float grow)
    {
        var rt = Ui.Box(transform, pic, Ui.BottomRight, pos, size);
        Ui.Pic(rt, pic, new Color(1, 1, 1, 0.92f));
        return new Pedal { rt = rt, glow = Ui.Pic(Ui.Fill(rt, "Glow"), mask, new Color(glow.r, glow.g, glow.b, 0)), grow = grow };
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e) { fingers[e.pointerId] = e.position; if (Distance(hand, e.position) < Mathf.Min(Distance(gas, e.position), Distance(brake, e.position))) pulling.Add(e.pointerId); }
    public void OnDrag(PointerEventData e) => fingers[e.pointerId] = e.position;
    public void OnPointerUp(PointerEventData e) { fingers.Remove(e.pointerId); pulling.Remove(e.pointerId); }

    void OnDisable()
    {
        fingers.Clear(); pulling.Clear();
        GameInput.Touch.throttle = GameInput.Touch.brake = 0f; GameInput.Touch.handbrake = false;
    }

    static float Distance(Pedal p, Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(p.rt, screen, null, out var l);
        Vector2 h = p.rt.sizeDelta * 0.5f;
        return new Vector2(Mathf.Max(0, Mathf.Abs(l.x) - h.x), Mathf.Max(0, Mathf.Abs(l.y) - h.y)).magnitude;
    }

    void Update()
    {
        gas.held = brake.held = hand.held = false; gas.push = brake.push = 0f;
        foreach (var one in fingers)
        {
            Vector2 f = one.Value;
            float g = Distance(gas, f), b = Distance(brake, f), h = Distance(hand, f);
            if (h > 0f && !pulling.Contains(one.Key)) h = 1000f;                // a thumb that slides up from the brake has to be right on it: it stays on
            var best = g <= b && g <= h ? gas : b <= h ? brake : hand;
            if (Mathf.Min(g, Mathf.Min(b, h)) < 90f) { best.held = true; best.push = Mathf.Max(best.push, Push(best, f)); }
        }
        GameInput.Touch.throttle = gas.push;
        GameInput.Touch.brake = brake.push;
        GameInput.Touch.handbrake = hand.held;
        Animate(gas); Animate(brake);
        var car = Game.PlayerCar; var parking = (car?.Driver as PlayerDriver)?.parking;
        handle.Show(car != null && car.Spec && car.Spec.electricBrake, parking != null ? parking.Pulls : hand.held, hand.held, parking != null ? parking.Fights : 0f);
    }

    /// Finger on the lower edge = light foot, from the middle upwards = pedal to the floor.
    static float Push(Pedal p, Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(p.rt, screen, null, out var l);
        return Mathf.Lerp(0.3f, 1f, Mathf.InverseLerp(-0.52f, -0.02f, l.y / p.rt.sizeDelta.y));
    }

    static void Animate(Pedal p)
    {
        float k = 1f - Mathf.Exp(-22f * Time.unscaledDeltaTime);
        var c = p.glow.color; c.a = Mathf.Lerp(c.a, p.held ? 0.28f : 0f, k); p.glow.color = c;
        float s = Mathf.Lerp(p.rt.localScale.y, p.held ? 0.94f : 1f, k);
        p.rt.localScale = new Vector3(Mathf.Lerp(1f, s, 0.4f), s, 1f);      // looks like the pedal tips away
    }
}

/// Floating joystick for walking: appears under the thumb on the left half of the screen. Pushing it past the rim runs.
public class WalkStick : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    const float Radius = 120f;
    RectTransform area, ring, knob;
    Image ringPic;
    int finger = -100;
    Vector2 home = new Vector2(270, 250), origin;

    public static WalkStick Create(Transform parent)
    {
        var rt = Ui.Box(parent, "WalkStick", Ui.BottomLeft, Vector2.zero, new Vector2(820, 760), Vector2.zero);
        Ui.Pic(rt, "white", Color.clear, true);
        var s = rt.gameObject.AddComponent<WalkStick>();
        s.area = rt;
        s.ring = Ui.Box(rt, "Ring", Ui.BottomLeft, s.home, Vector2.one * Radius * 2.3f);
        Ui.Pic(s.ring, "glass", new Color(1, 1, 1, 0.75f));
        s.ringPic = Ui.Pic(Ui.Fill(s.ring, "Edge"), "ring_thin", new Color(1, 1, 1, 0.35f));
        s.knob = Ui.Box(s.ring, "Knob", Ui.Center, Vector2.zero, Vector2.one * 124);
        Ui.Pic(s.knob, "stick", Color.white);
        return s;
    }

    Vector2 Local(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
        return p;
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

    public void OnPointerDown(PointerEventData e)
    {
        if (finger != -100) return;
        finger = e.pointerId;
        origin = Local(e);
        origin.x = Mathf.Max(origin.x, 160f); origin.y = Mathf.Max(origin.y, 160f);
        ring.anchoredPosition = origin;
        Move(Local(e));
    }

    public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Move(Local(e)); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Release(); }
    void OnDisable() => Release();

    void Move(Vector2 p)
    {
        Vector2 d = p - origin;
        float len = d.magnitude;
        if (len > Radius * 1.5f) { origin += d.normalized * (len - Radius * 1.5f); ring.anchoredPosition = origin; d = p - origin; }
        Vector2 v = d / Radius;
        bool run = v.magnitude > 1.08f;
        v = Vector2.ClampMagnitude(v, 1f);
        knob.anchoredPosition = v * Radius * 0.72f;
        GameInput.Touch.move = v.magnitude < 0.12f ? Vector2.zero : v;
        GameInput.Touch.run = run;
        ringPic.color = run ? new Color(Ui.Warm.r, Ui.Warm.g, Ui.Warm.b, 0.95f) : new Color(1, 1, 1, 0.35f);
    }

    void Release()
    {
        finger = -100;
        GameInput.Touch.move = Vector2.zero; GameInput.Touch.run = false;
        if (!ring) return;
        ring.anchoredPosition = home; knob.anchoredPosition = Vector2.zero; ringPic.color = new Color(1, 1, 1, 0.35f);
    }
}

/// Simple held button (horn).
public class HoldTouch : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    public System.Action<bool> Held;
    public void OnPointerDown(PointerEventData e) => Held?.Invoke(true);
    public void OnPointerUp(PointerEventData e) => Held?.Invoke(false);
    void OnDisable() => Held?.Invoke(false);
}
