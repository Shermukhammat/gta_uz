using NUnit.Framework;
using UnityEngine;

/// The best results of the player, and when the races are open.
public class RaceBookTests
{
    const string Race = "a test race";
    [SetUp] [TearDown] public void Forget() => PlayerPrefs.DeleteKey("race." + Race);

    [Test]
    public void TheBestPlaceAndTheBestTimeStay()
    {
        Assert.IsFalse(RaceBook.Best(Race, out _, out _));
        Assert.IsTrue(RaceBook.Note(Race, 3, 127.46f), "the first time is always a record");
        Assert.IsFalse(RaceBook.Note(Race, 1, 131f), "won, but slower"); Assert.IsTrue(RaceBook.Best(Race, out int place, out float time)); Assert.AreEqual(1, place); Assert.AreEqual(127.46f, time, 0.005f);
        Assert.IsTrue(RaceBook.Note(Race, 2, 120.2f)); RaceBook.Best(Race, out place, out time); Assert.AreEqual(1, place); Assert.AreEqual(120.2f, time, 0.005f);
    }

    [Test]
    public void SpoiltNumbersAreNoResult()
    {
        foreach (var s in new[] { "", "1", "x 12.5", "0 12.5", "2 -4", "1 2 3" }) { PlayerPrefs.SetString("race." + Race, s); Assert.IsFalse(RaceBook.Best(Race, out _, out _), s); }
        Assert.IsTrue(RaceBook.Note(Race, 4, 60f));
    }

    [TestCase(0f, "0:00,0")] [TestCase(7.49f, "0:07,4")] [TestCase(127.4f, "2:07,4")] [TestCase(59.99f, "0:59,9")] [TestCase(600f, "10:00,0")] [TestCase(-3f, "0:00,0")]
    public void TimesAreEasyToRead(float seconds, string words) => Assert.AreEqual(words, RaceBook.Say(seconds));

    [TestCase(19.9f, false)] [TestCase(20f, true)] [TestCase(23.99f, true)] [TestCase(0f, true)] [TestCase(5.4f, true)] [TestCase(5.5f, false)] [TestCase(12f, false)]
    public void TheyRaceAtNight(float hour, bool open) => Assert.AreEqual(open, Races.Open(hour));

    [Test]
    public void EveryRaceIsWorthMoreThanItCosts()
    {
        foreach (var r in Races.All)
        {
            Assert.AreSame(r, Races.Of(r.id)); Assert.Greater(r.prize, r.fee * 3, r.id); Assert.That(r.skill, Is.InRange(0.7f, 1f)); Assert.IsFalse(string.IsNullOrEmpty(r.text));
            Assert.IsFalse((r.name + r.text).Contains("'"), "an o‘ or g‘ is written with the wrong sign");
        }
        Assert.IsNull(Races.Of("nothing")); Assert.IsNull(Races.At(new RoadNetwork.Poi { type = PoiType.Shop, name = Races.All[0].name }));
    }
}
