// sim measure push [car]: does the player's car push other cars, and does it ever get stuck? In numbers.
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// Several cars on one test ground, stepped together.
sealed class Yard : IDisposable
{
    readonly DriveBench b; public readonly CarController me; public readonly List<CarController> others = new List<CarController>(); public float time;
    public Yard(string id) { b = new DriveBench(id); me = b.car; Game.Drive(me); me.Driver = new PlayerDriver(); Hands(0f, 0f, 0f); b.Place(Vector3.zero); Run(0.5f); }

    /// Another car with its middle at this place. driver: null = parked. onRails: moved by traffic code, no physics of its own.
    public CarController Add(string id, Vector3 at, float yaw, ICarDriver driver, bool onRails)
    {
        var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id);
        var c = CarFactory.Build(s, at, Quaternion.Euler(0f, yaw, 0f)); c.Teleport(at, Quaternion.Euler(0f, yaw, 0f)); c.Driver = driver;
        others.Add(c); for (int i = 0; i < 40; i++) { c.Tick(DriveBench.Dt); Physics.Simulate(DriveBench.Dt); }
        c.Simulated = !onRails; return c;
    }

    public static void Hands(float steer, float gas, float brake) { GameInput.Touch.steer = steer; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Poll(); }
    public void Run(float seconds, Action each = null)
    {
        for (int i = 0; i < Mathf.RoundToInt(seconds / DriveBench.Dt); i++) { me.Tick(DriveBench.Dt); foreach (var o in others) o.Tick(DriveBench.Dt); Physics.Simulate(DriveBench.Dt); time += DriveBench.Dt; each?.Invoke(); }
    }
    public void Dispose() => b.Dispose();
}

static class Push
{
    /// A driver who waits at a red light.
    sealed class Waiting : ICarDriver { public CarInput Read(ICar car, float dt) => new CarInput { handbrake = car.ForwardSpeed <= 0.6f, brake = car.ForwardSpeed > 0.6f ? 0.75f : 0f }; }

    static string N(float f, string k = "F1") => f.ToString(k, System.Globalization.CultureInfo.InvariantCulture);

    public static int Run(string[] a)
    {
        string mine = a.Length > 0 ? a[0] : "nexia2"; var them = new[] { "spark", "cobalt", "tracker", "damas" };
        Console.WriteLine($"{mine}: GAS HELD 4 s, NOSE ON THE OTHER CAR        moved, m: mine / other, turned, degrees");
        foreach (var (name, yaw, side) in new[] { ("from behind", 0f, 0f), ("into its side, middle", 90f, 0f), ("into its side, at the rear wheel", 90f, 1.2f), ("into its side, at the tail", 90f, 1.9f) })
            foreach (string id in them)
            {
                string line = $"  {name,-34}{id,-9}";
                foreach (var (how, driver, rails) in new (string, ICarDriver, bool)[] { ("traffic", new Waiting(), true), ("driver waits", new Waiting(), false), ("parked", null, false) })
                {
                    using var y = new Yard(mine); var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id);
                    float half = yaw == 0f ? s.size.z * 0.5f : s.size.x * 0.5f; Vector3 at = new Vector3(side, 0f, y.me.spec.size.z * 0.5f + half + 0.03f);
                    var o = y.Add(id, at, yaw, driver, rails); Vector3 p = y.me.Body.position, q = o.Body.position; float turn = o.transform.eulerAngles.y;
                    y.Run(4f, () => Yard.Hands(0f, 1f, 0f));
                    line += $" | {how,-12}{N((y.me.Body.position - p).magnitude),5} /{N((o.Body.position - q).magnitude),5}{N(Mathf.DeltaAngle(turn, o.transform.eulerAngles.y), "F0"),5}";
                }
                Console.WriteLine(line);
            }
        Console.WriteLine($"{mine}: HITS A STANDING CAR, foot off the gas      lost by mine / got by other, m/s; other moved m, turned degrees; mine moved m after the hit");
        foreach (var (name, yaw, side) in new[] { ("from behind", 0f, 0f), ("from behind, half", 0f, 0.8f), ("side, middle", 90f, 0f), ("side, tail", 90f, 1.6f) })
            foreach (float kmh in new[] { 10f, 25f, 50f, 80f })
            {
                string line = $"  {name,-20}{kmh,4:F0} km/h";
                foreach (string id in new[] { "cobalt", "tracker" })
                    foreach (var driver in new ICarDriver[] { new Waiting(), null })
                    {
                        using var y = new Yard(mine); var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id);
                        float half = yaw == 0f ? s.size.z * 0.5f : s.size.x * 0.5f; var o = y.Add(id, new Vector3(side, 0f, y.me.spec.size.z * 0.5f + half + 1f), yaw, driver, false); Vector3 q = o.Body.position; float turn = o.transform.eulerAngles.y;
                        y.me.Body.linearVelocity = new Vector3(0f, 0f, kmh / 3.6f); y.me.Machine.MatchSpeed(kmh / 3.6f); float lost = 0f, got = 0f; Vector3 p = default; bool hit = false;
                        y.me.Impact += h => { if (!hit) p = y.me.Body.position; hit = true; }; float v0 = kmh / 3.6f;
                        y.Run(3f, () => { Yard.Hands(0f, 0f, 0f); if (hit && lost == 0f) { lost = v0 - y.me.Body.linearVelocity.z; got = o.Body.linearVelocity.magnitude; } });
                        line += $" | {id[0]}{(driver == null ? " parked" : " driver")} {N(lost)}/{N(got)} moved {N((o.Body.position - q).magnitude)} turned {N(Mathf.DeltaAngle(turn, o.transform.eulerAngles.y), "F0"),4}, mine {N((y.me.Body.position - p).magnitude)}";
                    }
                Console.WriteLine(line);
            }
        Console.WriteLine($"{mine}: A FALLEN BUMPER UNDER THE NOSE, then gas 3 s");
        foreach (float ahead in new[] { 0f, 0.25f, 0.5f, 0.8f })
        {
            using var y = new Yard(mine); var g = new GameObject("Bumper") { layer = Layers.Debris }; var box = g.AddComponent<BoxCollider>(); box.size = new Vector3(1.53f, 0.40f, 0.62f); var rb = g.AddComponent<Rigidbody>();
            rb.mass = 5f; rb.inertiaTensor = new Vector3(0.23f, 1.14f, 1.04f); rb.maxDepenetrationVelocity = 2.5f; g.transform.position = new Vector3(0f, 0.2f, 1.83f + ahead);
            float up = 0f, load = 1e9f; y.Run(0.4f, () => { up = Mathf.Max(up, y.me.Body.position.y); load = Mathf.Min(load, y.me.GetWheel(0).load + y.me.GetWheel(1).load); }); Vector3 p = y.me.Body.position;
            y.Run(3f, () => { Yard.Hands(0f, 1f, 0f); up = Mathf.Max(up, y.me.Body.position.y); load = Mathf.Min(load, y.me.GetWheel(0).load + y.me.GetWheel(1).load); });
            Console.WriteLine($"  bumper {N(ahead, "F2")} m ahead of its place: car lifted {N(up * 100f)} cm, front wheels at least {N(load, "F0")} N, moved {N((y.me.Body.position - p).magnitude)} m, {N(y.me.SpeedKmh)} km/h");
            UnityEngine.Object.DestroyImmediate(g);
        }
        Console.WriteLine($"{mine}: INTO A WALL, then reverse 2 s");
        foreach (float turn in new[] { 0f, 30f, 60f, 80f })
        {
            using var y = new Yard(mine); CarFactory.Block("Wall", Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 1f, 8f), new Vector3(30f, 2f, 0.4f), Quaternion.Euler(0f, turn, 0f), Layers.Building);
            y.Run(3f, () => Yard.Hands(0f, 1f, 0f)); Vector3 p = y.me.Body.position; float v = y.me.SpeedKmh;
            y.Run(2.5f, () => Yard.Hands(0f, 0f, 1f)); Console.WriteLine($"  wall turned {N(turn, "F0")}: {N(v)} km/h after 3 s of gas, then {N((y.me.Body.position - p).magnitude)} m back");
        }
        return 0;
    }
}
