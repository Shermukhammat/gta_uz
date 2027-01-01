using NUnit.Framework;
using UnityEngine;

/// The parking brake: old cars have a lever that one pulls and lets off again, new ones a button that lets go by itself when he drives off.
public class ParkingBrakeTests
{
    const float Dt = 0.02f;
    static void Hold(ParkingBrake b, bool electric, bool pressed, float seconds, float gas = 0f, float speed = 0f) { for (float t = 0f; t < seconds; t += Dt) b.Step(electric, pressed, gas, speed, Dt); }

    [Test]
    public void OnePressPutsItOnAndTheNextLetsItOff([Values(false, true)] bool electric)
    {
        var b = new ParkingBrake(); Assert.IsFalse(b.Pulls);
        b.Step(electric, true, 0f, 0f, Dt); Assert.IsTrue(b.Pulls);
        Hold(b, electric, true, 0.1f); Hold(b, electric, false, 20f); Assert.IsTrue(b.On, "it went off by itself");
        b.Step(electric, true, 0f, 0f, Dt); Assert.IsFalse(b.Pulls);
        Hold(b, electric, true, 1f); Hold(b, electric, false, 1f); Assert.IsFalse(b.Pulls, "a long second press puts it on again");
    }

    [Test]
    public void TheElectricOneOpensWhenHeDrivesOff()
    {
        var b = new ParkingBrake(); Hold(b, true, true, 0.1f); Hold(b, true, false, 1f); Assert.IsTrue(b.On);
        b.Step(true, false, 0.5f, 0f, Dt); Assert.IsFalse(b.Pulls);
    }

    [Test]
    public void TheLeverHoldsAgainstTheEngine()
    {
        var b = new ParkingBrake(); Hold(b, false, true, 0.1f); Hold(b, false, false, 1f);
        Hold(b, false, false, 1f, 0.8f, 0.3f); Assert.IsTrue(b.On); Assert.Greater(b.Fights, 0.9f, "he has to be told");
        b.Step(false, true, 0.8f, 0.3f, Dt); Assert.IsFalse(b.Pulls); Assert.AreEqual(0f, b.Fights);
    }

    /// The turn with the handbrake: it acts as long as he holds it, and is off the moment he lets go.
    [Test]
    public void WhileDrivingItIsTheHandbrake([Values(false, true)] bool electric)
    {
        var b = new ParkingBrake(); Hold(b, electric, true, 0.8f, 0f, 12f); Assert.IsTrue(b.Pulls);
        b.Step(electric, false, 0f, 9f, Dt); Assert.IsFalse(b.Pulls);
        Hold(b, electric, true, 2f, 0f, 9f); b.Step(electric, false, 0f, 0.4f, Dt); Assert.IsTrue(b.On, "he braked to a stop with it: parked");
        b.Off(); Hold(b, electric, true, 1f, 1f, 0.5f); b.Step(electric, false, 1f, 0.5f, Dt); Assert.IsFalse(b.On, "spinning wheels at a standstill: he wants to go");
    }

    static void Press(float gas, bool hand) { GameInput.Touch.Release(); GameInput.Touch.throttle = gas; GameInput.Touch.handbrake = hand; GameInput.Poll(); }

    /// The whole car: with the lever up it does not get away, a press lets it go. A car with the button drives off at once.
    [TestCase("nexia1", false)] [TestCase("cobalt", false)] [TestCase("tesla", true)] [TestCase("malibu2", true)]
    public void TheCarStandsAndGoes(string id, bool button)
    {
        try
        {
            using (var b = new DriveBench(id))
            {
                Assert.AreEqual(button, b.spec.electricBrake); var hands = new PlayerDriver(); b.car.Driver = hands; Game.Drive(b.car);
                b.Place(Vector3.zero); Press(0f, false); b.Run(0.5f); Press(0f, true); b.Run(0.2f); Press(0f, false); b.Run(0.5f); Assert.IsTrue(b.car.HandbrakeOn);
                Press(1f, false); b.Run(2f);
                if (button) { Assert.IsFalse(b.car.HandbrakeOn); Assert.Greater(b.car.SpeedKmh, 12f); return; }
                Assert.IsTrue(b.car.HandbrakeOn); Assert.Less(b.car.SpeedKmh, 9f, "it drives off with the lever up");            // it drags its locked rear wheels along, as a real one does
                Press(0f, true); b.Run(0.2f); Press(1f, false); b.Run(2f); Assert.IsFalse(b.car.HandbrakeOn); Assert.Greater(b.car.SpeedKmh, 12f);
            }
        }
        finally { GameInput.Touch.Release(); GameInput.Poll(); Game.ShowMenu(null); }
    }
}
