using System.Collections.Generic;
using UnityEngine;

/// Drives one police car: along the lanes to the player, straight at him when the way is clear, stops beside him.
/// Added by PoliceForce to a normal car. The physics are those of every other car.
public class PoliceCar : MonoBehaviour, ICarDriver
{
    public ICar car;
    public LightBar lights;
    /// What it is for the traffic while it is on patrol, and for the officer one sees at its wheel.
    public TrafficCar street;
    public readonly List<Officer> crew = new List<Officer>(2);
    /// Officers still sitting inside.
    public int aboard = 2;
    /// No longer hunting: drives on until nobody sees it.
    public bool goingHome;
    /// Stands there with its crew outside until he is brought to them (PoliceTrap).
    public bool waits;
    /// Somebody is led to it, and it waits for him. leaves: he sits in the back, and it drives away with him.
    public bool carries, leaves;
    public float bornAt;
    public bool Stopped { get; private set; }
    public float Away { get; private set; } = 999f;       // metres to the player

    /// Seconds without getting nearer to the player.
    public float NoCloser => Time.time - nearestAt;

    readonly List<int> way = new List<int>(64);
    LaneRoute finder; RoadNetwork net;
    int leg; float side = 1f, passing, nearest, nearestAt; float s, nextPlan, stuck, backing, turn, swerve, nextLook, lastDamage;
    AudioSource siren;

    public void Begin(LaneRoute routes, AudioClip wail)
    {
        finder = routes; net = Game.Roads; bornAt = Time.time; nextPlan = 0f; way.Clear(); stuck = backing = swerve = 0f; Stopped = false; goingHome = waits = carries = leaves = false; aboard = 2; nearest = 9999f; nearestAt = Time.time; passing = 0f;
        if (!siren && wail) { siren = AudioDirector.NewSource(transform, "Siren", 1f, 7f, 180f); siren.clip = wail; siren.loop = true; siren.volume = 0.42f; }
        car.Impact -= Bumped; car.Impact += Bumped;
    }

    /// On patrol: the traffic drives it. It only notices when he rams it.
    public void Patrol() { aboard = 2; goingHome = waits = carries = leaves = Stopped = false; bornAt = Time.time; enabled = true; if (lights) lights.Calm = true; car.Impact -= Bumped; car.Impact += Bumped; }

    public void Wail(bool on)
    {
        if (lights) lights.On = on;
        if (!siren || siren.isPlaying == on) return;
        if (on) { siren.time = Random.value * siren.clip.length * 0.9f; siren.Play(); } else siren.Stop();
    }

    /// The player rammed it.
    void Bumped(CarImpact hit)
    {
        if (!this || !enabled || hit.speed < 5f || !hit.other || !Game.PlayerCar.Alive() || hit.other.attachedRigidbody != Game.PlayerCar.Body || Time.time - lastDamage < 2f) return;
        // Who drove into whom?
        if (Vector3.Dot(Game.PlayerCar.Body.linearVelocity, transform.position - Game.PlayerCar.transform.position) < 0f) return;
        lastDamage = Time.time;
        Crime.Report(CrimeKind.HitPoliceCar, transform.position, car);
    }

    void OnDisable() { if (car.Alive()) car.Impact -= Bumped; if (siren) siren.Stop(); if (lights) lights.On = lights.Calm = false; }

    public CarInput Read(ICar c, float dt)
    {
        if (!Game.Focus || !net) return new CarInput { brake = 1f };
        if (waits || carries && !leaves) { Stopped = true; return Halt(c.ForwardSpeed); }
        Vector3 me = c.transform.position, f = c.transform.forward, goal = goingHome ? me + f * 200f : Game.Focus.position;
        f.y = 0f; f.Normalize();
        Vector3 to = goal - me; to.y = 0f;
        Away = goingHome ? 999f : to.magnitude;
        if (Away < nearest - 8f) { nearest = Away; nearestAt = Time.time; }
        float v = c.ForwardSpeed;
        bool slow = Game.Mode == PlayerMode.OnFoot || Game.PlayerCar.Alive() && Game.PlayerCar.SpeedKmh < 12f;

        // Close enough: everybody out. Waits as long as he stays here or the officers are still outside.
        if (!goingHome && ((slow && Away < 20f) || (aboard < 2 && Away < 45f) || Health.Down)) { Stopped = Mathf.Abs(v) < 0.8f; stuck = 0f; return Halt(v); }
        Stopped = false;
        if (aboard <= 0 || c is CarController own && own.WheelsOff != 0) { Stopped = Mathf.Abs(v) < 0.8f; return Halt(v); }                // nobody inside, or a wheel is gone

        if (backing > 0f)
        {
            backing -= dt;
            return new CarInput { brake = v < 1f ? 0.7f : 1f, steer = turn };
        }

        bool straight = !goingHome && Away < 38f && !Physics.Linecast(me + Vector3.up, goal + Vector3.up, (1 << Layers.Building) | (1 << Layers.Prop), QueryTriggerInteraction.Ignore);
        Vector3 aim; float want;
        if (straight)
        {
            Vector3 lead = Game.FocusVelocity; lead.y = 0f;
            if (slow) { aim = goal; want = Mathf.Sqrt(2f * 5f * Mathf.Max(0f, Away - 9f)) + 1.5f; }
            else
            {
                // Not into his boot: past him on the left, then in front of him and slower, to stop him.
                Vector3 pf = lead.normalized, left = new Vector3(-pf.z, 0f, pf.x);
                float past = Vector3.Dot(me - goal, pf), beside = Vector3.Dot(me - goal, left);
                bool room = !Physics.Raycast(goal + Vector3.up, left, 4.6f, Layers.StaticMask, QueryTriggerInteraction.Ignore);
                if (past > 6f) { aim = goal + pf * (past + 9f); want = lead.magnitude * 0.72f; }
                else if (room && Vector3.Dot(f, pf) > 0.5f) { aim = me + pf * 11f + left * Mathf.Clamp(3.1f - beside, -3f, 3f); want = Mathf.Min(27f, lead.magnitude + 5f); }
                else { aim = goal + pf * Mathf.Min(lead.magnitude * 0.5f, 12f); want = Mathf.Min(26f, lead.magnitude + Mathf.Clamp((Away - 13f) * 0.6f, -4f, 5f)); }
            }
            nextPlan = 0f;
        }
        else
        {
            if (Time.time >= nextPlan) Plan(me, f, goal);
            Follow(me);
            float look = 6f + Mathf.Abs(v) * 0.6f;
            aim = Ahead(look);
            float bend = Vector3.Angle(Ahead(look) - Ahead(1f), Ahead(look * 2.3f + 4f) - Ahead(look));
            want = Mathf.Lerp(goingHome ? 13f : 23f, 6f, Mathf.Clamp01(bend / 50f));
            if (!goingHome && slow) want = Mathf.Min(want, Mathf.Sqrt(2f * 4.5f * Mathf.Max(0f, Away - 12f)) + 2f);       // does not race past him
        }

        // Somebody else in the way: around him on the left, slower when he is close.
        if (Time.time >= nextLook)
        {
            nextLook = Time.time + 0.15f;
            if (Time.time > passing) swerve = 0f;
            float far = 6f + Mathf.Abs(v) * 0.9f, nose = c.Rig ? c.Rig.bounds.max.z + 0.3f : 2.5f;
            if (Physics.SphereCast(me + Vector3.up * 0.8f + f * nose, 0.8f, f, out var hit, far, 1 << Layers.Car, QueryTriggerInteraction.Ignore)
                && !(Game.PlayerCar.Alive() && hit.rigidbody == Game.PlayerCar.Body)) 
            {
                swerve = 1f - hit.distance / far + 0.25f;
                Vector3 left = new Vector3(-f.z, 0f, f.x), low = me + Vector3.up * 0.8f;
                int mask = (1 << Layers.Car) | (1 << Layers.Building) | (1 << Layers.Prop);
                bool Free(Vector3 way) => !Physics.SphereCast(low, 0.7f, (f * 8f + way * 3.2f).normalized, out _, 9f + Mathf.Abs(v) * 0.5f, mask, QueryTriggerInteraction.Ignore);
                if (Time.time > passing) side = Free(left) || !Free(-left) ? 1f : -1f;
                passing = Time.time + 0.9f;                                   // stays out until he is past
            }
        }
        if (swerve > 0f) { aim += new Vector3(-f.z, 0f, f.x) * (3.2f * side); want *= 1f - 0.5f * Mathf.Clamp01(swerve); }

        to = aim - me; to.y = 0f;
        float angle = Vector3.SignedAngle(f, to, Vector3.up);
        if (Mathf.Abs(angle) > 70f) want = Mathf.Min(want, 5f);
        // Wheels turned and gas given, but it stands: back out the other way.
        stuck = Mathf.Abs(v) < 0.7f ? stuck + dt : 0f;
        if (stuck > 1.6f) { stuck = 0f; backing = 1.7f; turn = angle > 0f ? -1f : 1f; }

        bool calm = goingHome || carries && leaves; if (calm) want = Mathf.Min(want, 12f);           // nobody to catch: it pulls away without smoke
        float gap = want - v;
        return new CarInput { steer = Mathf.Clamp(angle / Mathf.Max(8f, c.Spec.maxSteer * 0.8f), -1f, 1f), throttle = gap > 0f ? Mathf.Clamp(gap / 3f, 0.15f, calm ? 0.38f : 1f) : 0f, brake = gap < -1.5f ? Mathf.Clamp01(-gap / 6f) : 0f };
    }

    static CarInput Halt(float v) => new CarInput { brake = v > 0.6f ? 1f : 0f, throttle = v < -0.6f ? 0.5f : 0f, handbrake = Mathf.Abs(v) < 3f };

    void Plan(Vector3 me, Vector3 f, Vector3 goal)
    {
        nextPlan = Time.time + 1.4f + Random.value * 0.4f;
        int here = net.NearestLane(me, 60f, out float hereS, f);
        if (here < 0) return;
        if (goingHome) { if (way.Count == 0 || leg >= way.Count - 1) { Wander(here); } return; }
        float metres = Route(finder, net, here, hereS, goal, way);
        // Turning round in the street is often much shorter.
        int back = net.NearestLane(me, 40f, out float backS, -f);
        if (back >= 0 && back != here && !net.lanes[back].IsConnector)
        {
            other.Clear();
            float m = Route(finder, net, back, backS, goal, other);
            if (m >= 0f && (metres < 0f || m + 70f < metres)) { way.Clear(); way.AddRange(other); }
        }
        leg = 0;
    }
    static readonly List<int> other = new List<int>(64), across = new List<int>(64);

    /// Shortest way from a lane to a place, whichever side of the street it ends on. Metres, or -1.
    public static float Route(LaneRoute finder, RoadNetwork net, int from, float fromS, Vector3 goal, List<int> way)
    {
        way.Clear();
        int a = net.NearestLane(goal, 80f, out float sa);
        if (a < 0) return -1f;
        float m = finder.Find(from, fromS, a, sa, way);
        net.lanes[a].Sample(sa, out _, out var dir);
        int b = net.NearestLane(goal, 40f, out float sb, -dir);
        if (b < 0 || b == a) return m;
        across.Clear();
        float n = finder.Find(from, fromS, b, sb, across);
        if (n >= 0f && (m < 0f || n < m)) { way.Clear(); way.AddRange(across); m = n; }
        return m;
    }

    void Wander(int here)
    {
        way.Clear(); way.Add(here); leg = 0;
        for (int i = 0; i < 14; i++) { var n = net.lanes[way[way.Count - 1]].next; if (n.Length == 0) break; way.Add(n[Random.Range(0, n.Length)]); }
    }

    /// Where on the route is the car now?
    void Follow(Vector3 me)
    {
        if (way.Count == 0) return;
        float best = float.MaxValue; int at = leg;
        for (int i = leg; i < Mathf.Min(way.Count, leg + 3); i++)
        {
            float d = net.lanes[way[i]].Project(me, out float ls);
            if (d < best - 0.5f) { best = d; at = i; s = ls; }
        }
        leg = at;
        if (s > net.lanes[way[leg]].length - 0.5f && leg < way.Count - 1) { leg++; s = 0f; }
    }

    Vector3 Ahead(float d)
    {
        if (way.Count == 0) return transform.position + transform.forward * d;
        d += s;
        for (int i = leg; i < way.Count; i++)
        {
            var l = net.lanes[way[i]];
            if (d <= l.length || i == way.Count - 1)
            {
                l.Sample(d, out var p, out var dir);
                return d > l.length ? p + dir * (d - l.length) : p;
            }
            d -= l.length;
        }
        return transform.position;
    }
}
