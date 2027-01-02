using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// A stolen car brings him to the police by itself (Autopilot). His wheel and his pedals do nothing then, so they are gone from the screen: where the
/// wheel was he sees how far it still is, and where the gas was is a big button that kicks the door.
public class TrapKeys : MonoBehaviour
{
    const float Wide = 464f, High = 126f, From = 42f, Line = 344f;              // the box, and the line of the way in it
    static readonly Color Dark = new Color(0.02f, 0.035f, 0.055f, 0.80f), Rest = new Color(1f, 1f, 1f, 0.24f);

    readonly List<GameObject> his = new List<GameObject>();
    GameObject all, hurry, way; TapButton kick; Text words, metres, act; RectTransform me, done; Autopilot.Stage shown;
    int left = -1; float most, at, rest, hit; bool leads; Vector3 goal;

    /// drive: what is on the screen in the car. others: the keys that do nothing while it drives by itself.
    public static TrapKeys Create(Transform drive, params Component[] others)
    {
        var k = Ui.Fill(drive, "Trap").gameObject.AddComponent<TrapKeys>(); foreach (var o in others) k.his.Add(o.gameObject);
        k.Build(); return k;
    }

    void Build()
    {
        all = Ui.Layer(transform, "Layer", true).gameObject; var t = all.transform;
        var box = Ui.Box(t, "TrapWay", Ui.BottomLeft, new Vector2(18f, 236f), new Vector2(Wide, High), new Vector2(0f, 0.5f)); Ui.Pic(Ui.Fill(box, "Back"), "panel", Dark);
        words = Ui.Label(Ui.Box(box, "TrapWords", Ui.TopLeft, new Vector2(24, -38), new Vector2(Wide - 48f, 46), new Vector2(0, 0.5f)), "", 32, Ui.White, TextAnchor.MiddleLeft, Ui.Skin.bold);
        metres = Ui.Label(Ui.Box(box, "TrapMetres", Ui.TopRight, new Vector2(-24, -38), new Vector2(120, 46), new Vector2(1, 0.5f)), "", 40, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        // The same signs as on the map: he is the arrow, and the line has the colour of the line on the small map.
        way = Ui.Box(box, "TrapLine", Ui.BottomLeft, new Vector2(From, 38f), new Vector2(Line, 6f), new Vector2(0f, 0.5f)).gameObject; Ui.Pic((RectTransform)way.transform, "white", Rest);
        done = Ui.Box(way.transform, "Done", Ui.Left, Vector2.zero, new Vector2(0f, 6f), new Vector2(0f, 0.5f)); Ui.Pic(done, "white", Ui.Route);
        var there = TownPlaces.Of(TownPlaces.Kind.Police); var sign = Ui.Box(way.transform, "Police", Ui.Right, new Vector2(30f, 0f), new Vector2(52f, 52f)); Ui.Pic(sign, "disc", there.colour); Ui.Icon(sign, there.icon, Vector2.zero, 34f, Color.white);
        me = Ui.Icon(way.transform, "arrow_me", Vector2.zero, 42f, Color.white).rectTransform; me.anchorMin = me.anchorMax = Ui.Left; me.localRotation = Quaternion.Euler(0f, 0f, -90f);
        hurry = Ui.Slant(t, "TEZROQ", Ui.BottomLeft, new Vector2(18f, 106f), new Vector2(312f, 96f), () => Autopilot.Hurried = true, false, "next", 46).gameObject;

        kick = Ui.Round(t, "kick", Ui.BottomRight, new Vector2(-172f, 244f), 244f, null, 0.60f); kick.gameObject.name = "TrapKick"; kick.sound = null; kick.on = true;
        kick.gameObject.AddComponent<HoldTouch>().Held = on => { if (!on) return; GameInput.Touch.enterExit = true; rest = 0f; hit = 1f; };        // with every touch, not when the finger leaves
        act = Ui.Label(Ui.Box(kick.transform, "TrapAct", Ui.Bottom, new Vector2(0f, -30f), new Vector2(320f, 46f)), "", 42, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.title);
        Autopilot.Changed += Lead; all.SetActive(false); Turn(Autopilot.Now); Lead();
    }

    void OnDestroy() => Autopilot.Changed -= Lead;

    /// The line on the small map. Also when he is out of the car and this here sleeps.
    void Lead()
    {
        bool on = Autopilot.Now == Autopilot.Stage.Drives; if (on == leads) return;
        leads = on;
        if (on) Radar.Gps.SetTarget(goal = Autopilot.Goal); else if (Radar.Gps.Active && (Radar.Gps.Target - goal).sqrMagnitude < 1f) Radar.Gps.Clear();
    }

    void OnEnable() { if (all) Turn(Autopilot.Now); }

    void Turn(Autopilot.Stage now)
    {
        bool on = now != Autopilot.Stage.Off, drives = now == Autopilot.Stage.Drives, open = now == Autopilot.Stage.There;
        if (shown == Autopilot.Stage.Off) { most = at = 0f; left = -1; }
        shown = now; rest = hit = 0f;
        foreach (var g in his) if (g.activeSelf == on) g.SetActive(!on);
        all.SetActive(on); if (!on) return;
        words.text = drives ? "Politsiyaga olib boryapti" : open ? "Eshik ochiq: qoching" : "Politsiya shu yerga kelyapti";
        metres.gameObject.SetActive(drives); hurry.SetActive(Autopilot.CanHurry);
        act.text = open ? "CHIQISH" : "TEPISH"; kick.icon.sprite = Ui.Skin.Get(open ? "exit_car" : "kick"); kick.icon.rectTransform.localRotation = Quaternion.identity;
    }

    void Update()
    {
        var now = Autopilot.Now; if (now != shown) Turn(now);
        if (now == Autopilot.Stage.Off) return;
        float dt = Time.unscaledDeltaTime;
        if (now == Autopilot.Stage.Drives)
        {
            if (hurry.activeSelf != Autopilot.CanHurry) hurry.SetActive(Autopilot.CanHurry);
            if (Autopilot.Metres != left) { left = Autopilot.Metres; most = Mathf.Max(most, left); metres.text = left >= 1000 ? (left / 1000f).ToString("0.0") + " km" : left + " m"; }
        }
        at = Mathf.MoveTowards(at, now == Autopilot.Stage.There ? 1f : most > 0f ? 1f - left / most : 0f, dt * 0.5f);
        me.anchoredPosition = new Vector2(Line * at, 0f); done.sizeDelta = new Vector2(Line * at, 6f);

        // Until he does it, the leg shows what the button is for.
        rest += dt; hit = Mathf.MoveTowards(hit, 0f, dt * 7f);
        float swing = now != Autopilot.Stage.There && rest > 1.2f ? Mathf.Max(0f, Mathf.Sin((rest - 1.2f) * 9f)) : 0f;
        kick.icon.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 16f * Mathf.Max(swing, hit)); kick.icon.rectTransform.localScale = Vector3.one * (1f + 0.14f * hit);
    }
}
