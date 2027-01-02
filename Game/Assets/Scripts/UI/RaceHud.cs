using UnityEngine;
using UnityEngine.UI;

/// The screen of a race. At the top the whole way as one line with everybody on it, and his place, lap and time; in the middle the last seconds
/// before the start, what he did wrong, and his place when he arrives.
public class RaceHud : MonoBehaviour
{
    const float Width = 700f, High = 80f, Way = 640f;
    static readonly Color Dark = new Color(0.02f, 0.035f, 0.055f, 0.94f), Behind = new Color(1f, 1f, 1f, 0.22f), Other = new Color(0.10f, 0.83f, 0.77f);

    Canvas canvas; GraphicRaycaster touch;
    Text place, of, lap, time, big, warn; RectTransform placeBox, bigBox, done;
    readonly RectTransform[] dots = new RectTransform[6]; readonly Image[] marks = new Image[4];
    RaceRun run; StreetRace.Stage stage; int shownPlace, shownLap, shownSecond, shownLeft, shownWarn; float jump, bigAt, bigFor, sure;

    /// under: the driving screen, so that it goes away together with it.
    public static RaceHud Create(Transform under) { var h = Ui.Fill(under, "Race").gameObject.AddComponent<RaceHud>(); h.Build(); return h; }

    void Build()
    {
        canvas = Ui.Layer(transform, "Layer", true); touch = canvas.GetComponent<GraphicRaycaster>(); var t = canvas.transform;       // its own layer: the dots move all the time
        var top = Ui.Box(t, "RaceBar", Ui.Top, new Vector2(-30, -47), new Vector2(Width, High)); Ui.Pic(Ui.Fill(top, "Back"), "panel", Dark);
        placeBox = Ui.Box(top, "Place", Ui.Left, new Vector2(54, 7), new Vector2(60, 64)); place = Ui.Label(placeBox, "", 68, Ui.Warm, TextAnchor.MiddleCenter, Ui.Skin.title);
        of = Ui.Label(Ui.Box(top, "Of", Ui.Left, new Vector2(78, 0), new Vector2(70, 50), new Vector2(0, 0.5f)), "", 36, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.title);
        lap = Ui.Label(Ui.Box(top, "Lap", Ui.Center, new Vector2(0, 7), new Vector2(320, 50)), "", 38, Ui.White, TextAnchor.MiddleCenter);
        time = Ui.Label(Ui.Box(top, "Time", Ui.Right, new Vector2(-34, 7), new Vector2(200, 50), new Vector2(1, 0.5f)), "", 46, Ui.White, TextAnchor.MiddleRight, Ui.Skin.title);
        Ui.Round(top, "close", Ui.Right, new Vector2(52, 0), 72, Stop, 0.42f);

        var way = Ui.Box(top, "Way", Ui.Bottom, new Vector2(0, 9), new Vector2(Way, 5)); Ui.Pic(way, "white", Behind);
        done = Ui.Box(way, "Done", Ui.Left, Vector2.zero, new Vector2(Way, 5), new Vector2(0, 0.5f)); Ui.Pic(done, "white", Ui.Warm);
        for (int i = 0; i < marks.Length; i++) marks[i] = Ui.Pic(Ui.Box(way, "Lap", Ui.Left, Vector2.zero, new Vector2(4, 15)), "white", Ui.White);
        for (int i = 0; i < dots.Length; i++)
        {
            bool me = i == dots.Length - 1; dots[i] = Ui.Box(way, me ? "Me" : "Racer", Ui.Left, Vector2.zero, Vector2.one * (me ? 24f : 16f));
            Ui.Pic(Ui.Fill(dots[i], "Edge", -3, -3, -3, -3), "disc", Dark); Ui.Pic(Ui.Fill(dots[i], "Dot"), "disc", me ? Ui.Accent : Other);
        }

        bigBox = Ui.Box(t, "Big", Ui.Center, new Vector2(0, 120), new Vector2(1400, 360)); big = Ui.Label(bigBox, "", 300, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        warn = Ui.Label(Ui.Box(t, "Warn", Ui.Top, new Vector2(0, -262), new Vector2(1400, 90)), "", 64, Ui.Red, TextAnchor.MiddleCenter, Ui.Skin.title);
        canvas.enabled = touch.enabled = false; big.enabled = false; warn.enabled = false;
    }

    /// Two touches: one finger that slips does not end a race that he has paid for.
    void Stop()
    {
        var r = StreetRace.Instance; if (!r || r.Now == StreetRace.Stage.Off) return;
        if (Time.unscaledTime < sure) { sure = 0f; r.Leave("Poygadan chiqdingiz"); return; }
        sure = Time.unscaledTime + 3f; Toast.Say("Poygadan chiqish uchun yana bir marta bosing");
    }

    void Update()
    {
        var r = StreetRace.Instance; bool on = r && r.Now != StreetRace.Stage.Off && r.Run != null;
        if (canvas.enabled != on) { canvas.enabled = touch.enabled = on; if (!on) { run = null; stage = StreetRace.Stage.Off; big.enabled = warn.enabled = false; } }
        if (!on) return;
        if (run != r.Run) Begin(r.Run);
        if (stage != r.Now) { stage = r.Now; if (stage == StreetRace.Stage.Race) Say("KETDIK!", 210, Ui.Warm, 1.1f); else if (stage == StreetRace.Stage.Over) Say(run.Me.place + "-O‘RIN", 250, run.Me.place == 1 ? Ui.Warm : Color.white, 1.8f); }
        if (stage == StreetRace.Stage.Count) { int left = Mathf.CeilToInt(r.Left); if (left != shownLeft && left <= 3 && left > 0) Say(Digits[left], 340, Color.white, 0.95f); shownLeft = left; }
        Top(); Dots(); Big(); Warn();
    }

    static readonly string[] Digits = { "", "1", "2", "3", "4", "5", "6", "7", "8", "9" };

    void Begin(RaceRun r)
    {
        run = r; shownPlace = shownLap = shownSecond = -1; shownLeft = 9; shownWarn = 0; of.text = "/" + r.all.Count; sure = 0f;
        for (int i = 0; i < marks.Length; i++) { bool there = i < r.Laps - 1; marks[i].enabled = there; if (there) ((RectTransform)marks[i].transform).anchoredPosition = new Vector2(Way * (i + 1) / r.Laps, 0f); }
    }

    void Top()
    {
        float dt = Time.unscaledDeltaTime; int p = Mathf.Clamp(run.Me.place, 1, 9);
        if (p != shownPlace) { if (shownPlace > 0) jump = 1f; shownPlace = p; place.text = Digits[p]; }
        if (jump > 0f) jump = Mathf.Max(0f, jump - dt * 3.2f);
        placeBox.localScale = Vector3.one * (1f + 0.45f * jump);
        int l = run.Laps > 1 ? run.Lap : 1000 + Mathf.CeilToInt((run.Finish - run.Me.metres) / 100f);
        if (l != shownLap) { shownLap = l; lap.text = run.Laps > 1 ? $"{l}/{run.Laps} aylana" : $"{(l - 1000) / 10},{(l - 1000) % 10} km qoldi"; }
        int s = Mathf.FloorToInt(run.Me.Home ? run.Me.time : run.Time); if (s != shownSecond) { shownSecond = s; time.text = s / 60 + (s % 60 < 10 ? ":0" : ":") + s % 60; }
    }

    float At(float metres) => Way * Mathf.Clamp01((metres - RaceRun.Line) / (run.Finish - RaceRun.Line));

    void Dots()
    {
        int k = 0;
        foreach (var r in run.all)
        {
            if (r.player || k >= dots.Length - 1) continue;
            bool there = !r.gone; if (dots[k].gameObject.activeSelf != there) dots[k].gameObject.SetActive(there);
            dots[k++].anchoredPosition = new Vector2(At(r.metres), 0f);
        }
        for (; k < dots.Length - 1; k++) if (dots[k].gameObject.activeSelf) dots[k].gameObject.SetActive(false);
        float me = At(run.Me.metres); dots[dots.Length - 1].anchoredPosition = new Vector2(me, 0f); done.localScale = new Vector3(me / Way, 1f, 1f);
    }

    void Say(string words, int size, Color c, float seconds) { big.text = words; big.fontSize = size; big.color = c; bigAt = Time.unscaledTime; bigFor = seconds; big.enabled = true; }

    void Big()
    {
        if (!big.enabled) return;
        float t = Time.unscaledTime - bigAt; if (t > bigFor) { big.enabled = false; return; }
        float comes = Mathf.Clamp01(t / 0.16f), goes = Mathf.Clamp01((bigFor - t) / 0.25f); var c = big.color; c.a = comes * goes; big.color = c;
        bigBox.localScale = Vector3.one * (1f + 0.7f * (1f - comes) * (1f - comes) + 0.25f * (1f - goes));
    }

    /// 1 = he drives back along the course; 100 and more: seconds until he is out.
    void Warn()
    {
        int w = stage != StreetRace.Stage.Race ? 0 : run.Lost > 1.5f ? 100 + Mathf.CeilToInt(RaceRun.Patience - run.Lost) : run.Wrong > 1f ? 1 : 0;
        if (w != shownWarn) { shownWarn = w; warn.enabled = w > 0; if (w > 0) warn.text = w == 1 ? "ORQAGA BURILING" : "YO‘LGA QAYTING: " + (w - 100); }
        if (w > 0) { var c = warn.color; c.a = 0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 9f); warn.color = c; }
    }
}
