using System.Collections.Generic;
using UnityEngine;

/// Cars that drive to a certain place by themselves, with real physics and in the middle of the traffic: a stolen car that brings the thief to the
/// police, also when he has jumped out of it.
public partial class TrafficManager
{
    LaneRoute planner; RoadNetwork plannerOf;
    readonly List<int> plan = new List<int>(64), trial = new List<int>(64), around = new List<int>(64);
    readonly List<(float far, int lane, float s)> kerbs = new List<(float, int, float)>(16);

    /// This car drives itself to the kerb in front of a place. nobody = there is nobody at its wheel. Returns the metres, -1 = there is no way from here.
    public float DriveTo(ICar car, Vector3 goal, bool nobody = false)
    {
        if (!car.Alive() || !car.Rig || !Prepare()) return -1f;
        var t = car.transform; var c = Find(car); var rig = car.Rig;
        Vector3 axle = t.TransformPoint(new Vector3(0f, 0f, (rig.WheelRest(0).z + rig.WheelRest(1).z) * 0.5f)), ahead = t.forward; ahead.y = 0f; ahead.Normalize();
        int lane = Game.Roads.NearestLane(axle, 12f, out float s, ahead); if (lane < 0) return -1f;
        Game.Roads.lanes[lane].Sample(s, out var on, out var dir); if (Vector3.Dot(dir, ahead) < 0.6f || Flat(on - axle) > 5.5f) return -1f;       // not on a road, or against its direction
        float metres = Plan(lane, s, goal, out float stop); if (metres < 0f) return -1f;

        if (c == null) { c = new TrafficCar(car, car.Spec) { taken = true }; cars.Add(c); }
        if (c.agent != null) Sim.Remove(c.agent);
        float v = Mathf.Max(0f, car.ForwardSpeed);
        SetPhysics(c, true, v);
        var g = c.agent = Sim.Add(lane, s, c.halfWidth, c.frontZ - c.rearZ, c.nose, c.tail, v); g.physical = true; c.sim = Sim;
        g.speedFactor = 1.2f; g.accel = 2.6f; g.brake = 2.7f; g.headway = 1.1f; g.reaction = 0.3f; g.bias = 0f;                        // a machine, and in a hurry
        c.use = TrafficCar.Use.Physics; c.spot = -1; c.calm = c.lost = c.shock = 0f; c.hazard = c.busy = false;
        c.errand = true; c.nobody = nobody; c.goal = goal; c.astray = 0; c.goesOn = false;
        car.Driver = c;
        Sim.Follow(g, axle, t.forward, v);
        Sim.Send(g, plan); g.endS = stop;
        return Mathf.Max(0f, Sim.ToGoal(g));
    }

    /// The way from a place on a lane to the kerb in front of the goal. The right side of the street is worth a detour. -1 = there is none.
    float Plan(int from, float s, Vector3 goal, out float stop)
    {
        var net = Game.Roads; stop = 0f; plan.Clear(); kerbs.Clear();
        if (plannerOf != net) { planner = new LaneRoute(net) { room = 45f }; plannerOf = net; }
        net.LanesNear(goal, 90f, around);
        foreach (int id in around)
        {
            var l = net.lanes[id]; if (l.IsConnector || l.right >= 0 || l.next.Length == 0 || l.length < 30f) continue;
            l.Project(goal, out float at); l.Sample(at, out var p, out _); float d = Flat(p - goal); if (d < 90f) kerbs.Add((d, id, at));
        }
        kerbs.Sort((a, b) => a.far.CompareTo(b.far));
        float best = float.MaxValue, metres = -1f;
        for (int k = 0; k < kerbs.Count && k < 6; k++)
        {
            float aside = (kerbs[k].far - kerbs[0].far) * 40f; if (aside >= best) break;
            var l = net.lanes[kerbs[k].lane]; float end = Mathf.Min(l.length - 14f, Mathf.Max(kerbs[k].s + 5f, Mathf.Min(20f, l.length * 0.5f))), m = planner.Find(from, s, l.id, end, trial);
            if (m < 0f || m + aside >= best) continue;
            best = m + aside; metres = m; stop = end; plan.Clear(); plan.AddRange(trial);
        }
        return metres;
    }

    /// Metres it still has to go, -1 = it does not drive there (any more).
    public float WayLeft(ICar car)
    {
        var c = Find(car); if (c == null || !c.errand || c.agent == null) return -1f;
        float d = Sim.ToGoal(c.agent);
        return d < TrafficSim.Far ? Mathf.Max(0f, d) : Flat(c.goal - c.Position) * 1.3f;              // off its way for a moment: it is looking for another one
    }

    /// It stands in front of its goal.
    public bool Arrived(ICar car) { var c = Find(car); return c != null && Arrived(c); }
    bool Arrived(TrafficCar c) => c.errand && c.agent != null && c.agent.v < 0.25f && Sim.ToGoal(c.agent) < 1.6f;

    /// It can't get there: broken down, no way from here, or something has stood in front of it for a long time.
    public bool Stuck(ICar car)
    {
        var c = Find(car); if (c == null || !c.errand) return true;
        if (c.agent == null || c.use == TrafficCar.Use.Wreck || c.astray > 6) return true;
        if (Sim.ToGoal(c.agent) < 1.6f) return false;
        return c.agent.stopped > (c.agent.why == HoldReason.Light ? 200f : c.agent.why == HoldReason.None || c.agent.why == HoldReason.Obstacle ? 16f : 60f);
    }

    /// Where its front bumper will stand in the end, and its direction there.
    public bool Stop(ICar car, out Vector3 at, out Vector3 way)
    {
        at = way = default; var c = Find(car); if (c == null || !c.errand || c.agent == null || c.agent.way.Count == 0 || c.agent.endS < 0f) return false;
        Game.Roads.lanes[c.agent.way[c.agent.way.Count - 1]].Sample(c.agent.endS, out at, out way); way.y = 0f; way.Normalize();
        return true;
    }

    /// He is out of a car that guards itself: its door falls shut, it locks itself, and when it was on its way it goes on without him.
    public void Empty(ICar car, bool goesOn)
    {
        var c = Find(car); if (c == null || CarRegistry.Kept.Contains(car)) return;
        c.nobody = true; c.shutAt = Time.time + 0.8f; c.goesOn = goesOn && c.agent == null; c.errand |= goesOn;
    }

    /// What lies between is left out: it is put on its way so many metres before its goal, while the screen is dark. false = it is nearer already, or there is no room.
    public bool Hurry(ICar car, float metres)
    {
        var c = Find(car); if (c == null || !c.errand || c.agent == null) return false;
        var g = c.agent; var net = Game.Roads; int now = Mathf.Clamp(g.wayAt, 0, Mathf.Max(0, g.way.Count - 1));
        if (Sim.ToGoal(g) < metres + 40f) return false;
        for (int n = 0; n < 8; n++, metres += 12f)
        {
            int i = g.way.Count - 1; float s = g.endS - g.nose - metres;
            while (s < 0f && i > now) s += net.lanes[g.way[--i]].length;
            if (net.lanes[g.way[i]].IsConnector) continue;                                   // not in the middle of a junction
            var l = net.lanes[g.way[i]]; if (s < c.tail + 3f || s > l.length - c.nose - 6f || i <= now) continue;
            l.Sample(s, out var p, out var dir); ClearAround(p, 16f); if (!Empty(p, 7f, car)) continue;
            dir.y = 0f; dir.Normalize(); Vector3 goal = c.goal; bool nobody = c.nobody;
            car.Teleport(p - dir * c.frontZ, Quaternion.LookRotation(dir)); Physics.SyncTransforms();
            if (car is CarController own) own.Roll(dir * Mathf.Min(11f, l.speedKmh * 0.2f));      // it was on its way all the time: no wheels that spin from a standstill
            FillNow();
            return DriveTo(car, goal, nobody) >= 0f;
        }
        return false;
    }

    static bool Empty(Vector3 p, float radius, ICar but)
    {
        foreach (var c in CarRegistry.All) if (c != but && c.Alive() && (c.transform.position - p).sqrMagnitude < radius * radius) return false;
        return true;
    }

    /// Five times a second: finds new ways, shuts doors, and takes the empty ones off the road when they are there.
    void Errands()
    {
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var c = cars[i]; if (!c.errand && c.shutAt <= 0f || !c.go) continue;
            if (c.shutAt > 0f && Time.time >= c.shutAt) Lock(c);
            if (!c.errand) continue;
            if (c.agent == null)
            {
                if (c.goesOn && c.shutAt <= 0f && c.use == TrafficCar.Use.Left && Clear(c) && DriveTo(c.car, c.goal, true) < 0f) c.errand = c.goesOn = false;
                continue;
            }
            var g = c.agent; var l = Game.Roads.lanes[g.lane];
            if (c.nobody && Arrived(c)) { var car = c.car; Adopt(car); car.Driver = null; CarController.Light(car, Lamps.None); continue; }
            if (l.IsConnector || Sim.OnWay(g) || Sim.ToGoal(g) < TrafficSim.Far) { c.astray = 0; continue; }
            if (Plan(g.lane, g.s, c.goal, out float stop) < 0f) { c.astray++; continue; }
            Sim.Send(g, plan); g.endS = stop;
        }
    }

    /// He who has just fallen out of it does not hold it up: beside it and behind its front wheels he is not in its way.
    void LeaveHimBehind()
    {
        var all = Sim.obstacles; int him = all.Count - 1;
        if (Game.Mode != PlayerMode.OnFoot || !Game.Focus || him < 0 || !all[him].person || (all[him].pos - Game.Focus.position).sqrMagnitude > 0.01f) return;
        foreach (var c in cars)
        {
            if (!c.nobody || c.agent == null || !c.go) continue;
            Vector3 p = c.go.transform.InverseTransformPoint(Game.Focus.position); if (p.z > c.frontZ + 0.3f || Mathf.Abs(p.x) < c.halfWidth) continue;
            var o = all[him]; o.owner = c.agent.index + 1; all[him] = o; return;
        }
    }

    /// Nobody stands close enough to be run over by a car that starts all by itself.
    static bool Clear(TrafficCar c) => Game.Mode != PlayerMode.OnFoot || !Game.Focus || Mathf.Abs(c.go.transform.InverseTransformPoint(Game.Focus.position).x) > c.halfWidth + 0.9f;

    /// The door falls shut and the lock clicks.
    void Lock(TrafficCar c)
    {
        if (DoorMover.Has(c.car) && DoorMover.Of(c.car).Opens) { DoorMover.Of(c.car).Move(0f, 0.3f); c.shutAt = Time.time + 0.5f; return; }
        c.shutAt = 0f; if (Game.PlayerCar == c.car) return;
        var p = CarPapers.Of(c.car); if (p.mine) return;
        p.locked = true; p.alarm = CarPapers.Howl.Horn; p.wires = CarPapers.Work(c.spec);
        Sfx.Play("car_lock", c.Position + Vector3.up, 0.9f); CarAlarm.Wink(c.car, 1);
    }
}
