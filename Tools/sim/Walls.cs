// sim measure walls [car]: does the player's car get off a wall again? In numbers.
using System;
using System.Linq;
using UnityEngine;

static class Walls
{
    static string N(float f, string k = "F1") => f.ToString(k, System.Globalization.CultureInfo.InvariantCulture);

    /// A long wall along z whose face is x = 0; the car stands left of it and looks at it under this angle (0 = along the wall), gap metres away.
    static void Stand(Yard y, float angle, float gap, bool tail = false)
    {
        var b = y.me.Rig.bounds; Quaternion q = Quaternion.Euler(0f, angle, 0f); float far = -1e9f;
        foreach (float x in new[] { b.min.x, b.max.x }) foreach (float z in new[] { b.min.z, b.max.z }) far = Mathf.Max(far, (q * new Vector3(x, 0f, z)).x);
        y.me.Teleport(new Vector3(-far - gap, 0.03f, 0f), q);
    }

    static GameObject Wall(Vector3 at, Vector3 size) { var g = new GameObject("Wall") { layer = Layers.Building }; g.AddComponent<BoxCollider>().size = size; g.transform.position = at; return g; }

    public static int Run(string[] a)
    {
        foreach (string mine in a.Length > 0 ? a : new[] { "nexia2", "damas", "tracker" })
        {
            Console.WriteLine($"{mine}: NOSE ON THE WALL, gas held 3 s             metres moved (speed at the end, km/h; turned, degrees)");
            foreach (float angle in new[] { 0f, 10f, 20f, 30f, 45f, 60f, 90f })
            {
                string line = $"  {angle,3:F0} deg ";
                foreach (var (name, steer) in new[] { ("straight", 0f), ("half away", -0.5f), ("away", -1f), ("towards", 0.6f) })
                {
                    using var y = new Yard(mine); var w = Wall(new Vector3(0.5f, 1.5f, 0f), new Vector3(1f, 3f, 200f)); Stand(y, angle, 0.01f); y.Run(0.3f, () => Yard.Hands(0f, 0f, 0f));
                    Vector3 p = y.me.Body.position; y.Run(3f, () => Yard.Hands(steer, 1f, 0f));
                    line += $" | {name,-9} {N((y.me.Body.position - p).magnitude),5} ({N(y.me.SpeedKmh, "F0"),2}; {N(Mathf.DeltaAngle(angle, y.me.transform.eulerAngles.y), "F0"),4})"; UnityEngine.Object.DestroyImmediate(w);
                }
                Console.WriteLine(line);
            }
            Console.WriteLine($"{mine}: DRIVES INTO THE WALL, gas held on 3 s after it");
            foreach (float kmh in new[] { 15f, 40f, 70f })
                foreach (float angle in new[] { 5f, 15f, 30f, 45f })
                {
                    string line = $"  {kmh,3:F0} km/h {angle,3:F0} deg ";
                    foreach (var (name, steer) in new[] { ("straight", 0f), ("away", -1f), ("towards", 0.6f) })
                    {
                        using var y = new Yard(mine); var w = Wall(new Vector3(0.5f, 1.5f, 0f), new Vector3(1f, 3f, 400f)); Stand(y, angle, 1.5f); y.me.Roll(y.me.transform.forward * (kmh / 3.6f)); bool hit = false; Vector3 p = default; float at = 0f, still = 0f, most = 0f;
                        Action<CarImpact> h = i => { if (!hit) { hit = true; p = y.me.Body.position; at = y.time; } }; y.me.Impact += h;
                        y.Run(4.5f, () => { Yard.Hands(steer * (hit ? 1f : 0f), 1f, 0f); if (hit && y.time < at + 3f) { still = y.me.SpeedKmh < 2f ? still + DriveBench.Dt : 0f; most = Mathf.Max(most, still); } });
                        line += $" | {name,-9} {N((y.me.Body.position - p).magnitude),5} (stood {N(most)} s, {N(y.me.SpeedKmh, "F0"),2} km/h)"; UnityEngine.Object.DestroyImmediate(w);
                    }
                    Console.WriteLine(line);
                }
            Console.WriteLine($"{mine}: PRESSED AGAINST IT FOR 2 s, then reverse 3 s; metres");
            string r = "  ";
            foreach (float angle in new[] { 0f, 10f, 30f, 60f, 90f })
                foreach (float steer in new[] { 0f, 1f })
                {
                    using var y = new Yard(mine); var w = Wall(new Vector3(0.5f, 1.5f, 0f), new Vector3(1f, 3f, 200f)); Stand(y, angle, 0.01f); y.Run(2f, () => Yard.Hands(0f, 1f, 0f));
                    Vector3 p = y.me.Body.position; y.Run(3f, () => Yard.Hands(steer, 0f, 1f)); r += $"{angle:F0} deg{(steer > 0f ? " turned" : "")} {N((y.me.Body.position - p).magnitude)}  "; UnityEngine.Object.DestroyImmediate(w);
                }
            Console.WriteLine(r);
            // Wall on the right, another one in front: only backwards.
            {
                using var y = new Yard(mine); var w = Wall(new Vector3(0.5f, 1.5f, 0f), new Vector3(1f, 3f, 200f)); Stand(y, 0f, 0.02f); var f = Wall(new Vector3(-5f, 1.5f, y.me.Rig.bounds.max.z + 0.52f), new Vector3(10f, 3f, 1f));
                y.Run(1.5f, () => Yard.Hands(0f, 1f, 0f)); Vector3 p = y.me.Body.position; y.Run(3f, () => Yard.Hands(0f, 0f, 1f)); float straight = (y.me.Body.position - p).magnitude;
                Stand(y, 0f, 0.02f); y.Run(1.5f, () => Yard.Hands(0f, 1f, 0f)); p = y.me.Body.position; y.Run(3f, () => Yard.Hands(1f, 0f, 1f));
                Console.WriteLine($"  in a corner: backwards {N(straight)} m, turned {N((y.me.Body.position - p).magnitude)} m"); UnityEngine.Object.DestroyImmediate(w); UnityEngine.Object.DestroyImmediate(f);
            }
        }
        return 0;
    }
}
