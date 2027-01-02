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

    /// The police look for the number of the car he sits in: his plate hangs under the small map, where the police cars are seen as dots.
    [Test]
    public void TheNumberTheyLookForHasItsPlace([Values("drive", "drive/eyes", "drive/wheel/gps", "drive/tilt/hurt", "drive/job/left", "drive/racing", "phone")] string page, [Values("hot", "reads")] string how, [Values("whole", "notch", "notchright", "narrow")] string hole)
    {
        ScreenPages.Open(page + "/" + how + "/" + hole);
        var chip = The("HotPlate"); var map = The("Radar"); Assert.Greater(chip.width, 240f); Assert.AreEqual(map.center.x, chip.center.x, 1f, "under the map"); Assert.Less(chip.yMax, map.yMin); Assert.Less(map.yMin - chip.yMax, 120f);
        foreach (var n in new[] { "Job", "RaceBar", "Radar", "Rim", "Health", "GpsText", "Phone", "Clock", "Street", "PartsPanel", "Wheel", "Bar" }) foreach (var o in All(n).Where(r => r.rect.width < 1500f && r.rect.width > 1f && r.GetComponentInParent<Canvas>().enabled)) Assert.GreaterOrEqual(Gap(chip, Place(o)), 4f, $"{Say(chip)} and {n} {Say(Place(o))}");
        foreach (var b in UnityEngine.Object.FindObjectsByType<TapButton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) { var at = Place((RectTransform)b.transform); if (at.width < 1800f) Assert.Greater(Gap(chip, at), 0f, $"{b.name} {b.transform.parent.name} {b.label?.text} {Say(at)}"); }
        var words = All("HotWords").Single().GetComponent<UnityEngine.UI.Text>(); Assert.AreEqual(how == "hot" ? "QIDIRUVDA" : "O‘QILYAPTI", words.text); Assert.LessOrEqual(words.preferredWidth, ((RectTransform)words.transform).rect.width + 0.5f, "the word has room");
        Assert.AreEqual("A 777 AA", All("Number").Single(r => r.parent.gameObject.name == "Plate").GetComponent<UnityEngine.UI.Text>().text, "his own number");
    }

    /// As soon as they are after him the stars stand there, and nothing is said about a car nobody looks for.
    [Test]
    public void TheNumberIsSilentDuringAChase([Values("drive", "drive/hot/stars2", "walk/walk/stars1")] string page) { ScreenPages.Open(page); CollectionAssert.IsEmpty(All("HotPlate").ToArray()); }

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
