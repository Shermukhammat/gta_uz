using UnityEngine;

/// Drives one car of a race: along the line of the course, as fast as the bends and his skill allow, and round everybody who is in the way.
public class RaceDriver : ICarDriver, IHelpedDriver
{
    public readonly string name;
    public readonly RaceCourse course;
    /// false = he waits at the start with his foot on the brake.
    public bool go;
    /// He has arrived and goes on quietly.
    public bool home;
    /// A little more or less than he can do, so that nobody drives alone: 0.9 .. 1.06.
    public float hurry = 1f;
    /// Metres from the start line, with all laps. Less than 0 = still before it.
    public float Metres { get; private set; }
    /// Metres beside the line, + = right.
    public float Side { get; private set; }
    /// Seconds without getting on.
    public float Held { get; private set; }

    public float Help { get; private set; }
    public float Asked { get; private set; }

    const float LookNear = 2.5f, LookOn = 0.2f;        // he steers towards a place this many metres ahead, and a fifth of a second of driving more
    readonly float[] pace; readonly float reach, sideways, brakes;
    float off, offWanted, limit = 99f, nextLook, backing, turn, wanted;

    /// skill: 1 = as fast as this car can be driven. start: where it stands, metres from the start line (less than 0 = before it).
    public RaceDriver(string name, RaceCourse course, CarSpec car, float skill, float start)
    {
        this.name = name; this.course = course; Metres = start; Help = 0.85f;
        float grip = 9.81f * car.grip * Mathf.Lerp(1f, CarDynamics.HelpFor(car), Help), tips = 9.81f * (car.trackFront + car.trackRear) * 0.25f / car.cogHeight;      // a narrow high car falls over before it slides
        sideways = Mathf.Min(grip * 0.74f, tips * 0.86f) * skill * skill; brakes = 8.5f * Mathf.Lerp(0.6f, 1f, skill);
        pace = course.Pace(sideways, brakes, 90f);
        reach = car.size.z * 0.5f;
    }

    /// Put somewhere else on the line: after a crash, out of sight.
    public void Move(float metres) { Metres = metres; off = offWanted = 0f; Held = 0f; backing = 0f; }

    public float PaceAt(float metres) => pace[course.Near(metres)] * hurry;

    public CarInput Read(ICar c, float dt)
    {
        Vector3 me = c.transform.position, f = c.transform.forward; f.y = 0f; f.Normalize(); float v = c.ForwardSpeed;
        Metres = course.Along(me, Metres + Mathf.Max(0f, v) * dt, out float side); Side = side; Asked = 0f;
        if (!go) { Held = 0f; off = offWanted = side; return new CarInput { brake = v > 0.3f ? 1f : 0f, handbrake = true }; }

        if ((nextLook -= dt) <= 0f) { nextLook = 0.1f; Look(c, me, v); }
        off = Mathf.MoveTowards(off, offWanted, (1.6f + Mathf.Abs(v) * 0.07f) * dt);

        // Along the circle that leads to a place ahead on his line.
        float look = Mathf.Clamp(LookNear + v * LookOn, 4.5f, 28f); Vector3 to = course.Point(Metres + look, off) - me; to.y = 0f;
        float angle = Vector3.SignedAngle(f, to, Vector3.up), far = Mathf.Max(3f, to.magnitude);
        float wheel = Mathf.Abs(angle) > 90f ? Mathf.Sign(angle) * c.Spec.maxSteer : Mathf.Atan(2f * c.Spec.wheelbase * Mathf.Sin(angle * Mathf.Deg2Rad) / far) * Mathf.Rad2Deg;

        if (backing > 0f) { backing -= dt; return new CarInput { brake = v < 1f ? 0.8f : 1f, steer = turn }; }
        Held = Mathf.Abs(v) < 0.8f && wanted > 1.5f ? Held + dt : Mathf.Max(0f, Held - dt * 2f);
        if (Held > 1.3f && Mathf.Repeat(Held, 3.2f) > 1.3f && Mathf.Repeat(Held - dt, 3.2f) <= 1.3f) { backing = 1.5f; turn = angle > 0f ? -1f : 1f; }

        Asked = Mathf.Clamp(wheel, -c.Spec.maxSteer, c.Spec.maxSteer);
        float want = Mathf.Min(Mathf.Min(PaceAt(Metres + Mathf.Max(0f, v) * 0.1f), limit), Inside(v));
        if (home) want = Mathf.Min(want, 13f);
        if (Mathf.Abs(angle) > 60f) want = Mathf.Min(want, 6f);                                     // he stands across the road
        wanted = want; if (want < 1f && v < 1.5f) return new CarInput { steer = Asked / c.Spec.maxSteer, brake = v > 0.3f ? 0.6f : 0f, handbrake = true };
        float gap = want - v, soon = Mathf.Min(want, PaceAt(Metres + 4f + Mathf.Max(0f, v) * 0.2f)), slow = (v * v - soon * soon) / (2f * 8f);      // m/s2 he has to lose: not only what he is too fast now
        return new CarInput { steer = Asked / c.Spec.maxSteer, throttle = gap > 0f ? Mathf.Clamp(gap / 1.6f, 0.12f, 1f) : 0f, brake = gap < -0.3f ? Mathf.Clamp01(slow / 9f) : 0f };
    }

    /// Beside the line on the inner side of a bend the circle is smaller: how fast may he come there?
    float Inside(float v)
    {
        if (Mathf.Abs(off) < 0.4f) return 99f;
        float most = 99f, far = 8f + v * v / (2f * brakes);
        for (float d = 0f; d < far; d += RaceCourse.Gap * 1.5f)
        {
            float b = course.bend[course.Near(Metres + d)], tight = b * off; if (tight < 0.02f) continue;
            float u = sideways * Mathf.Max(0.3f, 1f - tight) / Mathf.Abs(b); most = Mathf.Min(most, Mathf.Sqrt(u + 2f * brakes * d));
        }
        return most * hurry;
    }

    // ------------------------------------------------------------------ the others
    const int Most = 10;
    readonly float[] whereFrom = new float[Most], whereTo = new float[Most], howFar = new float[Most], howFast = new float[Most];

    /// Who is in the way, and on which side is there room?
    void Look(ICar me, Vector3 at, float v)
    {
        int n = 0; Vector3 w = course.way[course.Near(Metres)]; float see = 14f + Mathf.Max(0f, v) * 1.7f;
        float lo = -99f, hi = 99f; bool beset = false;
        for (float m = 0f; m <= Mathf.Max(12f, v * 1.2f); m += RaceCourse.Gap) { int p = course.Near(Metres + m); lo = Mathf.Max(lo, -course.left[p]); hi = Mathf.Min(hi, course.right[p]); }      // the room he has for the next second
        if (lo > hi) lo = hi = 0f; float left = lo, right = hi, after = 99f;
        foreach (var c in CarRegistry.All)
        {
            if (c == me || !c.Alive() || n >= Most) continue;
            Vector3 d = c.transform.position - at; if (Mathf.Abs(d.y) > 4f || d.x * d.x + d.z * d.z > see * see) continue;
            float ahead = d.x * w.x + d.z * w.z; if (ahead < -18f) continue;
            float s = course.Along(c.transform.position, Metres + ahead, out float beside, 5); ahead = s - Metres; if (Mathf.Abs(beside) > 14f) continue;
            Vector3 cw = course.way[course.Near(s)], cr = new Vector3(cw.z, 0f, -cw.x), u = c.Simulated && c.Body ? c.Body.linearVelocity : c.transform.forward * c.ForwardSpeed;
            float along = Vector3.Dot(u, cw), across = Vector3.Dot(u, cr), closing = v - along, length = reach + c.Spec.size.z * 0.5f + 0.6f;
            if (ahead > length + 3f && closing < 0.6f) continue;                                     // he is not slower
            float t = Mathf.Clamp((ahead - length) / Mathf.Max(0.8f, closing), 0f, 2.5f), half = Mathf.Abs(Vector3.Dot(c.transform.forward, cr)) * c.Spec.size.z * 0.5f + c.Spec.size.x * 0.5f + me.Spec.size.x * 0.5f + 0.35f;
            if (ahead < length)
            {
                // Beside him, or about to be: nobody moves over into the other.
                if (ahead < -length - Mathf.Max(0.5f, -closing * 0.7f)) continue;
                if (beside > Side) hi = Mathf.Min(hi, Mathf.Min(beside, beside + across * 0.3f) - half); else lo = Mathf.Max(lo, Mathf.Max(beside, beside + across * 0.3f) + half);
                if (ahead > -0.5f) after = Mathf.Min(after, Mathf.Max(3f, along - 2f));
                beset = true; continue;
            }
            float there = beside + across * t; whereFrom[n] = Mathf.Min(beside, there) - half; whereTo[n] = Mathf.Max(beside, there) + half;
            if (Mathf.Abs(across) > 3f) { whereFrom[n] = there - half; whereTo[n] = there + half; }        // he crosses the road: only where he will be then
            howFar[n] = ahead - length; howFast[n] = Mathf.Max(0f, along); n++;
        }
        limit = 99f; offWanted = 0f; if (n == 0 && !beset) return;
        float best = float.MaxValue, pick = float.NaN;
        if (lo > hi) { lo = hi = Mathf.Clamp((lo + hi) * 0.5f, left, right); limit = after; }      // no room for both of them: who is behind falls back
        for (int k = -3; k < 2 * n; k++)
        {
            float o = k == -3 ? 0f : k == -2 ? lo : k == -1 ? hi : k < n ? whereFrom[k] : whereTo[k - n]; if (o < lo - 0.01f || o > hi + 0.01f) continue;
            bool free = true; for (int j = 0; j < n && free; j++) free = o <= whereFrom[j] + 0.01f || o >= whereTo[j] - 0.01f;
            float cost = Mathf.Abs(o) + 0.6f * Mathf.Abs(o - off); if (free && cost < best) { best = cost; pick = o; }
        }
        offWanted = float.IsNaN(pick) ? Mathf.Clamp(off, lo, hi) : pick;
        // Whoever is still in front of him now, before he has moved aside, or because there is no room: not into his boot.
        for (int j = 0; j < n; j++)
            if (Side > whereFrom[j] && Side < whereTo[j]) limit = Mathf.Min(limit, Mathf.Sqrt(howFast[j] * howFast[j] + 2f * 6.5f * Mathf.Max(0f, howFar[j] - (float.IsNaN(pick) ? 1.5f : 0.4f))) + (float.IsNaN(pick) ? 0f : 0.8f));
    }
}
