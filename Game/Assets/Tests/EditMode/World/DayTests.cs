using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The clock of the city and how it looks at every hour.
public class DayTests
{
    [SetUp] public void Fresh() { PlayerPrefs.DeleteKey("day_hour"); PlayerPrefs.DeleteKey("day_count"); DayClock.Load(); }
    [TearDown] public void Away() => Fresh();

    static void Live(float realSeconds) { for (float t = 0f; t < realSeconds; t += 0.05f) DayClock.Advance(0.05f); }
    static float Bright(Color c) => c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f;

    [Test]
    public void ADayTakes48Minutes()
    {
        float from = DayClock.Hour; int day = DayClock.Day;
        Live(120f); Assert.AreEqual(Mathf.Repeat(from + 1f, 24f), DayClock.Hour, 0.01f);
        Live(46f * 60f); Assert.AreEqual(from, DayClock.Hour, 0.05f);
        Assert.AreEqual(day + 1, DayClock.Day);
    }

    /// So that the sunset comes soon, but not at once.
    [Test]
    public void ANewGameBeginsInTheAfternoon()
    {
        Assert.AreEqual(1, DayClock.Day);
        float wait = (20f - DayClock.Hour) * DayClock.DayMinutes / 24f;
        Assert.Greater(wait, 4f); Assert.Less(wait, 9f);
    }

    [Test]
    public void TheHourIsSaved()
    {
        DayClock.Set(21.5f); Live(20f); float was = DayClock.Hour; int day = DayClock.Day;
        DayClock.Save(); DayClock.Set(3f); DayClock.Load();
        Assert.AreEqual(was, DayClock.Hour, 0.001f); Assert.AreEqual(day, DayClock.Day);
    }

    [Test]
    public void SleepingJumpsIntoTheNextDay()
    {
        int told = 0; System.Action tell = () => told++; DayClock.Jumped += tell;
        try
        {
            DayClock.Set(22f); int day = DayClock.Day; told = 0;
            DayClock.Skip(9f);
            Assert.AreEqual(7f, DayClock.Hour, 0.001f); Assert.AreEqual(day + 1, DayClock.Day); Assert.AreEqual(1, told);
        }
        finally { DayClock.Jumped -= tell; }
    }

    [TestCase(18.7f, "18:42")]
    [TestCase(0f, "00:00")]
    [TestCase(23.9999f, "23:59")]
    [TestCase(7.05f, "07:03")]
    public void TheClockShowsIt(float hour, string text) { DayClock.Set(hour); Assert.AreEqual(text, DayClock.Text); }

    [Test]
    public void TheClockMakesNoGarbageBetweenMinutes() { DayClock.Set(12.5f); string a = DayClock.Text; DayClock.Advance(0.3f); Assert.AreSame(a, DayClock.Text); }

    // ------------------------------------------------------------------ the look

    /// The city was made for one late afternoon. At that hour everything has to look as it always did.
    [Test]
    public void TheOldAfternoonStaysAsItWas()
    {
        var k = DayLook.At(DayLook.Afternoon);
        Assert.Less(Vector3.Angle(k.light, new Vector3(-0.791f, 0.5f, -0.352f)), 0.6f);
        Is(new Color(2.1f, 1.5315f, 0.9112f), k.lightColor, "sun"); Is(new Color(0.2140f, 0.3185f, 0.5705f), k.above, "sky light"); Is(new Color(0.1873f, 0.1873f, 0.1960f), k.around, "light from the side");
        Is(new Color(0.0593f, 0.0470f, 0.0331f), k.below, "light from below"); Is(new Color(0.4770f, 0.5542f, 0.6559f), k.fog, "haze");
        Is(new Color(0.15f, 0.33f, 0.64f), k.top, "sky"); Is(new Color(0.42f, 0.60f, 0.82f), k.middle, "sky half way");
        Assert.AreEqual(0.00125f, k.haze, 0.00002f); Assert.AreEqual(0.35f, k.exposure, 0.01f); Assert.AreEqual(1f, k.mirror, 0.02f); Assert.AreEqual(0f, k.night, 0.001f); Assert.AreEqual(0f, k.lamps);
        void Is(Color a, Color b, string what) { Assert.AreEqual(a.r, b.r, 0.02f * Mathf.Max(0.3f, a.r), what); Assert.AreEqual(a.g, b.g, 0.02f * Mathf.Max(0.3f, a.g), what); Assert.AreEqual(a.b, b.b, 0.02f * Mathf.Max(0.3f, a.b), what); }
    }

    /// Nothing may jump while he drives: two seconds of playing are one minute of the day.
    [Test]
    public void NothingJumps()
    {
        var last = DayLook.At(0f); var names = new[] { "light", "above", "around", "below", "fog", "top", "middle" };
        for (float h = 1f / 60f; h <= 24.01f; h += 1f / 60f)
        {
            var k = DayLook.At(h % 24f); var a = Colours(last); var b = Colours(k);
            for (int i = 0; i < a.Length; i++) Assert.Less(Mathf.Abs(Bright(a[i]) - Bright(b[i])), 0.05f, $"{names[i]} at {h:F2}");
            if (Bright(k.lightColor) > 0.002f && Bright(last.lightColor) > 0.002f) Assert.Less(Vector3.Angle(last.light, k.light), 0.5f, $"the light jumps at {h:F2}");
            Assert.Less(Mathf.Abs(k.exposure - last.exposure), 0.04f, $"exposure at {h:F2}"); Assert.Less(Mathf.Abs(k.lamps - last.lamps), 0.25f, $"lamps at {h:F2}"); Assert.Less(Mathf.Abs(k.homes - last.homes), 0.02f, $"windows at {h:F2}");
            last = k;
        }
    }
    static Color[] Colours(DayLook k) => new[] { k.lightColor, k.above, k.around, k.below, k.fog, k.top, k.middle };

    [Test]
    public void TheSunGoesFromEastOverSouthToWest()
    {
        Vector3 up = DayLook.Sun(6.5f), noon = DayLook.Sun(13f), down = DayLook.Sun(19.5f);
        Assert.Greater(up.x, 0.9f); Assert.Less(down.x, -0.9f); Assert.Less(noon.z, -0.5f); Assert.AreEqual(0f, noon.x, 0.02f);
        Assert.AreEqual(52.5f, Mathf.Asin(noon.y) * Mathf.Rad2Deg, 1f);
        Assert.AreEqual(0f, DayLook.Sun(6f).y, 0.01f); Assert.AreEqual(0f, DayLook.Sun(20f).y, 0.01f);
        for (float h = 20.5f; h < 29.5f; h += 0.5f) Assert.Less(DayLook.Sun(h % 24f).y, -0.05f, $"sun at {h}");
    }

    [Test]
    public void ItIsDarkAtNightButOneStillSees()
    {
        float day = Light(DayLook.At(13f)), night = Light(DayLook.At(1f));
        Assert.Less(night, day / 12f); Assert.Greater(night, day / 60f);
        Assert.AreEqual(1f, DayLook.At(1f).night, 0.001f); Assert.AreEqual(1f, DayLook.At(1f).lamps, 0.001f); Assert.Greater(DayLook.At(1f).stars, 0.9f);
        // what falls on a flat road
        static float Light(DayLook k) => Bright(k.lightColor) * Mathf.Max(0f, k.light.y) + Bright(k.above);
    }

    /// The moon is the light of the night, and never both at once.
    [Test]
    public void TheMoonTakesOver()
    {
        Assert.Less(Vector3.Angle(DayLook.At(1f).light, DayLook.Moon(1f)), 0.1f); Assert.Greater(DayLook.Moon(1f).y, 0.6f);
        Assert.Greater(DayLook.At(1f).lightColor.b, DayLook.At(1f).lightColor.r, "moonlight is bluish");
        for (float h = 0f; h < 24f; h += 0.05f) { var k = DayLook.At(h); if (Bright(k.lightColor) > 0.0001f) Assert.Greater(k.light.y, 0f, $"light from below the ground at {h:F2}"); }
    }

    [Test]
    public void LampsComeOnWithTheDuskAndGoWithTheMorning()
    {
        foreach (float h in new[] { 7f, 10f, 13f, 17f, 19f }) Assert.AreEqual(0f, DayLook.At(h).lamps, $"lamps at {h}");
        foreach (float h in new[] { 20.6f, 22f, 0f, 3f, 5.2f }) Assert.AreEqual(1f, DayLook.At(h).lamps, 0.01f, $"lamps at {h}");
    }

    /// Windows: most families are at home in the evening, a few are still awake at three, by day nobody needs a lamp.
    [Test]
    public void PeopleSwitchTheirLampsOnAndOff()
    {
        Assert.AreEqual(0f, DayLook.At(13f).homes); Assert.Greater(DayLook.At(21f).homes, 0.5f); Assert.Less(DayLook.At(3f).homes, 0.12f); Assert.Greater(DayLook.At(3f).homes, 0.02f);
        Assert.Greater(DayLook.At(6.3f).homes, DayLook.At(4f).homes); Assert.Greater(DayLook.At(21f).shops, 0.8f); Assert.Less(DayLook.At(3f).offices, 0.1f);
    }

    /// In the evening the light is warm and low, the sky over the sun burns.
    [Test]
    public void TheSunsetIsWarm()
    {
        var k = DayLook.At(19.4f);
        Assert.Greater(k.lightColor.r, k.lightColor.b * 4f); Assert.Less(k.light.y, 0.2f); Assert.Greater(k.fog.r, k.fog.b); Assert.Greater(k.dusk, 0.6f);
        Assert.AreEqual(0f, DayLook.At(13f).dusk, 0.01f); Assert.AreEqual(0f, DayLook.At(1f).dusk, 0.01f);
    }

    // ------------------------------------------------------------------ what the hour means for the city

    [TestCase(12f, false)] [TestCase(19f, false)] [TestCase(19.7f, true)] [TestCase(23f, true)] [TestCase(3f, true)] [TestCase(6.2f, true)] [TestCase(6.6f, false)]
    public void CarsNeedLampsAtNight(float hour, bool dark) => Assert.AreEqual(dark, DayClock.IsDark(hour));

    [Test]
    public void TheStreetsAreEmptyLateAtNight()
    {
        for (float h = 0f; h < 24f; h += 0.1f)
        {
            DayClock.Set(h); float cars = DayClock.Cars, people = DayClock.People;
            Assert.GreaterOrEqual(cars, 0.25f, $"cars at {h}"); Assert.LessOrEqual(cars, 1f); Assert.GreaterOrEqual(people, 0.1f, $"people at {h}"); Assert.LessOrEqual(people, 1f);
            if (h > 9f && h < 20f) { Assert.AreEqual(1f, cars, 0.001f, $"cars at {h}"); Assert.AreEqual(1f, people, 0.001f, $"people at {h}"); }
        }
        DayClock.Set(3.5f); Assert.Less(DayClock.Cars, 0.4f); Assert.Less(DayClock.People, 0.15f);
        // no jump at midnight
        DayClock.Set(23.99f); float a = DayClock.Cars, b = DayClock.People; DayClock.Set(0.01f); Assert.AreEqual(a, DayClock.Cars, 0.02f); Assert.AreEqual(b, DayClock.People, 0.02f);
    }

    /// In the evening he sleeps until half past seven, by day he only rests.
    [TestCase(20f, 7.5f)] [TestCase(23.5f, 7.5f)] [TestCase(1f, 7.5f)] [TestCase(5.4f, 7.5f)] [TestCase(6f, 12f)] [TestCase(14f, 20f)]
    public void HeSleepsUntilTheMorning(float from, float to) => Assert.AreEqual(to, Mathf.Repeat(from + DayClock.Sleep(from), 24f), 0.01f);

    [Test]
    public void TheWeekHasSevenDays()
    {
        Assert.AreEqual("Juma", DayClock.Weekday);
        var seen = new HashSet<string>();
        for (int i = 0; i < 7; i++) { Assert.IsTrue(seen.Add(DayClock.Weekday), DayClock.Weekday); DayClock.Skip(24f); }
        Assert.AreEqual("Juma", DayClock.Weekday);
    }
}
