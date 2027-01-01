using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The other drivers of the street races, with the real physics of their cars on the real courses. The ground is flat and the houses are missing.
public class RaceDriverTests
{
    const float Dt = 0.02f;

    class Lap { public float time, beside, over, slow = 999f, fast, ideal; public int backs; public List<string> log = new List<string>(); }

    static CarSpec Spec(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }

    static Lap Drive(string race, string car, float skill, float most = 400f)
    {
        var course = RaceCourseTests.Course(race); var plan = Races.Of(race); var lap = new Lap();
        using var b = new DriveBench(car);
        var him = new RaceDriver("A", course, b.spec, skill, 0f) { go = true };
        b.Place(Flat(course.at[0]), Yaw(course.way[0])); b.car.Driver = him;
        b.Add(Spec("nexia2"), new Vector3(0f, 0f, 1150f), 0f, null);                       // as long as there is a second car, the bench does not carry the first one back to the middle
        float goal = plan.laps > 0 ? course.Length : course.Length - RaceRun.RunOut; int print = 0;
        while (him.Metres < goal && lap.time < most)
        {
            b.Step(); lap.time += Dt; float v = b.car.ForwardSpeed; lap.fast = Mathf.Max(lap.fast, v); if (lap.time > 4f) lap.slow = Mathf.Min(lap.slow, v);
            int i = course.Near(him.Metres); float out_ = Mathf.Max(-course.left[i] - him.Side, him.Side - course.right[i]);
            lap.beside = Mathf.Max(lap.beside, Mathf.Abs(him.Side)); lap.over = Mathf.Max(lap.over, out_);
            if (out_ > 1.2f && print < 12 && lap.time > 0.5f && (int)(lap.time / Dt) % 10 == 0) { print++; lap.log.Add($"   {race} {car} {lap.time:0.0} s at {him.Metres:0} m {course.at[i]}: {out_:0.0} m too far {(him.Side > 0 ? "right" : "left")}, {v * 3.6f:0} km/h, allowed {him.PaceAt(him.Metres) * 3.6f:0}, bend {course.bend[i]:0.000}"); }
        }
        return lap;
    }

    static Vector3 Flat(Vector3 p) => new Vector3(p.x, 0f, p.z);
    static float Yaw(Vector3 w) => Mathf.Atan2(w.x, w.z) * Mathf.Rad2Deg;

    [TestCase("xiyobon", "nexia2")] [TestCase("xiyobon", "damas")] [TestCase("xiyobon", "zeekr")] [TestCase("chilonzor", "cobalt")] [TestCase("chilonzor", "malibu2")] [TestCase("tungi", "nexia2")] [TestCase("tungi", "tesla")] [TestCase("halqa", "spark")] [TestCase("halqa", "zeekr")]
    public void HeStaysOnTheRoad(string race, string car)
    {
        foreach (float skill in new[] { 0.8f, 1f })
        {
            var l = Drive(race, car, skill); var c = RaceCourseTests.Course(race);
            System.Console.WriteLine($"{race} {car} skill {skill}: {l.time:0.0} s, {c.Length / l.time * 3.6f:0} km/h on average, {l.slow * 3.6f:0} to {l.fast * 3.6f:0} km/h, {l.over:0.00} m over the edge");
            foreach (var t in l.log) System.Console.WriteLine(t);
            Assert.Less(l.time, 399f, "never arrived"); Assert.Less(l.over, 0.8f, "he leaves the road");
        }
    }

    // ------------------------------------------------------------------ all of them together
    class Field
    {
        public RaceCourse course; public DriveBench bench; public List<RaceDriver> who = new List<RaceDriver>(); public List<CarController> cars = new List<CarController>(); public List<float> done = new List<float>();
        public float hardest, over; public int touches, passes, stuck; public List<string> log = new List<string>();
    }

    /// Metres between two cars seen from above, less than 0 = they stand in each other.
    static float Apart(CarController a, CarController b)
    {
        Vector3 d = b.transform.position - a.transform.position; d.y = 0f; if (d.sqrMagnitude > 64f) return 9f; float most = -9f;
        foreach (var n in new[] { a.transform.forward, a.transform.right, b.transform.forward, b.transform.right })
            most = Mathf.Max(most, Mathf.Abs(Vector3.Dot(d, n)) - Half(a, n) - Half(b, n));
        return most;
    }
    static float Half(CarController c, Vector3 n) => Mathf.Abs(Vector3.Dot(c.transform.forward, n)) * c.Spec.size.z * 0.5f + Mathf.Abs(Vector3.Dot(c.transform.right, n)) * c.Spec.size.x * 0.5f;

    /// The slowest stands in front, as it is when the player starts from behind. others: cars that stand or drive there.
    static Field Start(string race, (string car, float skill)[] them, System.Action<Field> more = null)
    {
        var f = new Field { course = RaceCourseTests.Course(race) }; f.bench = new DriveBench(them[0].car); Nobody();
        for (int k = 0; k < them.Length; k++)
        {
            float s = RaceRun.Grid(f.course, k, out float side); var at = Flat(f.course.Point(s, side)); float yaw = Yaw(f.course.way[f.course.Near(s)]);
            CarController c; if (k == 0) { c = f.bench.car; f.bench.Place(at, yaw); } else c = f.bench.Add(Spec(them[k].car), at, yaw, null);
            if (k > 0) c.Machine.SetIgnition(true, true);
            var d = new RaceDriver(them[k].car + k, f.course, c.Spec, them[k].skill, s); c.Driver = d; f.who.Add(d); f.cars.Add(c); f.done.Add(-1f); CarRegistry.Add(c);
        }
        more?.Invoke(f); return f;
    }

    static void Race(Field f, float goal, float most)
    {
        int n = f.who.Count; var before = new bool[n, n]; var v = new Vector3[n]; var all = new List<CarController>(f.cars); foreach (var o in f.bench.others) if (!all.Contains(o)) all.Add(o);
        for (int i = 0; i < n; i++) for (int j = 0; j < n; j++) before[i, j] = f.who[i].Metres > f.who[j].Metres; var near = new HashSet<(int, int)>(); var off = new bool[n]; var speed = new Vector3[all.Count]; int lines = 0;
        float t = 0f; for (; t < 1.5f; t += Dt) f.bench.Step(); foreach (var d in f.who) d.go = true;
        for (t = 0f; t < most; t += Dt)
        {
            for (int i = 0; i < all.Count; i++) speed[i] = all[i].Body.linearVelocity;
            f.bench.Step(); bool every = true;
            for (int i = 0; i < n; i++)
            {
                var d = f.who[i]; if (f.done[i] < 0f && d.Metres >= goal) { f.done[i] = t; d.home = true; } every &= f.done[i] >= 0f; if (d.Held > 3f) f.stuck++;
                int p = f.course.Near(d.Metres); float out_ = Beside(f.cars[i].transform.position); f.over = Mathf.Max(f.over, out_);
                if (out_ > 0.5f && !off[i]) f.log.Add($"   {t:0.0} s at {d.Metres:0} m: {d.name} leaves the road on the {(d.Side > 0 ? "right" : "left")}, {speed[i].magnitude * 3.6f:0} km/h, pace {d.PaceAt(d.Metres) * 3.6f:0}, bend {f.course.bend[p]:0.000}, {out_:0.0} m beside the lanes"); off[i] = out_ > 0.5f || off[i] && out_ > 0f;
                for (int j = 0; j < n; j++) if (d.Metres > f.who[j].Metres + 3f && !before[i, j]) { before[i, j] = true; before[j, i] = false; if (t > 2f) f.passes++; }
            }
            for (int i = 0; i < n; i++) for (int j = i + 1; j < all.Count; j++)
            {
                float a = Apart(all[i], all[j]); if (a > 0.3f) { near.Remove((i, j)); continue; }
                if (a > 0.02f || !near.Add((i, j))) continue;
                float hit = (speed[i] - speed[j]).magnitude; f.touches++; f.hardest = Mathf.Max(f.hardest, hit);
                if (lines++ < 14) f.log.Add($"   {t:0.0} s at {f.who[i].Metres:0} m: {f.who[i].name} ({speed[i].magnitude * 3.6f:0} km/h) touches {(j < n ? f.who[j].name : all[j].Spec.id)} ({speed[j].magnitude * 3.6f:0} km/h), {hit * 3.6f:0} km/h between them ({Vector3.Dot(speed[i] - speed[j], all[j].transform.forward) * 3.6f:0} along), {f.who[i].Side:0.0}{(j < n ? $" and {f.who[j].Side:0.0}" : "")} beside the line, bend {f.course.bend[f.course.Near(f.who[i].Metres)]:0.000}");
            }
            if (every) break;
        }
    }

    static readonly List<int> lanes = new List<int>();
    /// Metres that the middle of a car at this place is outside of every lane of the city. More than 0 = half of the car is beside the road.
    static float Beside(Vector3 p)
    {
        var net = RaceCourseTests.City(); net.LanesNear(p, 12f, lanes); float least = 144f;
        foreach (int i in lanes) least = Mathf.Min(least, net.lanes[i].Project(new Vector3(p.x, net.lanes[i].points[0].y, p.z), out _));
        return Mathf.Sqrt(least) - 1.75f;
    }

    static void Nobody() { for (int i = CarRegistry.All.Count - 1; i >= 0; i--) CarRegistry.Remove(CarRegistry.All[i]); }

    static void Tell(string title, Field f)
    {
        var s = new System.Text.StringBuilder(title + ":"); for (int i = 0; i < f.who.Count; i++) s.Append($"  {f.who[i].name} {f.done[i]:0.0} s");
        System.Console.WriteLine(s + $";  {f.passes} passed, {f.touches} touches, hardest {f.hardest * 3.6f:0} km/h, {f.over:0.00} m over the edge, stuck {f.stuck * Dt:0.0} s"); foreach (var l in f.log) System.Console.WriteLine(l);
    }

    /// Somebody on his way home: follows the lanes of the city and never brakes.
    class Homely
    {
        public CarController car; public int lane; public float s, speed; public System.Random dice;
        public void Step(RoadNetwork net)
        {
            var l = net.lanes[lane]; s += speed * Dt;
            while (s > l.length) { s -= l.length; if (l.next.Length == 0) { s = 0f; break; } lane = l.next[dice.Next(l.next.Length)]; l = net.lanes[lane]; }
            l.Sample(s, out var p, out var d); car.transform.SetPositionAndRotation(Flat(p), Quaternion.LookRotation(Flat(d))); car.Body.position = car.transform.position; car.Body.rotation = car.transform.rotation;
        }
    }

    [TestCase("xiyobon", 1)] [TestCase("chilonzor", 2)] [TestCase("tungi", 3)] [TestCase("halqa", 4)]
    public void TheyGetThroughTheTraffic(string race, int seed)
    {
        var net = RaceCourseTests.City(); var dice = new System.Random(seed); var slow = new List<Homely>();
        var f = Start(race, new[] { ("nexia2", 0.84f), ("cobalt", 0.9f), ("gentra", 0.95f) }, g =>
        {
            foreach (string id in new[] { "spark", "nexia1", "damas", "matiz", "cobalt", "lacetti", "tracker", "nexia3", "spark", "damas" })
            {
                // One in two drives where they race, the others come from the side streets.
                var near = new List<int>(); net.LanesNear(g.course.at[60 + dice.Next(g.course.Count - 90)], 30f, near); int lane = near[dice.Next(near.Count)];
                var c = g.bench.Add(Spec(id), new Vector3(0f, 0f, 1150f + slow.Count * 20f), 0f, null); c.Simulated = false; CarRegistry.Add(c);
                slow.Add(new Homely { car = c, lane = lane, s = net.lanes[lane].length * 0.3f, speed = 8f + (float)dice.NextDouble() * 6f, dice = dice });
            }
        });
        f.bench.each = () => { foreach (var h in slow) h.Step(net); };
        try { Race(f, race == "tungi" ? f.course.Length - RaceRun.RunOut : f.course.Length + RaceRun.Line, 420f); Tell(race + " in traffic", f); }
        finally { Nobody(); f.bench.Dispose(); }
        foreach (float d in f.done) Assert.Greater(d, 0f, "somebody never arrived");
    }

    [TestCase("xiyobon")] [TestCase("chilonzor")] [TestCase("tungi")]
    public void FiveOfThemRaceWithoutCrashes(string race)
    {
        var f = Start(race, new[] { ("nexia2", 0.84f), ("cobalt", 0.84f), ("lacetti", 0.88f), ("gentra", 0.92f), ("malibu2", 0.95f) });
        try { float goal = race == "tungi" ? f.course.Length - RaceRun.RunOut : f.course.Length * (race == "xiyobon" ? 2f : 1f) + RaceRun.Line; Race(f, goal, 420f); Tell(race, f); }
        finally { Nobody(); f.bench.Dispose(); }
        foreach (float d in f.done) Assert.Greater(d, 0f, "somebody never arrived");
        Assert.Greater(f.passes, 0, "nobody was overtaken"); Assert.Less(f.hardest, 7f, "a hard crash"); Assert.Less(f.stuck * Dt, 6f);
        Assert.Less(f.over, 1.3f, "somebody left the road");      // metres beside it: after a push in a bend, the pavement is wider
    }
}
