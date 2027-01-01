using System.Collections.Generic;
using UnityEngine;

/// One street race of the night: where it goes, what it costs and what it brings. Money in so'm.
public class RacePlan
{
    public string id, name, text;
    public Vector3[] through;            // the first place is the start
    public int laps = 1;                 // 0 = from one end to the other
    public long fee, prize;
    /// How good the others are: 1 = as fast as their cars can be driven.
    public float skill;
    /// How likely it is that somebody calls the police. early: they come during the race, else when it is over.
    public float police; public bool early;
    /// How much slower the others get when the player falls behind: 0.1 = a tenth.
    public float ease = 0.1f;
}

/// The races of the city. All names are invented.
public static class Races
{
    static Vector3 P(float x, float z) => new Vector3(x, 0f, z);

    public static readonly RacePlan[] All =
    {
        new RacePlan { id = "xiyobon", name = "Xiyobon aylanasi", text = "Markaz atrofida qisqa aylana, faqat o‘ngga burilasiz", laps = 3, fee = 1000000, prize = 6000000, skill = 0.80f, police = 0.2f, ease = 0.18f,
            through = new[] { P(6f, 128f), P(120f, 343f), P(236f, 250f), P(170f, 112f) } },
        new RacePlan { id = "chilonzor", name = "Chilonzor kechasi", text = "Keng ko‘chalar va to‘rtta keskin burilish", laps = 2, fee = 3000000, prize = 18000000, skill = 0.87f, police = 0.4f, ease = 0.14f,
            through = new[] { P(-90f, -243f), P(-350f, -250f), P(-600f, -390f), P(-658f, -540f), P(-540f, -617f), P(-300f, -602f), P(-80f, -590f), P(6f, -510f), P(6f, -350f) } },
        new RacePlan { id = "halqa", name = "Halqa yo‘li", text = "Butun halqa bo‘ylab, eng yuqori tezlik", laps = 1, fee = 8000000, prize = 45000000, skill = 0.93f, police = 0.6f, early = true, ease = 0.10f,
            through = new[] { P(150f, -782f), P(450f, -788f), P(908f, -400f), P(908f, 0f), P(908f, 350f), P(700f, 808f), P(-100f, 808f), P(-700f, 808f), P(-912f, 450f), P(-912f, 100f), P(-912f, -250f), P(-912f, -620f), P(-500f, -832f), P(-200f, -805f) } },
        new RacePlan { id = "tungi", name = "Tungi Toshkent", text = "Shahar bo‘ylab bir marta: uchta prospekt, xiyobon va halqa", laps = 0, fee = 15000000, prize = 90000000, skill = 0.98f, police = 0.8f, early = true, ease = 0.07f,
            through = new[] { P(-820f, -20f), P(-380f, -50f), P(-130f, -22f), P(0f, -78f), P(160f, 100f), P(560f, 170f), P(908f, 350f), P(560f, 557f), P(120f, 563f), P(-6f, 450f), P(-6f, 140f), P(-130f, -14f), P(-380f, -42f), P(-484f, -140f), P(-600f, -390f), P(-800f, -470f) } },
    };

    /// They race at night, when the streets are empty.
    public const float From = 20f, Until = 5.5f;
    public static bool Open(float hour) => hour >= From || hour < Until;

    public static RacePlan Of(string id) { foreach (var r in All) if (r.id == id) return r; return null; }
    /// The race that starts at this place of the map.
    public static RacePlan At(RoadNetwork.Poi p) { foreach (var r in All) if (p.type == PoiType.Race && r.name == p.name) return r; return null; }

    /// Where a driver stops to join: at the right edge of the road, a little behind the line. Put on the map together with the other places of the city.
    public static List<RoadNetwork.Poi> Places(RoadNetwork net)
    {
        var all = new List<RoadNetwork.Poi>(); var routes = new LaneRoute(net);
        foreach (var r in All)
        {
            var c = RaceCourse.Make(net, routes, r.through, r.laps > 0); if (c == null) continue;
            int i = c.Near(Stop); all.Add(new RoadNetwork.Poi { name = r.name, type = PoiType.Race, pos = c.Point(Stop, c.right[i]), yaw = Mathf.Atan2(c.way[i].x, c.way[i].z) * Mathf.Rad2Deg });
        }
        return all;
    }
    const float Stop = 10f;
}
