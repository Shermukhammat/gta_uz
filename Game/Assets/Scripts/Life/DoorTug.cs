using UnityEngine;

/// Somebody is pulled out of his car and does not want to: he holds on to the steering wheel, flies out and lies on the street, or keeps his car and drives off.
/// And a thief of the street who does the same to other drivers.
public partial class DoorLife
{
    const float Lying = 1.9f, Rising = 2.25f;

    Scene Of(ICar car, Stage stage) { foreach (var s in scenes) if (s.car == car && s.stage == stage) return s; return null; }

    /// The door of a car that somebody drives is open. From now on he can be seen on his seat, whoever he is. false = there is nobody to show.
    public bool Hold(ICar car, int look, Say first = Say.Owner)
    {
        var people = PedestrianManager.Instance; if (!people) return false;
        var t = car.transform; var s = new Scene { kind = Kind.Evicted, car = car, look = look, stage = Stage.Holds };
        s.body = people.Appear(look, t.TransformPoint(car.Rig.driverSeat), t.forward); if (s.body == null) return false;
        if (SeatedDrivers.Instance) SeatedDrivers.Instance.Drop(car);
        s.body.entry = s.entry; s.body.person.Do(PersonAction.Sit, 0f); HandReach.Of(s.body.person).Drive(car.Rig.steeringWheel, 0.02f); ShowDoor(s, true);
        s.way = OwnerRules.Of(look, s.body.person.pace); s.stood = t.position; s.seer = people.SeerOf(s.body); scenes.Add(s); SitStill(s); s.body.w.dir = t.forward;
        people.Shout(s.body, first);
        return true;
    }

    /// Who holds on there.
    public PedestrianManager.Body Holder(ICar car) => Of(car, Stage.Holds)?.body;
    public bool Fights(ICar car) => Of(car, Stage.Holds)?.way == OwnerRules.Way.Fights;
    /// 0..1, how much he comes towards the one who pulls.
    public void Gives(ICar car, float share) { var s = Of(car, Stage.Holds); if (s != null) s.leans = share; }

    /// He has lost his hold. thrown = he is torn out and falls, otherwise he gets out by himself. Ask the result when the doorway is Clear.
    public CarEntry LetsGo(ICar car, bool thrown)
    {
        var s = Of(car, Stage.Holds); if (s == null) return null;
        HandReach.Of(s.body.person).LetAll(0.08f); s.thrown = thrown;
        s.entry.StartOut(s.body.person, s.body.t, car, thrown ? 1.7f : 1.3f); s.entry.LeaveOpen = true; s.entry.Step(0f); Next(s, Stage.Out);
        return s.entry;
    }

    /// He was the stronger one: the door falls shut and he steps on the gas. false = he can not drive on from here.
    public bool Keeps(ICar car)
    {
        var s = Of(car, Stage.Holds); var traffic = TrafficManager.Instance; if (s == null || !traffic) return false;
        traffic.Adopt(car); if (!traffic.DriveOn(car, s.look)) return false;
        PedestrianManager.Instance.Vanish(s.body); s.body = null; scenes.Remove(s);
        DoorMover.Of(car).Move(0f, 0.35f); var c = traffic.Find(car); if (c == null) return true;
        if (SeatedDrivers.Instance) SeatedDrivers.Instance.Seat(c); if (c.agent != null) c.agent.rush = 4f;
        Sfx.Play("horn", c.Position + Vector3.up, 0.7f, c.hornPitch);
        return true;
    }

    void SitStill(Scene s)
    {
        var p = s.body.person; var r = s.car.Rig; var on = s.car.transform; float shake = s.leans > 0f ? Mathf.Sin(Time.time * 17f) * 0.012f : 0f;
        s.body.t.SetPositionAndRotation(on.TransformPoint(r.driverSeat - Vector3.up * (p.seatHip * p.scale) + new Vector3(-0.13f * s.leans + shake, 0f, 0f)), on.rotation * Quaternion.Euler(0f, -14f * s.leans, 9f * s.leans));
        s.body.w.pos = s.body.t.position;
    }

    // ======================================================================== on the ground
    /// He flies a step away from the door and falls. back = onto his back, because somebody has pushed him.
    void Throw(Scene s, bool back)
    {
        var t = s.car.transform; Vector3 away = (-t.right - t.forward * 0.35f).normalized; away.y = 0f;
        s.onBack = back; s.up = false; s.from = s.body.t.position; s.to = s.from + away * (back ? 0.9f : 0.75f); s.body.entry = s.entry;
        if (Physics.Raycast(s.from + Vector3.up * 0.6f, away, out var hit, 2.4f, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Car), QueryTriggerInteraction.Ignore) && hit.distance < 1.4f) s.to = s.from + away * Mathf.Max(0f, hit.distance - 0.5f);
        s.turn = Quaternion.LookRotation(back ? -away : away); s.turned = s.body.t.rotation;
        s.body.lies = true; s.body.onFace = !back; s.body.person.Do(back ? PersonAction.FallBack : PersonAction.Fall, 0.06f); Next(s, Stage.Lies);
    }

    bool Lies(Scene s, PedestrianManager people)
    {
        var b = s.body; if (b.w.down) { s.body = null; return End(s); }
        float k = Mathf.SmoothStep(0f, 1f, s.t / 0.5f); Vector3 p = Vector3.Lerp(s.from, s.to, k);
        if (Physics.Raycast(p + Vector3.up * 0.9f, Vector3.down, out var hit, 2f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) p.y = Mathf.Lerp(s.from.y, hit.point.y, k);
        b.t.SetPositionAndRotation(p, Quaternion.Slerp(s.turned, s.turn, k)); b.w.pos = p; b.w.dir = b.t.forward;
        if (s.next == 0f && s.t > 0.55f) { s.next = 1f; Sfx.Play("bump", p + Vector3.up * 0.3f, 0.7f, 0.95f); people.Shout(b, Say.Angry); }
        if (!s.up && s.t > Lying) { s.up = true; b.person.Do(s.onBack ? PersonAction.GetUpBack : PersonAction.GetUp, 0.15f); }
        if (s.t < Lying + Rising) return true;
        b.entry = null; b.lies = false; s.next = 1f;
        if (b.health < 100f) { people.Release(b); people.Sim.Flee(b.w, PlayerOnFoot.Instance ? PlayerOnFoot.Instance.transform.position : s.car.transform.position, 12f); s.body = null; return End(s); }
        if (s.kind == Kind.Thief) { people.Release(b); people.Sim.Flee(b.w, s.car.transform.position, 9f); s.body = null; return End(s); }
        if (s.beaten) return ToPavement(s, people);
        Beside(s, people); Next(s, Stage.Angry);
        return true;
    }

    /// The player sits in this man's car and holds on. 0 = it goes on, 1 = the player has pushed him away, -1 = he has him.
    int Tear(Scene s, PedestrianManager people, PlayerOnFoot hero, float dt)
    {
        if (!Scuffle.Is(s))
        {
            if (Scuffle.On || Arrest.Held) return 0;                                                          // somebody else is at it
            Scuffle.Begin(s, "Egasi sizni tortyapti: tez-tez bosing").Clings(Might.Hero(hero.person), Might.Of(s.body.person, s.look)); people.Shout(s.body, Say.Out);
            var a = hero.person ? hero.person.armL : null; if (a != null && a.Length > 1 && a[1]) { var h = HandReach.Of(s.body.person); h.Hold(0, a[1], Vector3.zero, 0.2f); h.Hold(1, a[1], new Vector3(0f, 0.08f, 0f), 0.2f); }
        }
        TugPose.Show(s.body.person, hero.person, 1f - Scuffle.Bar);
        int end = Scuffle.Step(s, dt); if (end != 0) HandReach.Of(s.body.person).LetAll(0.1f);
        return end;
    }

    /// The thief in his car was the stronger one.
    void Shoved(Scene s, PlayerOnFoot hero)
    {
        s.entry.Abort(); hero.HoldWheel(); DoorMover.Of(s.car).Move(0f, 0.5f); s.beaten = true; s.next = 0f; Sfx.Play("punch", s.body.t.position + Vector3.up, 0.6f); Throw(s, true);
    }

    // ======================================================================== other thieves
    [Tooltip("Seconds between two car thefts of other people, where the player can see them.")]
    public float robberies = 140f;
    float nextRobbery = 60f;
    /// For films and tests: as soon as a car waits near somebody.
    public void RobSomebody() => nextRobbery = 0f;
    /// For tests: how many were robbed, and how many have kept their car.
    public int Robberies { get; private set; }
    public int Kept { get; private set; }

    bool BeginRobbery(TrafficManager traffic, PedestrianManager people)
    {
        var cam = Camera.main; if (!cam || Wanted.Stars > 0) return false;
        foreach (var c in traffic.Cars)
        {
            if (c.use != TrafficCar.Use.Lane || c.agent == null || c.agent.why != HoldReason.Light || c.agent.v > 0.3f || c.busy || c.nobody || c.errand || c.crew || c.Length > 5.5f || !DoorMover.Has(c.car)) continue;
            Vector3 to = c.Position - Game.Focus.position; float d = to.sqrMagnitude; if (d < 64f || d > 1600f || c.car == (PlayerOnFoot.Instance ? PlayerOnFoot.Instance.Car : null)) continue;
            if (Vector3.Dot(c.Position - cam.transform.position, cam.transform.forward) < 3f || !CarDoorway.DoorCanOpen(c.car) || !CarPapers.Of(c.car).Strange || CarPapers.Of(c.car).police) continue;
            var b = people.Borrow(c.Position, 18f); if (b == null || b.person.pace < 1.05f) continue;
            CarDoorway.RouteAround(c.car, b.w.pos, CarEntry.HandlePlace(c.car), way); people.Sim.Send(b.w, way); b.w.hurry = 6f; b.w.sprint = OwnerRules.Sprint;
            scenes.Add(new Scene { kind = Kind.Thief, stage = Stage.Runs, car = c.car, body = b, look = b.look, seer = people.SeerOf(b) });
            return true;
        }
        return false;
    }

    bool Runs(Scene s, TrafficManager traffic)
    {
        var c = traffic.Find(s.car); if (c == null || c.use != TrafficCar.Use.Lane || s.t > 12f || s.body.w.state > WalkerState.Errand) return End(s);
        traffic.HoldStill(s.car); if (!s.body.w.arrived) return true;
        if (!CarDoorway.DoorCanOpen(s.car) || traffic.DrivesOff(s.car)) return End(s);
        int look = traffic.Release(s.car); traffic.Adopt(s.car); s.victim = look; s.body.entry = s.entry; ShowDoor(s, true); s.entry.StartIn(s.body.person, s.body.t, s.car, 1.4f); s.entry.SeatTaken = look >= 0;
        Next(s, Stage.Robs);
        return true;
    }

    bool Robs(Scene s, TrafficManager traffic, PedestrianManager people, float dt)
    {
        if (s.victim >= 0 && s.entry.Now >= CarEntry.Phase.Open && s.entry.Door.Open > 0.9f)
        {
            var him = Holder(s.car);
            if (him == null) { if (!Hold(s.car, s.victim)) s.victim = -1; else { him = Holder(s.car); s.free = 1.1f + 1.2f * (float)rnd.NextDouble(); s.pulled = Might.Of(s.body.person, s.look) * (0.85f + 0.5f * (float)rnd.NextDouble()) > Might.Of(him.person, s.victim); } }
            else if ((s.free -= dt) > 0f) { Gives(s.car, 0.5f + 0.4f * Mathf.Sin(s.t * 7f)); TugPose.Show(s.body.person, him.person, 0.5f); if (s.next == 0f && s.free < 1f) { s.next = 1f; people.Shout(him, Say.Fight); } }
            else if (!s.pulled && Keeps(s.car)) { s.entry.Abort(); s.next = 0f; Kept++; Throw(s, true); return true; }
            else
            {
                var v = Of(s.car, Stage.Holds); s.thief = LetsGo(s.car, true); v.robbed = true; if (v.way == OwnerRules.Way.Fights) v.way = OwnerRules.Way.Chases; s.victim = -1; Robberies++;
            }
        }
        if (s.entry.SeatTaken && s.victim < 0 && (s.thief == null || s.thief.Clear)) s.entry.SeatTaken = false;
        if (s.entry.Step(dt)) return true;
        people.Vanish(s.body); s.body = null; CarPapers.Of(s.car).taken = true;
        if (traffic.DriveOn(s.car, s.look) && traffic.Find(s.car) is TrafficCar c) { if (SeatedDrivers.Instance) SeatedDrivers.Instance.Seat(c); if (c.agent != null) c.agent.rush = 6f; }
        return End(s);
    }
}
