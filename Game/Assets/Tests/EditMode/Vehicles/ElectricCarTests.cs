using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// The electric car: nothing turns while it stands, it pulls at once and without a break, and it brakes with its motor when
/// the foot comes off the pedal.
public class ElectricCarTests
{
    public static readonly string[] Cars = CarSpecLibrary.Electric;
    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);
    static PlayerDriver Player(DriveBench b) { Game.Drive(b.car); Pedals(0f, 0f); return new PlayerDriver(); }

    static void Pedals(float gas, float brake, float steer = 0f, bool hand = false)
    {
        GameInput.Touch.steer = steer; GameInput.Touch.steerAnalog = false; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Touch.handbrake = hand;
        GameInput.Poll();
    }

    [TearDown] public void Release() { GameInput.Touch.Release(); GameInput.Poll(); }

    static DriveBench Standing(string id) { var b = new DriveBench(id); b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(1f); b.time = 0f; return b; }

    [Test]
    public void OnlyOneGearAndAMotor()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id);
            Assert.AreEqual(CarSpecLibrary.Electric.Contains(id), s.electric, id);
            if (s.electric) { Assert.AreEqual(1, s.gears.Length); Assert.AreEqual(0f, s.idleRpm); } else Assert.Greater(s.gears.Length, 4, id);
        }
    }

    /// The newest cars are the quietest ones, and nothing on the street is quieter than a motor.
    [Test]
    public void ElectricCarsAreTheQuietest()
    {
        CarSpec Of(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }
        float quietest = CarSpecLibrary.Ids.Select(Of).Where(s => !s.electric).Min(s => s.EngineLoudness);
        foreach (string id in Cars) Assert.Less(Of(id).EngineLoudness, quietest * 0.7f, id);
    }

    [Test]
    public void StandsSilentAndIsReadyAtOnce([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.car.Driver = null; b.Place(Vector3.zero); b.Run(1f); Assert.IsFalse(b.car.EngineOn);
            b.car.Driver = Player(b); b.Run(0.06f);
            Assert.IsTrue(b.car.EngineOn, "no starter to wait for");
            b.Run(2f, () => Assert.Less(b.car.Rpm, 5f, "no idling")); Assert.AreEqual(1, b.car.Gear);
            Pedals(1f, 0f); b.Run(1.5f); b.car.Ignition = false; b.Run(0.1f); Assert.IsFalse(b.car.EngineOn); Pedals(0f, 0f); b.Run(1f);
            b.car.Ignition = true; b.Run(0.1f); Assert.IsTrue(b.car.EngineOn);
        }
    }

    [Test]
    public void PullsAtOnceAndWithoutABreak([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Standing(id))
        {
            var speed = new List<float>(); Pedals(1f, 0f);
            b.Run(8f, () => { speed.Add(b.Forward); Assert.AreEqual(1, b.car.Gear); Assert.IsFalse(b.car.Shifting); });
            float Pull(int i) => (speed[i + 10] - speed[i]) / 0.2f;
            Debug.Log($"[ELECTRIC] m/s2 every 0.5 s: {string.Join(" ", Enumerable.Range(0, 15).Select(i => F(Pull(i * 25))))}, after 8 s {F(b.Kmh, "F0")} km/h");
            Assert.Greater(speed[24], 1.2f, "m/s after half a second");
            for (int i = 25; i < speed.Count - 40; i++) Assert.Greater(Pull(i), Pull(i + 20) - 0.35f, $"a hole in the pull at {i * 0.02f:F1} s");
        }
    }

    /// Like the real one: it slows down clearly, but nobody hits the windscreen.
    [Test]
    public void FootOffBrakesWithTheMotor([ValueSource(nameof(Cars))] string id, [Values(110f, 60f, 30f)] float kmh)
    {
        using (var b = Standing(id))
        {
            b.SetSpeed(kmh); b.Run(0.5f, () => Pedals(0.5f, 0f)); Pedals(0f, 0f); b.Run(0.4f);
            float v = b.Forward; b.Run(1f); float slows = v - b.Forward;
            b.car.Show(1f); bool lamps = (b.car.Rig.LampState & Lamps.Brake) != 0;
            Debug.Log($"[ELECTRIC] foot off at {F(kmh, "F0")}: -{F(slows, "F2")} m/s2");
            Assert.That(slows, Is.InRange(0.9f, 2.2f), "m/s2"); Assert.IsTrue(lamps, "the cars behind see it");
        }
    }

    [Test]
    public void RollsOutToAStopAndStays([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Standing(id))
        {
            b.SetSpeed(30f); b.Run(0.3f, () => Pedals(0.4f, 0f)); Pedals(0f, 0f); b.travelled = Vector3.zero; b.time = 0f;
            float stands = -1f, back = 0f; b.Run(25f, () => { back = Mathf.Min(back, b.Forward); if (stands < 0f && b.Forward < 0.1f) stands = b.time; });
            Assert.That(stands, Is.InRange(3f, 20f), "s"); Assert.Greater(back, -0.09f, "m/s backwards: only the sway of the body"); Assert.Less(b.Velocity.magnitude, 0.01f);
            b.car.Show(1f); Assert.IsTrue((b.car.Rig.LampState & Lamps.Brake) == 0, "no brake lamps at rest");
        }
    }

    [Test]
    public void StartsOnAHill([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id, false))
        {
            CarFactory.Block("Hill", Vector3.zero, new Vector3(200f, 2f, 200f), Quaternion.Euler(-8f, 0f, 0f));        // 14 %
            b.car.Driver = Player(b); b.Place(new Vector3(0f, 1.2f, 0f)); b.Run(1.5f);
            float z = b.car.Body.position.z, back = 0f; b.Run(2f, () => back = Mathf.Min(back, b.car.Body.position.z - z)); Assert.Greater(back, -0.01f, "held");
            Pedals(1f, 0f); b.Run(2f, () => back = Mathf.Min(back, b.car.Body.position.z - z));
            Assert.Greater(back, -0.03f, "rolled back, m"); Assert.Greater(b.Forward, 4f);
        }
    }

    [Test]
    public void BacksUpCalmlyAndPullsForwardAgain([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Standing(id))
        {
            float most = 0f, v = 0f; Pedals(0f, 1f);
            b.Run(5f, () => { most = Mathf.Max(most, (v - b.Forward) / DriveBench.Dt); v = b.Forward; });
            Assert.AreEqual(-1, b.car.Gear); Assert.That(b.Forward, Is.InRange(-11f, -4f)); Assert.Less(most, 5f, "m/s2 backwards");
            Pedals(1f, 0f); b.Run(4f); Assert.AreEqual(1, b.car.Gear); Assert.Greater(b.Forward, 5f);
        }
    }

    /// The motor brakes only the rear wheels: letting go in the middle of a bend must not throw the tail out.
    [Test]
    public void FootOffInAFastBendIsSafe([ValueSource(nameof(Cars))] string id, [Values(50f, 80f, 110f)] float kmh)
    {
        using (var b = Standing(id))
        {
            b.SetSpeed(kmh); float drift = 0f;
            b.Run(1.5f, () => Pedals(b.Kmh < kmh ? 1f : 0f, 0f, 1f)); b.Run(1.5f, () => { Pedals(0f, 0f, 1f); drift = Mathf.Max(drift, Mathf.Abs(b.Drift)); });
            Assert.Less(drift, 14f, "drift, degrees");
        }
    }
}
