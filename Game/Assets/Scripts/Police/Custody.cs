using System;
using System.Collections.Generic;
using UnityEngine;

/// An arrest from the first grip to the police car driving away: an officer holds him, throws him down, kneels on him, the handcuffs click, he is led to the
/// car and put in the back. Until they click he can tear himself free (Scuffle). The hero plays in it with PlayerOnFoot.Play, or sits in his car and is pulled out.
public class Custody
{
    public enum Stage : byte { None, Seat, Grab, Hold, Down, Cuff, Rolls, Raise, Lead, Door, In, Shut, Front, Away, Done }

    const float GrabTime = 0.34f, FallTime = 1.27f, CuffTime = 2.7f, RiseTime = 2.25f, InTime = 0.95f, Pace = 1.5f, FarCar = 30f;

    public Stage Now { get; private set; }
    public bool On => Now != Stage.None;
    public Officer Cop { get; private set; }
    public PoliceCar Car { get; private set; }
    /// The handcuffs are on: nothing helps any more.
    public bool Cuffed => Now >= Stage.Raise;
    /// More hands on him, who wait for their turn: set by the force in every picture.
    public int Helpers;

    readonly PoliceForce force; readonly ArrestPose pose; readonly Func<float, bool> act; readonly HurryKey hurry = new HurryKey();
    readonly List<Vector3> path = new List<Vector3>(8); readonly CarEntry entry = new CarEntry();
    PlayerOnFoot hero; ICar seat; ChaseCamera chase;
    float t, yaw, copYaw, stay; Vector3 spot, from, copFrom, slide; float yawFrom, copYawFrom; bool clicked, said, tackled, dark, walks; int leg; Vector3 eye; bool watches, waits;

    public Custody(PoliceForce force, ArrestPose pose) { this.force = force; this.pose = pose; act = Act; }

    void Go(Stage s) { Now = s; t = 0f; said = false; if (hero) { from = hero.transform.position; yawFrom = hero.transform.eulerAngles.y; } if (Cop) { copFrom = Cop.transform.position; copYawFrom = Cop.transform.eulerAngles.y; } }

    static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
    float Size => hero.person ? hero.person.scale : 1f;
    float Mine => Might.Hero(hero.person);
    static Quaternion Turn(float y) => Quaternion.Euler(0f, y, 0f);

    // ======================================================================== how it begins
    /// He has him by the arm. thrown = he ran into him from behind: both go down at once.
    public bool Begin(Officer by, PlayerOnFoot who, bool thrown)
    {
        if (On || !by || !who || who.Now != PlayerOnFoot.State.Walking || Health.Down) return false;
        Vector3 v = Game.FocusVelocity; v.y = 0f;
        if (!who.Play(act)) return false;
        hero = who; Cop = by; Take(); tackled = thrown; slide = thrown ? Vector3.ClampMagnitude(v, 5f) : Vector3.zero;
        Vector3 to = hero.transform.position - Cop.transform.position; to.y = 0f;
        yaw = (to.sqrMagnitude > 0.01f ? Quaternion.LookRotation(to) : hero.transform.rotation).eulerAngles.y;      // he ends with the officer behind him
        hero.Halt();
        if (thrown) { yaw = Quaternion.LookRotation(v.sqrMagnitude > 1f ? v : to).eulerAngles.y; Throw(); } else { Go(Stage.Grab); Cop.Shout(Say.Police); }
        return true;
    }

    /// His car stands, the officer is at his door.
    public bool AtCar(Officer by, PlayerOnFoot who)
    {
        if (On || !by || !who || who.Now != PlayerOnFoot.State.Driving || !who.Car.Alive() || Autopilot.Locked || Health.Down) return false;
        seat = who.Car; hero = who; Cop = by; Take();
        dark = !(DoorMover.Has(seat) && CarDoorway.DoorCanOpen(seat));
        if (!dark) { entry.StartIn(Cop.person, Cop.transform, seat, 1.25f); entry.SeatTaken = true; }
        Go(Stage.Seat); Cop.Shout(Say.Leave);
        return true;
    }

    void Take()
    {
        Cop.Acts(true); Arrest.Held = true; clicked = dark = watches = waits = false; Car = null; Helpers = 0; chase = hero.chaseCamera;
        pose.Begin(hero.person, Cop.person, force.cuffs);
    }

    // ======================================================================== every picture
    /// From PoliceForce.Update. What the hero plays himself comes from him (Act).
    public void Tick(float dt)
    {
        if (!On) return;
        if (!hero || !Cop && Now < Stage.Away || Health.Down || Game.Mode == PlayerMode.Menu || Now < Stage.Done && Car && !Car.car.Alive()) { End(); return; }
        if (Now == Stage.Seat) { Seat(dt); return; }
        if (!hero.Plays(act)) { End(); return; }                                   // he is somewhere else by now: at the station, in the menu
        if (watches && chase && eye != Vector3.zero) { Vector3 look = Car.transform.position + Vector3.up * 0.8f - eye; chase.Watch(eye, Quaternion.LookRotation(look), Mathf.Clamp(300f / Mathf.Max(5f, look.magnitude), 24f, 46f)); }
    }

    /// He holds on to the steering wheel while somebody tears at him.
    void Seat(float dt)
    {
        t += dt;
        if (waits) { if (t > 5f) End(); return; }                                  // he is on his way out of it
        bool gone = hero.Now != PlayerOnFoot.State.Driving || !seat.Alive(), drives = !gone && Mathf.Abs(seat.ForwardSpeed) > 1.7f;
        if (gone || drives) { Shake(drives ? 1.6f : 0f); return; }
        if (!dark) { if (!entry.Busy) { Shake(0f); return; } entry.Step(dt); if (entry.Now != CarEntry.Phase.Wait) return; }
        else if (t < 0.7f) { Cop.Face(seat.transform.position, dt); return; }
        if (!Scuffle.Is(this)) { Scuffle.Begin(this, "Mashinadan tortyapti: tez-tez bosing").Clings(Mine, Might.Officer); Cop.Shout(Say.Leave); }
        TugPose.Show(Cop.person, hero.person, 1f - Scuffle.Bar);
        int end = Scuffle.Step(this, dt, 0.10f * Helpers);
        if (end > 0) { Shake(2.6f); return; }
        if (end == 0) return;
        if (dark) { var car = seat; ShortFade.Run(() => { if (Now == Stage.Seat && hero && hero.Car == car) { hero.BeginOnFoot(CarDoorway.ExitPlace(car), car.transform.eulerAngles.y); OutOfCar(); } }); waits = true; t = 0f; return; }
        entry.Abort();
        var leaves = hero.DragOut(seat, OutOfCar);
        if (leaves == null) { Shake(0.5f); return; }
        pose.pull = 0f; waits = true; t = 0f;
    }

    void OutOfCar()
    {
        waits = false; if (!On || !hero) return;
        if (!hero.Play(act)) { End(); return; }
        Vector3 away = -seat.transform.right + seat.transform.forward * 0.25f; yaw = Quaternion.LookRotation(new Vector3(away.x, 0f, away.z)).eulerAngles.y; tackled = true; slide = Vector3.zero; Throw();
        if (DoorMover.Has(seat)) DoorMover.Of(seat).Move(0f, 0.6f);
    }

    /// The player is free: the officer falls or only loses his hold.
    void Shake(float lies)
    {
        var cop = Cop; if (entry.Busy) { var d = entry.Door; entry.Abort(); if (d) d.Move(0f, 0.5f); }
        if (seat.Alive() && hero && hero.Now == PlayerOnFoot.State.Driving) hero.HoldWheel();
        End(); if (!cop) return;
        cop.Loses(lies);
    }

    /// One picture of the hero. false = he is free again.
    bool Act(float dt)
    {
        if (!On || !Cop && Now < Stage.Away) return false;
        t += dt; float size = Size; Vector3 me = hero.transform.position;
        switch (Now)
        {
            case Stage.Grab:
            {
                float k = Ease(0f, GrabTime, t), y = yawFrom + Mathf.DeltaAngle(yawFrom, yaw) * k;
                hero.Stand(from, y, 0f, dt); Cop.Put(Vector3.Lerp(copFrom, Beside(from, yaw, -0.24f, -0.38f), k), copYawFrom + Mathf.DeltaAngle(copYawFrom, yaw) * k, dt);
                pose.left = 0.85f * k; pose.holds = k; pose.pull = k;
                if (t >= GrabTime) { Scuffle.Begin(this, "Qo‘lga tushyapsiz: tez-tez bosing").Held(Mine); Go(Stage.Hold); }
                break;
            }
            case Stage.Hold:
            {
                // They turn and stagger about a little: nobody stands still in this.
                float y = yaw + 20f * Mathf.Sin(t * 2.3f); Vector3 p = from + Turn(yaw) * new Vector3(Mathf.Sin(t * 1.9f) * 0.16f, 0f, Mathf.Sin(t * 2.7f) * 0.20f); if (Blocked(me, p)) p = me;
                hero.Stand(p, y, (p - me).magnitude / Mathf.Max(0.001f, dt), dt); Cop.Put(Beside(p, y, -0.24f, -0.38f), y, dt);
                int end = Scuffle.Step(this, dt, 0.13f * Helpers);
                if (end > 0) { Cop.Shout(Say.Police); Free(2.6f); return false; }
                if (end < 0) { yaw = y; Throw(); }
                break;
            }
            case Stage.Down:
            {
                slide = Vector3.MoveTowards(slide, Vector3.zero, 9f * dt); Vector3 p = me + slide * dt; if (Blocked(me, p)) { slide = Vector3.zero; p = me; }
                hero.Stand(p, yawFrom + Mathf.DeltaAngle(yawFrom, yaw) * Ease(0f, 0.3f, t), 0f, 0f, true);
                float k = Ease(tackled ? 0.1f : 0.35f, 1.15f, t); Cop.Put(Vector3.Lerp(copFrom, Kneels(p), k), copYawFrom + Mathf.DeltaAngle(copYawFrom, yaw + 90f) * k, dt);
                pose.lies = Ease(0.5f, 1.1f, t); pose.left = Mathf.Lerp(tackled ? 0f : 0.85f, 0f, Ease(0f, 0.35f, t)) + 0.9f * Ease(1f, 1.5f, t); pose.holds = tackled ? Ease(1.1f, 1.5f, t) : Mathf.Max(1f - Ease(0f, 0.3f, t), Ease(1.1f, 1.5f, t));
                pose.pull = 0f; pose.kneel = Ease(0.85f, 1.35f, t);
                if (!said && t > 0.5f) { said = true; Cop.Shout(Say.Floor); Sfx.Play("bump", p + Vector3.up * 0.2f, 0.8f, 0.9f); if (chase) chase.Kick(0.7f, 0.2f); }
                if (t > 1.55f) { Go(Stage.Cuff); Scuffle.Begin(this, "Oxirgi imkon: tez-tez bosing").Lying(Mine); Cop.Shout(Say.Cuffs); }
                break;
            }
            case Stage.Cuff:
            {
                Cop.Put(Kneels(me), yaw + 90f, dt); pose.kneel = pose.lies = 1f; pose.holds = 1f; pose.left = 0.9f + 0.1f * Ease(0f, 0.8f, t); pose.right = Ease(0.4f, 1.9f, t); pose.pull = clicked ? 0f : 0.35f;
                if (!clicked)
                {
                    int end = Scuffle.Step(this, dt, 0.06f * Helpers);
                    if (end > 0) { Cop.Loses(2.4f); Cop = null; force.Lost(); pose.Part(); Go(Stage.Rolls); hero.person.Do(PersonAction.GetUp, 0.12f); Arrest.Held = false; break; }
                    if (t >= CuffTime) { Scuffle.End(this); clicked = pose.cuffed = true; pose.right = pose.left = 1f; stay = t; Sfx.Play("car_lock", me + Vector3.up * 0.3f, 1f, 1.5f); force.Cuffed(); }
                }
                else if (t > stay + 0.7f) { FindCar(); hurry.Show(force.transform, true, Hurry); Go(Stage.Raise); hero.person.Do(PersonAction.GetUp, 0.15f); Cop.Shout(Say.March); }
                break;
            }
            case Stage.Rolls:                                                       // he has thrown him off and gets up
                pose.lies = 1f - Ease(0f, 0.7f, t); pose.left = pose.right = 1f - Ease(0f, 0.25f, t);
                if (t >= RiseTime) { End(); return false; }
                break;
            case Stage.Raise:
            {
                float k = Ease(0.25f, 1.6f, t); pose.lies = 1f - Ease(0.3f, 1f, t); pose.kneel = 1f - Ease(0f, 0.55f, t); pose.holds = 1f - Ease(0.1f, 0.6f, t); pose.arm = Ease(0.35f, 0.8f, t);
                Cop.Put(Vector3.Lerp(copFrom, Beside(me, yaw, -0.50f, -0.36f), k), copYawFrom + Mathf.DeltaAngle(copYawFrom, yaw) * k, dt);
                if (t >= RiseTime) { hero.Halt(); leg = 0; Go(Stage.Lead); }
                break;
            }
            case Stage.Lead: if (!Lead(dt, me)) Finish(); break;
            case Stage.Door:
            {
                var c = Car.car; var pieces = Pieces; Vector3 w = Ground(c, CustodyCar.Waits(c)), o = Ground(c, CustodyCar.Opens(c)); float to = c.transform.eulerAngles.y;
                float k = Ease(0f, 0.45f, t); hero.Stand(Vector3.Lerp(from, w, k), yawFrom + Mathf.DeltaAngle(yawFrom, to + 25f) * k, k < 1f ? (w - from).magnitude / 0.45f : 0f, dt);
                Cop.Put(Vector3.Lerp(copFrom, o, k), copYawFrom + Mathf.DeltaAngle(copYawFrom, to + 35f) * k, dt); pose.arm = 1f - k;
                if (!said && t > 0.5f) { said = true; if (!pieces || !pieces.CanOpen(CarPart.WindL)) { InTheDark(); break; } pieces.OpenByHand(CarPart.WindL, true); Cop.Reach(0, c.transform.TransformPoint(new Vector3(c.Rig.bounds.min.x + 0.03f, 0.84f, c.Rig.backSeat.z - 0.32f))); }
                if (t > 0.9f) Cop.Reach(-1, default);
                if (said && pieces && pieces.HowFar(CarPart.WindL) > 0.9f) { Go(Stage.In); walks = true; hero.Halt(); } else if (t > 2.5f) InTheDark();
                break;
            }
            case Stage.In: PutIn(dt, size); break;
            case Stage.Shut:
                Sits();
                if (t > 0.35f && !said) { said = true; if (Pieces) Pieces.OpenByHand(CarPart.WindL, false); }
                Cop.Put(Cop.transform.position, Cop.transform.eulerAngles.y, dt); pose.crown = 1f - Ease(0f, 0.3f, t);
                if (t > 0.9f) { pose.Part(); LookOn(); ToTheWheel(); }
                break;
            case Stage.Front: Sits(); Front(dt); break;
            case Stage.Away: Sits(); if (t > 3.4f || t > 1.6f && Flat(Car.transform.position - eye) > 38f) Finish(); break;
            case Stage.Done: if (Car) Sits(); break;
        }
        return true;
    }

    CarPieces Pieces { get { var d = CarDamage.Of(Car.car); return d ? d.Pieces : null; } }
    static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);
    /// A place beside somebody who looks this way.
    static Vector3 Beside(Vector3 p, float y, float x, float z) => p + Turn(y) * new Vector3(x, 0f, z);
    /// Across his back, from his left side.
    Vector3 Kneels(Vector3 p) => Beside(p, yaw, 0.15f * Size - 0.48f * Cop.person.scale, 0.80f * Size);

    static bool Blocked(Vector3 a, Vector3 b)
    {
        Vector3 d = b - a; d.y = 0f; float m = d.magnitude; if (m < 1e-4f) return false;
        return Physics.Raycast(a + Vector3.up * 0.7f, d / m, m + 0.35f, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Car), QueryTriggerInteraction.Ignore);
    }

    /// Down he goes, to where there is room for a man.
    void Throw()
    {
        float best = yaw;
        foreach (float w in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 150f, 180f })
        {
            Vector3 p = hero.transform.position, d = Turn(yaw + w) * Vector3.forward;
            if (Physics.SphereCast(p + Vector3.up * 0.5f, 0.25f, d, out _, 1.5f, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Car), QueryTriggerInteraction.Ignore)) continue;
            best = yaw + w; break;
        }
        yaw = best; Go(Stage.Down); pose.pull = 0f; if (hero.person) hero.person.Do(PersonAction.Fall, 0.08f);
        Cop.person.Do(PersonAction.Idle, 0.15f);
    }

    void Free(float lies) { var cop = Cop; End(); if (cop) cop.Loses(lies); force.Lost(); }

    // ======================================================================== to the car
    void FindCar()
    {
        Car = null; float best = FarCar;
        foreach (var c in force.All)
        {
            if (!c || !CustodyCar.Fits(c.car) || c.car is CarController own && (own.WheelsOff != 0 || own.Wrecked) || Mathf.Abs(c.car.ForwardSpeed) > 1f) continue;
            float d = Flat(c.transform.position - hero.transform.position) - (c == Cop.home ? 6f : 0f);
            if (d < best && Way(c.car)) { best = d; Car = c; }
        }
        if (Car) { Car.carries = true; Way(Car.car); }
    }

    /// The way there on foot; false = something stands in between.
    bool Way(ICar c)
    {
        Vector3 at = hero.transform.position; CarDoorway.RouteAround(c, at, c.transform.TransformPoint(CustodyCar.Waits(c)), path, 0.75f);
        const int wall = (1 << Layers.Building) | (1 << Layers.Prop); Vector3 a = at + Vector3.up * 0.8f;
        foreach (var p in path) { Vector3 b = new Vector3(p.x, at.y + 0.8f, p.z); if (Physics.Linecast(a, b, wall, QueryTriggerInteraction.Ignore)) return false; a = b; }
        return !Physics.CheckSphere(c.transform.TransformPoint(CustodyCar.Doorway(c, 1f)) + Vector3.up * 0.9f, 0.3f, wall, QueryTriggerInteraction.Ignore);
    }

    /// false = there is no car for him, or it takes too long: a few steps, and the rest is not shown.
    bool Lead(float dt, Vector3 me)
    {
        Vector3 goal = Car && leg < path.Count ? path[leg] : me + Turn(yaw) * Vector3.forward * 3f, to = goal - me; to.y = 0f; float left = to.magnitude;
        pose.arm = 1f; pose.pull = 0.12f;
        if (!Car && (t > 2.2f || Blocked(me, me + Turn(yaw) * Vector3.forward * 0.6f)) || t > FarCar) return false;
        if (Car && left < 0.14f) { if (++leg >= path.Count) { Go(Stage.Door); return true; } return true; }
        float y = hero.transform.eulerAngles.y, want = Quaternion.LookRotation(to).eulerAngles.y, turn = Mathf.DeltaAngle(y, want); y += Mathf.Clamp(turn, -210f * dt, 210f * dt);
        float v = Pace * Ease(0f, 0.5f, t) * Mathf.Lerp(1f, 0.15f, Mathf.InverseLerp(20f, 90f, Mathf.Abs(turn))); Vector3 p = me + to / Mathf.Max(left, 1e-4f) * Mathf.Min(left, v * dt);
        hero.Stand(p, y, v, dt); Cop.Put(Beside(p, y, -0.50f, -0.36f), y, dt); yaw = y;
        return true;
    }

    static Vector3 Ground(ICar c, Vector3 local) => c.transform.TransformPoint(local);

    void PutIn(float dt, float size)
    {
        var c = Car.car; Vector3 door = CustodyCar.Doorway(c, size); float to = c.transform.eulerAngles.y;
        if (walks)
        {
            float k = Ease(0.12f, 0.72f, t), aside = Ease(0f, 0.5f, t); Vector3 a = Ground(c, door); hero.Stand(Vector3.Lerp(from, a, k), yawFrom + Mathf.DeltaAngle(yawFrom, to + 55f) * k, (a - from).magnitude / 0.6f, dt);
            Cop.Put(Vector3.Lerp(copFrom, Ground(c, door + new Vector3(-0.42f, 0f, -0.34f)), k) - c.transform.right * (0.45f * Mathf.Sin(Mathf.PI * aside)), copYawFrom + Mathf.DeltaAngle(copYawFrom, to + 60f) * k, dt);      // he steps aside and lets him pass pose.crown = Ease(0.4f, 0.72f, t);
            if (t < 0.74f) return;
            walks = false; Go(Stage.In); copFrom = Cop.transform.position; hero.person.Do(PersonAction.GetIn, 0.1f); return;
        }
        float n = t / InTime, move = Ease(0.10f, 0.70f, n); Vector3 low = c.transform.InverseTransformPoint(from), sit = Seat(c, size);
        Quaternion q = Quaternion.Slerp(Turn(to + 55f * (1f - Ease(0.10f, 0.62f, n))), c.transform.rotation * Turn(55f * (1f - Ease(0.10f, 0.62f, n))), move);
        hero.Put(c.transform.TransformPoint(Vector3.Lerp(low, sit, move)), q); pose.ducks = 30f * Mathf.Sin(Mathf.Clamp01(n) * Mathf.PI); pose.crown = 1f - Ease(0.72f, 0.95f, n); Cop.Put(Cop.transform.position, to + 60f, dt);
        if (n < 1f) return;
        pose.ducks = 0f; if (hero.person) hero.person.Do(PersonAction.Sit, 0.12f); Go(Stage.Shut);
    }

    static Vector3 Seat(ICar c, float size) => c.Rig.backSeat - Vector3.up * (0.46f * size);
    void Sits() { if (!Car) return; var c = Car.car; var on = c.Rig.body ? c.Rig.body : c.transform; hero.Put(c.transform.TransformPoint(Seat(c, Size)), on.rotation); }

    /// The camera stays where it is when the car drives away: behind it on the left, where one sees him through the bars.
    void LookOn()
    {
        var c = Car.transform; Vector3 best = Vector3.zero, mid = c.position + Vector3.up * 1f;
        foreach (var l in new[] { new Vector3(-3.3f, 1.35f, -4.6f), new Vector3(-4.6f, 1.5f, 1f), new Vector3(3.3f, 1.35f, -4.6f), new Vector3(0.6f, 1.9f, -6f), new Vector3(-2f, 2.6f, -4f) })
        {
            Vector3 p = c.TransformPoint(l); if (Physics.Linecast(mid, p, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Ground), QueryTriggerInteraction.Ignore)) continue;
            best = p; break;
        }
        eye = best == Vector3.zero ? c.TransformPoint(new Vector3(-2f, 2.6f, -4f)) : best; watches = true;
    }

    void ToTheWheel()
    {
        Go(Stage.Front);
        if (Car.aboard > 1 || !DoorMover.Has(Car.car) || !CarDoorway.DoorCanOpen(Car.car)) { Drives(); return; }        // somebody sits there already
        walks = true;
    }

    void Front(float dt)
    {
        if (walks)
        {
            Vector3 a = CarEntry.HandlePlace(Car.car), out1 = Ground(Car.car, CustodyCar.Opens(Car.car) + new Vector3(-0.25f, 0f, 0.1f)); float k = Mathf.Clamp01(t / 1.25f), to = Car.transform.eulerAngles.y; Vector3 p = Vector3.Lerp(Vector3.Lerp(copFrom, out1, Ease(0f, 0.5f, k)), a, Ease(0.3f, 1f, k));
            Cop.Put(p, copYawFrom + Mathf.DeltaAngle(copYawFrom, to + 10f) * Ease(0f, 0.4f, k), dt);
            if (k >= 1f) { walks = false; entry.StartIn(Cop.person, Cop.transform, Car.car, 1.25f); entry.SeatTaken = false; }
            return;
        }
        if (!entry.Step(dt)) Drives();
    }

    void Drives() { var cop = Cop; Cop = null; if (cop) { cop.Acts(false); force.Board(cop, Car); } Car.leaves = true; Go(Stage.Away); }

    void InTheDark()
    {
        Go(Stage.Shut); said = true; t = -9f;
        ShortFade.Run(() => { if (!On || !Car) return; pose.Part(); pose.cuffed = false; if (hero.person) hero.person.Do(PersonAction.Sit, 0f); Sits(); LookOn(); var c = Cop; Cop = null; if (c) { c.Acts(false); force.Board(c, Car); } Car.leaves = true; Go(Stage.Away); });
    }

    /// The player does not want to see all of it.
    public void Hurry() { if (Cuffed && Now < Stage.Done) Finish(); }

    void Finish()
    {
        hurry.Show(force.transform, false, null); if (Now == Stage.Done) return;
        Arrest.Seen = Car && Now >= Stage.Shut ? Car.transform : null; Go(Stage.Done); if (watches && chase) { watches = false; chase.Unwatch(); }
        Arrest.Set(1f);
    }

    /// Everybody is free again, whatever was going on.
    public void End()
    {
        if (!On) return;
        var was = hero; Now = Stage.None; Scuffle.End(this); hurry.Show(force.transform, false, null); pose.End(); Arrest.Held = false; Arrest.Seen = null;
        if (entry.Busy) entry.Abort(); if (watches && chase) chase.Unwatch(); watches = waits = false; eye = Vector3.zero;
        if (Cop) Cop.Acts(false); if (Car) { Car.carries = Car.leaves = false; }
        Cop = null; Car = null; hero = null; seat = null;
        if (was && was.Plays(act)) was.Break();
    }
}
