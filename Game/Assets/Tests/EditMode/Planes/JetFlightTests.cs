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

    /// Only the stunt mode lets him do it: in normal flight the jet pulls out by itself.
    [Test] public void BreaksWhenItDivesIntoTheGround() => Assert.IsFalse(Run(Flying(200f), 10f, new JetInput { throttle = 1f, pitch = -1f, stunt = true }));

    [Test] public void WithoutWheelsItSlidesOnItsBellyUntilItStops()
    {
        var f = Flying(5f, 75f); Assert.IsTrue(Run(f, 3f, new JetInput { throttle = 0.3f, pitch = -0.1f, stunt = true })); Assert.IsTrue(f.Lies); Assert.IsTrue(f.grounded); Assert.Greater(f.Speed, 25f);
        Vector3 at = f.position; Assert.IsTrue(Run(f, 20f, new JetInput { throttle = 1f, burner = true, pitch = 1f })); Assert.Less(f.Speed, 0.1f, "its engine is broken"); Assert.AreEqual(f.belly, f.position.y, 0.05f);
        Assert.That((f.position - at).magnitude, Is.InRange(60f, 500f));
    }

    [Test] public void AHardLandingBreaksTheLegsAndAVeryHardOneEverything([Values(13f, 20f, 34f)] float down)
    {
        var f = Flying(3f, 75f); f.gearDown = true; f.velocity = new Vector3(0f, -down, 75f); f.pitch = -Mathf.Atan2(down, 75f) * Mathf.Rad2Deg; bool ok = Run(f, 0.5f, new JetInput { stunt = true });
        Assert.AreEqual(down < 30f, ok); if (!ok) return; Assert.AreEqual(down > 16f, f.Lies); Assert.Greater(f.Bump, 5f);
    }

    [Test] public void WithoutAWingTipItLeansButCanBeHeld([Values(-1f, 1f)] float side)
    {
        var f = Flying(400f); f.lame = side; for (float t = 0f; t < 3f; t += Dt) f.Step(Dt, new JetInput { throttle = 0.8f }, 0f); Assert.Greater(f.bank * side, 3f, "it pulls to the side without a tip");
        for (float t = 0f; t < 4f; t += Dt) f.Step(Dt, new JetInput { throttle = 0.8f, roll = -side }, 0f); Assert.Less(f.bank * side, -5f, "the stick is stronger");
    }

    [Test] public void WithHalfAWingItFalls()
    {
        var f = Flying(300f); f.lame = 1f; f.spins = true; float t = 0f; while (t < 30f && f.Step(Dt, new JetInput { throttle = 1f, pitch = 1f }, 0f)) t += Dt; Assert.That(t, Is.InRange(3f, 20f));
    }

    [Test] public void FliesOnLowWhenTheStickIsHeldDown([Values(-0.33f, -1f)] float stick, [Values(60f, 150f, 600f)] float from, [Values(70f, 120f, 200f)] float speed)
    {
        var f = Flying(from, speed); float low = 1e9f;
        for (float t = 0f; t < 25f; t += Dt)
        {
            Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 1f, burner = speed > 150f, pitch = stick }, 0f), $"broke after {t:F1} s at {f.velocity}");
            low = Mathf.Min(low, f.HeightOver(0f));
        }
        Assert.Greater(low, 2f); Assert.Less(f.HeightOver(0f), 45f, "low flying has to stay possible");
    }

    [Test] public void EveryLandingIsSoft([Values(-0.1f, -0.25f, -0.5f, -1f)] float stick, [Values(0f, 1f)] float lean, [Values(66f, 80f, 100f)] float speed)
    {
        var f = Flying(60f, speed); f.gearDown = true; float down = 0f;
        for (float t = 0f; t < 60f && !f.grounded; t += Dt) { down = f.velocity.y; Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 0.3f, pitch = stick, roll = lean }, 0f), $"broke at {f.velocity}, bank {f.bank:F0}"); }
        Assert.IsTrue(f.grounded, "never came down"); Assert.Greater(down, -3.5f); Assert.Less(Mathf.Abs(f.bank), 16f);
    }

    [Test] public void SeesTheHillBeforeItIsThere()
    {
        // A slope of 60 m that begins 300 m ahead. He holds the stick down.
        float Hill(float z) => Mathf.Clamp((z - 300f) * 0.25f, 0f, 60f);
        var f = Flying(40f, 120f);
        for (float t = 0f; t < 12f; t += Dt)
        {
            Vector3 p = f.position, v = f.velocity; float ahead = Mathf.Max(Hill(p.z + v.z), Hill(p.z + v.z * 2f));
            Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 1f, pitch = -0.5f }, Hill(p.z), ahead), $"broke at z {p.z:F0}");
        }
        Assert.Greater(f.position.z, 1000f);
    }

    [Test] public void TheFasterTheWiderTheTurn()
    {
        float Rate(float speed, bool burner)
        {
            var f = Flying(900f, speed); Run(f, 2f, new JetInput { throttle = 1f, burner = burner, roll = 1f }); float a = f.heading, v = f.Speed; Run(f, 0.5f, new JetInput { throttle = 1f, burner = burner, roll = 1f });
            float r = Mathf.DeltaAngle(a, f.heading) / 0.5f; Assert.Less(r * Mathf.Deg2Rad * v, 7.4f * 9.81f, "no pilot stands more"); return r;
        }
        Assert.AreEqual(27f, Rate(115f, false), 1.5f); Assert.AreEqual(20f, Rate(205f, true), 1.5f);
    }

    [Test] public void AHardTurnCostsSpeed()
    {
        var f = Flying(900f, 124f); Run(f, 7f, new JetInput { throttle = 1f, roll = 1f }); Assert.Less(f.Speed, 117f); Assert.Greater(f.Speed, 85f);
        Run(f, 12f, new JetInput { throttle = 1f }); Assert.Greater(f.Speed, 117f, "and comes back");
    }

    [Test] public void LeansWithWeightButWithoutWaiting()
    {
        var f = Flying(900f); float t = 0f; while (f.bank < 65f && t < 5f) { f.Step(Dt, new JetInput { throttle = 1f, roll = 1f }, 0f); t += Dt; }
        Assert.Greater(t, 0.85f); Assert.Less(t, 1.25f);
        float most = f.bank; for (float u = 0f; u < 2f; u += Dt) { f.Step(Dt, new JetInput { throttle = 1f, roll = 1f }, 0f); most = Mathf.Max(most, f.bank); } Assert.Less(most, 75f, "swings past");
        t = 0f; while (f.bank > 5f && t < 5f) { f.Step(Dt, new JetInput { throttle = 1f }, 0f); t += Dt; } Assert.Less(t, 1.5f);
    }

    [Test] public void TheEngineNeedsAMoment()
    {
        var f = New(); f.Step(Dt, new JetInput { throttle = 1f }, 0f); Assert.Less(f.Power, 0.05f);
        Run(f, 0.6f, new JetInput { throttle = 1f }); Assert.AreEqual(0.5f, f.Power, 0.05f); Run(f, 0.8f, new JetInput { throttle = 1f }); Assert.AreEqual(1f, f.Power, 0.001f);
        Run(f, 1.4f, new JetInput()); Assert.AreEqual(0f, f.Power, 0.001f);
    }

    // ---- airliners

    static JetFlight Liner(bool flying, float height = 400f, float speed = 110f)
    {
        var f = new JetFlight(JetNumbers.Liner(5f)); f.Place(Vector3.zero, 0f);
        if (flying) { f.position = new Vector3(0f, height, 0f); f.velocity = Vector3.forward * speed; f.grounded = false; f.gearDown = false; }
        return f;
    }

    [Test] public void AnAirlinerGetsOffTheRunwayOfTheAirport()
    {
        var f = Liner(false); float t = 0f;
        while (f.grounded && t < 60f) { Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 1f, pitch = 0.7f }, 0f)); t += Dt; }
        Assert.IsFalse(f.grounded); Assert.Less(f.position.z, 800f); Assert.Greater(f.position.z, 300f, "it is heavy");
        Run(f, 10f, new JetInput { throttle = 1f, pitch = 0.5f }); Assert.Greater(f.HeightOver(0f), 80f); Assert.IsFalse(f.Stalling);
    }

    [Test] public void AnAirlinerLeansOnlyALittleAndHasNoStunts()
    {
        var f = Liner(true); float most = 0f;
        for (float t = 0f; t < 20f; t += Dt) { Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 1f, roll = 1f, stunt = true, burner = true }, 0f)); most = Mathf.Max(most, Mathf.Abs(f.bank)); }
        Assert.Less(most, 42f); Assert.Greater(most, 30f); Assert.Less(f.Speed, 125f, "no afterburner");
        f = Liner(true); Run(f, 19f, new JetInput { throttle = 1f, roll = 1f }); Assert.Greater(f.heading, 130f); Assert.Less(f.heading, 230f);
    }

    [Test] public void AnAirlinerLandsSoftlyAndStopsOnTheRunway([Values(-0.15f, -0.5f, -1f)] float stick)
    {
        var f = Liner(true, 90f, 78f); f.gearDown = true; float down = 0f;
        for (float t = 0f; t < 90f && !f.grounded; t += Dt) { down = f.velocity.y; Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 0.3f, pitch = stick }, 0f), $"broke at {f.velocity}"); }
        Assert.IsTrue(f.grounded); Assert.Greater(down, -4f);
        float z = f.position.z; Run(f, 25f, new JetInput { brake = true }); Assert.Less(f.Speed, 0.1f); Assert.Less(f.position.z - z, 650f);
    }

    [Test] public void AnAirlinerTurnsBackBeforeTheLandEnds()
    {
        var f = Liner(true, 400f, 120f); f.position.z = 2700f - f.numbers.early; f.forcedHeading = 180f; float far = 0f;
        for (float t = 0f; t < 40f; t += Dt) { f.Step(Dt, new JetInput { throttle = 1f }, 0f); far = Mathf.Max(far, f.position.z); }
        Assert.Less(far, 3150f);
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
