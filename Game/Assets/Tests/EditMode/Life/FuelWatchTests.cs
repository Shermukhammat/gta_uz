using NUnit.Framework;
using UnityEngine;

/// What the driver sees of his fuel.
public class FuelWatchTests
{
    static CarSpec Petrol() { var s = ScriptableObject.CreateInstance<CarSpec>(); s.tank = 50f; s.thirst = 8f; s.grade = "AI-92"; return s; }
    static CarSpec Power() { var s = ScriptableObject.CreateInstance<CarSpec>(); s.tank = 0f; s.battery = 60f; s.draw = 15f; s.electric = true; return s; }
    static CarSpec Hybrid() { var s = Power(); s.tank = 45f; s.thirst = 5f; s.battery = 20f; s.grade = "AI-92"; return s; }

    [Test]
    public void TheCellsGoOutOneAfterTheOtherAndTheLastOneStaysToTheEnd()
    {
        Assert.AreEqual(FuelWatch.Cells, FuelWatch.Lit(1f));
        Assert.AreEqual(FuelWatch.Cells, FuelWatch.Lit(0.93f), "a few litres less is still full for the eye");
        Assert.AreEqual(4, FuelWatch.Lit(0.5f));
        Assert.AreEqual(1, FuelWatch.Lit(0.01f));
        Assert.AreEqual(0, FuelWatch.Lit(0f));
        int last = FuelWatch.Cells;
        for (float k = 1f; k >= 0f; k -= 0.01f) { int n = FuelWatch.Lit(k); Assert.LessOrEqual(n, last); Assert.GreaterOrEqual(n, last - 1); last = n; }
    }

    [Test]
    public void LitresForPetrolAndPercentForABattery()
    {
        var car = Petrol(); var t = new FuelSheet { petrol = 14.2f };
        Assert.AreEqual(36, FuelWatch.Amount(car, t, Fuel.Petrol)); Assert.AreEqual("l", FuelWatch.Unit(Fuel.Petrol));
        t = new FuelSheet { petrol = 49.7f };
        Assert.AreEqual(1, FuelWatch.Amount(car, t, Fuel.Petrol), "never 0 while something is left");
        t = new FuelSheet { petrol = 50f };
        Assert.AreEqual(0, FuelWatch.Amount(car, t, Fuel.Petrol));
        var ev = Power(); t = new FuelSheet { power = 15f };
        Assert.AreEqual(75, FuelWatch.Amount(ev, t, Fuel.Power)); Assert.AreEqual("%", FuelWatch.Unit(Fuel.Power));
        t = new FuelSheet { kit = (int)Fuel.Methane, gas = 5f };
        Assert.AreEqual(12, FuelWatch.Amount(car, t, Fuel.Methane)); Assert.AreEqual("m³", FuelWatch.Unit(Fuel.Methane));
    }

    [Test]
    public void AnEmptyCarShowsWhatItWouldNeed()
    {
        Assert.AreEqual(Fuel.Petrol, FuelWatch.Shown(Petrol(), new FuelSheet { petrol = 50f }));
        Assert.AreEqual(Fuel.Power, FuelWatch.Shown(Power(), new FuelSheet { power = 60f }));
        Assert.AreEqual(Fuel.Power, FuelWatch.Shown(Hybrid(), new FuelSheet()));
        Assert.AreEqual(Fuel.Power, FuelWatch.Shown(Hybrid(), new FuelSheet { power = 20f }), "a hybrid drives with its battery, empty or not");
    }

    [Test]
    public void TheSecondBarIsWhatElseIsOnBoard()
    {
        Assert.AreEqual(Fuel.None, FuelWatch.Beside(Petrol(), new FuelSheet()));
        Assert.AreEqual(Fuel.None, FuelWatch.Beside(Power(), new FuelSheet()));
        Assert.AreEqual(Fuel.Petrol, FuelWatch.Beside(Hybrid(), new FuelSheet()));
        Assert.AreEqual(Fuel.Petrol, FuelWatch.Beside(Hybrid(), new FuelSheet { power = 20f }));
        var gas = new FuelSheet { kit = (int)Fuel.Propane };
        Assert.AreEqual(Fuel.Petrol, FuelWatch.Beside(Petrol(), gas));
        gas.onPetrol = true;
        Assert.AreEqual(Fuel.Propane, FuelWatch.Beside(Petrol(), gas));
    }

    [Test]
    public void ItWarnsThreeTimesAndNotAgainUntilItWasFilled()
    {
        var w = new FuelWatch();
        Assert.AreEqual(FuelWatch.Note.None, w.Step(12f));
        Assert.AreEqual(FuelWatch.Note.Low, w.Step(2.9f)); Assert.AreEqual(FuelWatch.Note.None, w.Step(2.5f)); Assert.IsTrue(w.Low);
        Assert.AreEqual(FuelWatch.Note.None, w.Step(3.2f), "a little up and down says nothing new");
        Assert.AreEqual(FuelWatch.Note.None, w.Step(2.9f));
        Assert.AreEqual(FuelWatch.Note.VeryLow, w.Step(0.9f)); Assert.AreEqual(FuelWatch.Note.None, w.Step(0.5f)); Assert.IsTrue(w.VeryLow);
        Assert.AreEqual(FuelWatch.Note.Empty, w.Step(0f)); Assert.AreEqual(FuelWatch.Note.None, w.Step(0f));
        Assert.AreEqual(FuelWatch.Note.None, w.Step(1.6f), "five litres from a canister: no word, but the lamp stays on"); Assert.IsTrue(w.Low); Assert.IsFalse(w.VeryLow);
        Assert.AreEqual(FuelWatch.Note.VeryLow, w.Step(0.9f));
        Assert.AreEqual(FuelWatch.Note.None, w.Step(14f)); Assert.IsFalse(w.Low);
        Assert.AreEqual(FuelWatch.Note.Low, w.Step(2f));
    }

    [Test]
    public void AHybridIsToldToStartItsGeneratorWhileThereIsPetrol()
    {
        var s = Hybrid(); var t = new FuelSheet(); var w = new FuelWatch(); float full = Fuels.Minutes(s, t, Fuel.Power);
        Assert.AreEqual(FuelWatch.Note.None, w.Step(FuelWatch.Until(s, t)), "full");
        t.power = s.battery * 0.5f; Assert.AreEqual(FuelWatch.Note.None, w.Step(FuelWatch.Until(s, t)), "half of it is not low");
        t.power = s.battery * (1f - 1.3f / full); Assert.AreEqual(FuelWatch.Note.Low, w.Step(FuelWatch.Until(s, t))); StringAssert.Contains("GENERATOR", FuelWatch.Words(FuelWatch.Note.Low, s, t));
        t.power = s.battery; Assert.AreEqual(FuelWatch.Note.Empty, w.Step(FuelWatch.Until(s, t))); StringAssert.Contains("GENERATOR", FuelWatch.Words(FuelWatch.Note.Empty, s, t)); Assert.IsFalse(FuelWatch.Words(FuelWatch.Note.Empty, s, t).Contains("vakuator"));
        t.generator = true; Assert.AreEqual(FuelWatch.Note.None, w.Step(FuelWatch.Until(s, t))); Assert.IsFalse(w.Low, "it charges: nothing to say");
        t.petrol = s.tank * 0.95f; Assert.AreNotEqual(FuelWatch.Note.None, w.Step(FuelWatch.Until(s, t))); StringAssert.Contains("Benzin", FuelWatch.Words(FuelWatch.Note.Low, s, t));
        t.petrol = s.tank; t.generator = false; StringAssert.Contains("vakuator", FuelWatch.Words(FuelWatch.Note.Empty, s, t));
        StringAssert.Contains("vakuator", FuelWatch.Words(FuelWatch.Note.Empty, Petrol(), new FuelSheet { petrol = 50f }));
    }

    [Test]
    public void SittingDownInANearlyEmptyCarSaysItOnce()
    {
        var w = new FuelWatch();
        Assert.AreEqual(FuelWatch.Note.VeryLow, w.Step(0.4f), "the worst that is true, not one after the other");
        Assert.AreEqual(FuelWatch.Note.None, w.Step(0.4f));
    }
}
