// What a player feels, in numbers: sim measure [car ...]
using System;
using System.Linq;
using UnityEngine;

static class Measure
{
    static PlayerDriver Player(DriveBench b) { Game.Drive(b.car); Hands(0f, 0f, 0f, false, false); return new PlayerDriver(); }
    static void Hands(float steer, float gas, float brake, bool hand, bool wheel)
    {
        GameInput.Touch.steer = steer; GameInput.Touch.steerAnalog = wheel; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Touch.handbrake = hand; GameInput.Poll();
    }
    static DriveBench Rolling(string id, float kmh) { var b = new DriveBench(id); b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh); b.Run(0.3f, () => Hands(0f, b.Kmh < kmh ? 0.7f : 0f, 0f, false, false)); b.travelled = Vector3.zero; b.time = 0f; return b; }

    static void Hump(Vector3 at, Quaternion turn, float high, float length)
    {
        at.y = 0f; float slope = Mathf.Atan2(high, length * 0.5f) * Mathf.Rad2Deg;
        foreach (float side in new[] { -1f, 1f })
        {
            var q = turn * Quaternion.Euler(side * slope, 0f, 0f);
            CarFactory.Block("Hump", at + turn * new Vector3(0f, high * 0.5f, side * length * 0.25f) - q * Vector3.up * 0.25f, new Vector3(6f, 0.5f, length * 0.52f), q);
        }
    }

    /// What the springs and shock absorbers do: braking to a stop, a speed bump, a drop, a quick left and right.
    static int Ride(string[] cars)
    {
        foreach (string id in cars)
        {
            using (var b = Rolling(id, 60f))
            {
                float stop = 0f; string line = "";
                for (int i = 0; i < 200; i++) { Hands(0f, 0f, i < 10 ? 0f : 1f, false, false); b.Step(); if (stop == 0f && b.Forward < 0.1f) stop = b.time; if (i % 5 == 0) line += FormattableString.Invariant($" {b.Pitch:F1}"); }
                Console.WriteLine(FormattableString.Invariant($"{id,-9} brake at 0.2 s from 60, stands at {stop:F2} s; pitch every 0.1 s:{line}"));
            }
            using (var b = Rolling(id, 60f))
            {
                string line = ""; for (int i = 0; i < 175; i++) { Hands(i < 10 ? 0f : i < 60 ? 1f : i < 110 ? -1f : 0f, 0.5f, 0f, false, false); b.Step(); if (i % 5 == 0) line += FormattableString.Invariant($" {b.Roll:F1}"); }
                Console.WriteLine($"{id,-9} right at 0.2 s, left at 1.2 s, straight at 2.2 s; roll every 0.1 s:{line}");
            }
            foreach (float kmh in new[] { 20f, 45f, 80f })
                using (var b = Rolling(id, kmh))
                {
                    // A speed bump: 7 cm high, 0.9 m long with sloping sides, 10 m ahead.
                    Hump(b.car.transform.position + b.car.transform.forward * 10f, b.car.transform.rotation, 0.07f, 0.9f);
                    float y0 = b.car.Body.position.y, top = 0f, low = 0f, p0 = 0f, p1 = 0f; string line = ""; b.time = 0f; float start = -1f;
                    for (int i = 0; i < 400; i++)
                    {
                        Hands(0f, b.Kmh < kmh ? 0.4f : 0f, 0f, false, false); b.Step(); float y = b.car.Body.position.y - y0;
                        if (start < 0f && Vector3.Dot(b.travelled, b.car.transform.forward) > 10f - 2.2f) start = i;
                        if (start < 0f) continue;
                        top = Mathf.Max(top, y); low = Mathf.Min(low, y); p0 = Mathf.Min(p0, b.Pitch); p1 = Mathf.Max(p1, b.Pitch);
                        if ((i - (int)start) % 2 == 0 && i - start < 50) line += FormattableString.Invariant($" {y * 100f:F0}/{b.Pitch:F1}/{b.car.Machine.wheels[0].travel * 100f:F0}/{b.car.Machine.wheels[2].travel * 100f:F0}");
                    }
                    Console.WriteLine(FormattableString.Invariant($"{id,-9} speed bump at {kmh:F0}: body up {top * 100f:F1} cm, down {low * 100f:F1} cm, pitch {p0:F1} .. {p1:F1}; height cm / pitch / front and rear wheel cm every 0.04 s:{line}"));
                }
            using (var b = new DriveBench(id))
            {
                b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.6f); float y0 = b.car.Body.position.y; string line = "";
                b.car.Body.position += Vector3.up * 0.5f; b.car.transform.position = b.car.Body.position;
                for (int i = 0; i < 120; i++) { b.Step(); if (i % 5 == 0) line += FormattableString.Invariant($" {(b.car.Body.position.y - y0) * 100f:F0}"); }
                Console.WriteLine($"{id,-9} dropped from 0.5 m; height in cm every 0.1 s:{line}");
            }
        }
        return 0;
    }

    /// How much the car moves in a sharp turn, for the eye: lean of the body, the tail stepping out, swinging after quick presses,
    /// and how far the car turns away in the picture of the chase camera.
    static int Sharp(string[] cars)
    {
        Console.WriteLine("SHARP TURNS (arrow held 1.5 s, let go)        | QUICK (right 0.35 s, left 0.7 s, right 0.35 s, let go)");
        Console.WriteLine($"{"car",-9}{"km/h",5} | {"g",5}{"roll",6}{"deg/s",7}{"tail",6}{"turn/s",7}{"in picture",11}{"moves",7}{"after: swing",13}{"calm s",7} | {"g",5}{"roll",6}{"deg/s",7}{"tail",6}{"in picture",11}{"moves",7}{"after: swing",13}{"calm s",7}");
        foreach (string id in cars)
            foreach (float kmh in new[] { 40f, 60f, 80f, 110f })
            {
                if (id == "damas" && kmh > 90f) continue;
                string line = FormattableString.Invariant($"{id,-9}{kmh,5:F0}");
                foreach (bool quick in new[] { false, true })
                {
                    using var b = Rolling(id, kmh);
                    var go = new GameObject("Eye"); go.AddComponent<Camera>(); var cam = go.AddComponent<ChaseCamera>(); cam.remember = false; cam.Follow(b.car.transform, false);
                    b.Run(0.5f, () => { Hands(0f, b.Kmh < kmh ? 0.7f : 0f, 0f, false, false); cam.Step(DriveBench.Dt); }); b.time = 0f;
                    float g = 0f, roll = 0f, rate = 0f, tail = 0f, turn = 0f, seen = 0f, move = 0f, swing = 0f, calm = 0f, last = b.Roll, end = quick ? 1.4f : 1.5f, sign = 0f;
                    b.Run(end + 2f, () =>
                    {
                        float t = b.time, steer = t >= end ? 0f : !quick ? 1f : t < 0.35f ? 1f : t < 1.05f ? -1f : 1f;
                        Hands(steer, b.Kmh < kmh ? 0.8f : 0f, 0f, false, false); cam.Step(DriveBench.Dt);
                        float r = b.Roll, y = b.YawRate * Mathf.Rad2Deg, rear = Mathf.Atan2(Vector3.Dot(b.Velocity, b.car.Body.rotation * Vector3.right) - b.YawRate * b.spec.wheelbase * b.spec.frontWeight, Mathf.Max(2f, b.Forward)) * Mathf.Rad2Deg;
                        float away = Mathf.DeltaAngle(cam.transform.eulerAngles.y, b.car.transform.eulerAngles.y); var at = cam.transform.InverseTransformPoint(b.car.transform.position);
                        if (t <= end + 0.1f) { roll = Mathf.Max(roll, Mathf.Abs(r)); g = Mathf.Max(g, Mathf.Abs(b.YawRate) * b.Velocity.magnitude / 9.81f); turn = Mathf.Max(turn, Mathf.Abs(y)); tail = Mathf.Max(tail, Mathf.Abs(rear)); sign = Mathf.Sign(b.YawRate); }
                        else if (y * sign < 0f) swing = Mathf.Max(swing, Mathf.Abs(y));
                        rate = Mathf.Max(rate, Mathf.Abs(r - last) / DriveBench.Dt); last = r;
                        seen = Mathf.Max(seen, Mathf.Abs(away)); move = Mathf.Max(move, Mathf.Abs(at.x));
                        if (t > end && (Mathf.Abs(y) > 2f || Mathf.Abs(r) > 0.5f)) calm = t - end;
                    });
                    line += quick ? FormattableString.Invariant($" | {g,5:F2}{roll,6:F1}{rate,7:F0}{tail,6:F1}{seen,11:F1}{move,7:F2}{swing,13:F1}{calm,7:F2}") : FormattableString.Invariant($" | {g,5:F2}{roll,6:F1}{rate,7:F0}{tail,6:F1}{turn,7:F0}{seen,11:F1}{move,7:F2}{swing,13:F1}{calm,7:F2}");
                    UnityEngine.Object.DestroyImmediate(go);
                }
                Console.WriteLine(line);
            }
        return 0;
    }

    public static int Run(string[] a)
    {
        if (a.Length > 0 && a[0] == "sharp") return Sharp(a.Length > 1 ? a.Skip(1).ToArray() : new[] { "nexia2", "cobalt", "spark", "tracker", "damas", "malibu2" });
        if (a.Length > 0 && a[0] == "sound") return Sound.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "push") return Push.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "walls") return Walls.Run(a.Skip(1).ToArray());
        if (a.Length > 3 && a[0] == "view") return View.Run(a.Skip(1).ToArray());
        if (a.Length > 6 && a[0] == "climb") return Climb.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "ride") return Ride(a.Length > 1 ? a.Skip(1).ToArray() : new[] { "nexia2", "tracker", "damas" });
        string[] cars = a.Length > 0 ? a : new[] { "nexia2", "spark", "damas", "malibu2", "equinox" };
        foreach (bool wheel in new[] { false, true })
        {
            Console.WriteLine(wheel ? "WHEEL (finger turns to the stop in 0.3 s, speed held)" : "ARROWS (held, speed held)");
            Console.WriteLine($"{"car",-9}{"km/h",5} | {"turned after 0.3 s",19}{"0.5",6}{"1.0",6}{"1.5",6} | {"half rate, s",12} | {"radius m",8}{"g",6} | {"drift",6}{"roll",6} | {"straight again, s",17}");
            foreach (string id in cars)
                foreach (float kmh in new[] { 30f, 60f, 90f, 120f })
                {
                    if (id == "damas" && kmh > 100f) continue;
                    using var b = Rolling(id, kmh); float head = 0f, h3 = 0f, h5 = 0f, h10 = 0f, h15 = 0f, drift = 0f, roll = 0f, half = -1f, most = 0f, g = 0f; var rate = new System.Collections.Generic.List<float>();
                    b.Run(3f, () =>
                    {
                        Hands(wheel ? Mathf.Clamp01(b.time / 0.3f) : 1f, b.Kmh < kmh ? 0.8f : 0f, 0f, false, wheel); head += b.YawRate * DriveBench.Dt * Mathf.Rad2Deg; rate.Add(b.YawRate);
                        if (h3 == 0f && b.time >= 0.299f) h3 = head; if (h5 == 0f && b.time >= 0.499f) h5 = head; if (h10 == 0f && b.time >= 0.999f) h10 = head; if (h15 == 0f && b.time >= 1.499f) h15 = head;
                        drift = Mathf.Max(drift, Mathf.Abs(b.Drift)); roll = Mathf.Max(roll, Mathf.Abs(b.Roll));
                    });
                    float end = rate.Skip(100).Average(); for (int i = 0; i < rate.Count && half < 0f; i++) if (rate[i] > end * 0.5f) half = (i + 1) * DriveBench.Dt;
                    float radius = b.Velocity.magnitude / Mathf.Max(0.01f, end); g = b.Velocity.magnitude * end / 9.81f; b.time = 0f; float calm = -1f;
                    b.Run(2f, () => { Hands(0f, 0.3f, 0f, false, wheel); if (Mathf.Abs(b.YawRate) > 0.05f) calm = b.time; });
                    Console.WriteLine(FormattableString.Invariant($"{id,-9}{kmh,5:F0} | {h3,19:F1}{h5,6:F1}{h10,6:F1}{h15,6:F1} | {half,12:F2} | {radius,8:F1}{g,6:F2} | {drift,6:F1}{roll,6:F1} | {calm,17:F2}"));
                }
        }
        Console.WriteLine("BRAKE PEDAL held");
        Console.WriteLine($"{"car",-9} | {"40-0 m",7}{"s",6} | {"60-0 m",7}{"s",6} | {"100-0 m",7}{"s",6} | {"g",5}{"dive",6} | {"90 deg corner from 60 with brake then arrows: s",48}");
        foreach (string id in cars)
        {
            string line = $"{id,-9}"; float dive = 0f, gb = 0f;
            foreach (float kmh in new[] { 40f, 60f, 100f })
            {
                using var b = Rolling(id, kmh); float v = b.Forward; b.travelled = Vector3.zero; b.time = 0f;
                for (int i = 0; i < 600 && b.Forward > 0.15f; i++) { Hands(0f, 0f, 1f, false, false); b.Step(); dive = Mathf.Min(dive, b.Pitch); }
                line += FormattableString.Invariant($" | {b.travelled.magnitude,7:F1}{b.time,6:F2}"); gb = v / b.time / 9.81f;
            }
            using (var b = Rolling(id, 60f)) { float head = 0f; while (head < 90f && b.time < 12f) { bool slow = b.Kmh > 38f; Hands(b.time > 0.3f ? 1f : 0f, slow ? 0f : 0.7f, slow ? 1f : 0f, false, false); b.Step(); head += b.YawRate * DriveBench.Dt * Mathf.Rad2Deg; } line += FormattableString.Invariant($" | {gb,5:F2}{-dive,6:F1} | {b.time,48:F2}"); }
            Console.WriteLine(line);
        }
        return 0;
    }
}
