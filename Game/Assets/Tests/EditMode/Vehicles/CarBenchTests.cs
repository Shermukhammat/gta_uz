using System.Globalization;
using NUnit.Framework;
using UnityEngine;

/// Drives every car on a test ground in real Unity physics and compares it with the real car.
/// Prints one [BENCH] line per car.
public class CarBenchTests
{
    public static readonly string[] Cars = CarSpecLibrary.Ids;

    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);

    [Test]
    public void Performance([ValueSource(nameof(Cars))] string id)
    {
        var real = CarSpecLibrary.RealOf(id);
        bool bus = id == "bus", van = id is "damas" or "labo";
        float rest, jump = 0f, sprint = -1f, top = 0f, dive = 0f, stop, g, roll;

        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero);
            float y0 = b.car.Body.position.y;
            b.Run(2f, () => jump = Mathf.Max(jump, Mathf.Abs(b.car.Body.position.y - y0)));
            rest = 0f; b.Run(3f, () => rest = Mathf.Max(rest, b.Velocity.magnitude));

            b.time = 0f; b.hands.gas = 1f;
            b.Run(bus ? 90f : 140f, () => { if (sprint < 0f && b.Kmh >= real.sprint) sprint = b.time; top = Mathf.Max(top, b.Kmh); });

            // Brake from 100 (bus: from 60) with the pedal on the floor.
            float from = bus ? 60f : 100f;
            b.hands.gas = 0f; b.SetSpeed(from + 6f); b.Run(0.4f);
            while (b.Kmh > from) b.Step();
            b.travelled = Vector3.zero; b.hands.brake = 1f;
            for (int i = 0; i < 600 && b.Forward > 0.1f; i++) { b.Step(); dive = Mathf.Min(dive, b.Pitch); }
            stop = b.travelled.magnitude;
        }
        (g, roll) = Corner(id);

        Debug.Log($"[BENCH] {id,-8} 0-{real.sprint:F0} {F(sprint)} s (real {F(real.zeroTo)})  top {F(top, "F0")} km/h (real {F(real.top, "F0")})  {(bus ? 60 : 100)}-0 {F(stop)} m  cornering {F(g, "F2")} g  roll {F(roll)}  dive {F(-dive)}  rest {F(rest * 1000f, "F2")} mm/s");

        Assert.Less(jump, 0.03f, "jump at spawn, m");
        Assert.Less(rest, 0.005f, "speed at rest, m/s");
        Assert.That(sprint, Is.InRange(real.zeroTo * 0.88f, real.zeroTo * 1.12f), "sprint, s");
        if (!van) Assert.That(top, Is.InRange(real.top * 0.93f, real.top * 1.07f), "top speed, km/h");
        Assert.That(stop, bus ? Is.InRange(17f, 30f) : van ? Is.InRange(45f, 64f) : Is.InRange(41f, 55f), "braking distance, m");
        Assert.That(g, bus ? Is.InRange(0.5f, 0.75f) : van ? Is.InRange(0.58f, 0.78f) : Is.InRange(0.70f, 0.90f), "cornering, g");
        Assert.That(roll, bus ? Is.InRange(1.5f, 6f) : Is.InRange(2.8f, 6f), "roll at the limit, degrees");
        Assert.Less(-dive, 4.5f, "dive, degrees");
    }

    /// Turns the wheel slowly further at a steady speed and takes the best side grip that lasts.
    static (float g, float roll) Corner(string id)
    {
        float kmh = id == "bus" ? 40f : 65f, best = 0f, roll = 0f;
        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero); b.Run(0.5f); b.SetSpeed(kmh);
            float smooth = 0f; b.time = 0f;
            for (int i = 0; i < 50 * 35 && Mathf.Abs(b.Drift) < 30f; i++)
            {
                b.hands.steerDegrees = Mathf.Min(b.time * 0.7f, b.spec.maxSteer);
                b.hands.gas = Mathf.Clamp01(0.15f + (kmh / 3.6f - b.Forward) * 0.5f);
                b.Step();
                float now = Mathf.Abs(b.YawRate) * b.Velocity.magnitude / 9.81f;
                smooth = Mathf.Lerp(smooth, now, 0.04f);
                if (smooth > best) { best = smooth; roll = Mathf.Abs(b.Roll); }
            }
        }
        return (best, roll);
    }
}
