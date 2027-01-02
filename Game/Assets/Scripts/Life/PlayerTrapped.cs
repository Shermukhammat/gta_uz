using UnityEngine;

/// A car that guards itself (Autopilot.Guards) lets a thief drive for a short way. Then it takes the wheel, locks its doors and brings him to the police.
/// On the way he can kick his door open and roll out. In front of the police it opens its doors: who is quick can still run.
public partial class PlayerOnFoot
{
    const float Lures = 25f;                       // metres it lets him drive
    const float Patience = 10f;                    // seconds it looks for a way; then it stops where it is and calls them there
    const float Gives = 0.11f, Fades = 0.12f;      // what one kick does to the door, and what is lost again in a second: it needs a dozen quick ones
    const float Skip = 130f;                       // metres before its goal where a shortened way goes on

    float lured, nextTry, tries, trapped, kicks, upset; int told; bool denied;
    Vector3 station;

    /// One picture at the wheel of such a car. true = the button for the door is used up: its doors are locked.
    bool Trapped(float dt)
    {
        if (!Autopilot.On) { Lure(dt); return Autopilot.On; }
        if (Autopilot.Now == Autopilot.Stage.There) return false;
        trapped += dt;
        if (Free(dt)) return false;
        Talk();
        if (Autopilot.Now == Autopilot.Stage.Drives) Ride();
        if (GameInput.EnterExitDown) KickDoor();
        kicks = Mathf.Max(0f, kicks - Fades * dt);
        if (kicks > 0f) Work.Show("kick", "Eshikni tepyapti", kicks); else Work.Hide();
        if (kicks >= 1f) OpenDoor();
        return true;
    }

    // ------------------------------------------------------------------------ it notices
    void Lure(float dt)
    {
        if (!Car.Ignition || !Autopilot.Guards(Car)) return;
        lured += Mathf.Abs(Car.ForwardSpeed) * dt;
        if (lured < Lures || Health.Down || (nextTry -= dt) > 0f) return;
        nextTry = 0.5f; var traffic = TrafficManager.Instance;
        if (!traffic || !PoliceStation(out station)) return;                                  // nobody it could bring him to
        float way = traffic.DriveTo(Car, station);
        if (way < 0f && (tries += nextTry) < Patience) return;
        trapped = kicks = 0f; told = 0; denied = false;
        if (way >= 0f) Autopilot.Drive(station, way); else GiveUp();
        if (Car is CarController c) c.Signal.Off();
        HandsOff();
        Sfx.Play("car_lock", Car.transform.position + Vector3.up, 1f); CarAlarm.Hush(Car);
        Speech.Tell("say_d_tesla_1"); Toast.Say("Mashina o‘g‘irlikni sezdi: eshiklar qulflandi");
    }

    bool PoliceStation(out Vector3 at)
    {
        at = default; float best = float.MaxValue; Vector3 me = Car.transform.position; if (!Game.Roads || Game.Roads.pois == null) return false;
        foreach (var p in Game.Roads.pois) if (p.type == PoiType.Police && (p.pos - me).sqrMagnitude < best) { best = (p.pos - me).sqrMagnitude; at = p.pos; }
        return best < float.MaxValue;
    }

    /// What it says, and what he can do about it, one after the other.
    void Talk()
    {
        if (told == 0 && trapped > 2.8f) { told = 1; if (Autopilot.Now == Autopilot.Stage.Drives) Speech.Tell("say_d_tesla_3"); }
        if (told == 1 && trapped > 3.4f) { told = 2; Toast.Say("Chiqish uchun eshikni tez-tez teping"); }
        if (told == 2 && denied && trapped > 4.6f) { told = 3; Speech.Tell("say_d_tesla_2"); }
    }

    // ------------------------------------------------------------------------ on its way
    void Ride()
    {
        var traffic = TrafficManager.Instance; var police = PoliceForce.Instance; if (!traffic || traffic.Stuck(Car)) { GiveUp(); return; }
        if (traffic.Arrived(Car)) { Arrive(traffic, police); return; }
        float left = traffic.WayLeft(Car); Autopilot.Drive(station, left);
        if (Autopilot.Hurried) { Autopilot.Hurried = false; if (Autopilot.CanHurry) ShortFade.Run(() => { if (Autopilot.Now == Autopilot.Stage.Drives && Car.Alive() && TrafficManager.Instance) TrafficManager.Instance.Hurry(Car, Skip); }); }
        if (police && left < 200f && traffic.Stop(Car, out var at, out var way)) police.Expect(at, way, left);
    }

    /// It can't go on. Then they come to him.
    void GiveUp()
    {
        var c = Car; Autopilot.Stand(); if (TrafficManager.Instance) TrafficManager.Instance.Adopt(c);
        c.Driver = stopper ??= new StopDriver(); c.Ignition = false;
        if (PoliceForce.Instance) PoliceForce.Instance.Tell(c, c.transform.position, 1);
    }

    void Arrive(TrafficManager traffic, PoliceForce police)
    {
        var c = Car; Autopilot.Arrive(); Work.Hide(); traffic.Adopt(c); c.Driver = stopper ??= new StopDriver(); c.Ignition = false; kicks = 0f;
        Sfx.Play("car_unlock", c.transform.position + Vector3.up, 1f); Toast.Say("Politsiya! Eshik ochildi: qoching");
        if (police) police.Tell(c, c.transform.position, 1);
    }

    /// On its roof or burning it lets him go. true = he is free.
    bool Free(float dt)
    {
        var hurt = CarDamage.Of(Car); bool bad = Car.transform.up.y < 0.3f || hurt && hurt.Burning;
        upset = bad ? upset + dt : 0f; if (upset < 2f && !(hurt && hurt.Exploded)) return false;
        var c = Car; EndTrap(); if (TrafficManager.Instance) TrafficManager.Instance.Release(c);
        Sfx.Play("car_unlock", c.transform.position + Vector3.up, 1f);
        GiveWheel(); if (hands) hands.Drive(c.Rig.steeringWheel, 0.25f);
        return true;
    }

    // ------------------------------------------------------------------------ the door
    void KickDoor() { denied = true; kicks += Gives; due = true; }

    /// The lock gives way. Standing he gets out like from every other car; on the way he lets himself fall.
    void OpenDoor()
    {
        kicks = 0.99f;
        if (Mathf.Abs(Car.ForwardSpeed) > 1.5f) { if (CarDoorway.DoorIsFree(Car, false) || !DoorMover.Has(Car)) RollOut(); return; }        // not against a lamp post: a moment later
        kicks = 0f; goesOn = Autopilot.Now == Autopilot.Stage.Drives; Work.Hide(); Sfx.Play("hit_metal", DoorPlace(), 0.9f);
        if (TrafficManager.Instance) TrafficManager.Instance.Adopt(Car);
        Car.Driver = stopper ??= new StopDriver(); Now = State.Stopping; timer = 0f;
    }
    bool goesOn;

    Vector3 DoorPlace() { var b = Car.Rig.bounds; return Car.transform.TransformPoint(new Vector3(b.min.x, b.center.y, Car.Rig.driverSeat.z + 0.3f)); }

    void RollOut()
    {
        var old = Car; var c = old.transform; var b = old.Rig.bounds; float v = old.ForwardSpeed;
        Vector3 ahead = c.forward, left = -c.right; ahead.y = left.y = 0f; ahead.Normalize(); left.Normalize();
        Vector3 at = c.TransformPoint(new Vector3(b.min.x - 0.5f, 0f, old.Rig.driverSeat.z)); if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var floor, 3f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) at = floor.point;
        if (DoorMover.Has(old)) DoorMover.Of(old).Move(1f, 0.12f);
        Sfx.Play("hit_metal", DoorPlace(), 1f);
        goesOn = true; EndTrap(); LeaveSeat(); Show(true);
        PutAt(at, Quaternion.LookRotation(left)); body.enabled = true;
        shellOf = c; shell = c.GetComponentsInChildren<Collider>(); foreach (var x in shell) if (x && x.enabled) Physics.IgnoreCollision(body, x, true);
        Now = State.Down; CanEnter = false; near = null; right = true; flying = false; fall = -2f; roll = dip = spin = 0f;
        slide = ahead * (Mathf.Clamp(v * 0.7f, -11f, 11f)) + left * 2.4f; timer = slide.magnitude / 7.5f + 0.3f + 2.1f;
        turns = 360f * Mathf.Clamp(Mathf.RoundToInt(Mathf.Abs(v) / 7f), 1, 3) * (v < 0f ? 1f : -1f);
        if (person) person.Do(PersonAction.Fall, 0.03f, 0.42f);
        Sfx.Play("land", at, 1f, 0.8f); Sfx.Play("rub", at, 0.6f, 1.2f);
        FollowMe(); if (chaseCamera) chaseCamera.Kick(1.2f, 0.6f);
        Health.Hurt(Mathf.Min(Mathf.Max(0f, Mathf.Abs(v) - 4f) * 3f, Health.Now - 5f));
        if (PoliceForce.Instance) PoliceForce.Instance.Tell(old, at, 1);
    }

    /// He is out of it, or it is over for another reason.
    void EndTrap()
    {
        lured = nextTry = tries = trapped = kicks = upset = 0f; told = 0; denied = false; bool on = goesOn; goesOn = false;
        if (!Autopilot.On) return;
        Autopilot.End(); Work.Hide();
        if (TrafficManager.Instance && Car.Alive()) TrafficManager.Instance.Empty(Car, on);
    }

    // ------------------------------------------------------------------------ what one sees of it
    /// Nobody needs his hands at the wheel now: the left one pulls at the door, the right one holds on to the middle of the car.
    void HandsOff()
    {
        if (!hands) return;
        hands.LetAll(0.2f); hands.Hold(1, Car.transform, Car.Rig.driverSeat + new Vector3(0.285f, 0.085f, 0.20f), 0.35f);
        if (DoorMover.Has(Car)) { var d = DoorMover.Of(Car); hands.Hold(0, d.Door, d.Pull, 0.35f); }
    }

    Limb leg; Person legOf;
    float raised, foot, rests; bool due, strikes;
    bool Kicks => due || strikes || raised > 0f;

    /// His left foot goes out against the door, his body leans away from it. Quick ones run into each other: the leg stays up between them. Before the hands reach (HandReach).
    void KickPose(float dt)
    {
        if (Now != State.Driving || !Car.Alive()) { due = strikes = false; raised = foot = 0f; return; }
        if (strikes) { foot = Mathf.MoveTowards(foot, 1f, dt / 0.07f); if (foot >= 1f) { strikes = false; Knock(); } }
        else { foot = Mathf.MoveTowards(foot, 0f, dt / 0.11f); if (due && raised > 0.8f && foot < 0.35f) { due = false; strikes = true; } }
        rests = due || strikes ? 0f : rests + dt;
        bool up = rests < 0.16f; raised = Mathf.MoveTowards(raised, up ? 1f : 0f, dt / (up ? 0.08f : 0.22f));
        if (!person || !person.head || !person.head.parent || !person.head.parent.parent) return;
        Transform chest = person.head.parent.parent, spine = chest.parent, hips = spine ? spine.parent : null, c = Car.transform; if (!hips) return;
        if (legOf != person) { legOf = person; Transform thigh = hips.Find("ThighL"), shin = thigh ? thigh.Find("ShinL") : null, end = shin ? shin.Find("FootL") : null; leg = end ? new Limb(thigh, shin, end) : null; }
        float w = Soft(raised), lean = w * (0.45f + 0.55f * foot); spine.rotation = Quaternion.AngleAxis(-9f * lean, c.forward) * spine.rotation; chest.rotation = Quaternion.AngleAxis(-7f * lean, c.forward) * chest.rotation;
        if (leg == null) return;
        // The ankle: first drawn up before the seat, then so far out that the sole is at the lining of the door, 12 cm inside of the car's side.
        Vector3 seat = Car.Rig.driverSeat, drawn = seat + new Vector3(-0.13f, -0.06f, 0.40f), hit = new Vector3(Car.Rig.bounds.min.x + 0.12f + 0.10f * person.scale, seat.y - 0.08f, seat.z + 0.50f);
        leg.Solve(c.TransformPoint(Vector3.Lerp(drawn, hit, foot * foot)), c.rotation * Quaternion.LookRotation(new Vector3(0f, 0.6f, 0.8f), Vector3.right), c.TransformDirection(new Vector3(0.25f, 1f, -0.1f)), w, person.scale, 0f);
    }

    static float Soft(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    void Knock()
    {
        Vector3 at = DoorPlace(); Sfx.Play("hit_metal", at, 0.55f + 0.4f * kicks, UnityEngine.Random.Range(0.9f, 1.05f)); Sfx.Play("bump", at, 0.6f);
        if (DoorMover.Has(Car)) DoorMover.Of(Car).Give(0.025f + 0.06f * kicks);
        if (chaseCamera) chaseCamera.Kick(0.35f, UnityEngine.Random.value < 0.5f ? -0.3f : 0.3f);
    }
}
