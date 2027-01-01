using NUnit.Framework;
using UnityEngine;

/// What the lamps of a car show that drives with its own wheels: his turn signals, lamps that somebody else has switched on, and what stays on
/// when he leaves it.
public class CarLampTests
{
    static Lamps Seen(DriveBench b) { b.car.Show(1f); return b.car.Rig.LampState; }

    [Test]
    public void TheSignalShowsOnTheCar()
    {
        using (var b = new DriveBench("cobalt"))
        {
            b.Place(Vector3.zero); b.Run(0.3f); Assert.AreEqual(Lamps.None, Seen(b) & (Lamps.Left | Lamps.Right | Lamps.SignalL | Lamps.SignalR));
            b.car.Signal.Left(); Assert.AreEqual(Lamps.Left | Lamps.SignalL, Seen(b) & (Lamps.Left | Lamps.Right | Lamps.SignalL | Lamps.SignalR), "left alone");
            b.car.Signal.Step(0.45f, 0f, 0f); Assert.AreEqual(Lamps.SignalL, Seen(b) & (Lamps.Left | Lamps.SignalL), "the dark half");
            b.car.Signal.Warn(true); b.car.Driver = null; Assert.AreNotEqual(Lamps.None, Seen(b) & Lamps.SignalR, "he got out with the hazard lights on");
        }
    }

    /// Rivals in the night races, police cars and broken-down cars drove dark: their lamps were set on the car itself, which wrote its own over them.
    [Test]
    public void LampsThatTheGameSwitchesOnStayOn()
    {
        using (var b = new DriveBench("cobalt"))
        {
            b.Place(Vector3.zero); b.Run(0.3f); CarController.Light(b.car, Lamps.Head | Lamps.Tail);
            for (int i = 0; i < 5; i++) { b.Step(); Assert.AreEqual(Lamps.Head | Lamps.Tail, Seen(b) & (Lamps.Head | Lamps.Tail), $"picture {i}"); }
            CarController.Light(b.car, Lamps.None); Assert.AreEqual(Lamps.None, Seen(b) & Lamps.Head);
        }
    }

    /// An engine that runs has its daytime lights on, a parked car shows nothing.
    [Test]
    public void DaytimeLightsBurnWithTheEngine()
    {
        using (var b = new DriveBench("onix"))
        {
            b.Place(Vector3.zero); b.Run(0.3f); Assert.AreNotEqual(Lamps.None, Seen(b) & Lamps.Day);
            b.car.Driver = null; b.Run(0.3f); Assert.AreEqual(Lamps.None, Seen(b));
        }
    }
}
