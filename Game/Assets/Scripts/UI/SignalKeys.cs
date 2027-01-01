using UnityEngine;
using UnityEngine.UI;

/// Turn lights: a green arrow for each side and the red triangle for all four, in one row above whatever he steers with. They blink together with
/// the lamps of the car. The switch itself is TurnSignal in the car, the ticking comes from CarAudio.
public class SignalKeys : MonoBehaviour
{
    static readonly Color Green = new Color(0.22f, 1f, 0.42f), Red = new Color(1f, 0.24f, 0.16f), Off = new Color(0.97f, 0.98f, 1f, 0.72f);
    RectTransform row; TapButton left, right, all; int shown = -1;

    public static SignalKeys Create(Transform parent)
    {
        var rt = Ui.Box(parent, "Signals", Ui.BottomLeft, Vector2.zero, new Vector2(330, 90));
        var s = rt.gameObject.AddComponent<SignalKeys>(); s.row = rt;
        s.left = Key(rt, "turn_left", -120f, () => GameInput.Touch.signalLeft = true);
        s.all = Key(rt, "hazard", 0f, () => GameInput.Touch.hazard = true);
        s.right = Key(rt, "turn_right", 120f, () => GameInput.Touch.signalRight = true);
        s.Apply(); Settings.Changed += s.Apply;
        return s;
    }

    static TapButton Key(Transform t, string icon, float x, System.Action tap)
    {
        var b = Ui.Round(t, icon, Ui.Center, new Vector2(x, 0f), 90f, tap, 0.54f);
        b.sound = null; Destroy(b.glow.gameObject); b.glow = null;                 // the light is in the sign itself, as on a dashboard
        return b;
    }

    void OnDestroy() => Settings.Changed -= Apply;

    void Apply() => row.anchoredPosition = Settings.Steer == SteerMode.Wheel ? new Vector2(262f, 486f) : Settings.Steer == SteerMode.Tilt ? new Vector2(270f, 216f) : new Vector2(270f, 334f);

    void Update()
    {
        var car = Game.PlayerCar as CarController; if (!car) return;
        var s = car.Signal; bool l = s.Bright && (s.Hazard || s.Lever < 0), r = s.Bright && (s.Hazard || s.Lever > 0), a = s.Bright && s.Hazard;
        int now = (l ? 1 : 0) | (r ? 2 : 0) | (a ? 4 : 0); if (now == shown) return;
        shown = now; left.icon.color = l ? Green : Off; right.icon.color = r ? Green : Off; all.icon.color = a ? Red : Warn;
    }
    static readonly Color Warn = new Color(1f, 0.42f, 0.36f, 0.80f);
}
