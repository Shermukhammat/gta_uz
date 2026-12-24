using NUnit.Framework;
using UnityEngine;

/// The flight model alone: take off, turn, loop, stall, land, crash.
public class JetFlightTests
{
    const float Dt = 1f / 60f;

    static JetFlight New() { var f = new JetFlight(new JetNumbers()); f.Place(Vector3.zero, 0f); return f; }

    static JetFlight Flying(float height = 400f, float speed = 120f)
    {
        var f = New(); f.position = new Vector3(0f, height, 0f); f.velocity = Vector3.forward * speed; f.grounded = false; f.gearDown = false; return f;
    }

    static bool Run(JetFlight f, float seconds, JetInput i, float ground = 0f)
    {
        for (float t = 0f; t < seconds; t += Dt) if (!f.Step(Dt, i, ground)) return false;
        return true;
    }

    [Test] public void TakesOffWithinTheRunway()
    {
        var f = New();
        float t = 0f; while (f.grounded && t < 30f) { Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 1f, pitch = 0.6f }, 0f)); t += Dt; }
        Assert.IsFalse(f.grounded, "never left the ground"); Assert.Less(f.position.z, 450f); Assert.Greater(t, 3f);
        Run(f, 6f, new JetInput { throttle = 1f, pitch = 0.4f }); Assert.Greater(f.position.y, 60f);
    }

    [Test] public void StaysOnTheGroundWhenSlowOrNotPulled()
    {
        var f = New(); Run(f, 5f, new JetInput { throttle = 0.3f, pitch = 1f }); Assert.IsTrue(f.grounded);
        f = New(); Run(f, 7f, new JetInput { throttle = 1f }); Assert.IsTrue(f.grounded);
    }

    [Test] public void StandsStillWithoutGas()
    {
        var f = New(); Run(f, 3f, new JetInput()); Assert.Less(f.position.magnitude, 2.1f); Assert.AreEqual(0f, f.Speed, 0.01f);
    }

    [Test] public void FliesLevelWhenTheStickIsFree()
    {
        var f = Flying(); f.bank = 60f; f.pitch = -20f; Run(f, 4f, new JetInput { throttle = 0.9f });
        Assert.AreEqual(0f, f.bank, 2f); Assert.AreEqual(0f, f.pitch, 2f);
        float y = f.position.y; Run(f, 10f, new JetInput { throttle = 0.9f }); Assert.AreEqual(y, f.position.y, 6f);
    }

    [Test] public void TurnsTheWayItLeans()
    {
        var f = Flying(); Run(f, 4f, new JetInput { throttle = 1f, roll = 1f });
        Assert.Greater(f.heading, 60f); Assert.Less(f.heading, 130f); Assert.Greater(f.position.x, 50f); Assert.AreEqual(400f, f.position.y, 25f);
    }

    [Test] public void AfterburnerIsFaster()
    {
        var f = Flying(); Run(f, 30f, new JetInput { throttle = 1f }); Assert.AreEqual(125f, f.Speed, 5f);
        Run(f, 30f, new JetInput { burner = true }); Assert.AreEqual(205f, f.Speed, 8f);
    }

    [Test] public void SinksWhenTooSlowAndComesBack()
    {
        var f = Flying(600f, 70f); Run(f, 14f, new JetInput { pitch = 1f }); Assert.Less(f.Speed, 75f);
        Run(f, 8f, new JetInput { throttle = 1f }); Assert.IsFalse(f.Stalling); Assert.Greater(f.position.y, 100f);
    }

    [Test] public void LoopsAndRollsInStuntMode()
    {
        var f = Flying(800f, 150f); bool upside = false;
        for (float t = 0f; t < 7.5f; t += Dt) { Assert.IsTrue(f.Step(Dt, new JetInput { stunt = true, pitch = 1f, burner = true }, 0f)); upside |= (f.Rotation * Vector3.up).y < -0.9f; }
        Assert.IsTrue(upside, "no loop");
        f = Flying(); upside = false;
        for (float t = 0f; t < 3f; t += Dt) { f.Step(Dt, new JetInput { stunt = true, roll = 1f, throttle = 1f }, 0f); upside |= (f.Rotation * Vector3.up).y < -0.9f; }
        Assert.IsTrue(upside, "no roll");
        Run(f, 5f, new JetInput { throttle = 1f }); Assert.AreEqual(0f, f.bank, 3f);
    }

    [Test] public void LandsSoftlyAndStops()
    {
        var f = Flying(60f, 80f); f.gearDown = true;
        for (float t = 0f; t < 60f && !f.grounded; t += Dt) Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 0.4f, pitch = -0.08f }, 0f), $"broke at {f.velocity}");
        Assert.IsTrue(f.grounded);
        float z = f.position.z; Run(f, 12f, new JetInput { brake = true }); Assert.Less(f.Speed, 0.1f); Assert.Less(f.position.z - z, 400f);
    }

    [Test] public void BreaksWhenItDivesIntoTheGroundOrHasNoWheels()
    {
        Assert.IsFalse(Run(Flying(200f), 10f, new JetInput { throttle = 1f, pitch = -1f }));
        var f = Flying(5f, 75f); Assert.IsFalse(Run(f, 20f, new JetInput { throttle = 0.3f, pitch = -0.1f }));
    }

    [Test] public void ComesBackFromTheEdgeOfTheWorld()
    {
        var f = Flying(); f.forcedHeading = 180f; Run(f, 9f, new JetInput { throttle = 1f }); Assert.AreEqual(180f, f.heading, 8f);
    }

    [Test] public void StopsClimbingAtTheCeiling()
    {
        var f = Flying(1200f, 200f); Run(f, 60f, new JetInput { burner = true, pitch = 1f }); Assert.Less(f.position.y, 1530f);
    }

    [Test] public void FollowsBumpyGround()
    {
        var f = New(); for (float t = 0f; t < 12f; t += Dt) Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 0.25f }, 0.4f * Mathf.Sin(f.position.z * 0.05f)));
        Assert.IsTrue(f.grounded);
    }
}
