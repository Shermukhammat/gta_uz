using NUnit.Framework;
using UnityEngine;

/// The fuel in a car that drives: who uses it, and what happens when nothing is left.
public class CarFuelTests
{
    [TearDown] public void Off() { GameInput.Touch.Release(); GameInput.Poll(); Game.ShowMenu(null); }

    static PlayerDriver Player(DriveBench b) { Game.Drive(b.car); Pedals(0f, 0f); var p = new PlayerDriver(); b.car.Driver = p; return p; }
    static void Pedals(float gas, float brake) { GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Poll(); }

    static CarFuel Full(DriveBench b) { var f = CarFuel.Of(b.car); f.sheet = new FuelSheet(); f.Look(); return f; }
    static void Run(DriveBench b, CarFuel f, float seconds, System.Action each = null) => b.Run(seconds, () => { f.Step(DriveBench.Dt); each?.Invoke(); });

    [Test]
    public void AnEmptyCarRollsOutAndStartsAgainWhenSomethingIsInIt([Values("nexia2", "tesla", "bus", "l07h")] string id)
    {
        using var b = new DriveBench(id); b.Place(Vector3.zero); Player(b); var f = Full(b);
        Run(b, f, 0.5f); b.SetSpeed(60f); Run(b, f, 1f, () => Pedals(0.6f, 0f)); Assert.IsTrue(b.car.EngineOn, "runs"); Assert.IsFalse(b.car.Dry); Assert.Greater(b.Kmh, 55f);

        f.sheet.petrol = b.spec.tank; f.sheet.power = b.spec.battery; Run(b, f, 0.1f);
        Assert.AreEqual(Fuel.None, f.Now); Assert.IsTrue(b.car.Dry); Assert.IsFalse(b.car.EngineOn, "the engine died"); Assert.IsTrue(b.car.Ignition, "the key is still on");
        float speed = b.Kmh; Run(b, f, 4f, () => Pedals(1f, 0f)); Assert.Less(b.Kmh, speed - 2f, "rolls out with the pedal down"); Assert.Greater(b.Kmh, 5f, "but does not stop at once");
        Run(b, f, 6f, () => Pedals(0f, 1f)); Assert.Less(b.Kmh, 1f, "the brakes work without the engine");
        Run(b, f, 3f, () => Pedals(1f, 0f)); Assert.Less(b.Kmh, 1f, "does not start"); Assert.IsFalse(b.car.EngineOn);
        b.car.Ignition = false; b.car.Ignition = true; Run(b, f, 2f, () => Pedals(1f, 0f)); Assert.IsFalse(b.car.EngineOn, "not with the key either"); Assert.Less(b.Kmh, 1f);

        Fuels.Fill(b.spec, f.sheet, b.spec.battery > 0f ? Fuel.Power : Fuel.Petrol, 5f); Pedals(0f, 0f); Run(b, f, 1.5f);
        Assert.IsFalse(b.car.Dry); Assert.IsTrue(b.car.EngineOn, "runs again by itself"); Run(b, f, 4f, () => Pedals(1f, 0f)); Assert.Greater(b.Kmh, 12f, "and pulls");
    }

    [Test]
    public void OnlyThePlayerUsesFuel()
    {
        using var b = new DriveBench("cobalt"); b.Place(Vector3.zero); var f = Full(b);
        b.hands.gas = 1f; Run(b, f, 5f); Assert.AreEqual(0f, f.sheet.petrol, "a driver of the city never has to stop for it"); Assert.AreEqual(1f, f.Level);
        b.hands.gas = 0f; Player(b); Run(b, f, 5f, () => Pedals(1f, 0f)); Assert.Greater(f.sheet.petrol, 0.01f); Assert.Less(f.Level, 1f);
        b.car.Ignition = false; Pedals(0f, 0f); Run(b, f, 0.1f); float now = f.sheet.petrol; Run(b, f, 3f); Assert.AreEqual(now, f.sheet.petrol, "the engine is off");
        b.car.Driver = null; Run(b, f, 3f); Assert.AreEqual(now, f.sheet.petrol, "nobody inside");
    }

    [Test]
    public void AStreetCarIsNeverDryAndTwoAskersGetTheSame()
    {
        Random.InitState(3);
        using var b = new DriveBench("damas"); var f = CarFuel.Of(b.car); Assert.AreSame(f, CarFuel.Of(b.car)); Assert.AreNotEqual(Fuel.None, f.Now); Assert.That(f.Level, Is.InRange(0.2f, 0.96f)); Assert.Greater(f.Rest, 2f); Assert.IsFalse(b.car.Dry);
    }

    [Test]
    public void ComingBackToThePhysicsDoesNotStartAnEmptyCar()
    {
        using var b = new DriveBench("nexia2"); b.Place(Vector3.zero); var f = Full(b); f.sheet.petrol = 50f; f.Step(0.02f); Assert.IsTrue(b.car.Dry);
        b.car.Simulated = false; b.car.Simulated = true; Run(b, f, 0.2f); Assert.IsFalse(b.car.EngineOn, "coming back to the physics does not start it");
    }

    static float Sprint(string id, FuelSheet s)
    {
        using var b = new DriveBench(id); b.Place(Vector3.zero); var f = CarFuel.Of(b.car); f.sheet = s; f.Look(); b.Run(0.5f); b.hands.gas = 1f; b.time = 0f;
        while (b.Kmh < 80f && b.time < 60f) b.Step();
        return b.time;
    }

    [Test]
    public void MethanePullsALittleLess()
    {
        float petrol = Sprint("nexia2", new FuelSheet()), propane = Sprint("nexia2", new FuelSheet { kit = (int)Fuel.Propane }), methane = Sprint("nexia2", new FuelSheet { kit = (int)Fuel.Methane });
        Debug.Log($"0-80: petrol {petrol:F1} s, propane {propane:F1} s, methane {methane:F1} s");
        Assert.Greater(propane, petrol); Assert.Greater(methane, propane); Assert.That(methane / petrol, Is.InRange(1.05f, 1.2f));
        Assert.AreEqual(petrol, Sprint("nexia2", new FuelSheet { kit = (int)Fuel.Methane, onPetrol = true }), 0.05f, "switched to petrol");
    }
}
