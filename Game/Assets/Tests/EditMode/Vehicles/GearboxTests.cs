using System.Collections.Generic;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

/// Changing gears like in a real car: with the clutch worked by the car, with a clutch pedal, and the automatic. Real Unity physics.
public class GearboxTests
{
    public static readonly string[] Cars = System.Array.FindAll(CarSpecLibrary.Ids, id => System.Array.IndexOf(CarSpecLibrary.Electric, id) < 0);      // an electric car has nothing to change
    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);
    static float Pace(string id, float kmh) => id == "bus" ? kmh * 0.5f : id is "damas" or "labo" || id == "tico" ? kmh * 0.75f : kmh;

    readonly List<string> heard = new List<string>();
    [SetUp] public void Listen() { heard.Clear(); Sfx.At = (id, p, v, q) => { if (id.StartsWith("gear")) heard.Add(id); }; }
    [TearDown] public void Quiet() { Sfx.At = null; GameInput.Touch.Release(); GameInput.SetGear(0); GameInput.Poll(); }
    int Heard(string id) => heard.FindAll(h => h == id).Count;

    /// A manual car standing on the road, engine running, lever in this gear.
    DriveBench Manual(string id, int gear, bool pedal = false, bool ground = true)
    {
        var b = new DriveBench(id, ground);
        b.hands.manual = true; b.hands.clutchPedal = pedal; b.hands.clutch = pedal ? 1f : 0f; b.hands.gear = 0;
        if (ground) { b.Place(Vector3.zero); b.Run(0.3f); b.hands.gear = gear; b.Run(0.6f); }
        return b;
    }

    /// Already rolling in this gear.
    DriveBench Rolling(string id, int gear, float kmh, bool pedal = false)
    {
        var b = Manual(id, 0, pedal);
        b.SetSpeed(kmh); b.car.Machine.manual.Put(gear); b.hands.gear = gear; b.hands.clutch = 0f;
        b.car.Machine.engine.MatchRpm(kmh / 3.6f / b.spec.wheelRadius * EngineModel.ToRpm * Mathf.Abs(b.car.Machine.manual.Of(gear)));
        b.Run(0.2f); heard.Clear();
        return b;
    }

    [Test]
    public void PullsAwayInFirstWithoutStalling([ValueSource(nameof(Cars))] string id, [Values(0.4f, 1f)] float gas)
    {
        using (var b = Manual(id, 1))
        {
            Assert.AreEqual(1, b.car.Gear); Assert.AreEqual(1, Heard("gear_shift"));
            Vector3 p = b.car.Body.position; b.Run(1f); Assert.Less((b.car.Body.position - p).magnitude, 0.005f, "creeps in gear without gas");
            float low = 1e9f, back = 0f, z = b.car.Body.position.z; b.hands.gas = gas;
            b.Run(4f, () => { low = Mathf.Min(low, b.car.Rpm); back = Mathf.Min(back, b.car.Body.position.z - z); });
            Assert.IsTrue(b.car.EngineOn); Assert.Greater(low, b.spec.idleRpm * 0.8f, "revs"); Assert.Greater(back, -0.01f);
            Assert.Greater(b.Kmh, id == "bus" ? 4f : 9f, "km/h after 4 s"); Assert.AreEqual(1, b.car.Gear, "nobody shifted");
        }
    }

    [Test]
    public void HillStartInFirst([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Manual(id, 0, false, false))
        {
            CarFactory.Block("Hill", Vector3.zero, new Vector3(200f, 2f, 200f), Quaternion.Euler(-5.7f, 0f, 0f));         // 10 %
            b.Place(new Vector3(0f, 1.2f, 0f)); b.Run(1f); b.hands.gear = 1; b.Run(1f);
            float z = b.car.Body.position.z, back = 0f; b.hands.gas = 1f;
            b.Run(4f, () => back = Mathf.Min(back, b.car.Body.position.z - z));
            Assert.Greater(back, -0.05f, "rolled back, m"); Assert.Greater(b.Forward, 1f);
        }
    }

    /// Every gear at the redline, up to 100. Not more than 8 % behind the automatic.
    [Test]
    public void SprintThroughTheGears([ValueSource(nameof(Cars))] string id)
    {
        float to = id == "bus" ? 60f : 100f; string log = "";
        float Sprint(bool manual)
        {
            using (var b = new DriveBench(id))
            {
                Game.Drive(b.car); GameInput.TopGear = b.spec.gears.Length; GameInput.SetGear(0); GameInput.Touch.throttle = 0f; GameInput.Poll();
                b.car.Driver = new PlayerDriver { manual = manual }; b.Place(Vector3.zero); b.Run(1.2f); GameInput.SetGear(1); b.Run(0.6f);
                GameInput.Touch.throttle = 1f; GameInput.Poll(); b.time = 0f; int gear = 1;
                while (b.Kmh < to && b.time < 90f)
                {
                    float road = b.Forward / b.spec.wheelRadius * EngineModel.ToRpm * b.car.Machine.manual.Of(gear);
                    if (manual && road > b.spec.redlineRpm * 0.96f && b.car.Gear == gear && !b.car.Shifting && gear < b.spec.gears.Length) { GameInput.SetGear(++gear); log += $" {gear}@{F(b.Kmh, "F0")}"; }
                    b.Step();
                }
                if (manual) Assert.AreEqual(gear, b.car.Gear);
                return b.time;
            }
        }
        float auto = Sprint(false); heard.Clear(); float own = Sprint(true);
        Debug.Log($"[GEARS] {id,-8} 0-{to:F0}: automatic {F(auto)} s, manual {F(own)} s, shifted{log}");
        // The player's automatic shifts early to stay quiet (AutoGearbox.top), so full revs by hand may be up to a quarter faster.
        Assert.That(own, Is.InRange(auto * 0.75f, auto * 1.08f), "sprint, s"); Assert.AreEqual(0, Heard("gear_grind"));
    }

    [Test]
    public void StuttersOnTheLimiterAndStaysInGear([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Rolling(id, 2, Pace(id, 40f)))
        {
            b.hands.gas = 1f; for (int i = 0; i < 50 * 40 && b.car.Rpm < b.spec.redlineRpm; i++) b.Step();
            float low = 1e9f, high = 0f; int cuts = 0; bool fired = true;
            b.Run(3f, () => { low = Mathf.Min(low, b.car.Rpm); high = Mathf.Max(high, b.car.Rpm); bool f = b.car.Load > 0.5f; if (fired && !f) cuts++; fired = f; });
            Assert.AreEqual(2, b.car.Gear); Assert.Less(high, b.spec.redlineRpm * 1.05f); Assert.Greater(low, b.spec.redlineRpm * 0.91f);
            Assert.Greater(cuts, 9, "cuts in 3 s");
        }
    }

    [Test]
    public void GearsThatDoNotFitGrindAndStayOut([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Rolling(id, 4, Pace(id, 95f)))
        {
            b.hands.gear = 1; b.Run(1f);
            Assert.AreEqual(0, b.car.Gear, "neutral after a refused gear"); Assert.AreEqual(1, Heard("gear_grind")); Assert.AreEqual(0, Heard("gear_shift"));
            b.hands.gear = 4; b.Run(0.8f); Assert.AreEqual(4, b.car.Gear); Assert.AreEqual(1, Heard("gear_shift"));
            b.hands.gear = 0; b.hands.brake = 0.5f; while (b.Kmh > 15f) b.Step(); b.hands.brake = 0f;
            heard.Clear(); b.hands.gear = -1; b.Run(0.6f); Assert.AreEqual(0, b.car.Gear, "reverse at 15 km/h"); Assert.AreEqual(1, Heard("gear_grind"));
            b.hands.brake = 1f; b.Run(5f); Assert.Less(Mathf.Abs(b.Forward), 0.05f, "the brake only brakes"); Assert.AreEqual(-1, b.car.Gear, "goes in when the car stands");
            b.hands.brake = 0f; b.hands.gas = 0.7f; b.Run(id == "bus" ? 5f : 3f); Assert.Less(b.Forward, -0.8f, "gas drives backwards");
        }
    }

    /// On the screen the lever slides through neutral. With the gas held down the engine must not scream in between.
    [Test]
    public void LeverMayPassNeutral()
    {
        using (var b = Rolling("nexia2", 1, 38f))
        {
            b.hands.gas = 1f; b.Run(0.3f); float revs = b.car.Rpm, high = 0f;
            b.hands.gear = 0; b.Run(0.16f, () => high = Mathf.Max(high, b.car.Rpm)); b.hands.gear = 2; b.Run(0.6f, () => high = Mathf.Max(high, b.car.Rpm));
            Assert.AreEqual(2, b.car.Gear); Assert.Less(high, revs + 250f);
            b.hands.gear = 0; b.Run(1.2f); Assert.Greater(b.car.Rpm, 6000f, "but it revs when the driver stays in neutral");
        }
    }

    /// Stalled with the clutch pedal, then the player switches the pedal off in the settings: the engine comes back.
    [Test]
    public void EngineComesBackWithoutThePedal()
    {
        using (var b = Manual("nexia2", 1, true))
        {
            b.hands.clutch = 0f; b.Run(1f); Assert.IsFalse(b.car.EngineOn);
            b.hands.clutchPedal = false; b.Run(1.2f); Assert.IsTrue(b.car.EngineOn);
            b.hands.gas = 1f; b.Run(2f); Assert.Greater(b.Kmh, 8f);
        }
    }

    /// Too high: hardly pulls. Too low: brakes hard.
    [Test]
    public void EveryGearHasItsOwnPull([ValueSource(nameof(Cars))] string id)
    {
        float Pull(int gear, float kmh, float gas, float seconds)
        {
            using (var b = Rolling(id, gear, kmh)) { b.hands.gas = gas; b.Run(0.4f); float v = b.Forward; b.Run(seconds); Assert.IsTrue(b.car.EngineOn); return (b.Forward - v) / seconds; }
        }
        float slow = Pace(id, 24f), quick = Pace(id, 72f); int top = Spec(id).gears.Length;
        float second = Pull(2, slow, 1f, 1.2f), last = Pull(top, slow, 1f, 1.2f), coast = -Pull(4, quick, 0f, 1f), engineBrake = -Pull(2, quick, 0f, 1f);
        Debug.Log($"[GEARS] {id,-8} full gas at {F(slow, "F0")} km/h: 2nd {F(second, "F2")}, top gear {F(last, "F2")} m/s2; foot off at {F(quick, "F0")} km/h: 4th -{F(coast, "F2")}, 2nd -{F(engineBrake, "F2")} m/s2");
        Assert.Less(last, second * 0.35f); Assert.Greater(engineBrake, coast * 1.45f);
    }

    static CarSpec Spec(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }

    [Test]
    public void ClutchPedalStallsAndRestarts([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Manual(id, 1, true))
        {
            Assert.AreEqual(1, b.car.Gear); float z = b.car.Body.position.z, buck = 0f;
            b.hands.clutch = 0f; b.Run(1f, () => buck = Mathf.Max(buck, b.Forward));                        // let go at once, no gas
            Assert.IsFalse(b.car.EngineOn, "must stall"); Assert.Less(Mathf.Abs(b.car.Body.position.z - z), 0.6f); Assert.Greater(buck, 0.03f, "bucks");
            b.Run(1f); Assert.Less(b.car.Rpm, 5f); Assert.Less(b.Velocity.magnitude, 0.05f);
            b.time = 0f; b.hands.clutch = 1f; float runs = -1f; b.Run(2f, () => { if (runs < 0f && b.car.EngineOn && b.car.Rpm > b.spec.idleRpm * 0.8f) runs = b.time; });
            Assert.That(runs, Is.InRange(0.4f, 1.3f), "runs again, s after the clutch is pressed");
            // Neutral wakes it up as well.
            b.hands.clutch = 0f; b.Run(1f); Assert.IsFalse(b.car.EngineOn); b.hands.gear = 0; b.Run(1.4f); Assert.IsTrue(b.car.EngineOn);
        }
        using (var b = Rolling(id, 3, Pace(id, 45f), true))
        {
            b.hands.brake = 0.4f; b.Run(12f); Assert.IsFalse(b.car.EngineOn, "stopped in gear with the clutch closed");
        }
    }

    /// Done right it works: clutch, gear, gas, let the clutch come up slowly.
    [Test]
    public void ClutchPedalDoneRight([ValueSource(nameof(Cars))] string id)
    {
        using (var b = Manual(id, 1, true))
        {
            bool bus = id == "bus"; float up = bus ? 4f : 1.6f;
            b.hands.gas = bus ? 0.8f : 0.45f; b.Run(0.35f);
            b.time = 0f; b.Run(up, () => { b.hands.clutch = 1f - b.time / up; Assert.IsTrue(b.car.EngineOn); }); b.hands.clutch = 0f; b.Run(1f);
            Assert.IsTrue(b.car.EngineOn); Assert.Greater(b.Kmh, bus ? 3f : 7f);
            for (int gear = 2; gear <= 4; gear++)
            {
                b.hands.gas = 1f; for (int i = 0; i < 50 * 30 && b.car.Rpm < b.spec.redlineRpm * 0.75f; i++) b.Step();
                b.hands.gas = 0f; b.hands.clutch = 1f; b.Run(0.1f); b.hands.gear = gear; b.Run(0.22f); b.time = 0f; b.Run(0.25f, () => b.hands.clutch = 1f - b.time / 0.25f); b.hands.clutch = 0f;
                b.Run(0.3f); Assert.AreEqual(gear, b.car.Gear); Assert.IsTrue(b.car.EngineOn);
            }
            Assert.AreEqual(0, Heard("gear_grind")); Assert.AreEqual(4, Heard("gear_shift"));
            // Without the clutch it grinds, and goes in as soon as the pedal is down.
            b.hands.gear = 3; b.Run(0.4f); Assert.AreEqual(0, b.car.Gear); Assert.AreEqual(1, Heard("gear_grind"));
            b.hands.clutch = 1f; b.Run(0.4f); Assert.AreEqual(3, b.car.Gear);
        }
    }

    [Test]
    public void AutomaticIsSmoothAndKicksDown([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero); b.Run(1f); b.hands.gas = 1f; b.Run(id == "bus" ? 2f : 1.2f);
            var pull = new List<float>(); var shift = new List<bool>(); float v = b.Forward;
            b.Run(20f, () => { pull.Add((b.Forward - v) / DriveBench.Dt); v = b.Forward; shift.Add(b.car.Shifting); });
            int shifts = 0; float worst = 1f;
            for (int i = 5; i < pull.Count - 25; i++)
            {
                if (!shift[i] || shift[i - 1]) continue;
                int end = i; while (end < pull.Count - 12 && shift[end]) end++;
                float after = 0f, low = 99f; for (int k = 0; k < 8; k++) after += pull[end + 3 + k] / 8f;
                for (int k = i; k <= end + 2; k++) low = Mathf.Min(low, pull[k]);
                shifts++; if (after > 0.25f) worst = Mathf.Min(worst, low / after);
            }
            Assert.Greater(shifts, 0); Assert.Greater(worst, 0.55f, "the pull breaks off in a shift: lowest / level after it");

            b.hands.gas = 0.2f; b.SetSpeed(Pace(id, 60f)); b.Run(4f); int gear = b.car.Gear; heard.Clear();
            float a = b.Forward; b.Run(0.5f); float cruise = (b.Forward - a) / 0.5f; b.hands.gas = 1f; float down = -1f; b.time = 0f;
            b.Run(1f, () => { if (down < 0f && b.car.Gear < gear) down = b.time; }); a = b.Forward; b.Run(0.5f);
            Debug.Log($"[GEARS] {id,-8} automatic: {shifts} shifts, lowest pull in a shift {F(worst * 100f, "F0")} % of the level after it; kick-down {gear} to {b.car.Gear} after {F(down, "F2")} s, {F(cruise, "F2")} -> {F((b.Forward - a) / 0.5f, "F2")} m/s2");
            Assert.That(down, Is.InRange(0f, 0.5f), "kick-down, s"); Assert.Greater((b.Forward - a) / 0.5f, cruise + 0.3f);
        }
    }

    /// The player's own driver with the lever of GameInput, and the switch between both gearboxes while driving.
    [Test]
    public void PlayerUsesTheLeverAndMaySwitchWhileDriving()
    {
        using (var b = new DriveBench("nexia2"))
        {
            var player = new PlayerDriver { manual = true }; Game.Drive(b.car); GameInput.SetGear(0); GameInput.Poll();
            b.car.Driver = player; b.Place(Vector3.zero); b.Run(1.5f);
            GameInput.Touch.throttle = 1f; GameInput.Poll(); b.Run(0.8f); Assert.AreEqual(0, b.car.Gear); Assert.Less(b.Kmh, 0.5f); Assert.Greater(b.car.Rpm, 3000f, "revs in neutral");
            GameInput.Touch.throttle = 0f; GameInput.Touch.gearUp = true; GameInput.Poll(); b.Run(0.8f); Assert.AreEqual(1, b.car.Gear);
            GameInput.Touch.throttle = 1f; GameInput.Poll(); b.Run(2.5f); GameInput.Touch.gearUp = true; GameInput.Poll(); b.Run(1f); Assert.AreEqual(2, b.car.Gear);
            float v = b.Kmh; player.manual = false; b.Run(0.4f); Assert.GreaterOrEqual(b.car.Gear, 1); Assert.Greater(b.Kmh, v - 1f, "no jolt when changing to automatic");
            b.Run(3f); int auto = b.car.Gear; GameInput.TopGear = 5; GameInput.SetGear(auto); v = b.Kmh; player.manual = true; b.Run(0.4f);
            Assert.AreEqual(auto, b.car.Gear, "the same gear stays in"); Assert.Greater(b.Kmh, v - 1f);
        }
    }

    [Test]
    public void SomebodyGetsIntoAManualCarOnAHill()
    {
        foreach (bool pedal in new[] { false, true })
            using (var b = new DriveBench("nexia2", false))
            {
                CarFactory.Block("Hill", Vector3.zero, new Vector3(200f, 2f, 200f), Quaternion.Euler(-8.53f, 0f, 0f));
                b.car.Driver = null; b.Place(new Vector3(0f, 1.2f, 0f)); b.Run(2.5f); Vector3 p = b.car.Body.position;
                Game.Drive(b.car); GameInput.SetGear(0); GameInput.Poll(); b.car.Driver = new PlayerDriver { manual = true, clutchPedal = pedal }; b.Run(4f);
                Assert.Less((b.car.Body.position - p).magnitude, 0.006f, "stands in neutral until the driver touches a pedal");
                GameInput.Touch.brake = 1f; GameInput.Poll(); b.Run(0.5f); GameInput.Touch.brake = 0f; GameInput.Poll(); b.Run(6f);
                Assert.Greater((b.car.Body.position - p).magnitude, 1f, "then it rolls in neutral, like a real one");
            }
    }
}
