using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// The two pages of the street races. Before: the course on the map of the city, with a light that runs along it, what it costs and what it brings.
/// After: his place, everybody's times and the money, beside his car that rolls out.
public partial class Menus
{
    public Action<RacePlan> RaceStarts;                             // everybody to the line
    public Action NightWanted;                                      // by day: wait until they race
    public Action<bool> RaceLeft;                                   // the results are read; true = the same race once more

    RacePlan plan; RectTransform raceView, raceWorld, raceFlag, raceLight; UiLine raceHalo, raceLine, raceTail; RaceCourse raceCourse; float raceRun;
    Text raceName, raceText, raceMoney, raceWhy, raceLength, raceLaps, raceBest, raceBestWord; readonly Text[] racePrize = new Text[3];
    TapButton raceGo;
    readonly List<Vector2> racePoints = new List<Vector2>(1700);

    /// A race that he may drive, at the place where it starts.
    public void ShowRace(RacePlan p)
    {
        if (p == null) return;
        if (!raceView) BuildRace();
        plan = p; back = Page.None; Go(Page.Race); Game.SetPaused(true); MarkRace();
    }

    void BuildRace()
    {
        var t = NewPage(Page.Race).transform; t.gameObject.SetActive(false);
        Ui.Pic(Ui.Fill(t, "Shade"), "white", new Color(0.012f, 0.012f, 0.03f, 0.90f));
        raceView = Ui.Fill(t, "Map", 64, 52, 800, 168); raceView.gameObject.AddComponent<RectMask2D>(); Ui.Pic(Ui.Fill(raceView, "Ground"), "white", Fields);
        raceWorld = Ui.Box(raceView, "World", Ui.Center, Vector2.zero, Vector2.zero); var r = Ui.Skin.radarWorld;
        var raw = Ui.Box(raceWorld, "City", Ui.Center, r.center, r.size).gameObject.AddComponent<RawImage>(); raw.texture = Ui.Skin.radarMap; raw.color = Tint; raw.raycastTarget = false;
        raceHalo = Line("Halo", new Color(1f, 0.30f, 0.16f, 0.30f)); raceHalo.edgeShare = 0f; raceLine = Line("Course", Ui.Accent); raceLine.edge = new Color(0.10f, 0.02f, 0.05f);
        raceTail = Line("Tail", new Color(1f, 0.93f, 0.78f)); raceTail.edgeShare = 0f;
        raceLight = Ui.Box(raceWorld, "Light", Ui.Center, Vector2.zero, new Vector2(34, 34)); Ui.Pic(Ui.Fill(raceLight, "Glow", -44, -44, -44, -44), "glow", new Color(1f, 0.85f, 0.55f, 0.8f)); Ui.Pic(Ui.Fill(raceLight, "Dot"), "disc", Color.white);
        raceFlag = Ui.Box(raceWorld, "Flag", Ui.Center, Vector2.zero, new Vector2(74, 74), new Vector2(0.27f, 0.06f)); Ui.Pic(raceFlag, "poi_race", Color.white);

        BackButton(t, Hide);
        raceName = Title(t, "");
        raceMoney = Ui.Label(Ui.Box(t, "Money", Ui.TopRight, new Vector2(-64, -88), new Vector2(600, 60), new Vector2(1, 0.5f)), "", 44, Ui.Warm, TextAnchor.MiddleRight, Ui.Skin.title);
        const float W = 680f;
        raceText = Ui.Label(Ui.Box(t, "Text", Ui.TopRight, new Vector2(-64, -168), new Vector2(W, 100), new Vector2(1, 1)), "", 38, Ui.White, TextAnchor.UpperLeft, Ui.Skin.text); raceText.horizontalOverflow = HorizontalWrapMode.Wrap;
        for (int i = 0; i < 3; i++)
        {
            float y = i == 0 ? -352 : -372 - i * 84; int size = i == 0 ? 104 : 62;
            Ui.Label(Ui.Box(t, "Place", Ui.TopRight, new Vector2(-64, y), new Vector2(W, 100), new Vector2(1, 0.5f)), i + 1 + "-o‘rin", i == 0 ? 50 : 38, i == 0 ? Ui.White : Ui.Dim, TextAnchor.MiddleLeft);
            racePrize[i] = Ui.Label(Ui.Box(t, "Prize", Ui.TopRight, new Vector2(-64, y), new Vector2(W, 110), new Vector2(1, 0.5f)), "", size, i == 0 ? Ui.Warm : Ui.White, TextAnchor.MiddleRight, Ui.Skin.title);
        }
        Ui.Pic(Ui.Box(t, "Rule", Ui.TopRight, new Vector2(-64, -604), new Vector2(W, 3), new Vector2(1, 0.5f)), "white", Ui.Line);
        raceLength = Fact(t, W, 0f, "", out raceLaps); Fact(t, W, 250f, "raqib", out var _).text = "4"; raceBest = Fact(t, W, 400f, "", out raceBestWord);
        raceGo = Ui.Slant(t, "", Ui.BottomRight, new Vector2(-64, 176), new Vector2(W, 128), Enter, true, "poi_race", 56);
        raceWhy = Ui.Label(Ui.Box(t, "Why", Ui.BottomRight, new Vector2(-64, 78), new Vector2(W, 44), new Vector2(1, 0.5f)), "", 34, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
    }

    static readonly Color Tint = new Color(0.33f, 0.31f, 0.54f), Fields = new Color(0.26f, 0.246f, 0.356f);      // the map at night, and what lies around it

    UiLine Line(string name, Color c) { var l = Ui.Box(raceWorld, name, Ui.Center, Vector2.zero, Vector2.zero).gameObject.AddComponent<UiLine>(); l.color = c; l.raycastTarget = false; return l; }

    static Text Fact(Transform t, float w, float x, string word, out Text under)
    {
        under = Ui.Label(Ui.Box(t, "Word", Ui.TopRight, new Vector2(-64 - w + x, -716), new Vector2(300, 40), new Vector2(0, 0.5f)), word, 32, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text);
        return Ui.Label(Ui.Box(t, "Fact", Ui.TopRight, new Vector2(-64 - w + x, -664), new Vector2(300, 64), new Vector2(0, 0.5f)), "", 58, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
    }

    void MarkRace()
    {
        raceName.text = plan.name.ToUpperInvariant(); raceText.text = plan.text; raceMoney.text = Wallet.Som(Wallet.Money);
        for (int i = 0; i < 3; i++) racePrize[i].text = Wallet.Short(RaceRun.Prize(plan, i + 1));
        var race = StreetRace.Instance; raceCourse = race ? race.Course(plan) : null;
        float km = raceCourse == null ? 0f : new RaceRun(plan, raceCourse).Finish / 1000f; raceLength.text = km.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " km"; raceLaps.text = plan.laps == 0 ? "bir tomonga" : plan.laps + " aylana";
        bool been = RaceBook.Best(plan.id, out int place, out float time); raceBest.text = been ? RaceBook.Say(time) : "–"; raceBestWord.text = been ? $"eng yaxshisi, {place}-o‘rin" : "hali qatnashmagansiz";
        string no = StreetRace.NoStart(plan); bool day = !Races.Open(DayClock.Hour) && Game.Mode == PlayerMode.Driving && Wanted.Stars == 0;
        raceGo.label.text = day ? "KECHANI KUTISH" : "KIRISH: " + Wallet.Short(plan.fee).ToUpperInvariant(); raceGo.icon.sprite = Ui.Skin.Get(day ? "moon" : no != null ? "lock" : "poi_race");
        raceWhy.text = day ? $"Soat {DayClock.Text}. Poygalar 20:00 dan tonggacha o‘tadi" : no ?? "Hozirgi mashinangizda qatnashasiz";
        DrawCourse();
    }

    /// The whole course as large as it fits into the picture.
    void DrawCourse()
    {
        bool there = raceCourse != null; raceLine.enabled = raceHalo.enabled = raceTail.enabled = there; raceFlag.gameObject.SetActive(there); raceLight.gameObject.SetActive(there); if (!there) return;
        racePoints.Clear(); Vector2 lo = Vector2.one * 1e6f, hi = -lo;
        for (int i = 0; i < raceCourse.Count; i += 2) { var p = new Vector2(raceCourse.at[i].x, raceCourse.at[i].z); racePoints.Add(p); lo = Vector2.Min(lo, p); hi = Vector2.Max(hi, p); }
        if (raceCourse.loop) racePoints.Add(racePoints[0]);
        Canvas.ForceUpdateCanvases(); Vector2 room = raceView.rect.size, size = hi - lo + Vector2.one * 60f; float zoom = Mathf.Min(room.x * 0.90f / size.x, room.y * 0.86f / size.y, 2.6f);
        raceWorld.localScale = Vector3.one * zoom; raceWorld.anchoredPosition = -(lo + hi) * 0.5f * zoom; raceLine.width = raceTail.width = 12f / zoom; raceHalo.width = 40f / zoom; raceLine.SetPoints(racePoints); raceHalo.SetPoints(racePoints);
        raceFlag.localScale = raceLight.localScale = Vector3.one / zoom; var start = raceCourse.Point(plan.laps > 0 ? RaceRun.Line : raceCourse.Length - RaceRun.RunOut); raceFlag.anchoredPosition = new Vector2(start.x, start.z); raceRun = RaceRun.Line; RunLight();
    }

    void Update() { if (page == Page.Race) RunLight(); else if (page == Page.Thieves) Press(); }

    /// The light shows which way round. The whole course in nine seconds.
    void RunLight()
    {
        if (raceCourse == null) return;
        raceRun += raceCourse.Length / 9f * Mathf.Min(0.05f, Time.unscaledDeltaTime); if (raceRun > raceCourse.Length) raceRun -= raceCourse.Length;
        racePoints.Clear(); float tail = Mathf.Min(raceCourse.Length * 0.07f, raceCourse.loop ? 1e9f : raceRun);
        for (int i = 14; i >= 0; i--) { float s = raceRun - tail * i / 14f; if (s < 0f) s += raceCourse.Length; var q = raceCourse.Point(s); racePoints.Add(new Vector2(q.x, q.z)); }
        raceTail.SetPoints(racePoints); raceLight.anchoredPosition = racePoints[14];
    }

    void Enter()
    {
        if (!Races.Open(DayClock.Hour) && Game.Mode == PlayerMode.Driving && Wanted.Stars == 0) { Hide(); NightWanted?.Invoke(); return; }
        string no = StreetRace.NoStart(plan); if (no != null) { Sfx.Play2D("ui_back"); if (Wallet.Money < plan.fee) Poor(plan.fee); else Toast.Say(no); MarkRace(); return; }
        var p = plan; Hide(); RaceStarts?.Invoke(p);
    }

    // ------------------------------------------------------------------ the results
    class RaceRow { public Image back; public Text place, name, car, time; }
    readonly RaceRow[] raceRows = new RaceRow[6];
    Text endPlace, endRace, endWon; GameObject endRecord; TapButton endAgain;

    /// The city goes on behind it: his car rolls out of the race by itself.
    public void ShowRaceEnd(StreetRace.Outcome o)
    {
        if (!endPlace) BuildRaceEnd();
        plan = o.plan; endPlace.text = o.place + "-O‘RIN"; endPlace.color = o.won > 0 ? Ui.Warm : Color.white; endRace.text = o.plan.name + ", " + RaceBook.Say(o.time);
        for (int i = 0; i < raceRows.Length; i++)
        {
            var r = raceRows[i]; bool there = i < o.rows.Length; r.back.gameObject.SetActive(there); if (!there) continue;
            var w = o.rows[i]; r.back.color = w.me ? Ui.Accent : new Color(1f, 1f, 1f, 0.05f); r.place.text = w.place.ToString(); r.name.text = w.name; r.car.text = w.car; r.time.text = w.time > 0f ? RaceBook.Say(w.time) : "to‘xtadi";
            r.car.color = r.time.color = w.me ? Color.white : Ui.White;
        }
        endWon.text = o.won > 0 ? "+" + Wallet.Som(o.won) : "Bu safar mukofotsiz"; endWon.color = o.won > 0 ? Ui.Warm : Ui.Dim; endRecord.SetActive(o.record);
        endAgain.label.text = "YANA: " + Wallet.Short(o.plan.fee).ToUpperInvariant();
        back = Page.None; Go(Page.RaceEnd);
    }

    void BuildRaceEnd()
    {
        var t = NewPage(Page.RaceEnd).transform; t.gameObject.SetActive(false); const float W = 860f;
        var s = Ui.Box(t, "Scrim", Ui.Left, Vector2.zero, new Vector2(1500, 0), new Vector2(0, 0.5f)); s.anchorMin = Vector2.zero; s.anchorMax = new Vector2(0, 1); s.sizeDelta = new Vector2(1500, 0); Ui.Pic(s, "fade_h", new Color(0.012f, 0.012f, 0.03f, 0.96f));
        endPlace = Ui.Label(Ui.Box(t, "Place", Ui.TopLeft, new Vector2(64, -138), new Vector2(W, 200), new Vector2(0, 0.5f)), "", 196, Ui.Warm, TextAnchor.MiddleLeft, Ui.Skin.title);
        endRace = Ui.Label(Ui.Box(t, "Race", Ui.TopLeft, new Vector2(70, -258), new Vector2(W, 50), new Vector2(0, 0.5f)), "", 42, Ui.White, TextAnchor.MiddleLeft);
        endRecord = Ui.Box(t, "Record", Ui.TopLeft, new Vector2(64 + W, -258), new Vector2(232, 56), new Vector2(1, 0.5f)).gameObject; Ui.Pic((RectTransform)endRecord.transform, "chip", new Color(0.10f, 0.62f, 0.58f)); Ui.Label(Ui.Fill(endRecord.transform, "Text"), "Yangi rekord", 34, Color.white);
        for (int i = 0; i < raceRows.Length; i++)
        {
            var b = Ui.Box(t, "Row", Ui.TopLeft, new Vector2(64, -344 - i * 80), new Vector2(W, 72), new Vector2(0, 0.5f)); var r = raceRows[i] = new RaceRow { back = Ui.Pic(b, "panel", Ui.Line) };
            Text Say(float x, float w, int size, TextAnchor a, Font f, Color c) => Ui.Label(Ui.Box(b, "Text", Ui.Left, new Vector2(x, 0), new Vector2(w, 60), new Vector2(0, 0.5f)), "", size, c, a, f, false);
            r.place = Say(20, 50, 48, TextAnchor.MiddleCenter, Ui.Skin.title, Color.white); r.name = Say(94, 270, 40, TextAnchor.MiddleLeft, null, Color.white); r.car = Say(372, 280, 34, TextAnchor.MiddleLeft, Ui.Skin.text, Ui.Dim); r.time = Say(W - 224, 200, 42, TextAnchor.MiddleRight, Ui.Skin.title, Ui.White);
        }
        endWon = Ui.Label(Ui.Box(t, "Won", Ui.BottomLeft, new Vector2(64, 244), new Vector2(W, 90), new Vector2(0, 0.5f)), "", 76, Ui.Warm, TextAnchor.MiddleLeft, Ui.Skin.title);
        Ui.Slant(t, "DAVOM ETISH", Ui.BottomLeft, new Vector2(64, 112), new Vector2(452, 116), () => LeaveRaceEnd(false), true, "play", 50);
        endAgain = Ui.Slant(t, "", Ui.BottomLeft, new Vector2(536, 112), new Vector2(388, 116), () => LeaveRaceEnd(true), false, "poi_race", 46);
    }

    void LeaveRaceEnd(bool again)
    {
        if (again) { string no = Wallet.Money < plan.fee ? "" : null; if (no != null) { Poor(plan.fee); return; } }
        Go(Page.None); RaceLeft?.Invoke(again);
    }
}
