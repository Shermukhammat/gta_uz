using NUnit.Framework;
using UnityEngine;

/// The engine starts by itself when somebody gets in. A button switches it off and on again, and nobody gets stuck with a dead engine.
public class EngineKeyTests
{
    static PlayerDriver Player(DriveBench b) { Game.Drive(b.car); Hands(0f, 0f, 0f); return new PlayerDriver(); }

    static void Hands(float steer, float gas, float brake)
    {
        GameInput.Touch.steer = steer; GameInput.Touch.steerAnalog = false; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Touch.handbrake = false;
        GameInput.Poll();
    }

    [TearDown] public void Release() { GameInput.Touch.Release(); GameInput.Poll(); }

    [Test]
    public void StartsWithTheDriverAndStopsWithoutHim()
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.car.Driver = null; b.Place(Vector3.zero); b.Run(1f);
            Assert.IsFalse(b.car.Ignition); Assert.IsFalse(b.car.EngineOn);
            b.car.Ignition = true;
            Assert.IsFalse(b.car.Ignition, "nobody inside who could turn the key");
            b.car.Driver = Player(b); b.Run(1.2f);
            Assert.IsTrue(b.car.Ignition); Assert.IsTrue(b.car.EngineOn); Assert.Greater(b.car.Rpm, b.spec.idleRpm * 0.8f);
            b.car.Driver = null; b.Run(1.5f);
            Assert.IsFalse(b.car.Ignition); Assert.Less(b.car.Rpm, 60f);
        }
    }

    [Test]
    public void LeftRunningItIdlesInItsPlaceUntilSomebodyTurnsTheKey([Values("nexia2", "malibu2", "zeekr")] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(1.5f); LeftCar.Forget();
            b.car.LeaveRunning(); b.car.Driver = null; LeftCar.Leave(b.car); Game.Walk(b.car.transform);
            var at = b.car.transform.position; b.Run(6f);
            Assert.IsTrue(b.car.Ignition); Assert.IsTrue(b.car.EngineOn); Assert.Less((b.car.transform.position - at).magnitude, 0.05f, "it does not creep away");
            if (b.spec.idleRpm > 0f) Assert.AreEqual(b.spec.idleRpm, b.car.Rpm, b.spec.idleRpm * 0.2f);
            LeftCar.Tick(at, null); Assert.AreSame(b.car, LeftCar.Now);
            b.car.Driver = Player(b); b.Run(0.02f); Assert.IsTrue(b.car.EngineOn, "it runs already, nothing to start"); Assert.GreaterOrEqual(b.car.Rpm, b.spec.idleRpm * 0.7f);
            b.car.Ignition = false; b.car.LeaveRunning(); b.car.Driver = null; b.Run(1f); Assert.IsFalse(b.car.EngineOn, "switched off before he got out");
            LeftCar.Tick(at, null); Assert.IsNull(LeftCar.Now);
        }
    }

    [Test]
    public void TheLeftCarIsSwitchedOffWhenHeGoesAway()
    {
        using (var b = new DriveBench("nexia2"))
        {
            void Out() { b.car.Driver = Player(b); b.Run(1f); b.car.LeaveRunning(); b.car.Driver = null; LeftCar.Leave(b.car); Game.Walk(b.car.transform); }
            b.Place(Vector3.zero); LeftCar.Forget(); var at = b.car.transform.position;
            Out(); LeftCar.Tick(at + Vector3.right * 60f, null); Assert.IsTrue(b.car.Ignition); LeftCar.Tick(at + Vector3.right * 100f, null); Assert.IsFalse(b.car.Ignition); Assert.IsNull(LeftCar.Now);
            Out(); LeftCar.Tick(at, b.car); Assert.IsTrue(b.car.Ignition, "he climbs into it again"); LeftCar.SwitchOff(); Assert.IsFalse(b.car.Ignition);
            Out(); b.car.Driver = null; Assert.IsFalse(b.car.Ignition, "the garage or the traffic puts it away: off");
            Out(); b.car.Driver = Player(b); LeftCar.SwitchOff(); Assert.IsTrue(b.car.Ignition, "somebody else sits in it by now");
        }
    }

    [Test]
    public void SwitchedOffItStaysOffUntilTheGasIsHeld([Values("nexia2", "malibu2")] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(1.2f);
            b.car.Ignition = false; b.Run(1.5f);
            Assert.IsFalse(b.car.EngineOn); Assert.Less(b.car.Rpm, 60f); Assert.Less(b.Kmh, 0.5f, "stands still");
            Hands(0f, 1f, 0f); b.Run(0.2f); Hands(0f, 0f, 0f); b.Run(1f);
            Assert.IsFalse(b.car.EngineOn, "a short touch of the gas does not start it");
            Hands(0f, 1f, 0f); b.Run(4f);
            Assert.IsTrue(b.car.EngineOn); Assert.Greater(b.Kmh, 12f, "held gas starts the engine and drives off");
            b.car.Ignition = false; b.car.Ignition = true; b.Run(1f);
            Assert.IsTrue(b.car.EngineOn, "off and on again while driving");
        }
    }

    [Test]
    public void RollsOutSoftlyWithADeadEngine([Values("spark", "nexia2", "equinox")] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.SetSpeed(70f); b.Run(0.5f);
            float before = b.Kmh; b.car.Ignition = false; b.Run(2f);
            Assert.IsFalse(b.car.EngineOn); Assert.Less(b.Kmh, before - 1f); Assert.Greater(b.Kmh, before - 22f, "rolls on, no hard stop");
            float yaw = b.car.transform.eulerAngles.y; Hands(1f, 0f, 0f); b.Run(1.2f);
            Assert.Greater(Mathf.DeltaAngle(yaw, b.car.transform.eulerAngles.y), 12f, "still steers");
            Hands(0f, 0f, 1f); b.Run(4f); Hands(0f, 0f, 0f); b.Run(0.5f);
            Assert.Less(b.Kmh, 1f, "still brakes");
            Assert.IsFalse(b.car.EngineOn, "braking does not start it");
        }
    }

    [Test]
    public void TheKeyKeepsItsPlaceWhenTrafficCodeMovesTheCar()
    {
        using (var b = new DriveBench("cobalt"))
        {
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(1f); b.car.Ignition = false; b.Run(0.5f);
            b.car.Simulated = false; Assert.IsFalse(b.car.EngineOn);
            b.car.Simulated = true; b.Run(0.3f); Assert.IsFalse(b.car.EngineOn); Assert.IsFalse(b.car.Ignition);
        }
    }
}
