using System;
using NUnit.Framework;
using UnityEngine;

/// The F-35 standing on its jets: straight up, stay, move, turn, straight down, and away with its wings. The flight model alone.
public class JetHoverTests
{
    const float Dt = 1f / 50f;

    static JetNumbers Numbers => new JetNumbers { hovers = true, stand = 1.94f, top = 195f, rollRate = 125f };

    static JetFlight New() { var f = new JetFlight(Numbers); f.Place(Vector3.zero, 0f); return f; }

    static JetFlight Flying(float height, float speed, bool wheels = false)
    {
        var f = New(); f.position = new Vector3(0f, height + f.numbers.stand, 0f); f.velocity = Vector3.forward * speed; f.grounded = false; f.gearDown = wheels; return f;
    }

    /// In the air at this height, standing still.
    static JetFlight Hanging(float height)
    {
        var f = New(); Assert.IsTrue(f.SetHover(true)); Run(f, 3f, default); f.position = new Vector3(0f, height + f.numbers.stand, 0f); f.grounded = false; Run(f, 0.5f, default); return f;
    }

    static void Run(JetFlight f, float seconds, JetInput i, Action look = null)
    {
        for (float t = 0f; t < seconds; t += Dt) { f.gearDown |= f.Hover; Assert.IsTrue(f.Step(Dt, i, 0f), $"broke after {t:F1} s at {f.velocity}, {f.HeightOver(0f):F1} m, pitch {f.pitch:F0}, bank {f.bank:F0}"); look?.Invoke(); }
    }

    static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

    [Test] public void OnlyAPlaneWithAFanCanDoIt()
    {
        var f = new JetFlight(new JetNumbers()); f.Place(Vector3.zero, 0f); Assert.IsFalse(f.SetHover(true)); Assert.IsFalse(f.Hover);
        Run(f, 4f, new JetInput { rise = 1f }); Assert.IsTrue(f.grounded); Assert.AreEqual(0f, f.Jets);
        foreach (string id in new[] { "f35", "f22", "su57", "j10", "b787", "uzairways" }) Assert.AreEqual(id == "f35", PlaneInfo.Read(id).Numbers().hovers, id);
    }

    [Test] public void OpensItsDoorsAndGoesStraightUp()
    {
        var f = New(); Assert.IsTrue(f.SetHover(true)); float left = -1f, t = 0f;
        Run(f, 8f, new JetInput { rise = 1f }, () => { t += Dt; if (left < 0f && !f.grounded) left = t; });
        Assert.Greater(left, 1.5f, "the doors need their time"); Assert.Less(left, 3f); Assert.AreEqual(1f, f.Jets);
        Assert.Greater(f.HeightOver(0f), 25f); Assert.Less(Flat(f.position), 0.3f, "straight up"); Assert.AreEqual(0f, f.heading, 0.1f); Assert.AreEqual(0f, f.pitch, 1f); Assert.AreEqual(0f, f.bank, 1f);
        Assert.IsFalse(f.Stalling);
    }

    [Test] public void StandsOnTheGroundUntilTheLeverGoesUp()
    {
        var f = New(); f.SetHover(true); Run(f, 6f, new JetInput { pitch = 1f, roll = 1f }); Assert.IsTrue(f.grounded); Assert.Less(Flat(f.position), 0.1f); Assert.AreEqual(0f, f.heading, 0.1f);
        Run(f, 3f, new JetInput { rise = -1f }); Assert.IsTrue(f.grounded);
        Run(f, 3f, new JetInput { rise = 0.5f }); Assert.IsFalse(f.grounded);
    }

    [Test] public void StaysWhereItIsWhenHeLetsGo([Values(1f, 0.4f, -1f)] float lever)
    {
        var f = Hanging(40f); Run(f, 2f, new JetInput { rise = lever, pitch = 1f, roll = 0.5f }); Run(f, 4f, default);
        Vector3 p = f.position; float yaw = f.heading; Run(f, 10f, default);
        Assert.Less((f.position - p).magnitude, 0.5f); Assert.AreEqual(yaw, f.heading, 0.5f); Assert.Less(f.Speed, 0.05f); Assert.AreEqual(0f, f.bank, 0.5f); Assert.AreEqual(0f, f.pitch, 0.5f);
    }

    [Test] public void TheStickMovesItAndTurnsItsNose()
    {
        var f = Hanging(30f); Run(f, 5f, new JetInput { pitch = 1f }); Assert.AreEqual(16f, f.velocity.z, 1f); Assert.AreEqual(30f, f.HeightOver(0f), 1f);
        Run(f, 4f, default); Assert.Less(f.Speed, 0.3f);
        float z = f.position.z; Run(f, 4f, new JetInput { pitch = -1f }); Assert.Less(f.position.z, z - 15f, "backwards"); Run(f, 4f, default);
        Vector3 p = f.position; Run(f, 2f, new JetInput { roll = 1f }); Assert.AreEqual(90f, f.heading, 20f); Assert.Less((f.position - p).magnitude, 1f, "it turns on the spot");
        Run(f, 1f, default); float yaw = f.heading; Run(f, 2f, new JetInput { roll = -1f }); Assert.Less(Mathf.DeltaAngle(yaw, f.heading), -70f);
    }

    [Test] public void GoesWhereItsNoseLooks()
    {
        var f = Hanging(30f); Run(f, 8f, new JetInput { pitch = 1f, roll = 0.5f });
        Vector3 nose = f.Forward; nose.y = 0f; Vector3 way = f.velocity; way.y = 0f; Assert.Less(Vector3.Angle(nose, way), 22f, "it slides sideways");
    }

    [Test] public void EveryLandingIsSoft([Values(-0.3f, -1f)] float lever, [Values(2f, 15f, 60f)] float from, [Values(0f, 1f)] float stick)
    {
        var f = Hanging(from); float down = 0f, t = 0f, lean = 0f;
        for (; t < 60f && !f.grounded; t += Dt) { down = f.velocity.y; lean = Mathf.Max(Mathf.Abs(f.bank), Mathf.Abs(f.pitch)); Assert.IsTrue(f.Step(Dt, new JetInput { rise = lever, pitch = stick, roll = stick }, 0f)); }
        Assert.IsTrue(f.grounded, "never came down"); Assert.Greater(down, -1.6f); Assert.Less(lean, 3f, "one wheel first");
        if (lever == -1f && stick == 0f) Assert.Less(t, 20f, "it must not take for ever");
        Run(f, 2f, default); Assert.Less(f.Speed, 0.1f); Assert.IsTrue(f.grounded);
    }

    [Test] public void FliesAwayAndKeepsItsHeight([Values(false, true)] bool burner)
    {
        var f = Hanging(30f); f.SetHover(false); float low = 99f, t = 0f, fast = -1f;
        Run(f, 12f, new JetInput { throttle = 0.9f, burner = burner }, () => { t += Dt; low = Mathf.Min(low, f.HeightOver(0f)); Assert.IsFalse(f.Stalling, $"at {t:F1} s"); if (fast < 0f && f.Speed > f.numbers.liftOff) fast = t; });
        Assert.Greater(low, 29f, "it sinks"); Assert.Greater(fast, 2f); Assert.Less(fast, 7f); Assert.AreEqual(0f, f.Jets); Assert.AreEqual(0f, f.heading, 1f); Assert.Less(f.HeightOver(0f), 80f); Assert.Greater(f.Speed, 80f);
    }

    [Test] public void StopsInTheAirFromEverySpeed([Values(40f, 64f, 90f, 125f, 195f)] float speed)
    {
        var f = Flying(200f, speed); f.SetHover(true); float t = 0f, low = 1e9f, high = 0f, nose = 0f;
        for (; t < 30f && f.Speed > 0.5f; t += Dt) { Assert.IsTrue(f.Step(Dt, default, 0f)); low = Mathf.Min(low, f.HeightOver(0f)); high = Mathf.Max(high, f.HeightOver(0f)); nose = Mathf.Max(nose, Mathf.Abs(f.pitch)); }
        Assert.Less(t, 17f, "too long"); Assert.Greater(low, 190f, "it falls"); Assert.Less(high, 212f); Assert.Less(nose, 18f); Assert.AreEqual(1f, f.Jets); Assert.Less(f.position.z, 1500f);
    }

    /// He presses the button between houses: first over them, then away.
    [Test] public void GoesOverTheHousesBeforeItLeaves([Values(2f, 12f, 28f)] float from)
    {
        float Town(float z) => z > 40f && z < 90f || z > 300f && z < 340f ? 30f : 0f;
        var f = Hanging(from); f.SetHover(false);
        for (float t = 0f; t < 20f; t += Dt)
        {
            float z = f.position.z, v = Mathf.Max(f.velocity.z, 4f), a = Mathf.Max(Town(z + 9f + v), Town(z + 9f + 2f * v));
            Assert.IsTrue(f.Step(Dt, new JetInput { throttle = 0.9f }, Town(z), a), $"broke at z {z:F0}");
            Assert.Greater(f.HeightOver(Town(z + 8.5f)), 1f, $"its nose is in a house at z {z:F0}, {t:F1} s");
        }
        Assert.Greater(f.position.z, 600f, "and then it really leaves");
    }

    [Test] public void StopsBeforeAWall([Values(0.5f, 1f)] float stick)
    {
        var f = Hanging(10f); const float Wall = 60f;
        for (float t = 0f; t < 15f; t += Dt) { Assert.IsTrue(f.Step(Dt, new JetInput { pitch = stick }, 0f, float.MinValue, Wall - f.position.z)); Assert.Less(f.position.z, Wall - 0.5f); }
        Assert.Greater(f.position.z, Wall - 8f, "but it may come close");
    }

    /// A child with the phone: everything at once, and the button again and again.
    [Test] public void NothingHeDoesBreaksIt([Values(1, 2, 3, 4, 5, 6)] int seed)
    {
        var dice = new System.Random(seed); float D() => (float)dice.NextDouble() * 2f - 1f;
        var f = Hanging(20f); var i = default(JetInput); float next = 0f;
        for (float t = 0f; t < 120f; t += Dt)
        {
            if (t >= next) { next = t + 0.3f + Mathf.Abs(D()) * 3f; i = new JetInput { pitch = D(), roll = D(), rise = D(), throttle = Mathf.Abs(D()), burner = D() > 0.8f, brake = D() > 0.8f }; if (D() > 0.3f) f.SetHover(!f.Hover); }
            f.gearDown = f.Hover || f.Jets > 0f || f.grounded || f.HeightOver(0f) < 30f;
            Assert.IsTrue(f.Step(Dt, i, 0f), $"seed {seed}: broke after {t:F1} s at {f.velocity}, hover {f.Hover}, jets {f.Jets:F2}, pitch {f.pitch:F0}, bank {f.bank:F0}");
        }
    }

    [Test] public void TheBurnerTakesItAway()
    {
        var f = Hanging(30f); Run(f, 0.2f, new JetInput { burner = true }); Assert.IsFalse(f.Hover); Run(f, 6f, new JetInput { burner = true }); Assert.Greater(f.Speed, 62f);
    }

    [Test] public void TheDoorsCloseWhenHeGetsOut()
    {
        var f = Hanging(3f); Run(f, 6f, new JetInput { rise = -1f }); Assert.IsTrue(f.grounded); Assert.AreEqual(1f, f.Jets);
        float t = 0f; while (f.Jets > 0f && t < 9f) { f.Close(Dt); t += Dt; }
        Assert.AreEqual(0f, f.Jets); Assert.IsFalse(f.Hover); Assert.Greater(t, 1.5f);
    }

    [Test] public void WithoutTheButtonItFliesLikeTheOthers()
    {
        var a = New(); var b = new JetFlight(new JetNumbers { stand = 1.94f, top = 195f, rollRate = 125f }); b.Place(Vector3.zero, 0f);
        for (float t = 0f; t < 20f; t += Dt) { var i = new JetInput { throttle = 1f, pitch = t > 5f ? 0.5f : 0f, roll = t > 10f ? 1f : 0f, rise = 1f }; a.Step(Dt, i, 0f); b.Step(Dt, i, 0f); }
        Assert.Less((a.position - b.position).magnitude, 0.01f);
    }
}
