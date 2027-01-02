using UnityEngine;

/// The player tears a driver out of his car. Who is weak or afraid comes at once, a strong one holds on to the steering wheel: then it needs quick fingers,
/// and who is too slow is pushed away and sees the car drive off.
public partial class PlayerOnFoot
{
    bool tugs, scared, cried; float letsGo, hitAt;

    /// From GetIn, while somebody still sits there.
    void PullDriver(float dt)
    {
        var doors = DoorLife.Instance;
        if (!tugs)
        {
            if (entry.Now < CarEntry.Phase.Open || entry.Door.Open <= 0.9f) return;
            scared = Arsenal.Now;
            if (!doors || !doors.Hold(Car, leaverLook, scared ? Say.Fear : Say.Owner)) { leaver = null; leaverLook = -1; if (SeatedDrivers.Instance) SeatedDrivers.Instance.Drop(Car); Steal(null); return; }
            tugs = true; letsGo = hitAt = timer = 0f; cried = false;
            return;
        }
        if (entry.Now < CarEntry.Phase.Wait) return;
        var him = doors ? doors.Holder(Car) : null; if (him == null) { tugs = false; leaverLook = -1; Scuffle.End(this); return; }
        timer += dt;
        if (scared) { if (timer > 0.25f) Torn(doors, false); return; }                         // nobody pulls against a gun
        if (!Scuffle.Is(this))
        {
            var way = OwnerRules.Of(leaverLook, him.person.pace); float gives = way == OwnerRules.Way.Calls ? 0.7f : way == OwnerRules.Way.Chases ? 0.4f : 0f;
            Scuffle.Begin(this, "Haydovchini torting: tez-tez bosing", "TORTISH").Tears(Might.Hero(person), Might.Of(him.person, leaverLook), gives);
            var a = him.person.armL; if (hands && a != null && a.Length > 1 && a[1]) { hands.Hold(0, a[1], Vector3.zero, 0.2f); hands.Hold(1, a[1], new Vector3(0f, 0.08f, 0f), 0.2f); }
        }
        if (timer > 0.9f && hitAt == 0f) hitAt = timer;
        if (timer > 0.6f && !cried) cried = PedestrianManager.Instance.Shout(him, Say.Fight) > 0f;
        if (hitAt > 0f && timer > hitAt + 1f && doors.Fights(Car)) { hitAt = timer; Health.Hurt(4f); Sfx.Play("hit_soft", transform.position + Vector3.up * 1.4f, 0.7f); if (chaseCamera) chaseCamera.Kick(0.4f, 0.12f); }       // he kicks
        Vector3 away = transform.position - Car.transform.position; letsGo = GameInput.Move.magnitude > 0.7f && Against(-away) ? letsGo + dt : 0f;
        doors.Gives(Car, Scuffle.Bar); TugPose.Show(person, him.person, Scuffle.Bar);
        int end = letsGo > 0.35f ? -1 : Scuffle.Step(this, dt, 0f, GameInput.EnterExitDown);
        if (end > 0) Torn(doors, true); else if (end < 0) Pushed(doors, letsGo > 0.35f);
    }

    void Torn(DoorLife doors, bool thrown)
    {
        tugs = false; if (hands) hands.LetAll(0.15f);
        leaver = doors.LetsGo(Car, thrown); leaverLook = -1;
        Steal(leaver != null ? doors.Owner(leaver) : null);
    }

    /// The driver was stronger, or the player has let go of him.
    void Pushed(DoorLife doors, bool gaveUp)
    {
        var car = Car; Scuffle.End(this);
        if (!doors.Keeps(car)) { if (TrafficManager.Instance) TakeOver(); Torn(doors, true); return; }          // he can not drive away from here
        tugs = false; leaverLook = -1; Vector3 at = transform.position, away = -car.transform.right; Quaternion turn = transform.rotation;
        Crime.Report(CrimeKind.BrokeIn, at, car);
        LeaveSeat(); PutAt(at, turn); StartWalking(); nextLook = Time.time + 1.5f;
        if (gaveUp) return;
        Knock(away * 2.6f, 0.4f); Sfx.Play("punch", at + Vector3.up, 0.7f); Toast.Say("Haydovchi mashinasini bermadi");
    }

    /// Something else has happened in the middle of it.
    void StopPull() { if (!tugs) return; tugs = false; Scuffle.End(this); if (DoorLife.Instance && Car.Alive()) { if (!DoorLife.Instance.Keeps(Car)) DoorLife.Instance.LetsGo(Car, false); } }
}
