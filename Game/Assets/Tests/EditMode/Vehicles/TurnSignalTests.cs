using NUnit.Framework;
using UnityEngine;

/// The povorot of the player's car: he switches it on, it blinks at once, and after the turn it goes off by itself.
public class TurnSignalTests
{
    const float Dt = 0.02f;

    static void Drive(TurnSignal s, float seconds, float turn, float speed) { for (int i = 0, n = Mathf.RoundToInt(seconds / Dt); i < n; i++) s.Step(Dt, turn, speed); }

    [Test]
    public void ItShinesTheMomentHePressesAndThenBlinks()
    {
        var s = new TurnSignal(); Assert.AreEqual(Lamps.None, s.Lamps);
        Drive(s, 0.37f, 0f, 0f); s.Left();
        Assert.AreEqual(Lamps.Left | Lamps.SignalL, s.Lamps, "no light at once");
        int changes = 0; bool was = true; float lit = 0f;
        for (int i = 0; i < 500; i++) { s.Step(Dt, 0f, 0f); if (s.Bright != was) { was = s.Bright; changes++; } if (s.Bright) lit += Dt; Assert.AreEqual(Lamps.SignalL, s.Lamps & (Lamps.SignalL | Lamps.SignalR)); }
        Assert.That(changes / 2f / 10f, Is.InRange(1f, 2f), "a real one blinks 60 to 120 times a minute"); Assert.That(lit / 10f, Is.InRange(0.4f, 0.7f));
    }

    [Test]
    public void ItGoesOffAfterTheTurn([Values(-1, 1)] int side)
    {
        var s = new TurnSignal(); if (side < 0) s.Left(); else s.Right();
        Drive(s, 3f, 0f, 9f); Assert.AreEqual(side, s.Lever, "before the junction");
        Drive(s, 20f, 0f, 0f); Assert.AreEqual(side, s.Lever, "waiting at the red light");
        Drive(s, 2.4f, 36f * side, 7f); Assert.AreEqual(side, s.Lever, "in the middle of the turn");
        Drive(s, 0.6f, 0f, 8f); Assert.AreEqual(0, s.Lever, "the lever did not spring back"); Assert.AreEqual(Lamps.None, s.Lamps);
    }

    [Test]
    public void TurningTheOtherWayFirstDoesNotCount()
    {
        var s = new TurnSignal(); s.Right();
        Drive(s, 0.8f, -14f, 7f); Drive(s, 0.3f, 0f, 7f); Assert.AreEqual(1, s.Lever, "he only swung out");
        Drive(s, 2.6f, 40f, 7f); Drive(s, 0.6f, 0f, 7f); Assert.AreEqual(0, s.Lever);
    }

    [Test]
    public void ItGoesOffAfterAChangeOfLanes()
    {
        var s = new TurnSignal(); s.Left();
        Drive(s, 1f, 0f, 15f); Drive(s, 0.7f, -9f, 15f); Assert.AreEqual(-1, s.Lever); Drive(s, 0.7f, 9f, 15f); Drive(s, 1.2f, 0f, 15f);
        Assert.AreEqual(0, s.Lever);
    }

    [Test]
    public void AForgottenOneGoesOff()
    {
        var s = new TurnSignal(); s.Right();
        Drive(s, 8f, 0f, 14f); Assert.AreEqual(1, s.Lever, "112 m before the junction"); Drive(s, 10f, 0f, 14f); Assert.AreEqual(0, s.Lever);
    }

    [Test]
    public void PressedAgainItGoesOffAndTheOtherSideTakesOver()
    {
        var s = new TurnSignal(); s.Left(); s.Left(); Assert.IsFalse(s.On);
        s.Left(); s.Right(); Assert.AreEqual(1, s.Lever); Assert.AreEqual(Lamps.Right | Lamps.SignalR, s.Lamps);
    }

    [Test]
    public void TheHazardLightsStayUntilHePressesAgain()
    {
        var s = new TurnSignal(); s.Warn(true);
        Assert.AreEqual(Lamps.Left | Lamps.Right | Lamps.SignalL | Lamps.SignalR, s.Lamps);
        Drive(s, 3f, 30f, 8f); Drive(s, 60f, 0f, 14f); Assert.IsTrue(s.Hazard, "they went off by themselves");
        s.Warn(false); Assert.AreEqual(Lamps.None, s.Lamps);
    }
}
