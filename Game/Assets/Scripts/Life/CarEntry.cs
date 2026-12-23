using UnityEngine;

/// One person getting into a car or out of it through the driver's door: hand on the handle, the door swings open,
/// sits down, pulls it shut. Used by the player and by the people of the city. Works in the space of the car, so it
/// also fits when the car still rolls a little. The numbers of the two clips are the ones of Blender/people/clips.py.
public class CarEntry
{
    public enum Phase : byte { None, Reach, Open, Wait, StepIn, In, Settle, Push, Out, Away, Done }

    const float OutX = 0.78f;                       // standing at the open door: metres beside the seat, at scale 1
    const float InTime = 0.95f, OutTime = 0.90f;    // length of the clips
    const float ReachTime = 0.2f, OpenTime = 0.55f, ShutTime = 0.36f, PushTime = 0.3f, AwayTime = 0.55f;

    public Phase Now { get; private set; }
    public bool Busy => Now != Phase.None && Now != Phase.Done;
    public bool Into { get; private set; }
    /// Getting in: on the seat, the door closes.
    public bool Seated => Into && Now >= Phase.Settle;
    /// Getting out: the doorway is free for the next person.
    public bool Clear => !Into && (Now == Phase.None || Now >= Phase.Away);
    /// Somebody is still in the seat: the person opens the door and waits beside it.
    public bool SeatTaken;
    /// Getting out: does not close the door, because somebody else gets in.
    public bool LeaveOpen;
    /// 1 = normal, 1.5 = in a hurry.
    public float Haste = 1f;

    public ICar Car { get; private set; }
    public Person Who { get; private set; }
    public DoorMover Door { get; private set; }

    Transform mover;
    HandReach hands;
    float t, yaw, fromYaw, ground, seatY, size;
    Vector3 at, from, rest;                         // places in the space of the car
    bool first, second;

    // ======================================================================== start
    /// From a place close to the door. mover = the object that carries the person.
    public void StartIn(Person who, Transform mover, ICar car, float haste = 1f)
    {
        Begin(who, mover, car, true, haste);
        Go(Phase.Reach);
        hands.Hold(0, Door.Door, Door.Handle, ReachTime * 0.9f / Haste);
    }

    /// From the seat.
    public void StartOut(Person who, Transform mover, ICar car, float haste = 1f)
    {
        Begin(who, mover, car, false, haste);
        at = Seat(); yaw = 0f;
        if (Door.Open > 0.9f) StartClipOut();
        else { Go(Phase.Push); hands.Hold(0, Door.Door, Door.Pull, 0.12f / Haste); }
    }

    void Begin(Person who, Transform mover, ICar car, bool into, float haste)
    {
        Who = who; this.mover = mover; Car = car; Into = into; Haste = haste; SeatTaken = LeaveOpen = false;
        Door = DoorMover.Of(car); hands = HandReach.Of(who); size = who.scale;
        if (who.animator) who.animator.speed = haste;
        at = car.transform.InverseTransformPoint(mover.position);
        yaw = Mathf.DeltaAngle(car.transform.eulerAngles.y, mover.eulerAngles.y);
        seatY = car.Rig.driverSeat.y - who.seatHip * size;
        ground = GroundAt(car, Doorway());
        rest = Vector3.zero;
    }

    /// Stops in the middle, for example when the car is gone.
    public void Abort()
    {
        if (hands) hands.LetAll();
        if (Who && Who.animator) Who.animator.speed = 1f;
        Now = Phase.None;
    }

    void Go(Phase p) { Now = p; t = 0f; from = at; fromYaw = yaw; first = second = false; }

    void Finish()
    {
        if (Who.animator) Who.animator.speed = 1f;
        Now = Phase.Done;
    }

    // ======================================================================== places, in the space of the car
    Vector3 Seat() => new Vector3(Car.Rig.driverSeat.x, seatY, Car.Rig.driverSeat.z);
    Vector3 Doorway() => new Vector3(Car.Rig.driverSeat.x - OutX * size, ground, Car.Rig.driverSeat.z);
    Vector3 Behind() => new Vector3(Door.SideX - 0.44f, ground, Door.EdgeZ - 0.22f);           // the open door swings past here
    Vector3 Aside() => Behind() + new Vector3(-0.32f, 0f, -0.42f);

    /// Where somebody has to stand to open the door from outside, world space.
    public static Vector3 HandlePlace(ICar car)
    {
        var d = DoorMover.Of(car);
        Vector3 p = new Vector3(d.SideX - 0.44f, 0f, d.EdgeZ - 0.22f);
        p.y = GroundAt(car, p);
        return car.transform.TransformPoint(p);
    }

    static float GroundAt(ICar car, Vector3 p)
    {
        Vector3 w = car.transform.TransformPoint(new Vector3(p.x, 0.8f, p.z));
        return Physics.Raycast(w, Vector3.down, out var hit, 1.9f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore) ? car.transform.InverseTransformPoint(hit.point).y : 0f;
    }

    // ======================================================================== every frame
    static float Ease(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

    /// Returns true while it is still going on.
    public bool Step(float dt)
    {
        if (!Busy) return false;
        if (!Car.Alive() || !Who) { Abort(); return false; }
        dt *= Haste; t += dt;
        switch (Now)
        {
            case Phase.Reach:
            {
                Vector3 h = Behind(), to = Car.transform.InverseTransformPoint(Door.Door.TransformPoint(Door.Handle)) - h;
                Glide(h, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, Ease(0f, 1f, t / ReachTime), dt);
                if (t >= ReachTime) { Door.Move(1f, OpenTime / Haste); Go(Phase.Open); }
                break;
            }
            case Phase.Open:
            {
                float k = t / OpenTime;
                if (SeatTaken) Glide(Aside(), 48f, Ease(0.05f, 0.85f, k), dt); else Glide(Doorway(), 55f, Ease(0.32f, 1f, k), dt);
                if (k > 0.58f && !first) { first = true; hands.Let(0, 0.2f); }
                if (k >= 1f) { if (SeatTaken) Go(Phase.Wait); else StartClipIn(); }
                break;
            }
            case Phase.Wait:
                Glide(Aside(), 48f, 1f, dt);
                if (!SeatTaken) Go(Phase.StepIn);
                break;
            case Phase.StepIn:
                Glide(Doorway(), 55f, Ease(0f, 1f, t / 0.42f), dt);
                if (t >= 0.42f) StartClipIn();
                break;
            case Phase.In:
            {
                float k = t / InTime, move = Ease(0.10f, 0.70f, k);
                at = Vector3.Lerp(Doorway(), Seat(), move) + rest * (1f - Ease(0f, 0.2f, k)); yaw = 55f * (1f - Ease(0.10f, 0.62f, k));
                Put(move);
                if (k > 0.76f && !first) { first = true; hands.Hold(0, Door.Door, Door.Pull, 0.13f / Haste); }
                if (k > 0.86f && !second) { second = true; Door.Move(0f, ShutTime / Haste); }
                if (k < 1f) break;
                Who.Do(PersonAction.Sit, 0.12f);
                Go(Phase.Settle);
                break;
            }
            case Phase.Settle:
                at = Seat(); yaw = 0f; Put(1f);
                if (Door.Busy) break;
                if (Door.Open > 0.02f && t < 1f) { Door.Move(0f, ShutTime / Haste); break; }
                hands.Let(0, 0.18f);
                Finish();
                break;

            case Phase.Push:
                Put(1f);
                if (t > 0.1f && !first) { first = true; Door.Move(1f, 0.42f / Haste); }
                if (t >= PushTime) StartClipOut();
                break;
            case Phase.Out:
            {
                float k = t / OutTime, move = Ease(0.24f, 0.90f, k);
                at = Vector3.Lerp(Seat(), Doorway(), move); yaw = -60f * Ease(0.08f, 0.72f, k);
                Put(1f - move);
                if (k > 0.16f && !first) { first = true; hands.Let(0, 0.2f); }
                if (k < 1f) break;
                if (LeaveOpen) Finish(); else Go(Phase.Away);
                break;
            }
            case Phase.Away:
            {
                float k = t / AwayTime;
                Glide(Behind(), 14f, Ease(0f, 0.8f, k), dt);
                if (k > 0.15f && !first) { first = true; hands.Hold(0, Door.Door, Door.Edge, 0.16f / Haste); }
                if (k > 0.36f && !second) { second = true; Door.Move(0f, 0.4f / Haste); }
                if (k < 1f || Door.Busy) break;
                hands.Let(0, 0.2f);
                Finish();
                break;
            }
        }
        return Busy;
    }

    /// The person walks on by himself, the door falls shut behind him.
    public void WalkOff()
    {
        if (Now != Phase.Away) return;
        Door.Move(0f, 0.45f);
        hands.LetAll(0.2f);
        Finish();
    }

    void StartClipIn()
    {
        Go(Phase.In);
        rest = at - Doorway();
        Who.Do(PersonAction.GetIn, 0.1f);
    }

    void StartClipOut() { Go(Phase.Out); Who.Do(PersonAction.GetOut, 0.1f); }

    /// A few steps from where this phase began, with walking legs.
    void Glide(Vector3 goal, float goalYaw, float k, float dt)
    {
        Vector3 before = at;
        at = Vector3.Lerp(from, goal, k); at.y = Mathf.Lerp(from.y, ground, k);
        yaw = fromYaw + Mathf.DeltaAngle(fromYaw, goalYaw) * k;
        Put(0f);
        Vector3 step = at - before; step.y = 0f;
        float a = yaw * Mathf.Deg2Rad, ahead = step.x * Mathf.Sin(a) + step.z * Mathf.Cos(a);
        Who.Walk(dt > 0f ? step.magnitude / dt * (ahead < -0.3f * step.magnitude ? -1f : 1f) : 0f, dt);
    }

    void Put(float inside)
    {
        var c = Car.transform;
        Quaternion q = c.rotation * Quaternion.Euler(0f, yaw, 0f);
        if (inside < 1f)
        {
            // Outside people stand upright, inside they lean with the car.
            Vector3 f = q * Vector3.forward; f.y = 0f;
            if (f.sqrMagnitude > 1e-4f) q = Quaternion.Slerp(Quaternion.LookRotation(f, Vector3.up), q, inside);
        }
        mover.SetPositionAndRotation(c.TransformPoint(at), q);
    }
}
