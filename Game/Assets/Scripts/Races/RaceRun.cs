using System.Collections.Generic;
using UnityEngine;

/// One race while it runs: who is where, the gates of light, the places and the times. Knows nothing of the scene.
public class RaceRun
{
    /// Metres from the start of the course to the line that starts and ends the race. The cars stand before it.
    public const float Line = 34f;
    /// A race that ends somewhere else has this much road behind the finish, to slow down.
    public const float RunOut = 110f;
    const float Wide = 7f, Away = 30f;              // metres beside the road: still through the gate; no longer on the course
    /// Seconds away from the course after which he is out.
    public const float Patience = 15f;

    public class Racer
    {
        public string name; public CarSpec car; public bool player;
        public float metres;                        // from the start of the course, with all laps
        public float time = -1f;                    // when he arrived, -1 = not yet
        public bool gone;                           // given up, or the car is broken
        public int place;
        public bool Home => time >= 0f;
    }

    public readonly RacePlan plan; public readonly RaceCourse course;
    public readonly List<Racer> all = new List<Racer>(6);
    public Racer Me { get; private set; }
    public bool Running { get; private set; }
    public float Time { get; private set; }
    public float Finish { get; }
    public int Laps => Mathf.Max(1, plan.laps);
    /// The lap the player drives now, 1 ..
    public int Lap => plan.laps < 2 ? 1 : Mathf.Clamp(1 + Mathf.FloorToInt((Me.metres - Line) / course.Length), 1, Laps);
    /// Metres of every gate from the first one after the start to the finish line.
    public readonly float[] gates;
    /// The gate he has to drive through next.
    public int Next { get; private set; }
    public bool LastGate => Next == gates.Length - 1;
    /// Seconds since he left the course, and since he began to drive back along it.
    public float Lost { get; private set; }
    public float Wrong { get; private set; }

    public RaceRun(RacePlan plan, RaceCourse course)
    {
        this.plan = plan; this.course = course;
        Finish = plan.laps > 0 ? plan.laps * course.Length + Line : course.Length - RunOut;
        gates = Gates(course, plan.laps, Finish);
    }

    /// Where car number k stands before the start: two in a row, the later ones behind them. side: metres beside the line of the course.
    public static float Grid(RaceCourse c, int k, out float side)
    {
        float s = Line - 7f - k * 5.2f; int i = c.Near(s); float middle = (c.right[i] - c.left[i]) * 0.5f, half = Mathf.Min(2.1f, (c.right[i] + c.left[i]) * 0.5f);
        side = middle + (k % 2 == 0 ? -half : half); return s;
    }

    public Racer Add(string name, CarSpec car, float metres, bool player = false) { var r = new Racer { name = name, car = car, metres = metres, player = player }; all.Add(r); if (player) Me = r; r.place = all.Count; return r; }

    public void Go() { Running = true; Time = 0f; Next = 0; }

    /// A gate behind every real bend and on long straights between them, so that the way is clear and nobody takes a short cut.
    static float[] Gates(RaceCourse c, int laps, float finish)
    {
        const float Close = 90f, Far = 260f; var one = new List<float>(); float end = laps > 0 ? c.Length : finish, gap = c.Length / c.Count, last = Line;
        float calm = 0f; bool bent = false;
        for (float s = Line + gap; s < end + (laps > 0 ? Line : 0f) - Close * 0.6f; s += gap)
        {
            if (Mathf.Abs(c.bend[c.Near(s)]) > 1f / 70f) { bent = true; calm = 0f; } else calm += gap;
            if (bent && calm > 16f && s - last > Close || s - last > Far) { if (s - last > Far || bent) { one.Add(s); last = s; } bent = false; }
        }
        var all = new List<float>();
        for (int lap = 0; lap < Mathf.Max(1, laps); lap++) { foreach (float g in one) all.Add(g + lap * c.Length); if (lap < laps - 1) all.Add(Line + (lap + 1) * c.Length); }
        all.Add(finish); return all.ToArray();
    }

    /// One moment of the race. The others tell their metres themselves before it.
    public void Step(float dt, Vector3 at, Vector3 speed)
    {
        if (!Running) return;
        Time += dt;
        foreach (var r in all) if (!r.player && !r.Home && !r.gone && r.metres >= Finish) r.time = Time;
        if (!Me.Home && !Me.gone) Watch(dt, at, speed);
        Rank();
    }

    void Watch(float dt, Vector3 at, Vector3 speed)
    {
        float from = Next > 0 ? gates[Next - 1] : 0f, to = gates[Next], s = course.Between(at, from - 40f, to + 40f, out float side); int i = course.Near(s);
        float beside = Mathf.Max(0f, Mathf.Max(-course.left[i] - side, side - course.right[i]));
        Me.metres = Mathf.Clamp(s, from, to);
        if (s >= to && s < to + 36f && beside < Wide)
        {
            Me.metres = s; if (LastGate) { Me.time = Time; Me.metres = Finish; } else Next++;
        }
        Lost = beside > Away ? Lost + dt : 0f;
        Wrong = Lost <= 0f && Vector3.Dot(speed, course.way[i]) < -2.5f ? Wrong + dt : 0f;
        if (Lost > Patience) Me.gone = true;
    }

    /// Home first, then who is further, those who gave up last.
    void Rank()
    {
        for (int i = 1; i < all.Count; i++) for (int j = i; j > 0 && Before(all[j], all[j - 1]); j--) (all[j], all[j - 1]) = (all[j - 1], all[j]);
        for (int i = 0; i < all.Count; i++) all[i].place = i + 1;
    }
    static bool Before(Racer a, Racer b) => a.Home != b.Home ? a.Home : a.Home ? a.time < b.time : a.gone != b.gone ? b.gone : a.metres > b.metres + 0.01f;

    /// The times of those who are still on the way when the player has arrived: as if they went on as fast as before.
    public float Expected(Racer r) => r.Home ? r.time : r.gone ? -1f : Time + (Finish - r.metres) / Mathf.Max(6f, (r.metres - Line) / Mathf.Max(5f, Time));

    /// A racer who is behind hurries, one who is far in front takes it easy: a race and no lonely drive.
    public float Hurry(Racer r) => 1f + Mathf.Clamp((Me.metres - r.metres) / 900f, -plan.ease, 0.05f);

    /// So'm for this place.
    public static long Prize(RacePlan p, int place) => place == 1 ? p.prize : place == 2 ? p.prize * 2 / 5 : place == 3 ? p.fee : 0;
}
