using NUnit.Framework;
using UnityEngine;

/// Fuel of the planes: how long it lasts, what it costs, what he hears, and that a plane without it can still come down.
public class JetTankTests
{
    static float Lasts(JetTank t, float power, float burner, float jets, bool grounded)
    {
        float s = 0f; while (!t.Empty && s < 1e5f) { t.Burn(0.5f, JetTank.Flow(power, burner, jets, grounded)); s += 0.5f; }
        return s / 60f;
    }

    [TestCase(15f)] [TestCase(20f)]
    public void AFullTankNeverLastsLongerInTheAirThanItSays(float minutes)
    {
        foreach (float gas in new[] { 0f, 0.3f, 0.6f }) Assert.AreEqual(minutes, Lasts(new JetTank { minutes = minutes }, gas, 0f, 0f, false), 0.1f, "gas " + gas);
        Assert.That(Lasts(new JetTank { minutes = minutes }, 1f, 0f, 0f, false), Is.InRange(minutes * 0.75f, minutes));
        Assert.That(Lasts(new JetTank { minutes = minutes }, 1f, 1f, 0f, false), Is.InRange(minutes * 0.35f, minutes * 0.45f), "the afterburner is thirsty");
        Assert.Less(Lasts(new JetTank { minutes = minutes }, 0.85f, 0f, 1f, false), minutes * 0.7f, "so is standing in the air");
        Assert.Greater(Lasts(new JetTank { minutes = minutes }, 0f, 0f, 0f, true), minutes * 5f, "waiting on the ground costs little");
    }

    [Test]
    public void HeIsWarnedOnceAtEachStep()
    {
        var t = new JetTank { minutes = 16f }; int said = 0; string last = null;
        for (int i = 0; i < 4000; i++) { t.Burn(0.5f, 1f); string n = t.News(); if (n == null) continue; said++; last = n; if (said == 1) { StringAssert.Contains("4 daqiqa", n); Assert.AreEqual(0.25f, t.Share, 0.01f); } }
        Assert.AreEqual(3, said); StringAssert.Contains("tugadi", last);
        t.Set(1f); Assert.IsNull(t.News()); t.Set(0.2f); Assert.IsNull(t.News(), "he knows it when he gets in: the screen shows it");
        t.Pour(t.Room); t.Burn(t.minutes * 60f * 0.8f, 1f); Assert.IsNotNull(t.News(), "after filling he is warned again");
    }

    [Test]
    public void FillingIsPaidByTheLitre()
    {
        var t = new JetTank { litres = 5600f }; t.Set(0f);
        Assert.AreEqual(81760000, JetTank.Cost(t.Room)); Assert.AreEqual(100f, JetTank.For(1460000), 0.01f); Assert.AreEqual(0f, JetTank.For(0));
        Assert.AreEqual(2800f, t.Pour(2800f), 0.5f); Assert.AreEqual(0.5f, t.Share, 0.001f); Assert.AreEqual(2800f, t.Pour(9999f), 1f); Assert.AreEqual(1f, t.Share);
    }

    static JetFlight High(JetNumbers n, float height, float speed)
    {
        var f = new JetFlight(n); f.Place(Vector3.zero, 0f); f.grounded = false; f.gearDown = false; f.position = new Vector3(0f, height, 0f); f.velocity = Vector3.forward * speed; return f;
    }

    /// The engine is out. He lets the stick go and puts the wheels down near the ground: it comes down softly enough.
    [TestCase(false)] [TestCase(true)]
    public void WithoutFuelItGlidesAndLands(bool heavy)
    {
        var n = heavy ? JetNumbers.Liner(4f) : new JetNumbers(); var f = High(n, 300f, 110f); f.dry = true; float s = 0f; bool whole = true;
        while (!f.grounded && whole && s < 200f)
        {
            if (f.HeightOver(0f) < 70f) f.gearDown = true;
            whole = f.Step(0.02f, new JetInput { throttle = 1f, burner = true }, 0f); s += 0.02f;
        }
        Assert.IsTrue(whole && f.grounded && !f.Lies, $"after {s:0} s, height {f.HeightOver(0f):0}"); Assert.Greater(f.position.z, 1200f, "it glides a good way"); Assert.Less(f.Power, 0.01f); Assert.Less(f.Burner, 0.01f);
    }

    [Test]
    public void ItCannotStartOrStandOnItsJetsWithoutFuel()
    {
        var f = new JetFlight(new JetNumbers { hovers = true }) { dry = true }; f.Place(Vector3.zero, 0f); f.dry = true; f.SetHover(true);
        for (int i = 0; i < 400; i++) f.Step(0.02f, new JetInput { throttle = 1f, rise = 1f }, 0f);
        Assert.IsTrue(f.grounded); Assert.Less(f.Speed, 0.5f);
    }
}
