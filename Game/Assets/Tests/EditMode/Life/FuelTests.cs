using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// Tanks, batteries and gas bottles: what fits in, how long it lasts, what it costs.
public class FuelTests
{
    static CarSpec Spec(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }
    static readonly string[] OnlyPower = { "tesla", "yuanup", "han", "zeekr", "l07", "s07" }, Hybrids = { "chazor", "l07h", "s07h", "l9" };
    static bool In(string[] l, string id) => Array.IndexOf(l, id) >= 0;

    [Test]
    public void EveryCarHasWhatItsRealOneHas()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var s = Spec(id);
            Assert.AreEqual(!In(OnlyPower, id), s.tank > 0f, id + " has a tank"); Assert.AreEqual(In(OnlyPower, id) || In(Hybrids, id), s.battery > 0f, id + " has a battery to drive with");
            if (s.electric || id == "bus") Assert.AreEqual(0f, s.gasShare, id + " gets no gas");
        }
        foreach (var (id, litres) in new[] { ("l9", 65f), ("gklass", 75f), ("e34", 80f), ("x5", 85f), ("f90", 68f), ("nexia1", 50f), ("nexia2", 50f), ("nexia3", 45f), ("cobalt", 47f), ("spark", 35f), ("tico", 30f), ("matiz", 38f), ("damas", 37f), ("lacetti", 60f), ("gentra", 60f), ("malibu1", 73f), ("equinox", 59f), ("onix", 44f), ("tracker", 44f) })
            Assert.AreEqual(litres, Spec(id).tank, 0.01f, id);
        foreach (var (id, kwh) in new[] { ("tesla", 57.5f), ("yuanup", 45.1f), ("han", 85.4f), ("zeekr", 100f), ("l07", 56.1f), ("s07", 66.8f), ("chazor", 8.3f), ("l9", 52.3f) }) Assert.AreEqual(kwh, Spec(id).battery, 0.06f, id);
    }

    [Test]
    public void AFullCarLastsTwentyMinutesAtMost()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var s = Spec(id); float all = 0f;
            foreach (var f in new[] { Fuel.Petrol, Fuel.Power }) all += Fuels.Minutes(s, null, f);
            Assert.That(all, Is.InRange(11.5f, 20f), $"{id} goes {all:F1} min on everything it was built with");
        }
        Assert.Greater(Fuels.Minutes(Spec("zeekr"), null, Fuel.Power), Fuels.Minutes(Spec("yuanup"), null, Fuel.Power), "a large battery goes further");
        Assert.Greater(Fuels.Minutes(Spec("gentra"), null, Fuel.Petrol), Fuels.Minutes(Spec("tico"), null, Fuel.Petrol));
    }

    [Test]
    public void AnEmptySheetIsAFullCar()
    {
        var s = Spec("nexia2"); var t = new FuelSheet();
        Assert.AreEqual(50f, Fuels.Left(s, t, Fuel.Petrol)); Assert.AreEqual(Fuel.Petrol, Fuels.Now(s, t)); Assert.AreEqual(1f, Fuels.Level(s, t)); Assert.AreEqual(0f, Fuels.Room(s, t, Fuel.Petrol));
        Assert.AreEqual(Fuel.Power, Fuels.Now(Spec("tesla"), t)); Assert.AreEqual(Fuel.Power, Fuels.Now(Spec("chazor"), t), "a hybrid drives with its battery first");
        Assert.AreEqual(0f, Fuels.Left(s, t, Fuel.Power)); Assert.AreEqual(0f, Fuels.Left(s, t, Fuel.Methane)); Assert.AreEqual(0f, Fuels.Full(s, t, Fuel.None));
    }

    static float Until(CarSpec s, FuelSheet t, Func<bool> stop, float speed = 14f, float load = 0.4f)
    {
        float time = 0f;
        while (!stop() && time < 7200f) { Fuels.Burn(s, t, speed, load, 0.5f); time += 0.5f; }
        return time / 60f;
    }

    [Test]
    public void DrivingEmptiesItAndThenNothingIsLeft()
    {
        var s = Spec("nexia2"); var t = new FuelSheet();
        float all = Until(s, t, () => Fuels.Now(s, t) == Fuel.None);
        Assert.That(all, Is.InRange(11f, 22f)); Assert.AreEqual(0f, Fuels.Left(s, t, Fuel.Petrol)); Assert.AreEqual(50f, t.petrol, 1e-4f, "never less than nothing"); Assert.AreEqual(0f, Fuels.Rest(s, t));
        Fuels.Burn(s, t, 30f, 1f, 10f); Assert.AreEqual(50f, t.petrol, 1e-4f);
    }

    [Test]
    public void AHybridDrivesOnlyWithItsBatteryAndPetrolOnlyChargesIt()
    {
        foreach (string id in Hybrids)
        {
            var s = Spec(id); var t = new FuelSheet(); Assert.IsTrue(Fuels.Hybrid(s), id);
            float power = Until(s, t, () => Fuels.Now(s, t) != Fuel.Power);
            Assert.AreEqual(Fuel.None, Fuels.Now(s, t), id + " stands: petrol does not turn its wheels"); Assert.AreEqual(0f, t.petrol, id + ": the petrol was not touched"); Assert.IsFalse(Fuels.Stuck(s, t), id + " can still charge itself");
            t.generator = true; Assert.AreEqual(Fuel.Power, Fuels.Now(s, t), id);
            float more = Until(s, t, () => { if (t.petrol < s.tank && Fuels.Share(s, t, Fuel.Power) < 0.5f) t.generator = true; Fuels.Generate(s, t, 0.5f); return Fuels.Now(s, t) == Fuel.None; });      // he presses again when it was full
            Assert.Greater(more, power * 0.8f, id); Assert.That(power + more, Is.InRange(13f, 21f), id + " goes as long as before on both"); Assert.AreEqual(s.tank, t.petrol, 1e-3f); Assert.IsFalse(t.generator, "it went out without petrol"); Assert.IsTrue(Fuels.Stuck(s, t));
        }
        foreach (string id in new[] { "tesla", "nexia2", "bus" }) Assert.IsFalse(Fuels.Hybrid(Spec(id)), id);
    }

    [Test]
    public void TheGeneratorChargesWhileDrivingAndStandingAndStopsWhenTheBatteryIsFull()
    {
        foreach (string id in Hybrids)
        {
            var s = Spec(id); var t = new FuelSheet { power = s.battery, generator = true };
            for (float a = 0f; a < 60f; a += 0.5f) { Fuels.Generate(s, t, 0.5f); Fuels.Burn(s, t, 30f, 1f, 0.5f); }
            float after = Fuels.Left(s, t, Fuel.Power); Assert.Greater(after, 0f, id + " gains even at full throttle"); Assert.Greater(t.petrol, 0.5f, id);
            float time = 0f; while (t.generator && time < 1200f) { Fuels.Generate(s, t, 0.5f); time += 0.5f; }
            Assert.AreEqual(1f, Fuels.Share(s, t, Fuel.Power), 1e-4f, id + " is full"); Assert.That(time, Is.InRange(60f, 300f), id + " fills in some minutes, standing"); Assert.Less(t.petrol, s.tank * 0.8f, id + " has petrol left"); Debug.Log($"{id}: battery {Fuels.Minutes(s, null, Fuel.Power):F1} min, tank {Fuels.Minutes(s, null, Fuel.Petrol):F1} min, fills in {time:F0} s");
            float petrol = t.petrol; Fuels.Generate(s, t, 10f); Assert.AreEqual(petrol, t.petrol, "switched off it burns nothing");
        }
        var n = Spec("nexia2"); var q = new FuelSheet { petrol = 5f, generator = true }; Fuels.Generate(n, q, 10f); Assert.AreEqual(5f, q.petrol, "a car without a battery has none"); Assert.IsFalse(q.generator);
        Assert.IsFalse(JsonUtility.ToJson(new FuelSheet { generator = true }).Contains("generator"), "a parked car's generator is off after a restart");
    }

    [Test]
    public void GasIsUsedFirstAndTheDriverCanSwitch()
    {
        var s = Spec("nexia2"); var t = new FuelSheet { kit = (int)Fuel.Methane };
        Assert.AreEqual(Fuel.Methane, Fuels.Now(s, t)); Assert.Greater(Fuels.Full(s, t, Fuel.Methane), 10f); Assert.AreEqual(0f, Fuels.Full(s, t, Fuel.Propane), "only one kind of bottle");
        t.onPetrol = true; Assert.AreEqual(Fuel.Petrol, Fuels.Now(s, t));
        t.petrol = 50f; Assert.AreEqual(Fuel.Methane, Fuels.Now(s, t), "goes on with what is left");
        t.onPetrol = false; t.petrol = 0f; t.gas = 99f; Assert.AreEqual(Fuel.Petrol, Fuels.Now(s, t)); Assert.AreEqual(0f, Fuels.Left(s, t, Fuel.Methane), "a sheet that says too much is empty, not less");
        t.petrol = 50f; Assert.AreEqual(Fuel.None, Fuels.Now(s, t));
        Assert.Less(Fuels.Minutes(s, new FuelSheet { kit = (int)Fuel.Methane }, Fuel.Methane), Fuels.Minutes(s, new FuelSheet { kit = (int)Fuel.Propane }, Fuel.Propane), "methane has the shortest way");
        Assert.Less(Fuels.Minutes(s, new FuelSheet { kit = (int)Fuel.Propane }, Fuel.Propane), Fuels.Minutes(s, t, Fuel.Petrol));
    }

    [Test]
    public void GasIsCheaperThanPetrol()
    {
        foreach (string id in new[] { "nexia1", "nexia2", "cobalt", "damas" })
        {
            var s = Spec(id);
            double Minute(Fuel f) { var t = new FuelSheet { kit = f is Fuel.Propane or Fuel.Methane ? (int)f : 0 }; return Fuels.Price(s, f) * (double)Fuels.Full(s, t, f) / Fuels.Minutes(s, t, f); }
            Assert.Less(Minute(Fuel.Propane), Minute(Fuel.Petrol) * 0.8, id); Assert.Less(Minute(Fuel.Methane), Minute(Fuel.Propane) * 0.8, id);
        }
        Assert.AreEqual(1f, Fuels.Strength(Fuel.Petrol)); Assert.Less(Fuels.Strength(Fuel.Methane), Fuels.Strength(Fuel.Propane)); Assert.Greater(Fuels.Strength(Fuel.Methane), 0.85f);
    }

    [Test]
    public void ThePumpCountsWithRealPrices()
    {
        var s = Spec("nexia2"); var t = new FuelSheet { petrol = 40f };
        Assert.That(Fuels.Price(s, Fuel.Petrol), Is.InRange(12000, 14500), "AI-92 in December 2026"); Assert.That(Fuels.Price(Spec("tracker"), Fuel.Petrol), Is.InRange(18500, 21500), "AI-95");
        Assert.That(Fuels.Price(Spec("bus"), Fuel.Petrol), Is.InRange(15000, 18500), "diesel"); Assert.AreEqual("AI-92", Fuels.Name(s, Fuel.Petrol)); Assert.AreEqual("Dizel", Fuels.Name(Spec("bus"), Fuel.Petrol));
        Assert.AreEqual(40f, Fuels.Room(s, t, Fuel.Petrol)); Assert.AreEqual(20 * Fuels.Price(s, Fuel.Petrol), Fuels.Cost(s, Fuel.Petrol, 20f)); Assert.AreEqual(0, Fuels.Cost(s, Fuel.Petrol, 0f));
        Assert.AreEqual(0, Fuels.Cost(s, Fuel.Petrol, 7.77f) % 100, "no small coins"); Assert.Greater(Fuels.Cost(s, Fuel.Petrol, 0.01f), 0);
        Assert.AreEqual(20f, Fuels.Fill(s, t, Fuel.Petrol, 20f)); Assert.AreEqual(30f, Fuels.Left(s, t, Fuel.Petrol)); Assert.AreEqual(20f, Fuels.Fill(s, t, Fuel.Petrol, 500f), "it does not run over"); Assert.AreEqual(1f, Fuels.Level(s, t));
        Assert.AreEqual(0f, Fuels.Fill(s, t, Fuel.Methane, 5f), "no bottle, no gas");
        Assert.AreEqual(10f, Fuels.For(s, Fuel.Petrol, 10 * Fuels.Price(s, Fuel.Petrol) + 50), 0.05f, "what this much money buys"); Assert.AreEqual(0f, Fuels.For(s, Fuel.Petrol, 0));
    }

    [Test]
    public void MostCarsOfTheCityRunOnGas()
    {
        UnityEngine.Random.InitState(5);
        foreach (string id in CarSpecLibrary.Ids)
        {
            var s = Spec(id); int gas = 0, methane = 0; const int N = 400;
            for (int i = 0; i < N; i++)
            {
                var t = Fuels.Street(s, () => UnityEngine.Random.value);
                if (t.kit != 0) gas++; if (t.kit == (int)Fuel.Methane) methane++;
                Assert.AreNotEqual(Fuel.None, Fuels.Now(s, t), id + " can be driven away"); Assert.That(Fuels.Level(s, t), Is.InRange(0.15f, 1f), id); Assert.Greater(Fuels.Rest(s, t), 2f, id + " goes some minutes");
            }
            if (s.gasShare <= 0f) Assert.AreEqual(0, gas, id); else { Assert.Greater(gas, N * 0.5f, id + " mostly has gas"); Assert.Greater(methane, 0, id); Assert.Less(methane, gas, id); }
        }
        foreach (string old in new[] { "nexia1", "nexia2", "damas", "tico" }) Assert.GreaterOrEqual(Spec(old).gasShare, 0.8f, old);
    }

    [Test]
    public void ASaveWithoutFuelIsAFullCar()
    {
        var o = JsonUtility.FromJson<OwnCar>("{\"key\":3,\"car\":\"nexia2\",\"plate\":\"01 A 777 AA\"}");
        Assert.AreEqual("nexia2", o.car); var s = Spec("nexia2"); Assert.AreEqual(1f, Fuels.Level(s, o.fuel)); Assert.AreEqual(Fuel.Petrol, Fuels.Now(s, o.fuel));
        o.fuel.petrol = 12.5f; o.fuel.kit = (int)Fuel.Propane; o.fuel.gas = 3f; o.fuel.onPetrol = true;
        var again = JsonUtility.FromJson<OwnCar>(JsonUtility.ToJson(o)); Assert.AreEqual(12.5f, again.fuel.petrol); Assert.AreEqual((int)Fuel.Propane, again.fuel.kit); Assert.AreEqual(3f, again.fuel.gas); Assert.IsTrue(again.fuel.onPetrol);
    }

    [Test]
    public void GasExplodesBigger()
    {
        var s = Spec("nexia2"); float petrol = Fuels.Blast(s, new FuelSheet()), propane = Fuels.Blast(s, new FuelSheet { kit = (int)Fuel.Propane }), methane = Fuels.Blast(s, new FuelSheet { kit = (int)Fuel.Methane });
        Assert.AreEqual(1f, petrol, 0.01f); Assert.Greater(propane, 1.2f); Assert.Greater(methane, propane + 0.1f); Assert.Less(methane, 2f);
        Assert.Less(Fuels.Blast(s, new FuelSheet { petrol = 50f }), petrol, "an empty tank burns less"); Assert.Less(Fuels.Blast(Spec("tesla"), new FuelSheet()), petrol);
        Assert.Less(Fuels.Blast(s, new FuelSheet { kit = (int)Fuel.Methane, gas = 99f }), propane, "an empty bottle does not burst");
        Assert.AreEqual(1f, Fuels.Blast(s, null), 0.01f);
    }

    /// Two drivers: one in the town, one who never lifts his foot. Real driving code, real pedals.
    [Test]
    public void ACalmDriverGetsTwentyMinutesAtMostAndAWildOneLess([ValueSource(typeof(CarSpecLibrary), "Ids")] string id)
    {
        float Drive(bool wild)
        {
            using var b = new DriveBench(id); b.Place(Vector3.zero); b.Run(0.5f);
            var t = new FuelSheet(); var f = Fuels.Now(b.spec, t); float full = Fuels.Full(b.spec, t, f), minutes = Fuels.Minutes(b.spec, t, f);
            float want = 0f, hold = 0f; bool go = true; const float Time = 90f;
            for (int i = 0; i * DriveBench.Dt < Time; i++)
            {
                float cruise = wild ? Mathf.Min(150f, CarSpecLibrary.RealOf(id).top * 0.95f) : 65f;
                if (go) { if (b.Kmh > cruise - 2f) hold += DriveBench.Dt; if (hold > (wild ? 6f : 14f) || wild && b.time - want > 34f) { go = false; hold = 0f; } }
                else { if (b.Kmh < (wild ? 45f : 1f)) hold += DriveBench.Dt; if (hold > (wild ? 0f : 4f)) { go = true; hold = 0f; want = b.time; } }
                b.hands.gas = go ? Mathf.Clamp01((cruise - b.Kmh) * 0.25f) * (wild ? 1f : 0.8f) : 0f; b.hands.brake = go || b.Kmh < 1f && !wild ? 0f : wild ? 0.9f : 0.35f; b.hands.handbrake = !go && !wild && b.Kmh < 1f;
                b.Step(); Fuels.Burn(b.spec, t, b.car.ForwardSpeed, b.car.Load, DriveBench.Dt);
            }
            return minutes * (Time / 60f) / (minutes * (full - Fuels.Left(b.spec, t, f)) / full);
        }
        // minutes on everything it was built with
        float all = 0f; var s = Spec(id); foreach (var f in new[] { Fuel.Petrol, Fuel.Power }) all += Fuels.Minutes(s, null, f);
        var now = Fuels.Now(s, new FuelSheet()); float k = all / Fuels.Minutes(s, null, now), calm = Drive(false) * k, wild = Drive(true) * k;
        Debug.Log($"{id}: {calm:F1} min in town, {wild:F1} min flat out");
        Assert.That(calm, Is.InRange(12f, 20.2f), "in town, and enough for the way to Chorvoq"); Assert.That(wild, Is.InRange(7.5f, 14f), "flat out"); Assert.That(calm / wild, Is.InRange(1.15f, 2f), "a calm foot pays");
    }
}
