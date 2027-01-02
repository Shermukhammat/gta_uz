using System;
using UnityEngine;

/// The hero in a small play (Fuelling, JetEntry): somebody else says where he stands, he lends his body, gets out of his car for it and back in. All the time the
/// game goes on as before: who came in a car still is the driver of that car, with the brake on.
public partial class PlayerOnFoot : IFiller
{
    Func<float, bool> scene;                       // one picture of the play, false = it is over
    bool fromSeat;
    byte part;                                     // through the door of the car: 0 not begun, 1 on the way, 2 waits for the dark, 3 done in the dark

    /// He plays in this one.
    public bool Plays(Func<float, bool> act) => Now == State.Scene && scene == act;

    /// Begins at the wheel or on foot. false = he has something else to do.
    public bool Play(Func<float, bool> act)
    {
        if (act == null) return false;
        if (Now == State.Driving && Car.Alive()) { Car.Driver = stopper ??= new StopDriver(); fromSeat = true; }
        else if (Now == State.Walking)
        {
            body.enabled = false; near = null; fromSeat = false; speed = fall = ease = sideways = 0f; slide = Vector3.zero;
            if (visual) { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; }
        }
        else return false;
        scene = act; part = 0; CanEnter = false; Now = State.Scene;
        return true;
    }

    void PlayScene(float dt)
    {
        var act = scene;
        if (act != null && act(dt)) return;
        if (Now == State.Scene && scene == act) PlayedOut();
    }

    /// Something came between: who sits drives on, who is outside stays there.
    public void Break()
    {
        if (Now != State.Scene) return;
        if (entry.Busy) { bool into = entry.Into; StopEntry(); if (Car.Alive()) { if (into) Sit(); else Beside(); } }
        PlayedOut();
    }

    void PlayedOut()
    {
        scene = null; part = 0;
        if (transform.parent && Car.Alive())
        {
            Now = State.Driving;
            GiveWheel();
        }
        else
        {
            if (fromSeat && Car.Alive()) SwitchOff(Car);
            Vector3 at = transform.position; Quaternion turn = transform.rotation;
            LeaveSeat(); PutAt(at - Vector3.up * 0.02f, turn); StartWalking();
        }
        if (wantedHero >= 0) SetHero(wantedHero);
    }

    void StopEntry() { if (!entry.Busy) return; var d = entry.Door; entry.Abort(); if (d) d.ShutNow(); }

    /// Out of the seat at once, to where he stands when he has shut the door.
    void Beside()
    {
        if (hands) hands.LetAll(0f);
        if (transform.parent) transform.SetParent(null, true);
        transform.localScale = Vector3.one;
        PutAt(CarEntry.HandlePlace(Car), Car.transform.rotation * Quaternion.Euler(0f, 14f, 0f));
        if (person) person.Do(PersonAction.Idle, 0f);
    }

    bool ByDoor => DoorMover.Has(Car) && CarDoorway.DoorCanOpen(Car);

    void InTheDark(Action what)
    {
        part = 2;
        ShortFade.Run(() => { if (Now != State.Scene || part != 2 || !Car.Alive()) return; what(); Sfx.Play("door_close", Car.transform.position + Vector3.up, 0.9f); part = 3; });
    }

    // ------------------------------------------------------------------ what the play asks of him
    public Vector3 At => transform.position;
    public float Yaw => transform.eulerAngles.y;
    public float Size => person ? person.scale : 1f;

    public bool Out(float dt)
    {
        if (!Car.Alive()) return true;
        if (dt > 1f) { StopEntry(); Beside(); part = 0; return true; }
        switch (part)
        {
            case 0:
                if (!ByDoor) { InTheDark(Beside); return false; }
                if (hands) hands.LetAll(0.12f);
                transform.SetParent(null, true); entry.StartOut(person, transform, Car, 1.15f); part = 1; return false;
            case 1: if (entry.Step(dt)) return false; break;
            case 2: return false;
        }
        part = 0; return true;
    }

    public bool In(float dt)
    {
        if (!Car.Alive()) return true;
        if (dt > 1f) { StopEntry(); Sit(); part = 0; return true; }
        switch (part)
        {
            case 0:
                if (!ByDoor) { InTheDark(Sit); return false; }
                entry.StartIn(person, transform, Car, 1.15f); entry.SeatTaken = false; part = 1; return false;
            case 1: if (entry.Step(dt)) return false; Sit(); break;
            case 2: return false;
        }
        part = 0; return true;
    }

    /// Exactly there, also in the air: on a ladder, in a seat.
    public void Put(Vector3 at, Quaternion turn) { transform.SetPositionAndRotation(at, turn); speed = 0f; grounded = true; }

    public void Stand(Vector3 at, float yaw, float v, float dt) => Stand(at, yaw, v, dt, false);

    /// own = the body goes on with the move it is in, a fall for example.
    public void Stand(Vector3 at, float yaw, float v, float dt, bool own)
    {
        transform.SetPositionAndRotation(StationMan.OnGround(at, transform.position.y, dt, out var on), Quaternion.Euler(0f, yaw, 0f));
        if (on) floor = Surfaces.Of(on);
        speed = v; grounded = true;
        if (own) return;
        if (person) person.Walk(v, dt);
        Steps(v);
    }

    public void Halt() { speed = 0f; if (person) person.Halt(); }
}
