// What stands where on the real screens of the game: nothing may lie on something else. Only here, because Unity's tests have no screen of a phone.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// On 2027-01-01 the user's phone showed "Propar" and "11": the brake pedal lay on the fuel. The speed was placed by the width of the whole screen,
/// the pedals hang in the part without the camera hole. Every screen is therefore looked at with the hole at the left, at the right and without one.
public class ScreenTests
{
    [TearDown] public void Close() => ScreenPages.Close();

    /// The place of a thing that can be seen, counted from the lower left corner of the screen in points of a screen 1080 high.
    static Rect Place(RectTransform r)
    {
        var m = Screens.World(r); var q = r.rect; Vector2 a = m.Times(q.xMin, q.yMin), b = m.Times(q.xMax, q.yMax);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }
    static IEnumerable<RectTransform> All(string name) => Object.FindObjectsByType<RectTransform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.gameObject.name == name && r.gameObject.activeInHierarchy);
    static Rect The(string name) { var all = All(name).Where(r => name != "left" && name != "right" || r.rect.width > 200f).ToArray(); Assert.AreEqual(1, all.Length, "how many " + name); return Place(all[0]); }

    static string Say(Rect r) => $"{r.xMin:0}..{r.xMax:0} x {r.yMin:0}..{r.yMax:0}";
    static float Gap(Rect a, Rect b) => Mathf.Max(Mathf.Max(a.xMin - b.xMax, b.xMin - a.xMax), Mathf.Max(a.yMin - b.yMax, b.yMin - a.yMax));

    [Test]
    public void NothingLiesOnTheSpeedAndTheFuel([Values(1920, 2160, 2340, 2436, 2560)] int width, [Values("whole", "notch", "notchright")] string hole, [Values("drive", "drive/eyes", "drive/wheel", "drive/tilt", "phone", "phone/eyes")] string page)
    {
        if (width == 1920 && hole != "whole") Assert.Ignore("phones with a camera hole are longer");
        ScreenPages.Open($"{page}/propane/wide_{width}/{hole}");
        var mine = new[] { "Speed", "Fuel", "Change" }.Select(n => new { n, at = The(n) }).ToArray();
        var others = new List<string> { "pedal_gas", "pedal_brake", "ParkingBrake" };
        if (page.Contains("wheel")) others.Add("Wheel"); else if (page.Contains("tilt")) others.Add("Bar"); else { others.Add("left"); others.Add("right"); }
        if (page.StartsWith("phone")) others.Add("Phone");
        foreach (var o in others)
        {
            var at = The(o);
            foreach (var m in mine) Assert.GreaterOrEqual(Gap(m.at, at), 14f, $"{m.n} {Say(m.at)} and {o} {Say(at)}");
        }
        foreach (var m in mine.Skip(1)) Assert.GreaterOrEqual(Gap(m.at, The("Pedals")), -0.5f, "a tap on " + m.n + " brakes");
        foreach (var m in mine) Assert.IsTrue(m.at.xMin >= 0f && m.at.xMax <= width && m.at.yMin >= 0f, m.n + " is on the screen: " + Say(m.at));
    }

    /// Who phones the police has a sign over the head, and the words that are called out lie on nothing.
    [Test]
    public void TheCallerHasASignAndTheWordsHaveRoom([Values("drive", "drive/eyes", "drive/wheel", "walk/walk", "walk/walk/door")] string page, [Values("whole", "notch", "notchright")] string hole)
    {
        ScreenPages.Open(page + "/calls/say_a_radio_1/" + hole);
        var cam = Camera.main; Vector3 v = cam.WorldToViewportPoint(Witness.Head + Vector3.up * 0.35f); var sign = All("Caller").Where(r => r.rect.width > 60f).ToArray();
        Assert.AreEqual(1, sign.Length, $"a sign over his head, he is at {v} of the picture"); Assert.AreEqual(v.x * 2436f, Place(sign[0]).center.x, 3f); Assert.AreEqual(v.y * 1080f, Place(sign[0]).center.y, 3f);
        var words = The("Said"); float long_ = All("Said").First().GetComponent<UnityEngine.UI.Text>().preferredWidth; Assert.Less(long_, 860f, "the longest line has room");
        words = Rect.MinMaxRect(words.center.x - long_ * 0.5f, words.yMin, words.center.x + long_ * 0.5f, words.yMax);
        foreach (var n in page.StartsWith("drive") ? new[] { "Speed", "Fuel", "Change", "pedal_brake", "ParkingBrake", page.Contains("wheel") ? "Wheel" : "right" } : new[] { "Stick" })
            foreach (var o in All(n)) Assert.GreaterOrEqual(Gap(words, Place(o)), 6f, $"the words {Say(words)} and {n} {Say(Place(o))}");
    }

    /// The ring of a work, its word and what somebody shouts at the same moment.
    [Test]
    public void TheRingOfAWorkHasItsOwnPlace([Values("drive", "drive/eyes", "drive/wheel", "drive/door")] string page, [Values("wires", "system")] string what, [Values("whole", "notch", "notchright", "narrow")] string hole)
    {
        ScreenPages.Open(page + "/" + what + "/say_a_radio_1/" + hole);
        var ring = The("WorkRing"); var word = The("Ground"); var said = The("Said"); Assert.Greater(ring.width, 90f);
        Assert.GreaterOrEqual(Gap(ring, word), 4f); Assert.GreaterOrEqual(Gap(word, said), 4f, $"{Say(word)} {Say(said)}");
        foreach (var n in new[] { "Speed", "Fuel", "Change", "pedal_brake", "ParkingBrake", page.Contains("wheel") ? "Wheel" : "right" })
            foreach (var o in All(n)) foreach (var mine in new[] { ring, word }) Assert.GreaterOrEqual(Gap(mine, Place(o)), 6f, $"{Say(mine)} and {n} {Say(Place(o))}");
        foreach (var b in UnityEngine.Object.FindObjectsByType<TapButton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { var at = Place((RectTransform)b.transform); if (at.width < 1800f) Assert.Greater(Gap(ring, at), 0f, $"{b.name} {b.transform.parent.name} {b.label?.text} {Say(at)}"); }
    }

    /// A car without a key: the button for the engine does nothing until the wires are joined, so nobody tells him to press it.
    [Test]
    public void NobodyTellsHimToStartAnEngineWithoutAKey([Values(true, false)] bool noKey)
    {
        ScreenPages.Open("drive"); ScreenPages.Frames(3); var car = Game.PlayerCar; Assert.IsTrue(car.Ignition, "it runs at first");
        CarPapers.Of(car).wires = noKey ? 2f : 0f; car.Ignition = false; ScreenPages.Frames(3);
        bool said = UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Text>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Any(t => t.text != null && t.text.StartsWith("Dvigatel o"));
        Assert.AreEqual(!noKey, said);
    }

    static readonly string[] HisKeys = { "pedal_gas", "pedal_brake", "ParkingBrake", "Wheel", "Bar", "exit_car", "lights", "engine", "reset", "horn", "turn_left", "turn_right", "hazard" };

    /// A stolen car drives him to the police by itself: his own keys are gone, and where they were are the way that is left and the button for the door.
    [Test]
    public void WhileItDrivesHimOnlyTheDoorIsLeft([Values("drive", "drive/eyes", "drive/wheel", "drive/tilt")] string page, [Values("trap_1640", "trap_120", "trap_stands", "trap_there")] string how, [Values("whole", "notch", "notchright", "narrow")] string hole)
    {
        ScreenPages.Open(page + "/" + how + "/kicks/say_d_tesla_1/" + hole); bool drives = how == "trap_1640" || how == "trap_120";
        foreach (var n in HisKeys) CollectionAssert.IsEmpty(All(n).Select(r => n + " " + Say(Place(r))).ToArray(), n + " does nothing now");
        CollectionAssert.IsEmpty(All("left").Concat(All("right")).Where(r => r.rect.width > 150f).ToArray(), "the arrows of the wheel");
        var kick = The("TrapKick"); var way = The("TrapWay"); Assert.Greater(kick.width, 220f, "a button for a quick thumb"); Assert.Greater(kick.center.x, Screen.width * 1080f / Screen.height * 0.8f);
        var mine = new List<(string n, Rect at)> { ("TrapKick", kick), ("TrapAct", The("TrapAct")), ("TrapWay", way) }; if (how == "trap_1640") mine.Add(("TEZROQ", The("TEZROQ"))); else CollectionAssert.IsEmpty(All("TEZROQ").ToArray());
        foreach (var m in mine)
        {
            Assert.IsTrue(m.at.xMin >= 0f && m.at.yMin >= 0f && m.at.yMax < 1080f, m.n + " is on the screen " + Say(m.at));
            foreach (var n in new[] { "Speed", "Fuel", "Change", "WorkRing", "Ground", "Said", "Radar", "Health", "camera", "pause", "GpsText", "Radio" }) foreach (var o in All(n).Where(r => r.rect.width > 1f && r.rect.width < 1500f)) Assert.GreaterOrEqual(Gap(m.at, Place(o)), 6f, $"{m.n} {Say(m.at)} and {n} {Say(Place(o))}");
            foreach (var o in mine) if (o.n != m.n && !(o.n.StartsWith("TrapK") || m.n.StartsWith("TrapK"))) Assert.GreaterOrEqual(Gap(m.at, o.at), 6f, m.n + " and " + o.n);
        }
        UnityEngine.UI.Text T(string n) => All(n).Single().GetComponentInChildren<UnityEngine.UI.Text>();
        var words = T("TrapWords"); Assert.LessOrEqual(words.preferredWidth, words.rectTransform.rect.width, words.text); Assert.AreEqual(how == "trap_there" ? "CHIQISH" : "TEPISH", T("TrapAct").text);
        Assert.AreEqual(drives, Radar.Gps.Active, "the small map shows where it goes"); if (!drives) { CollectionAssert.IsEmpty(All("TrapMetres").ToArray()); return; }
        var metres = T("TrapMetres"); Assert.AreEqual(how == "trap_120" ? "120 m" : "1.6 km", metres.text); Assert.GreaterOrEqual(Gap(Ink(words), Ink(metres)), 12f, Say(Ink(words)) + " " + Say(Ink(metres)));
    }

    /// Every touch is a kick, also when the finger stays; and when it is over everything is as before.
    [Test]
    public void HisKeysComeBackWhenItIsOver([Values("drive", "drive/wheel", "drive/tilt")] string page, [Values(false, true)] bool looks)
    {
        ScreenPages.Open(page); var before = HisKeys.ToDictionary(n => n, n => All(n).Count()); ScreenPages.Close();
        ScreenPages.Open(page + "/trap_640"); All("TrapKick").Single().GetComponent<HoldTouch>().Held(true); Assert.IsTrue(GameInput.Touch.enterExit); GameInput.Touch.enterExit = false;
        All("TrapKick").Single().GetComponent<HoldTouch>().Held(false); Assert.IsFalse(GameInput.Touch.enterExit);
        All("TEZROQ").Single().GetComponent<TapButton>().Tapped(); Assert.IsTrue(Autopilot.Hurried);
        var his = new Vector3(-120f, 0f, 420f); if (looks) Radar.Gps.SetTarget(his);                              // meanwhile he has chosen a place on the big map
        Autopilot.End(); ScreenPages.Frames(3); foreach (var n in HisKeys) Assert.AreEqual(before[n], All(n).Count(), n);
        CollectionAssert.IsEmpty(All("TrapKick").Concat(All("TrapWay")).Concat(All("TEZROQ")).ToArray()); Assert.AreEqual(looks, Radar.Gps.Active, "his own line stays, the one to the police goes");
    }

    /// The police look for the number of the car he sits in: his plate hangs under the small map, where the police cars are seen as dots.
    [Test]
    public void TheNumberTheyLookForHasItsPlace([Values("drive", "drive/eyes", "drive/wheel/gps", "drive/tilt/hurt", "drive/job/left", "drive/racing", "phone")] string page, [Values("hot", "reads")] string how, [Values("whole", "notch", "notchright", "narrow")] string hole)
    {
        ScreenPages.Open(page + "/" + how + "/" + hole);
        var chip = The("HotPlate"); var map = The("Radar"); Assert.Greater(chip.width, 240f); Assert.AreEqual(map.center.x, chip.center.x, 1f, "under the map"); Assert.Less(chip.yMax, map.yMin); Assert.Less(map.yMin - chip.yMax, 120f);
        foreach (var n in new[] { "Job", "RaceBar", "Radar", "Rim", "Health", "GpsText", "Phone", "Clock", "Street", "PartsPanel", "Wheel", "Bar" }) foreach (var o in All(n).Where(r => r.rect.width < 1500f && r.rect.width > 1f && r.GetComponentInParent<Canvas>().enabled)) Assert.GreaterOrEqual(Gap(chip, Place(o)), 4f, $"{Say(chip)} and {n} {Say(Place(o))}");
        foreach (var b in UnityEngine.Object.FindObjectsByType<TapButton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { var at = Place((RectTransform)b.transform); if (at.width < 1800f && b.gameObject.name != "HotPlate") Assert.Greater(Gap(chip, at), 0f, $"{b.name} {b.transform.parent.name} {b.label?.text} {Say(at)}"); }
        var words = All("HotWords").Single().GetComponent<UnityEngine.UI.Text>(); Assert.AreEqual(how == "hot" ? "QIDIRUVDA" : "O‘QILYAPTI", words.text); Assert.LessOrEqual(words.preferredWidth, ((RectTransform)words.transform).rect.width + 0.5f, "the word has room");
        Assert.AreEqual("A 777 AA", All("Number").Single(r => r.parent.gameObject.name == "Plate").GetComponent<UnityEngine.UI.Text>().text, "his own number");
    }

    /// As soon as they are after him the stars stand there, and nothing is said about a car nobody looks for.
    [Test]
    public void TheNumberIsSilentDuringAChase([Values("drive", "drive/hot/stars2", "walk/walk/stars1")] string page) { ScreenPages.Open(page); CollectionAssert.IsEmpty(All("HotPlate").ToArray()); }

    /// A tap on that number shows the way to where he gets another one.
    [Test]
    public void ATapOnTheNumberShowsTheWayToTheThieves()
    {
        ScreenPages.Open("drive/hot"); Assert.IsFalse(Radar.Gps.Active); All("HotPlate").Single().GetComponent<TapButton>().Tapped();
        Assert.IsTrue(Radar.Gps.Active); Assert.AreEqual(0f, Vector3.Distance(Thieves.Nearest(Game.Focus.position), Radar.Gps.Target), 0.01f); Radar.Gps.Clear();
    }

    // ------------------------------------------------------------------ the thieves' garage
    static bool OnPage(Transform t) { for (; t; t = t.parent) if (t.gameObject.name == "Thieves") return true; return false; }
    static RectTransform[] Here(string name) => All(name).Where(r => OnPage(r)).ToArray();
    static UnityEngine.UI.Text Words(string name) => Here(name).Select(r => r.GetComponentInChildren<UnityEngine.UI.Text>()).Single(t => t);
    static TapButton Key(string name) => Here(name).Select(r => r.GetComponent<TapButton>()).Single(b => b);

    /// Where the letters stand, not the box around them.
    static Rect Ink(UnityEngine.UI.Text t)
    {
        var r = Place((RectTransform)t.transform); float w = Mathf.Min(t.preferredWidth, r.width); int side = (int)t.alignment % 3;
        float x = side == 0 ? r.xMin : side == 1 ? r.center.x - w * 0.5f : r.xMax - w; return Rect.MinMaxRect(x, r.center.y - t.fontSize * 0.5f, x + w, r.center.y + t.fontSize * 0.5f);
    }

    /// Every word of the page has room, and nothing lies on something else.
    [Test]
    public void ThePageOfTheThievesHasRoomForEverything([Values("thieves", "thieves/hot/hurt", "thieves/full/in_l07h", "thieves/his/in_l9", "thieves/gone/poor/in_damas", "thieves/rich/in_gklass")] string page, [Values("whole", "notch", "notchright", "narrow")] string hole)
    {
        ScreenPages.Open(page + "/" + hole); float wide = hole == "narrow" ? 1920f : 2436f;
        var all = new List<(string n, Rect at)> { ("back", Place((RectTransform)Key("back").transform)), ("Plate", Place(Here("Plate").Single())), ("SOTISH", Place((RectTransform)Key("SOTISH").transform)), ("YANGI RAQAM VA RANG", Place((RectTransform)Key("YANGI RAQAM VA RANG").transform)) };
        foreach (var n in new[] { "Title", "Says", "Money", "Brand", "Name", "SOTISH izoh", "YANGI RAQAM VA RANG izoh" }) { var t = Words(n); Assert.LessOrEqual(t.preferredWidth, Place((RectTransform)t.transform).width + 0.5f, $"{n}: {t.text}"); Assert.IsNotEmpty(t.text); all.Add((n, Ink(t))); }
        foreach (var p in Here("Paint")) all.Add(("Paint", Place(p)));
        foreach (var a in all) Assert.IsTrue(a.at.xMin >= (hole == "notch" ? 99f : 20f) || a.n == "back", $"{a.n} {Say(a.at)} lies free of the camera"); 
        foreach (var a in all) Assert.IsTrue(a.at.xMax <= wide - 20f && a.at.yMin >= 12f && a.at.yMax <= 1070f, $"{a.n} {Say(a.at)} is on the screen");
        for (int i = 0; i < all.Count; i++) for (int k = 0; k < i; k++) Assert.GreaterOrEqual(Gap(all[i].at, all[k].at), 3f, $"{all[i].n} {Say(all[i].at)} and {all[k].n} {Say(all[k].at)}");
        var stamp = The("Stamp"); foreach (var a in all) if (a.n != "Plate") Assert.GreaterOrEqual(Gap(stamp, a.at), 3f, $"the stamp {Say(stamp)} and {a.n} {Say(a.at)}");
        Assert.Greater(stamp.xMin, Ink(Words("Number")).xMax - 30f, "his number can be read"); Assert.Less(stamp.xMin, all[1].at.xMax, "but the stamp is on it");
        foreach (var b in new[] { "SOTISH", "YANGI RAQAM VA RANG" }) { var som = Key(b).GetComponentsInChildren<UnityEngine.UI.Text>().Single(t => t.gameObject.name == "Som"); if (som.text != "") Assert.GreaterOrEqual(Ink(som).xMin - Ink(Key(b).label).xMax, 12f, $"{b}: {som.text}"); }
    }

    [Test]
    public void ThePageOfTheThievesSaysWhatIsTrue()
    {
        ScreenPages.Open("thieves"); StringAssert.Contains("3 ta", Words("SOTISH izoh").text); StringAssert.Contains("Uyim, 2-joy", Words("YANGI RAQAM VA RANG izoh").text); Assert.AreEqual("stamp_papers", Stamped()); Close();
        ScreenPages.Open("thieves/hot/hurt"); Assert.AreEqual("stamp_hot", Stamped()); StringAssert.Contains("Shikasti", Words("SOTISH izoh").text); Close();
        ScreenPages.Open("thieves/full"); StringAssert.Contains("to‘la", Words("YANGI RAQAM VA RANG izoh").text); Close();
        ScreenPages.Open("thieves/gone"); StringAssert.Contains("ertaga", Words("SOTISH izoh").text); Close();
        ScreenPages.Open("thieves/his"); StringAssert.Contains("qoladi", Words("YANGI RAQAM VA RANG izoh").text);
        string Stamped() => All("Stamp").Single().GetComponentInChildren<UnityEngine.UI.Image>().sprite.name;
    }

    /// A colour is seen on the car at once. Who leaves has his old one again, who pays gets the one he chose.
    [Test]
    public void ThePageOfTheThievesPaintsTheCar()
    {
        ScreenPages.Open("thieves"); var menus = Object.FindAnyObjectByType<Menus>(); var car = Game.PlayerCar; Color was = car.Rig.Paint, got = Color.clear; bool left = false; ICar who = null;
        menus.ThievesLeft = () => left = true; menus.ThievesMask = (c, p) => { who = c; got = p; };
        var all = Thieves.Paints(car.Spec); Assert.Greater(all.Count, car.Spec.paints.Distinct().Count()); Assert.AreEqual(all.Count, Here("Paint").Length, "a spot for every colour");
        Paint(all.Count - 1); Assert.AreEqual(all[all.Count - 1], car.Rig.Paint); Assert.IsTrue(menus.OnThievesPage); Assert.IsTrue(Game.Paused);
        menus.Back(); Assert.IsTrue(left); Assert.AreEqual(was, car.Rig.Paint); Assert.IsFalse(menus.Covers); Assert.IsFalse(Game.Paused);
        menus.ShowThieves(car); Paint(0); Key("YANGI RAQAM VA RANG").Tapped(); Assert.AreSame(car, who); Assert.AreEqual(all[0], got); Assert.AreEqual(was, car.Rig.Paint, "not before the curtain"); Assert.IsFalse(menus.Covers);
        void Paint(int i) => Here("Paint").OrderBy(r => Place(r).xMin).ElementAt(i).GetComponent<TapButton>().Tapped();
    }

    [Test]
    public void TheThievesBuyAtOnceButAskForHisOwnCar()
    {
        int sold = Try("thieves", out var menus); Assert.AreEqual(1, sold, "sold at once"); Assert.IsFalse(menus.Covers); Close();
        Assert.AreEqual(0, Try("thieves/gone", out menus), "no fourth car"); Assert.IsTrue(menus.OnThievesPage); Close();
        int n = 0; ScreenPages.Open("thieves/his"); menus = Object.FindAnyObjectByType<Menus>(); menus.ThievesBuy = c => n++;
        Key("SOTISH").Tapped(); Assert.AreEqual(0, n); Assert.AreEqual(1, Here("ORQAGA").Length, "he is asked"); menus.Back(); Assert.AreEqual(0, n); Assert.IsTrue(menus.OnThievesPage); Assert.AreEqual(0, Here("ORQAGA").Length);
        Key("SOTISH").Tapped(); Key("HA").Tapped(); Assert.AreEqual(1, n); Assert.IsFalse(menus.Covers); Close();
        ScreenPages.Open("thieves/poor/in_gklass"); menus = Object.FindAnyObjectByType<Menus>(); menus.ThievesMask = (c, p) => n = 9; Key("YANGI RAQAM VA RANG").Tapped(); Assert.AreEqual(1, n, "he can't pay"); Assert.IsTrue(menus.OnThievesPage);
        static int Try(string page, out Menus m) { int k = 0; ScreenPages.Open(page); m = Object.FindAnyObjectByType<Menus>(); m.ThievesBuy = c => k++; Key("SOTISH").Tapped(); return k; }
    }

    /// The list beside the big map: every kind of place has its tile on the screen.
    [Test]
    public void EveryKindOfPlaceIsInTheListOfTheMap([Values("whole", "notch", "notchright", "narrow")] string hole)
    {
        ScreenPages.Open("map/" + hole); var tiles = new List<(string n, Rect at)>();
        for (var k = TownPlaces.Kind.Home; k < TownPlaces.Kind.None; k++) { string n = TownPlaces.Of(k).name; var t = All(n).Where(r => r.GetComponent<TapButton>()).ToArray(); Assert.AreEqual(1, t.Length, n); tiles.Add((n, Place(t[0]))); }
        foreach (var t in tiles) Assert.IsTrue(t.at.yMin >= 12f && t.at.yMax < 930f && t.at.xMin >= (hole == "notch" ? 99f : 20f), $"{t.n} {Say(t.at)}");
        for (int i = 0; i < tiles.Count; i++) for (int k = 0; k < i; k++) Assert.GreaterOrEqual(Gap(tiles[i].at, tiles[k].at), 6f, tiles[i].n + " and " + tiles[k].n);
    }

    /// Police cars on the small map: the near ones while his number is known, all of the neighbourhood while they are after him, none otherwise.
    [TestCase("drive/police", 0)]
    [TestCase("drive/police/hot", 2)]
    [TestCase("drive/police/stars2", 2)]
    [TestCase("walk/walk/police/stars1", 2)]
    public void TheSmallMapShowsThePolice(string page, int dots)
    {
        ScreenPages.Open(page); var all = All("Police").ToArray(); Assert.AreEqual(dots, all.Length); var rim = The("Radar");
        foreach (var d in all) Assert.Less(Vector2.Distance(Place(d).center, rim.center), 134f, "inside the ring");
    }
}
