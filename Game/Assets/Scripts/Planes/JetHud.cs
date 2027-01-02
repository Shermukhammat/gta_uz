using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// The flying panel: stick on the left, throttle, afterburner and brake on the right, speed and height below.
public class JetHud : MonoBehaviour
{
    public Vector2 Stick => stick.Value;
    public float Throttle { get => throttle.Lifts ? 0f : throttle.Value; set { if (!throttle.Lifts) throttle.Value = value; } }
    /// The lever lifts the plane, which stands on its jets.
    public bool Lifts { set => throttle.Lifts = value; }
    public float Rise => throttle.Rise;
    public bool Burner { get; private set; }
    public bool Brake { get; private set; }
    public bool Shoots { get; private set; }                       // the button of the gun is held
    public Action<Vector2> Swiped;
    /// A finger has come to or left the free part of the screen.
    public Action<bool> Touched;
    public Action TappedTwice;

    JetPilot pilot;
    JetStick stick; JetThrottle throttle;
    TapButton burner, brake, stunt, exit, roll, wheels, land, hover, eject, gun; float pulls; bool pulling;
    Text speed, height, fuel, minutes, hint, far; RectTransform level; Image ink;
    RectTransform all, horizon, mark, numbers, cross; Text rounds; int lastRounds = -1;
    Camera cam;
    int lastSpeed = -1, lastHeight = -1, lastFar = -1, lastFuel = -1, lastMinutes = -1; string lastHint = "";
    Runway ahead; float looked;

    public static JetHud Create(Hud hud, JetPilot pilot)
    {
        var layer = Ui.Layer(hud.Safe, "Jet", true);
        layer.transform.SetAsFirstSibling();                       // map and pause stay on top
        var h = layer.gameObject.AddComponent<JetHud>(); h.pilot = pilot; h.Build(layer.transform);
        layer.gameObject.SetActive(false);
        return h;
    }

    void Build(Transform t)
    {
        var pad = Ui.Fill(t, "LookPad"); Ui.Pic(pad, "white", Color.clear, true);
        var look = pad.gameObject.AddComponent<JetLookPad>(); look.Moved = d => Swiped?.Invoke(d); look.Twice = () => TappedTwice?.Invoke(); look.Held = on => Touched?.Invoke(on);

        stick = JetStick.Create(t);
        throttle = JetThrottle.Create(t);
        burner = Hold(t, "FORSAJ", new Vector2(-372, 150), 190, Ui.Accent, on => Burner = on);
        brake = Hold(t, "TORMOZ", new Vector2(-372, 352), 146, Ui.Red, on => { Brake = on; if (on) Throttle = 0f; });
        gun = Hold(t, "OTISH", new Vector2(-748, 334), 168, Ui.Warm, on => Shoots = on);
        rounds = Ui.Label(Ui.Box(gun.transform, "Rounds", Ui.Center, new Vector2(0, -42), new Vector2(120, 30)), "", 26, Ui.White);
        hover = Named(t, "hover", "VERTIKAL", () => pilot.Vertical()); Put(hover, -372, 532);          // the F-35 only
        stunt = Named(t, "reset", "TRYUK", () => { pilot.Stunt = !pilot.Stunt; Toast.Say(pilot.Stunt ? "Tryuk rejimi: aylana oling!" : "Oddiy parvoz"); });
        wheels = Named(t, "legs", "G‘ILDIRAK", () => { if (pilot.Now) pilot.Now.MoveWheels(); });
        land = Named(t, "landing", "QO‘NISH", () => pilot.Land());
        Ui.Round(t, "camera", Ui.TopRight, new Vector2(-84, -206), 96, () => GameInput.Touch.camera = true);
        eject = Ui.Round(t, "eject", Ui.TopRight, new Vector2(-84, -330), 112, null, 0.66f); eject.sound = null; eject.gameObject.AddComponent<HoldTouch>().Held = on => { pulling = on; if (on) Sfx.Play2D("ui_click"); };      // where the way out is on the ground
        eject.label = Ui.Label(Ui.Box(eject.transform, "Name", Ui.Bottom, new Vector2(0, -14), new Vector2(190, 28)), "KATAPULTA", 24, Ui.White);
        exit = Ui.Round(t, "exit_car", Ui.TopRight, new Vector2(-84, -330), 112, () => GameInput.Touch.enterExit = true, 0.58f);
        roll = Ui.Round(t, "garage", Ui.TopRight, new Vector2(-222, -330), 112, pilot.RollIn, 0.58f); roll.on = true;          // on the apron of his hangar
        Ui.Label(Ui.Box(roll.transform, "Name", Ui.Bottom, new Vector2(0, -14), new Vector2(180, 28)), "ANGARGA", 24, Ui.White);

        var box = numbers = Ui.Box(t, "Numbers", Ui.Bottom, new Vector2(0, 26), new Vector2(760, 128), new Vector2(0.5f, 0));
        Ui.Pic(Ui.Fill(box, "Back"), "panel", new Color(0.02f, 0.035f, 0.05f, 0.5f));
        speed = Number(box, -250, "TEZLIK, km/soat", out _); height = Number(box, 0, "BALANDLIK, m", out _); fuel = Number(box, 250, "YOQILG‘I", out minutes);
        foreach (float x in new[] { -125f, 125f }) Ui.Pic(Ui.Box(box, "Split", Ui.Center, new Vector2(x, 0f), new Vector2(2, 84)), "white", Ui.Line);
        var bar = Ui.Box(box, "Tank", Ui.Center, new Vector2(250, -58), new Vector2(Bar, 5)); Ui.Pic(bar, "white", new Color(1f, 1f, 1f, 0.18f));
        level = Ui.Box(bar, "Level", new Vector2(0f, 0.5f), Vector2.zero, new Vector2(Bar, 5), new Vector2(0f, 0.5f)); ink = Ui.Pic(level, "white", Ui.White);

        // A thin line that stays level: shows how far the jet leans.
        horizon = Ui.Box(t, "Horizon", Ui.Center, new Vector2(0, 0), new Vector2(10, 10));
        foreach (float x in new[] { -150f, 150f }) Ui.Pic(Ui.Box(horizon, "Line", Ui.Center, new Vector2(x, 0), new Vector2(110, 4)), "white", new Color(1f, 1f, 1f, 0.5f));
        // Straight ahead of the nose: where the gun fires.
        cross = Ui.Box(t, "Cross", Ui.Center, Vector2.zero, new Vector2(54, 54)); cross.SetSiblingIndex(1);
        for (int k = 0; k < 4; k++) { var arm = Ui.Box(cross, "Arm", Ui.Center, new Vector2(k == 0 ? -20 : k == 1 ? 20 : 0, k == 2 ? -20 : k == 3 ? 20 : 0), k < 2 ? new Vector2(14, 3) : new Vector2(3, 14)); Ui.Pic(arm, "white", new Color(1f, 1f, 1f, 0.8f)); }
        // Where the runway is that one can land on.
        all = (RectTransform)t; mark = Ui.Box(t, "Runway", Ui.Center, Vector2.zero, new Vector2(64, 64)); mark.SetSiblingIndex(1);
        Ui.Pic(Ui.Fill(mark, "Ring"), "ring_thin", new Color(1f, 1f, 1f, 0.75f)); Ui.Pic(Ui.Box(mark, "Strip", Ui.Center, Vector2.zero, new Vector2(7, 30)), "white", new Color(1f, 1f, 1f, 0.85f));
        far = Ui.Label(Ui.Box(mark, "Far", Ui.Bottom, new Vector2(0, -16), new Vector2(200, 30)), "", 26, Ui.White);
        hint = Ui.Label(Ui.Box(t, "Hint", Ui.Top, new Vector2(0, -210), new Vector2(1000, 60)), "", 42, Ui.Warm, TextAnchor.MiddleCenter, Ui.Skin.title);
    }

    static TapButton Named(Transform t, string icon, string name, Action tap)
    {
        var b = Ui.Round(t, icon, Ui.BottomRight, Vector2.zero, 116, tap);
        b.label = Ui.Label(Ui.Box(b.transform, "Name", Ui.Bottom, new Vector2(0, -14), new Vector2(170, 28)), name, 24, Ui.White);
        return b;
    }

    /// An airliner has no afterburner and flies no loops: the other buttons move down.
    void Arrange(bool heavy, bool hovers)
    {
        hover.gameObject.SetActive(hovers);
        burner.gameObject.SetActive(!heavy); gun.gameObject.SetActive(!heavy); stunt.gameObject.SetActive(!heavy);
        Put(brake, -372, heavy ? 128 : 352); Put(stunt, -560, 104); Put(wheels, -560, heavy ? 104 : 254); Put(land, -560, heavy ? 254 : 404);
    }

    static void Put(TapButton b, float x, float y) => ((RectTransform)b.transform).anchoredPosition = new Vector2(x, y);

    const float Bar = 190f;

    static Text Number(RectTransform box, float x, string unit, out Text name)
    {
        name = Ui.Label(Ui.Box(box, "Unit", Ui.Center, new Vector2(x, -42), new Vector2(240, 28)), unit, 21, Ui.Dim);
        return Ui.Label(Ui.Box(box, "Number", Ui.Center, new Vector2(x, 12), new Vector2(240, 80)), "0", 76, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
    }

    static TapButton Hold(Transform t, string name, Vector2 pos, float size, Color glow, Action<bool> held)
    {
        var rt = Ui.Box(t, name, Ui.BottomRight, pos, new Vector2(size, size));
        Ui.Pic(rt, "glass", Color.white, true);
        Ui.Pic(Ui.Fill(rt, "Back"), "disc", new Color(0.02f, 0.03f, 0.04f, 0.34f));
        var b = rt.gameObject.AddComponent<TapButton>(); b.sound = null;
        b.glow = Ui.Pic(Ui.Fill(rt, "Glow"), "disc", new Color(glow.r, glow.g, glow.b, 0f));
        Ui.Pic(Ui.Fill(rt, "Edge"), "ring_thin", new Color(glow.r, glow.g, glow.b, 0.8f));
        b.label = Ui.Label(Ui.Fill(rt, "Text"), name, Mathf.RoundToInt(size * 0.2f), Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        rt.gameObject.AddComponent<HoldTouch>().Held = held;
        return b;
    }

    public void Reset() { Lifts = false; throttle.Value = 0f; Burner = Brake = Shoots = false; lastRounds = -1; lastSpeed = lastHeight = lastFar = lastFuel = lastMinutes = -1; looked = 0f; if (pilot.Now) Arrange(pilot.Now.numbers.heavy, pilot.Now.numbers.hovers); }
    void OnDisable() { Burner = Brake = Shoots = pulling = false; pulls = 0f; }

    /// Held for a moment, so that nobody falls out by accident.
    const float Pull = 0.7f;
    bool Ejects()
    {
        bool can = pilot.CanEject; Show(eject, can); if (!can) { pulls = 0f; pulling = false; return false; }
        pulls = pulling ? pulls + Time.deltaTime : 0f; eject.on = pulling && pulls % 0.2f < 0.12f; if (pulls < Pull) return false;
        pulling = false; pulls = 0f; pilot.Eject(); return true;
    }

    void Update()
    {
        var j = pilot.Now; if (!j) return;
        var f = j.Flight;
        int v = Mathf.RoundToInt(f.Speed * 3.6f), h = Mathf.Max(0, Mathf.RoundToInt(j.Height));
        if (v != lastSpeed) { lastSpeed = v; speed.text = v.ToString(); }
        if (h != lastHeight) { lastHeight = h; height.text = h.ToString(); }
        ShowFuel(j.tank);
        stunt.on = pilot.Stunt; burner.on = pilot.Input.burner; land.on = pilot.Auto != null || pilot.Sinking;
        hover.on = f.Hover && (f.Jets >= 1f || Time.time % 0.5f < 0.25f);
        wheels.on = j.WheelsMove ? Time.time % 0.5f < 0.25f : j.WheelsDown;
        Show(wheels, !f.grounded && !f.Hover); Show(land, !f.grounded); if (!f.numbers.heavy) Show(stunt, !f.Hover);
        ShowRunway(f); ShowGun(j);
        bool inside = pilot.Seated && j.cockpit; if (numbers.gameObject.activeSelf == inside) { numbers.gameObject.SetActive(!inside); horizon.gameObject.SetActive(!inside); }          // there the glass and the screens say it
        horizon.localRotation = Quaternion.Euler(0f, 0f, f.bank); if (Ejects()) return;
        exit.gameObject.SetActive(f.grounded && f.Speed < 2.5f && !eject.gameObject.activeSelf); roll.gameObject.SetActive(Hangar.Instance && Hangar.Instance.Reaches(j));
        string s = pulling ? "Ushlab turing: katapulta" : j.Harm.Burning ? "YONMOQDA! Katapultani bosib turing yoki qo‘ning" : pilot.Auto != null ? Auto() : f.Hover || f.Jets > 0f && !f.grounded ? OnJets(j) : f.dry ? f.grounded ? "Yoqilg‘i yo‘q" : "DVIGATEL O‘CHDI: sirpanib qo‘ning" + (pilot.CanEject ? " yoki katapulta" : "") : f.Slow ? "TEZLIK PAST! Gaz bering"
            : f.grounded && f.Speed < 1f && pilot.Input.throttle < 0.05f ? "Gazni yuqoriga suring"
            : f.grounded && f.Lift >= 1f && pilot.Input.throttle > 0.1f ? "Dastani yuqoriga: parvoz!"
            : j.TooFast ? "Qo‘nish uchun gazni kamaytiring" : "";
        if (s != lastHint) { lastHint = s; hint.text = s; }
    }

    /// Warm when a quarter is left, red and blinking near the end. A new text only when a number changes.
    void ShowFuel(JetTank t)
    {
        int k = Mathf.CeilToInt(t.Share * 100f), m = Mathf.CeilToInt(t.Minutes);
        if (k != lastFuel) { lastFuel = k; fuel.text = k + "%"; level.sizeDelta = new Vector2(Bar * t.Share, 5f); }
        if (m != lastMinutes) { lastMinutes = m; minutes.text = m > 0 ? $"YOQILG‘I, {m} daqiqa" : "YOQILG‘I YO‘Q"; }
        Color c = t.Share > JetTank.Low ? Color.white : t.Share > JetTank.Last ? Ui.Warm : Ui.Red; if (t.Share <= JetTank.Last && Time.time % 0.8f > 0.5f) c.a = 0.45f;
        if (fuel.color != c) { fuel.color = c; ink.color = c; }
    }

    void ShowGun(Jet j)
    {
        bool can = pilot.Gun && pilot.Gun.Ready; Show(gun, can); if (!can) Shoots = false;
        if (can && j.drum.Rounds != lastRounds) { lastRounds = j.drum.Rounds; rounds.text = lastRounds.ToString(); rounds.color = lastRounds > JetDrum.Full / 5 ? Ui.White : Ui.Red; }
        gun.on = can && pilot.Gun.Fires;
        if (!cam) cam = Camera.main;
        Vector3 v = can && cam ? cam.WorldToViewportPoint(j.transform.TransformPoint(JetGun.Place(j.id)) + j.transform.forward * 600f) : Vector3.zero;
        bool seen = v.z > 0f && v.x > 0.03f && v.x < 0.97f && v.y > 0.03f && v.y < 0.97f; if (cross.gameObject.activeSelf != seen) cross.gameObject.SetActive(seen);
        if (seen && RectTransformUtility.ScreenPointToLocalPointInRectangle(all, new Vector2(v.x * Screen.width, v.y * Screen.height), null, out var at)) cross.anchoredPosition = at - all.rect.center;
    }

    static void Show(TapButton b, bool on) { if (b.gameObject.activeSelf != on) b.gameObject.SetActive(on); }

    string OnJets(Jet j)
    {
        var f = j.Flight;
        if (!f.Hover) return "Tezlik olyapti";
        if (f.grounded) return f.Jets < 1f ? "Dvigatel pastga buriliyapti" : pilot.Input.rise > 0.1f ? "" : "Dastakni yuqoriga suring";
        bool lands = pilot.Sinking || pilot.Input.rise < 0f;
        if (!j.Clear && lands && j.Height < 12f) return "Joy band: bu yerga qo‘nib bo‘lmaydi";
        if (Time.time - j.Touched < 0.6f) return lands ? "Joy tor: bu yerga qo‘nib bo‘lmaydi" : "Joy tor";
        return pilot.Sinking ? "Pastga tushyapti" : f.Speed > 25f ? "Havoda to‘xtayapti" : "";
    }

    /// What the autopilot is doing. A new text only when the number on the screen changes.
    string Auto()
    {
        var a = pilot.Auto; if (a.Now == Landing.Phase.Roll) return "Avtopilot: tormoz beryapti";
        int k = Mathf.Max(1, Mathf.RoundToInt(a.Left / 100f)); if (k == autoFar) return autoText;
        autoFar = k; return autoText = $"Avtopilot qo‘nyapti: {k / 10},{k % 10} km qoldi";
    }
    int autoFar = -1; string autoText = "";

    void ShowRunway(JetFlight f)
    {
        if (Time.time > looked) { looked = Time.time + 0.5f; ahead = f.grounded ? null : pilot.Goal ? pilot.Goal : Runway.For(f, null, out _, out _); }
        if (!cam) cam = Camera.main;
        Vector3 v = ahead && cam ? cam.WorldToViewportPoint(ahead.Middle) : Vector3.zero;
        bool seen = ahead && v.z > 60f && v.x > 0.06f && v.x < 0.94f && v.y > 0.06f && v.y < 0.9f;
        if (mark.gameObject.activeSelf != seen) mark.gameObject.SetActive(seen);
        if (!seen) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(all, new Vector2(v.x * Screen.width, v.y * Screen.height), null, out var at)) mark.anchoredPosition = at - all.rect.center;
        int k = Mathf.RoundToInt(Vector3.Distance(f.position, ahead.Middle) / 100f);
        if (k != lastFar) { lastFar = k; far.text = $"{k / 10},{k % 10} km"; }
    }
}

/// Swipes on the free part of the screen turn the camera, a double tap brings it back.
public class JetLookPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    public Action<Vector2> Moved;
    public Action Twice;
    public Action<bool> Held;
    float downAt, tapAt = -9f, moved; int fingers;
    void OnDisable() { if (fingers > 0) Held?.Invoke(false); fingers = 0; }
    public void OnPointerDown(PointerEventData e) { downAt = Time.unscaledTime; moved = 0f; if (fingers++ == 0) Held?.Invoke(true); }
    public void OnPointerUp(PointerEventData e)
    {
        if (fingers > 0 && --fingers == 0) Held?.Invoke(false);
        bool tap = moved < Screen.height * 0.02f && Time.unscaledTime - downAt < 0.25f;
        if (tap && downAt - tapAt < 0.3f) { Twice?.Invoke(); tap = false; }
        tapAt = tap ? Time.unscaledTime : -9f;
    }
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnDrag(PointerEventData e) { moved += e.delta.magnitude; Moved?.Invoke(e.delta); }
}

/// Flying stick. Up = nose up, sideways = lean and turn. Appears where the thumb lands.
public class JetStick : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    const float Radius = 135f;
    public Vector2 Value { get; private set; }
    RectTransform area, ring, knob;
    int finger = -100;
    readonly Vector2 home = new Vector2(280, 260);
    Vector2 origin;

    public static JetStick Create(Transform parent)
    {
        var rt = Ui.Box(parent, "JetStick", Ui.BottomLeft, Vector2.zero, new Vector2(760, 700), Vector2.zero);
        Ui.Pic(rt, "white", Color.clear, true);
        var s = rt.gameObject.AddComponent<JetStick>(); s.area = rt;
        s.ring = Ui.Box(rt, "Ring", Ui.BottomLeft, s.home, Vector2.one * Radius * 2.3f);
        Ui.Pic(s.ring, "glass", new Color(1, 1, 1, 0.75f));
        Ui.Pic(Ui.Fill(s.ring, "Edge"), "ring_thin", new Color(1, 1, 1, 0.35f));
        s.knob = Ui.Box(s.ring, "Knob", Ui.Center, Vector2.zero, Vector2.one * 132);
        Ui.Pic(s.knob, "stick", Color.white);
        return s;
    }

    Vector2 Local(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p); return p; }
    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e)
    {
        if (finger != -100) return;
        finger = e.pointerId; origin = Vector2.Max(Local(e), new Vector2(170, 170));
        ring.anchoredPosition = origin; Move(Local(e));
    }
    public void OnDrag(PointerEventData e) { if (e.pointerId == finger) Move(Local(e)); }
    public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Release(); }
    void OnDisable() => Release();

    void Move(Vector2 p)
    {
        Vector2 v = Vector2.ClampMagnitude((p - origin) / Radius, 1f);
        knob.anchoredPosition = v * Radius * 0.72f;
        Value = new Vector2(Curve(v.x), Curve(v.y));
    }
    /// Small movements stay small: easier to hold a line.
    static float Curve(float x) { float a = Mathf.InverseLerp(0.08f, 0.95f, Mathf.Abs(x)); return Mathf.Sign(x) * (0.55f * a + 0.45f * a * a); }

    void Release() { finger = -100; Value = Vector2.zero; if (knob) knob.anchoredPosition = Vector2.zero; if (ring) ring.anchoredPosition = home; }
}

/// Throttle lever: stays where the thumb leaves it. While the plane stands on its jets the same lever lifts it: in the middle it keeps its height, and there the lever
/// springs back to.
public class JetThrottle : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler, IInitializePotentialDragHandler
{
    const float Travel = 400f;
    RectTransform area, fill, grip;
    Text percent, title; GameObject arrows;
    float value; bool lifts;
    public float Value { get => value; set { this.value = Mathf.Clamp01(value); Show(); } }

    public bool Lifts { get => lifts; set { lifts = value; title.text = value ? "BALANDLIK" : "GAZ"; arrows.SetActive(value); percent.enabled = !value; Value = value ? 0.5f : 0f; } }
    /// -1 = down, 1 = up. Small movements stay small.
    public float Rise { get { if (!lifts) return 0f; float x = value * 2f - 1f, a = Mathf.InverseLerp(0.1f, 0.95f, Mathf.Abs(x)); return Mathf.Sign(x) * (0.5f * a + 0.5f * a * a); } }

    public static JetThrottle Create(Transform parent)
    {
        var rt = Ui.Box(parent, "Throttle", Ui.BottomRight, new Vector2(-150, 305), new Vector2(200, Travel + 130));
        Ui.Pic(rt, "white", Color.clear, true);
        var s = rt.gameObject.AddComponent<JetThrottle>(); s.area = rt;
        var slot = Ui.Box(rt, "Slot", Ui.Center, Vector2.zero, new Vector2(74, Travel + 74));
        Ui.Pic(slot, "panel", new Color(0.02f, 0.035f, 0.05f, 0.6f)); Ui.Pic(Ui.Fill(slot, "Edge"), "panel_line", Ui.Line);
        s.fill = Ui.Box(slot, "Fill", Ui.Bottom, new Vector2(0, 14), new Vector2(46, 10), new Vector2(0.5f, 0f));
        Ui.Pic(s.fill, "white", new Color(0.3f, 0.95f, 0.5f, 0.55f));
        s.grip = Ui.Box(rt, "Grip", Ui.Center, Vector2.zero, new Vector2(150, 76));
        Ui.Pic(s.grip, "panel", new Color(0.92f, 0.95f, 0.97f, 0.95f));
        s.percent = Ui.Label(Ui.Fill(s.grip, "Text"), "", 38, new Color(0.05f, 0.08f, 0.1f), TextAnchor.MiddleCenter, Ui.Skin.title, false);
        s.title = Ui.Label(Ui.Box(rt, "Name", Ui.Top, new Vector2(0, 14), new Vector2(200, 34)), "GAZ", 32, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.title);
        s.arrows = Ui.Fill(s.grip, "Arrows").gameObject;
        for (int k = -1; k <= 1; k += 2) { var a = Ui.Icon(s.arrows.transform, "next", new Vector2(0, 17f * k), 30f, new Color(0.05f, 0.08f, 0.1f)); a.transform.localRotation = Quaternion.Euler(0f, 0f, 90f * k); }
        s.Lifts = false;
        return s;
    }

    public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;
    public void OnPointerDown(PointerEventData e) => Move(e);
    public void OnDrag(PointerEventData e) => Move(e);
    public void OnPointerUp(PointerEventData e) { if (lifts) Value = 0.5f; }
    void OnDisable() { if (lifts) Value = 0.5f; }
    void Move(PointerEventData e)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(area, e.position, e.pressEventCamera, out var p);
        float v = Mathf.Clamp01(p.y / Travel + 0.5f);
        Value = v > 0.96f ? 1f : v < 0.04f ? 0f : v;
    }

    void Show()
    {
        if (!grip) return;
        grip.anchoredPosition = new Vector2(0, (value - 0.5f) * Travel);
        float from = lifts ? Mathf.Min(value, 0.5f) : 0f, to = lifts ? Mathf.Max(value, 0.5f) : value;
        fill.anchoredPosition = new Vector2(0, 14f + (lifts ? 23f + from * Travel : 0f)); fill.sizeDelta = new Vector2(46, (lifts ? 0f : 23f) + (to - from) * Travel);
        percent.text = Mathf.RoundToInt(value * 100f) + "%";
    }
}
