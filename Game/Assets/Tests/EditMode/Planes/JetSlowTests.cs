using NUnit.Framework;
using UnityEngine;

/// How a fighter flies when it is slow or turns hard. Slow flight has to be calm: nothing nods, nothing trembles, and no alarm that goes on and off.
public class JetSlowTests
{
    const float Dt = 1f / 60f;

    [Test] public void SlowFlightIsCalm([Values(0f, 0.1f, 0.2f, 0.3f, 0.4f, 0.6f)] float gas, [Values(0f, 0.3f, 1f)] float stick)
    {
        var f = new JetFlight(new JetNumbers()); f.Place(Vector3.zero, 0f); f.position = Vector3.up * 1400f; f.velocity = Vector3.forward * 90f; f.grounded = f.gearDown = false;
        var i = new JetInput { throttle = gas, pitch = stick }; for (float t = 0f; t < 15f; t += Dt) Assert.IsTrue(f.Step(Dt, i, 0f));
        int alarms = 0, turns = 0; float low = 99f, high = -99f, was = f.pitch, way = 0f, v0 = f.Speed; bool stall = f.Stalling;
        for (float t = 0f; t < 10f; t += Dt)
        {
            f.Step(Dt, i, 0f); low = Mathf.Min(low, f.pitch); high = Mathf.Max(high, f.pitch); if (f.Stalling != stall) { alarms++; stall = !stall; }
            float d = f.pitch - was; was = f.pitch; if (d * way < 0f && Mathf.Abs(d) > 0.002f) turns++; if (Mathf.Abs(d) > 0.002f) way = d;
        }
        string s = $"gas {gas} stick {stick}: pitch {low:F2}..{high:F2}, turned {turns} times, alarm changed {alarms} times, {v0:F0} -> {f.Speed:F0} m/s, sinks {f.velocity.y:F1}, stall {f.Stalling}"; System.Console.WriteLine(s);
        Assert.Less(high - low, 3f, s); Assert.LessOrEqual(turns, 1, s); Assert.AreEqual(0f, JetCamera.Tremble(f, 0f), 1e-4f, s); Assert.LessOrEqual(alarms, 0, s); Assert.IsFalse(f.Stalling, s);
    }

    static JetFlight At(float speed, string id = null)
    {
        var f = new JetFlight(id == null ? new JetNumbers() : PlaneInfo.Read(id).Numbers()); f.Place(Vector3.zero, 0f); f.position = Vector3.up * 900f; f.velocity = Vector3.forward * speed; f.grounded = f.gearDown = false; return f;
    }
    static void Run(JetFlight f, float s, JetInput i) { for (float t = 0f; t < s; t += Dt) Assert.IsTrue(f.Step(Dt, i, 0f)); }
    static float Rate(JetFlight f, JetInput i) { float a = f.heading; Run(f, 0.5f, i); return Mathf.DeltaAngle(a, f.heading) * 2f; }

    [Test] public void PulledInTheTurnItTurnsTighterAndLosesMoreSpeed()
    {
        JetInput lean = new JetInput { throttle = 1f, roll = 1f }, pull = lean; pull.pitch = 1f;
        JetFlight a = At(125f), b = At(125f); Run(a, 2f, lean); Run(b, 2f, pull); Assert.Greater(Rate(b, pull), Rate(a, lean) * 1.1f); Assert.Greater(b.Load, a.Load + 0.5f); Assert.Less(b.Load, 7.6f);
        Run(a, 3f, lean); Run(b, 3f, pull); Assert.Less(b.Speed, a.Speed - 4f);
    }

    [Test] public void SlowOnesTurnWide() { var i = new JetInput { throttle = 0.3f, roll = 1f }; var a = At(72f); Run(a, 1.2f, i); var b = At(120f); Run(b, 1.2f, i); Assert.Less(Rate(a, i), Rate(b, i) * 0.8f); }

    /// Each with its own character: who turns tightest, who rolls quickest, who keeps his speed.
    [Test] public void EachJetFliesItsOwnWay()
    {
        (float turn, float left, float roll) Try(string id)
        {
            var i = new JetInput { throttle = 1f, roll = 1f, pitch = 1f }; var f = At(140f, id); float r = 0f; while (f.bank < 60f) { f.Step(Dt, i, 0f); r += Dt; }
            float h = f.heading, sum = 0f; for (float t = 0f; t < 4f; t += Dt) { float was = f.heading; f.Step(Dt, i, 0f); sum += Mathf.DeltaAngle(was, f.heading); }
            System.Console.WriteLine($"{id}: {sum / 4f:F1} deg/s, {f.Speed:F0} m/s left of 140, leans 60 deg in {r:F2} s"); return (sum / 4f, f.Speed, r);
        }
        var j = Try("j10"); var s = Try("su57"); var r22 = Try("f22"); var l = Try("f35");
        Assert.Greater(r22.turn, s.turn * 0.98f); Assert.Greater(s.turn, j.turn * 1.04f); Assert.Greater(j.turn, l.turn * 1.02f); Assert.Less(j.roll, r22.roll); Assert.Less(r22.roll, l.roll); Assert.Greater(r22.left, l.left + 3f);
    }

    /// He may pull as hard as he likes without gas: it does not fall, it glides.
    [Test] public void WithoutGasItGlides([Values(0f, 1f)] float stick)
    {
        var f = At(110f); var i = new JetInput { pitch = stick }; Run(f, 22f, i); Vector3 a = f.position; Run(f, 20f, i); Vector3 d = f.position - a;
        Assert.That(d.z / -d.y, Is.InRange(6f, 11f), $"{d}"); Assert.IsFalse(f.Stalling); Assert.Greater(f.Speed, 62f);
    }

    /// The full control of TRYUK lets him do it: the nose falls, and it flies again.
    [Test] public void OnlyInStuntModeItFallsFromTheSky()
    {
        var f = At(90f); var i = new JetInput { stunt = true, pitch = 1f }; bool fell = false; float shook = 0f;
        for (float t = 0f; t < 12f; t += Dt) { if (f.pitch > 70f || fell) i.pitch = 0f; f.Step(Dt, i, 0f); fell |= f.Stalling; shook = Mathf.Max(shook, JetCamera.Tremble(f, 0f)); }
        Assert.IsTrue(fell); Assert.Greater(shook, 0.05f); Assert.LessOrEqual(shook, 0.2f); Assert.Less(f.pitch, 5f, "the nose comes down by itself"); Run(f, 6f, new JetInput { throttle = 1f }); Assert.IsFalse(f.Stalling);
    }

    /// The slower, the higher it holds its nose, and never so high that its tail would touch the runway.
    [Test] public void TheNoseLooksUpWhenItIsSlow()
    {
        JetFlight a = At(66f), b = At(125f); var i = new JetInput { throttle = 0.15f }; Run(a, 1.5f, i); i.throttle = 1f; Run(b, 1.5f, i); Assert.That(a.Alpha, Is.InRange(6f, 11f)); Assert.That(b.Alpha, Is.InRange(1f, 4f));
        var f = At(75f); f.position = Vector3.up * 40f; f.gearDown = true; for (float t = 0f; t < 40f && !f.grounded; t += Dt) f.Step(Dt, new JetInput { throttle = 0.1f, pitch = -0.3f }, 0f);
        Assert.IsTrue(f.grounded); Assert.That(f.pitch + f.Alpha, Is.InRange(2f, 12f), "it comes down on its main wheels"); Run(f, 4f, new JetInput { brake = true }); Assert.Less(f.Alpha, 0.5f);
    }
}
