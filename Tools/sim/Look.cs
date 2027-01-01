// sim.sh look 17 19.5 22     how the city looks at these hours (DayLook.cs), as JSON for Tools/shade/city.js
using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

static class Look
{
    public static int Run(string[] hours)
    {
        Console.WriteLine("{" + string.Join(",\n", hours.Select(h => $"\"{h}\":{One(float.Parse(h, CultureInfo.InvariantCulture))}")) + "}");
        return 0;
    }

    /// sim.sh lamps <pack folder of city.py>: the light of all street lamps. Writes Lamps.raw (rgba, first row south) and Heads.raw (place, colour, size).
    public static int Lamps(string pack)
    {
        using var doc = System.Text.Json.JsonDocument.Parse(System.IO.File.ReadAllBytes(pack + "/pack.json")); var names = doc.RootElement.GetProperty("models").EnumerateArray().Select(m => m.GetProperty("name").GetString()).ToArray(); var map = new LampMap();
        foreach (var c in doc.RootElement.GetProperty("copies").EnumerateArray()) { float F(int i) => c[i].GetSingle(); map.Add(names[c[0].GetInt32()], new Vector3(F(1), F(2), F(3)), F(4)); }
        var ground = System.IO.File.Exists(pack + "/ground.raw") ? System.IO.File.ReadAllBytes(pack + "/ground.raw") : null;       // floats, 2048 x 2048 m from -1024, -1024
        float High(float x, float z) { int i = (int)(x + 1024f), k = (int)(z + 1024f); return ground == null || i < 0 || k < 0 || i > 2047 || k > 2047 ? 0f : BitConverter.ToSingle(ground, (k * 2048 + i) * 4); }
        var p = map.Picture(High); var b = new byte[p.Length * 4]; for (int i = 0; i < p.Length; i++) { b[4 * i] = p[i].r; b[4 * i + 1] = p[i].g; b[4 * i + 2] = p[i].b; b[4 * i + 3] = p[i].a; }
        var q = map.Nearest(); var n = new byte[q.Length * 4]; for (int i = 0; i < q.Length; i++) { n[4 * i] = q[i].r; n[4 * i + 1] = q[i].g; n[4 * i + 2] = q[i].b; n[4 * i + 3] = q[i].a; }
        System.IO.File.WriteAllBytes(pack + "/Near.raw", n); System.IO.File.WriteAllBytes(pack + "/Lamps.raw", b); System.IO.File.WriteAllBytes(pack + "/Heads.raw", map.heads.SelectMany(h => new[] { h.at.x, h.at.y, h.at.z, h.color.r, h.color.g, h.color.b, h.size }).SelectMany(BitConverter.GetBytes).ToArray());
        Console.WriteLine($"{map.heads.Count} lamps, brightest {map.light.Max():F2}"); return 0;
    }

    static string N(float v) => v.ToString("0.#####", CultureInfo.InvariantCulture);
    static string V(params float[] v) => "[" + string.Join(",", v.Select(N)) + "]";
    static string C(Color c, float a = 1f) => V(c.r, c.g, c.b, a);

    /// The same numbers that DayLight.cs gives to the shaders.
    static string One(float hour)
    {
        var k = DayLook.At(hour);
        var globals = string.Join(",", DayGlobals.Of(k).Select(g => $"\"{g.name}\":{V(g.value.x, g.value.y, g.value.z, g.value.w)}"));
        return $"{{\"sun\":{V(k.light.x, k.light.y, k.light.z)},\"sunColor\":{C(k.lightColor)},\"sky\":{C(k.above)},\"equator\":{C(k.around)},\"below\":{C(k.below)},\"fog\":{C(k.fog)},\"density\":{N(k.haze)}," +
               $"\"exposure\":{N(k.exposure)},\"mirror\":[1,1,1],\"sunOpen\":{N(k.open)},\"skyValues\":{{{string.Join(",", DayGlobals.Sky(k).Select(g => $"\"{g.name}\":{V(g.value.x, g.value.y, g.value.z, g.value.w)}"))}}},\"globals\":{{{globals}}}}}";
    }
}
