using UnityEngine;

/// A locked car: he breaks the window on his side, gets in, and connects two wires under the steering wheel, because he has no key. Everything else
/// (walking to the door, climbing in, driving) is the same as with every other car.
public partial class PlayerOnFoot
{
    const float Howls = 14f;                       // seconds an alarm goes on
    const float Swing = 0.16f, Calm = 0.34f;       // s until he strikes, and from the broken glass until he opens the door

    PlayerFists fists;
    CarPart pane; bool swung, broke, wiring; float brokeAt, nextSpark, bow;

    /// The car within reach is locked.
    public bool Locked => CanEnter && near.Alive() && near.transform.TryGetComponent<CarPapers>(out var p) && p.locked;

    static readonly Vector3[] Under = { new Vector3(-0.07f, -0.17f, 0.10f), new Vector3(0.06f, -0.16f, 0.10f) };      // his hands below the steering wheel, from its middle

    // ------------------------------------------------------------------------ the window
    void BreakIn()
    {
        Now = State.Breaking; timer = 0f; speed = 0f; swung = broke = false;
        pane = byDoor || !right ? CarPart.DoorL : CarPart.WindDR;
        if (person) person.Do(PersonAction.Idle, 0.12f);
    }

    /// Where his fist goes: the front half of the window on his side.
    Vector3 Pane()
    {
        var r = Car.Rig; float x = r.bounds.extents.x - 0.06f;
        float z = byDoor && DoorMover.Has(Car) ? DoorMover.Of(Car).EdgeZ + 0.32f : r.driverSeat.z;
        return Car.transform.TransformPoint(new Vector3(r.bounds.center.x + (pane == CarPart.DoorL ? -x : x), r.driverSeat.y + 0.55f, z));
    }

    void AtTheWindow(float dt)
    {
        if (!CarStillThere()) return;
        timer += dt;
        Vector3 at = Pane(), to = at - transform.position; to.y = 0f;
        if (to.sqrMagnitude > 0.01f && !(broke && timer > brokeAt + 0.2f)) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 720f * dt);
        sideways = Mathf.MoveTowards(sideways, 0f, 400f * dt);
        if (chaseCamera) chaseCamera.LookAt(Car.transform.TransformPoint(Car.Rig.driverSeat), dt);
        if (!swung && timer > Swing)
        {
            swung = true;
            if (!fists) TryGetComponent(out fists);
            if (fists && fists.isActiveAndEnabled) fists.At(at, Smash); else Smash();
        }
        if (!broke) { if (timer > 1.5f) Smash(); return; }
        if (timer < brokeAt + Calm) return;
        Sfx.Play("car_unlock", at, 0.35f);                                       // he reaches in and pulls the knob
        if (byDoor) Enter(); else EnterInTheDark();
    }

    void Smash()
    {
        if (broke || Now != State.Breaking || !Car.Alive()) return;
        broke = true; brokeAt = timer;
        var papers = CarPapers.Of(Car); Vector3 at = Pane(); var hurt = CarDamage.Of(Car);
        if (hurt) hurt.Smash(pane); else Sfx.Play("glass", at, 0.65f);
        if (chaseCamera) chaseCamera.Kick(0.5f, Random.Range(-0.3f, 0.3f));
        papers.taken = true; CarAlarm.Ring(Car, Howls); papers.locked = false;
        Miss(Car); Crime.Report(CrimeKind.BrokeIn, Car.transform.position, Car);
    }

    // ------------------------------------------------------------------------ the wires
    /// He has sat down: the car is his, or at first only its wires.
    void GiveWheel()
    {
        bool keyless = CarPapers.Of(Car).wires > 0f;
        Car.Driver = keyless ? stopper ??= new StopDriver() : MakeDriver != null ? MakeDriver() : new SimpleDriver();
        Car.Ignition = !keyless;                                                 // a wreck takes neither
    }

    /// One picture of it. false = there is nothing to connect (any more).
    bool Wire(float dt)
    {
        if (!Car.transform.TryGetComponent<CarPapers>(out var papers) || papers.wires <= 0f) return false;
        var wheel = Car.Rig.steeringWheel; bool box = CarPapers.Work(Car.Spec) >= 4f;
        if (!wiring)
        {
            wiring = true; nextSpark = 0.35f;
            if (wheel && hands) { hands.LetAll(0.1f); for (int i = 0; i < 2; i++) hands.Hold(i, wheel.parent, wheel.localPosition + Under[i], 0.3f); }
        }
        papers.wires -= dt;
        if ((nextSpark -= dt) < 0f)
        {
            nextSpark = Random.Range(0.3f, 0.7f); Vector3 at = wheel ? wheel.parent.TransformPoint(wheel.localPosition + Under[1] * 1.1f) : Car.transform.TransformPoint(Car.Rig.driverSeat + Vector3.up * 0.4f);
            Sfx.Play("spark", at, box ? 0.25f : 0.5f, box ? 1.25f : 1f);
            if (!box) CrashEffects.Sparks(at, Car.transform.up * 0.3f - Car.transform.forward * 0.4f, 5);
        }
        Work.Show("bolt", box ? "Tizimga ulanyapti" : "Simlarni ulayapti", 1f - papers.wires / CarPapers.Work(Car.Spec));
        if (papers.wires > 0f) return true;
        papers.wires = 0f; StopWiring(); CarAlarm.Hush(Car);
        GiveWheel(); if (hands) hands.Drive(wheel, 0.25f);
        return false;
    }

    void StopWiring() { if (!wiring) return; wiring = false; Work.Hide(); }

    /// His back bends over the wheel while he looks for them. Before the hands reach there (HandReach).
    void Bow(float dt)
    {
        bow = Mathf.MoveTowards(bow, wiring ? 1f : 0f, dt * 3.5f);
        if (bow <= 0f || !person || !person.head || !person.head.parent || !person.head.parent.parent) return;
        float k = bow * bow * (3f - 2f * bow); Vector3 side = transform.right; Transform chest = person.head.parent.parent, spine = chest.parent;
        if (spine) spine.rotation = Quaternion.AngleAxis(13f * k, side) * spine.rotation;
        chest.rotation = Quaternion.AngleAxis(11f * k, side) * chest.rotation;
        person.head.rotation = Quaternion.AngleAxis(16f * k, side) * person.head.rotation;
    }
}
