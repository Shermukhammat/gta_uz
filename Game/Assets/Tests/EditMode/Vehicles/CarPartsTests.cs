using NUnit.Framework;
using UnityEngine;

/// The plain vehicle classes, without a scene.
public class CarPartsTests
{
    static CarSpec Spec(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }

    [Test]
    public void TyreHasItsBestGripAtOneAndSlidesGently()
    {
        for (float r = 0.05f; r < 1f; r += 0.05f) Assert.Less(TyreModel.Curve(r - 0.05f), TyreModel.Curve(r), "grip rises up to the best slip");
        Assert.AreEqual(1f, TyreModel.Curve(1f), 0.001f);
        for (float r = 1.05f; r < 7f; r += 0.05f) Assert.LessOrEqual(TyreModel.Curve(r), TyreModel.Curve(r - 0.05f) + 1e-5f);
        Assert.That(TyreModel.Curve(2f), Is.InRange(0.92f, 0.97f), "just over the limit is still easy to catch");
        Assert.That(TyreModel.Curve(7f), Is.InRange(0.78f, 0.86f), "sliding");
        Assert.Greater(TyreModel.Curve(7f, true), 0.95f, "loose ground");
    }

    [Test]
    public void MoreLoadMeansLessFrictionButMoreForce()
    {
        var t = new TyreSpec { grip = 0.9f, refLoad = 2500f, loadLoss = 0.11f };
        Assert.AreEqual(0.9f, TyreModel.Friction(t, 2500f), 1e-4f);
        Assert.Less(TyreModel.Friction(t, 4000f), TyreModel.Friction(t, 2500f));
        Assert.Greater(TyreModel.Friction(t, 4000f) * 4000f, TyreModel.Friction(t, 2500f) * 2500f);
    }

    [Test]
    public void SpringCarriesTheCarAndStopsAtTheEnds()
    {
        var s = SuspensionCorner.Create(2800f, 1.35f, 0.34f, 0.18f);
        Assert.AreEqual(2800f, s.Force(0f, 0f), 1f);
        Assert.AreEqual(0f, s.Force(-s.droop, 0f), 1f);
        Assert.Greater(s.Force(s.bump, 0f), 2800f * 2.5f, "bump stop");
        Assert.Greater(s.Force(0f, 0.2f), s.Force(0f, 0f)); Assert.Less(s.Force(0f, -0.2f), s.Force(0f, 0f));
        for (float x = -s.droop + 0.005f; x < s.bump; x += 0.005f) Assert.GreaterOrEqual(s.Force(x, 0f), s.Force(x - 0.005f, 0f) - 0.01f);
    }

    [Test]
    public void EngineIdlesAndStopsAtTheLimiter()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var spec = Spec(id); var e = new EngineModel(); e.Setup(spec);
            if (spec.electric) continue;                                    // ElectricCarTests
            e.SetOn(true, false);
            for (int i = 0; i < 400 * 3; i++) e.Turn(e.Torque(0f, 0.0025f), 0.0025f);
            Assert.That(e.Rpm, Is.InRange(spec.idleRpm * 0.93f, spec.idleRpm * 1.12f), id + " idle");
            float top = 0f, low = 1e9f;
            for (int i = 0; i < 400 * 4; i++) { e.Turn(e.Torque(1f, 0.0025f), 0.0025f); if (i > 1000) { top = Mathf.Max(top, e.Rpm); low = Mathf.Min(low, e.Rpm); } }
            Assert.Less(top, spec.redlineRpm * 1.05f, id + " limiter"); Assert.Greater(low, spec.redlineRpm * 0.93f, id + " limiter");
            e.SetOn(false, false);
            for (int i = 0; i < 400 * 5; i++) e.Turn(e.Torque(0f, 0.0025f), 0.0025f);
            Assert.Less(e.Rpm, 5f, id + " off");
        }
    }

    [Test]
    public void GearboxDoesNotHuntAtSteadySpeed()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var spec = Spec(id);
            foreach (float throttle in new[] { 0.1f, 0.25f, 0.4f, 0.6f, 0.8f, 1f })
                for (float kmh = 10f; kmh < 120f; kmh += 3.7f)
                {
                    var g = new AutoGearbox(); g.Setup(spec); var e = new EngineModel(); e.Setup(spec); e.SetOn(true, true);
                    float wheel = kmh / 3.6f / spec.wheelRadius * EngineModel.ToRpm;
                    void Drive()                                                    // the engine follows at once, so every shift ends
                    {
                        g.Step(0.02f, wheel, throttle, 0f, false, false); e.MatchRpm(wheel * g.Of(g.Gear));
                        for (int k = 0; k < 2; k++) g.Work(e, wheel / EngineModel.ToRpm, throttle, 200f, 0.01f, out _, out _, out _);
                    }
                    g.Select(g.GearFor(wheel, throttle));
                    for (int i = 0; i < 250; i++) Drive();                          // settle
                    int shifts = 0, gear = g.Gear;
                    for (int i = 0; i < 750; i++) { Drive(); if (g.Gear != gear) { shifts++; gear = g.Gear; } }
                    Assert.IsFalse(g.Shifting);
                    Assert.AreEqual(0, shifts, $"{id} at {kmh:F0} km/h, throttle {throttle}: shifts in 15 s");
                }
        }
    }

    /// Flat road at y = 0 and from z = edge on a block of this height. Exact for rays in any direction.
    class StepRoad : IRoad
    {
        public float edge = 1f, high = 0.15f;
        public bool Ray(Vector3 o, Vector3 d, float length, out float distance, out Vector3 normal, out SurfaceType surface)
        {
            surface = SurfaceType.Asphalt; normal = Vector3.up; distance = float.PositiveInfinity;
            if (d.y < 0f)
            {
                float road = -o.y / d.y, top = (high - o.y) / d.y;
                if (road >= 0f && o.z + d.z * road < edge) distance = road;
                if (top >= 0f && top < distance && o.z + d.z * top >= edge) distance = top;
            }
            if (d.z > 0f && o.z < edge)
            {
                float t = (edge - o.z) / d.z;
                if (t < distance && o.y + d.y * t < high) { distance = t; normal = Vector3.back; }
            }
            return distance <= length;
        }
    }

    [Test]
    public void WheelRollsUpAKerbInsteadOfJumping()
    {
        const float r = 0.28f; var road = new StepRoad(); var probe = new WheelProbe(road); var seen = new SeenEdges();
        float before = 0f, biggest = 0f;
        for (float z = 0f; z < 2f; z += 0.01f)
        {
            float x = probe.Find(new Vector3(0f, r, z), Vector3.up, Vector3.forward, r, 0.18f, 0.25f, 0.09f, ref seen, out var c);
            Assert.IsTrue(c.hit);
            biggest = Mathf.Max(biggest, x - before); Assert.GreaterOrEqual(x, before - 0.001f);
            if (z < 0.7f) Assert.AreEqual(0f, x, 0.002f);
            if (x > 0.02f && x < 0.12f) Assert.Greater(c.climb, 0.2f, "the edge pushes back");
            // The round tyre must not cut into the edge.
            float e = road.edge - z, need = Mathf.Abs(e) < r ? 0.15f + Mathf.Sqrt(r * r - e * e) - r : 0f;
            if (e > 0f) Assert.GreaterOrEqual(x, Mathf.Max(0f, need) - 0.012f, $"tyre cuts into the edge at {e:F2} m");
            before = x;
        }
        Assert.AreEqual(0.15f, before, 0.002f, "on top of the kerb");
        Assert.Less(biggest, 0.035f, "biggest step for 1 cm of travel, m");
        // A wall is not a kerb.
        road.high = 0.6f; seen = default;
        Assert.Less(probe.Find(new Vector3(0f, r, 0.85f), Vector3.up, Vector3.forward, r, 0.18f, 0.25f, 0.09f, ref seen, out _), 0.01f);
        Assert.IsFalse(seen.front.known);
    }

    /// Nose up or down, the rays under the wheel run into the face of the kerb. The tyre must still stand on its edge.
    [Test]
    public void TiltedWheelDoesNotLoseTheKerb()
    {
        const float r = 0.28f; var probe = new WheelProbe(new StepRoad());
        foreach (float tilt in new[] { -8f, -3f, -1f, 0f, 1f, 3f, 8f })
        {
            var q = Quaternion.Euler(-tilt, 0f, 0f); Vector3 up = q * Vector3.up, ahead = q * Vector3.forward;
            for (float z = 0.6f; z < 1.3f; z += 0.004f)
            {
                var seen = new SeenEdges();                       // every position on its own, without help from the one before
                var centre = new Vector3(0f, r, z);
                float x = probe.Find(centre, up, ahead, r, 0.18f, 0.25f, 0.09f, ref seen, out var c);
                Vector3 toEdge = new Vector3(0f, 0.15f, 1f) - centre;
                float along = Vector3.Dot(toEdge, ahead), need = 0f;
                if (along <= 0f) need = 0.15f / up.y; else if (along < r) need = Mathf.Max(0f, Vector3.Dot(toEdge, up) + Mathf.Sqrt(r * r - along * along));
                Assert.IsTrue(c.hit, $"tilt {tilt}, z {z:F3}"); Assert.AreEqual(need, x, 0.004f, $"tilt {tilt}, z {z:F3}");
            }
        }
    }

    static SteerView View(float kmh) => new SteerView { speed = kmh / 3.6f, wheelbase = 2.52f, maxSteer = 36f, grip = 0.9f * 1.9f, bestSlip = CarDynamics.FrontBestSlip };

    [Test]
    public void ButtonsSteerFastInTownAndCalmOnTheHighway()
    {
        float Hold(float kmh, float seconds) { var h = new SteeringHelp(); for (float t = 0f; t < seconds; t += 0.02f) h.Step(1f, false, View(kmh), 0.02f); return h.Angle; }
        Assert.Greater(Hold(5f, 0.3f), 33f, "parking: full lock at once");
        Assert.That(Hold(100f, 2f), Is.InRange(2.5f, 5f), "at 100 km/h");
        Assert.Less(Hold(100f, 0.06f), 2f, "a tap at 100 km/h");
        var s = new SteeringHelp();
        for (int i = 0; i < 60; i++) s.Step(1f, false, View(50f), 0.02f);
        for (int i = 0; i < 16; i++) s.Step(0f, false, View(50f), 0.02f);
        Assert.AreEqual(0f, s.Angle, 0.01f, "back in the middle 0.32 s after letting go");
    }

    [Test]
    public void SkidGetsOppositeLockAndAnalogIsDirect()
    {
        var h = new SteeringHelp(); var v = View(60f); v.rearDrift = 20f; v.frontDrift = 14f;          // tail slides to the right... the car travels to its right
        for (int i = 0; i < 25; i++) h.Step(0f, false, v, 0.02f);
        Assert.That(h.Angle, Is.InRange(6f, 16f), "steers towards the slide");
        var a = new SteeringHelp();
        float one = a.Step(0.5f, true, View(30f), 0.02f), two = a.Step(0.5f, true, View(30f), 0.02f);
        Assert.AreEqual(one, two, 0.001f, "no delay on a wheel or stick");
        Assert.AreEqual(0f, a.Step(0.02f, true, View(30f), 0.02f), 0.001f, "deadzone");
    }

    [Test]
    public void BrakePedalReversesOnlyAfterAStop()
    {
        var spec = Spec("nexia2"); var box = new AutoGearbox(); box.Setup(spec); var p = new PedalLogic(); p.Reset();
        Assert.Greater(p.Step(0.02f, 0f, 1f, false, 10f, true, box).brake, 0.9f); Assert.AreEqual(1, box.Gear);
        for (int i = 0; i < 10; i++) p.Step(0.02f, 0f, 1f, false, 0f, true, box);
        Assert.AreEqual(1, box.Gear, "still waiting after the stop");
        for (int i = 0; i < 15; i++) p.Step(0.02f, 0f, 1f, false, 0f, true, box);
        Assert.AreEqual(-1, box.Gear, "reverse after a short wait");
        Assert.Greater(p.Step(0.02f, 0f, 1f, false, -1f, true, box).throttle, 0.3f);
        Assert.Greater(p.Step(0.02f, 1f, 0f, false, -5f, true, box).brake, 0.9f, "gas while rolling back: brake first");
        p.Step(0.02f, 1f, 0f, false, 0f, true, box);
        Assert.AreEqual(1, box.Gear);
    }

    [Test]
    public void ACrashWithTrafficIsShared()
    {
        Assert.AreEqual(0.5f, CarController.CrashShare(1100f, 1100f), 1e-4f);
        Assert.Greater(CarController.CrashShare(700f, 14000f), 0.94f, "a Tico against a bus is close to a wall");
    }

    /// Cost of one physics step of one car, without the rays. A phone core is about 5 times slower than this laptop.
    [Test]
    public void StepIsCheap()
    {
        var spec = Spec("nexia2"); var d = new CarDynamics(); d.Setup(spec); d.SetIgnition(true, true);
        var b = new BodyState { com = new Vector3(0f, spec.cogHeight, 0f), right = Vector3.right, up = Vector3.up, forward = Vector3.forward, velocity = Vector3.forward * 15f };
        d.MatchSpeed(15f);
        var c = new CarControls { throttle = 0.5f, steer = 4f };
        foreach (var w in d.wheels) w.contact = new WheelContact { hit = true, normal = Vector3.up, point = new Vector3(w.rest.x, 0f, w.rest.z), grip = 1f, rolling = 0.013f };
        for (int i = 0; i < 200; i++) d.Step(0.02f, b, c);
        long bytes = System.GC.GetAllocatedBytesForCurrentThread();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        const int n = 4000;
        for (int i = 0; i < n; i++) d.Step(0.02f, b, c);
        double us = clock.Elapsed.TotalMilliseconds * 1000.0 / n;
        Debug.Log($"[COST] CarDynamics.Step {us:F1} microseconds, garbage {System.GC.GetAllocatedBytesForCurrentThread() - bytes} bytes in {n} steps");
        Assert.Less(us, 150.0);
    }
}
