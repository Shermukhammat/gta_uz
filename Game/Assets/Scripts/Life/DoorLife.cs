using System.Collections.Generic;
using UnityEngine;

/// Little scenes with car doors, where the player can see them: somebody parks, gets out and walks away; somebody walks to
/// a parked car, gets in and drives off; the driver of a car the player takes gets out first, and then does what OwnerRules says:
/// calls the police from the pavement, runs after his car, or pulls the thief out of it again.
[DefaultExecutionOrder(-80)]
public partial class DoorLife : MonoBehaviour
{
    public static DoorLife Instance { get; private set; }

    [Tooltip("Scenes at the same time.")]
    public int most = 2;
    [Tooltip("Seconds between two scenes.")]
    public float every = 11f;
    [Tooltip("Where they happen, metres from the player.")]
    public float nearest = 9f, farthest = 42f;

    enum Kind : byte { Arrive, Depart, Evicted, Thief }
    enum Stage : byte { Coming, Resting, Out, Leaving, Walking, In, Starting, Angry, Chase, Grab, Pull, Watch, Holds, Lies, Runs, Robs }

    class Scene
    {
        public Kind kind; public Stage stage;
        public TrafficCar tc; public ICar car;
        public PedestrianManager.Body body;
        public readonly CarEntry entry = new CarEntry();
        public float t; public int look;
        // the owner whose car is taken
        public OwnerRules.Way way; public Vector3 stood; public CarEntry thief; public float next, sat, free; public bool pulled, key; public PedestrianManager.Seer seer;
        // pulled out (DoorTug)
        public bool thrown, onBack, up, beaten, robbed; public float leans; public Vector3 from, to; public Quaternion turn, turned; public int victim = -1;
    }

    readonly List<Scene> scenes = new List<Scene>(4);
    readonly List<Vector3> way = new List<Vector3>(6);
    readonly System.Random rnd = new System.Random();
    float next = 4f;
    int turn;

    /// For tests: how many scenes ended well.
    public int Arrived { get; private set; }
    public int Departed { get; private set; }
    public int Running => scenes.Count;

    /// For tests and films: the scene that began first.
    public bool NowPlaying(out ICar car, out string kind, out string stage)
    {
        bool any = scenes.Count > 0; var s = any ? scenes[0] : null;
        car = any ? s.car : null; kind = any ? s.kind.ToString() : ""; stage = any ? s.stage.ToString() : "";
        return any;
    }

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    /// Somebody is getting in or out of this car right now.
    public bool AtTheDoor(ICar car)
    {
        foreach (var s in scenes) if (s.car == car && (s.entry.Busy || s.stage == Stage.Resting)) return true;
        return false;
    }

    /// The driver of a car the player takes climbs out through the open door and walks away. Ask the result when the doorway is Clear.
    public CarEntry Evict(ICar car, int look)
    {
        var people = PedestrianManager.Instance;
        if (!people) return null;
        var s = new Scene { kind = Kind.Evicted, car = car, look = look };
        if (!StartOut(s, 1.15f)) return null;
        s.entry.LeaveOpen = true; Robbed(s, people);
        return s.entry;
    }

    /// There was no room at the door, so nobody could watch it: he stands beside the car already.
    public PedestrianManager.Seer PutOut(ICar car, int look)
    {
        var people = PedestrianManager.Instance; if (!people || people.Sim == null) return null;
        Vector3 at = CarDoorway.ExitPlace(car), to = car.transform.position - at; to.y = 0f;
        var s = new Scene { kind = Kind.Evicted, car = car, look = look, stage = Stage.Angry, body = people.Appear(look, at, to.normalized) };
        if (s.body == null) return null;
        way.Clear(); way.Add(at); people.Sim.Send(s.body.w, way);
        Robbed(s, people);
        return s.seer;
    }

    void Robbed(Scene s, PedestrianManager people)
    {
        s.way = OwnerRules.Of(s.look, s.body.person.pace); s.stood = s.car.transform.position; s.seer = people.SeerOf(s.body);
        people.Shout(s.body, Say.Owner);
        scenes.Add(s);
    }

    /// The one who gets out there, as a witness of it.
    public PedestrianManager.Seer Owner(CarEntry entry)
    {
        foreach (var s in scenes) if (s.entry == entry) return s.seer;
        return null;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        for (int i = scenes.Count - 1; i >= 0; i--) if (!Play(scenes[i], dt)) scenes.RemoveAt(i);

        var traffic = TrafficManager.Instance; var people = PedestrianManager.Instance;
        if ((next -= dt) > 0f || !traffic || traffic.Sim == null || !people || people.Sim == null) return;
        next = 1.4f; if ((nextRobbery -= next) <= 0f && BeginRobbery(traffic, people)) { nextRobbery = robberies * (0.7f + 0.8f * (float)rnd.NextDouble()); return; }
        int busy = 0; foreach (var s in scenes) if (s.stage != Stage.Watch) busy++;
        if (busy >= most || Game.FocusVelocity.sqrMagnitude > 90f) return;
        if (turn++ % 2 == 0 ? BeginArrive(traffic) || BeginDepart(traffic, people) : BeginDepart(traffic, people) || BeginArrive(traffic))
            next = every * (0.7f + 0.8f * (float)rnd.NextDouble());
    }

    // ======================================================================== beginnings
    bool BeginArrive(TrafficManager traffic)
    {
        var c = traffic.ParkSomebody(nearest, farthest);
        if (c == null) return false;
        scenes.Add(new Scene { kind = Kind.Arrive, stage = Stage.Coming, tc = c, car = c.car, look = c.driverLook });
        return true;
    }

    bool BeginDepart(TrafficManager traffic, PedestrianManager people)
    {
        var c = traffic.ReadyToLeave(nearest, farthest);
        if (c == null) return false;
        foreach (var s in scenes) if (s.car == c.car) return false;
        var b = people.Borrow(c.Position, 28f);
        if (b == null) return false;
        CarDoorway.RouteAround(c.car, b.w.pos, CarEntry.HandlePlace(c.car), way);
        people.Sim.Send(b.w, way);
        c.busy = true;
        scenes.Add(new Scene { kind = Kind.Depart, stage = Stage.Walking, tc = c, car = c.car, body = b, look = b.look });
        return true;
    }

    bool StartOut(Scene s, float haste)
    {
        var t = s.car.transform;
        s.body = PedestrianManager.Instance.Appear(s.look, t.TransformPoint(s.car.Rig.driverSeat), t.forward);
        if (s.body == null) return false;
        if (SeatedDrivers.Instance) SeatedDrivers.Instance.Drop(s.car);
        s.body.entry = s.entry; s.stage = Stage.Out;
        s.body.person.Do(PersonAction.Sit, 0f);
        ShowDoor(s, true);
        s.entry.StartOut(s.body.person, s.body.t, s.car, haste);
        s.entry.Step(0f);
        return true;
    }

    // ======================================================================== one scene, every frame
    bool Play(Scene s, float dt)
    {
        s.t += dt;
        var people = PedestrianManager.Instance;
        if (s.seer != null && !s.seer.Here) s.body = null;                                 // gone from the street: this body is somebody else now
        bool carGone = !s.car.Alive() || !s.car.transform.gameObject.activeInHierarchy;
        // The player took the car, or a crash moved it.
        bool changed = s.tc != null && s.kind != Kind.Evicted && s.stage != Stage.Coming && s.stage != Stage.Leaving && s.tc.use != TrafficCar.Use.Parked;
        if (!people || carGone || changed || (s.kind == Kind.Evicted && s.body == null) || (s.body != null && (s.body.w == null || !s.body.w.active || !s.body.person))) return End(s);

        switch (s.stage)
        {
            case Stage.Coming:
                if (s.tc.parkedNow) { s.tc.parkedNow = false; Next(s, Stage.Resting); }
                else if (s.t > 45f || s.tc.use != TrafficCar.Use.Lane) return End(s);
                return true;

            case Stage.Resting:                                         // engine off, belt off
                if (s.t < 0.7f) return true;
                if (!CarDoorway.DoorCanOpen(s.car)) return s.t < 6f || End(s);
                return StartOut(s, 1f) || End(s);

            case Stage.Out:
                if (s.entry.Step(dt)) return true;
                if (s.body.w == null) return End(s);
                if (s.kind == Kind.Evicted) { if (s.thrown) { Throw(s, false); return true; } Beside(s, people); Next(s, Stage.Angry); return true; }
                WalkAway(s, people);
                s.key = true; Next(s, Stage.Leaving);
                return true;

            case Stage.Angry: case Stage.Chase: case Stage.Grab:
                if (Beaten(s, people)) return End(s);
                if (s.body.w.state > WalkerState.Errand) { s.next = 0f; return true; }    // jumps aside
                return s.stage == Stage.Angry ? Angry(s, people, dt) : s.stage == Stage.Chase ? Chase(s, people) : Grab(s, people);

            case Stage.Holds: SitStill(s); return s.t < 20f || End(s);
            case Stage.Lies: return Lies(s, people);
            case Stage.Runs: return TrafficManager.Instance ? Runs(s, TrafficManager.Instance) : End(s);
            case Stage.Robs: return TrafficManager.Instance ? Robs(s, TrafficManager.Instance, people, dt) : End(s);

            case Stage.Pull: return Pull(s, people, dt);

            case Stage.Watch:                                       // on the pavement, he phones; if the car stands there alone he goes back to it
                if (Beaten(s, people) || s.t > 60f || (s.body.w.pos - s.car.transform.position).sqrMagnitude > 2500f) { s.body = null; return End(s); }
                if (people.MoodOf(s.seer) == PoliceCall.Mood.Fine && !(PoliceForce.Instance && PoliceForce.Instance.Hears(s.seer)) && Free(s, dt, 1.5f)) ToHandle(s, people);
                return true;

            case Stage.Leaving:
                if (s.key && s.t > 1.1f) { s.key = false; Lock(s.car); }
                if (s.kind == Kind.Evicted && Beaten(s, people)) return End(s);
                if (s.kind == Kind.Evicted && Free(s, dt, 0.7f)) { ToHandle(s, people); return true; }
                if (!s.body.w.arrived && s.t < 25f) return true;
                if (s.kind == Kind.Evicted && s.robbed) return End(s);
                if (s.kind == Kind.Evicted) { people.Release(s.body); Next(s, Stage.Watch); return true; }
                if (s.kind == Kind.Arrive) Arrived++;
                return End(s);

            case Stage.Walking:
                if (s.body.w.state > WalkerState.Errand) return s.t < 40f || End(s);      // jumped aside or fell: goes on afterwards
                if ((s.body.w.pos - s.car.transform.position).sqrMagnitude < 42f) Unlock(s.car);
                if (!s.body.w.arrived) return s.t < 40f || End(s);
                if (!CarDoorway.DoorCanOpen(s.car)) return End(s);
                s.body.entry = s.entry; ShowDoor(s, true);
                s.entry.StartIn(s.body.person, s.body.t, s.car);
                Next(s, Stage.In);
                return true;

            case Stage.In:
                if (s.entry.Step(dt)) return true;
                s.tc.driverLook = s.look;
                if (SeatedDrivers.Instance) SeatedDrivers.Instance.Seat(s.tc);
                people.Vanish(s.body); s.body = null;
                Sfx.Play("engine_start", s.car.transform.position + Vector3.up, 0.7f);
                Next(s, Stage.Starting);
                return true;

            default:                                                    // Starting
                if (s.t < 0.9f) return true;
                ShowDoor(s, false);
                if (TrafficManager.Instance.PullOut(s.tc, s.look)) Departed++;
                return End(s);
        }
    }

    static void Next(Scene s, Stage stage) { s.stage = stage; s.t = 0f; }

    /// He presses the key on the way: the locks click, newer cars beep, and the lamps blink.
    void Lock(ICar car)
    {
        if (!car.Alive() || car.Driver != null || CarPapers.Of(car).taken) return;              // somebody was quicker than his key
        CarPapers.Lock(car, (float)rnd.NextDouble(), (float)rnd.NextDouble()); if (!CarPapers.Of(car).locked) return;      // he forgot it
        Key(car, "car_lock", "car_beep", 1);
    }

    void Unlock(ICar car) { var p = CarPapers.Of(car); if (!p.locked) return; p.Unlock(); Key(car, "car_unlock", "car_beeps", 2); }

    static void Key(ICar car, string click, string beep, int blinks)
    {
        Vector3 at = car.transform.position + Vector3.up; Sfx.Play(click, at, 0.5f); if (!CarPapers.Young(car.Spec)) return;
        Sfx.Play(beep, at, 0.45f); CarAlarm.Wink(car, blinks);
    }

    // ======================================================================== his car is taken
    /// Out of the thief's way, next to the driver's door.
    void Beside(Scene s, PedestrianManager people)
    {
        var w = s.body.w; s.body.entry = null; w.pos = s.body.t.position; w.dir = s.body.t.forward;
        way.Clear(); way.Add(s.car.transform.TransformPoint(new Vector3(s.car.Rig.bounds.min.x - 1.35f, 0f, s.car.Rig.driverSeat.z - 0.25f)));
        people.Sim.Send(w, way); w.hurry = 1f;
    }

    static bool Moves(ICar c) => Mathf.Abs(c.ForwardSpeed) > 1.6f;
    static bool Away(Scene s) => Mathf.Abs(s.car.ForwardSpeed) > 0.9f && (s.car.transform.position - s.stood).sqrMagnitude > 1.4f;

    /// Somebody has hit him: he has had enough and runs away. He does not go back to the car.
    bool Beaten(Scene s, PedestrianManager people)
    {
        if (!s.body.w.down && s.body.health >= 100f) return false;
        if (!s.body.w.down && s.body.w.path.Count > 0) { float reel = s.body.w.stagger; people.Release(s.body); people.Sim.Flee(s.body.w, PlayerOnFoot.Instance ? PlayerOnFoot.Instance.transform.position : s.car.transform.position, 12f); s.body.w.stagger = reel; }
        s.body = null;
        return true;
    }

    /// Stands beside it and tells him what he thinks of it.
    bool Angry(Scene s, PedestrianManager people, float dt)
    {
        var w = s.body.w; var hero = PlayerOnFoot.Instance; bool his = hero && hero.Car == s.car, sits = his && hero.Now == PlayerOnFoot.State.Driving;
        if (Away(s)) { if (s.way == OwnerRules.Way.Calls) return ToPavement(s, people); s.next = 0f; Next(s, Stage.Chase); return true; }
        s.sat = sits ? s.sat + dt : 0f;
        if (w.arrived || w.state == WalkerState.Stand) { w.state = WalkerState.Stand; w.stand = StandStyle.Chat; w.look = s.car.transform.TransformPoint(s.car.Rig.driverSeat); w.timer = 0.3f; }
        if (s.t > 1.2f && s.next == 0f) { s.next = 1f; people.Shout(s.body, Say.Owner); }
        if (Free(s, dt, 0.7f)) { ToHandle(s, people); return true; }
        if (s.way == OwnerRules.Way.Fights && s.sat > OwnerRules.Grabs && !Moves(s.car) && CarDoorway.DoorCanOpen(s.car)) { ToHandle(s, people); return true; }
        return s.way == OwnerRules.Way.Calls && s.t > 2.4f || s.t > OwnerRules.Waits ? ToPavement(s, people) : true;
    }

    /// Nobody sits in his car any more and the thief has gone away from it: for so many seconds.
    static bool Free(Scene s, float dt, float seconds)
    {
        var hero = PlayerOnFoot.Instance; var hurt = CarDamage.Of(s.car);
        bool free = !s.robbed && s.car != Game.PlayerCar && !(hero && (hero.Car == s.car || (hero.transform.position - s.car.transform.position).sqrMagnitude < 20f)) && !Moves(s.car) && !(hurt && (hurt.Exploded || hurt.Burning || hurt.Engine < 15f));
        s.free = free ? s.free + dt : 0f;
        return s.free > seconds && CarDoorway.DoorCanOpen(s.car);
    }

    void ToHandle(Scene s, PedestrianManager people)
    {
        CarDoorway.RouteAround(s.car, s.body.w.pos, CarEntry.HandlePlace(s.car), way);
        people.Sim.Send(s.body.w, way); s.body.w.hurry = 2f; Next(s, Stage.Grab);
    }

    /// Runs behind it until he has no breath or sees that it makes no sense.
    bool Chase(Scene s, PedestrianManager people)
    {
        var w = s.body.w; var t = s.car.transform; Vector3 to = t.position - w.pos; to.y = 0f;
        if (s.t > OwnerRules.Breath || to.sqrMagnitude > OwnerRules.Gone * OwnerRules.Gone) return ToPavement(s, people);
        if (s.t > 0.3f && !Moves(s.car) && to.sqrMagnitude < 25f) { s.stood = t.position; s.next = 1f; Beside(s, people); Next(s, Stage.Angry); return true; }        // caught it at the next light
        if (s.t < s.next) return true;
        if (s.next == 0f || s.t > 3f && s.next < 3.1f) people.Shout(s.body, Say.Stop);
        s.next = s.t + 0.3f;
        way.Clear(); way.Add(t.TransformPoint(new Vector3(-0.5f, 0f, s.car.Rig.bounds.min.z - 0.9f)));
        people.Sim.Send(w, way); w.hurry = 1f; w.sprint = OwnerRules.Sprint;
        return true;
    }

    /// The last step to the handle.
    bool Grab(Scene s, PedestrianManager people)
    {
        if (Away(s)) { s.next = 0f; Next(s, Stage.Chase); return true; }
        if (s.t > 20f || !CarDoorway.DoorCanOpen(s.car)) return ToPavement(s, people);
        var hero = PlayerOnFoot.Instance; bool his = hero && hero.Car == s.car;
        if (his && hero.Now != PlayerOnFoot.State.Driving) { Beside(s, people); s.next = 0f; Next(s, Stage.Angry); return true; }              // the thief is at the door again
        if (!s.body.w.arrived) return true;
        s.thief = null; s.pulled = false; s.free = 0f;
        s.body.entry = s.entry; s.entry.StartIn(s.body.person, s.body.t, s.car, 1.3f); s.entry.SeatTaken = his;
        Next(s, Stage.Pull);
        return true;
    }

    /// He tears the door open, pulls the thief out and sits down himself.
    bool Pull(Scene s, PedestrianManager people, float dt)
    {
        var hero = PlayerOnFoot.Instance;
        if (Moves(s.car) && !s.pulled) { Scuffle.End(s); HandReach.Of(s.body.person).LetAll(0.1f); s.entry.Abort(); DoorMover.Of(s.car).Move(0f, 0.3f); s.body.entry = null; s.body.w.pos = s.body.t.position; s.next = 0f; Next(s, Stage.Chase); return true; }
        if (!s.pulled && s.entry.Now >= CarEntry.Phase.Open && s.entry.Door.Open > 0.9f)
        {
            if (hero && hero.Car == s.car && hero.Now == PlayerOnFoot.State.Driving && !Autopilot.Locked && !Health.Down)
            {
                int end = Tear(s, people, hero, dt);
                if (end > 0) { Shoved(s, hero); return true; }
                if (end == 0) { s.entry.Step(dt); return true; }
            }
            s.pulled = true; s.thief = hero ? hero.DragOut(s.car) : null;
        }
        if (s.pulled && s.entry.SeatTaken && (s.thief == null || s.thief.Clear) && (s.free += dt) > 0.45f) s.entry.SeatTaken = false;
        if (s.entry.Step(dt)) return true;
        if (PoliceForce.Instance) PoliceForce.Instance.Settled(s.seer);
        people.Vanish(s.body); s.body = null;
        return Back(s);
    }

    /// He has his car back and drives on.
    bool Back(Scene s)
    {
        CarPapers.Of(s.car).taken = false;
        var traffic = TrafficManager.Instance; if (!traffic || !traffic.DriveOn(s.car, s.look)) return End(s);
        if (SeatedDrivers.Instance && traffic.Find(s.car) is TrafficCar c) SeatedDrivers.Instance.Seat(c);
        Toast.Say("Egasi mashinasini qaytarib oldi");
        return End(s);
    }

    /// He runs to the pavement, where nobody runs him over, and phones there (PoliceForce).
    bool ToPavement(Scene s, PedestrianManager people)
    {
        var w = s.body.w; if (!people.Sim.NearestPavement(w.pos, 45f, out var goal)) goal = w.pos;
        CarDoorway.RouteAround(s.car, w.pos, goal, way); people.Sim.Send(w, way); w.hurry = 8f;
        Next(s, Stage.Leaving);
        return true;
    }

    /// Around the car to the pavement.
    void WalkAway(Scene s, PedestrianManager people)
    {
        s.body.entry = null;
        var w = s.body.w; var t = s.car.transform; var b = s.car.Rig.bounds;
        w.pos = s.body.t.position; w.dir = s.body.t.forward;
        CarDoorway.RouteAround(s.car, w.pos, t.TransformPoint(new Vector3(b.max.x + 1.5f, 0f, b.min.z + 0.4f)), way);
        people.Sim.Send(w, way);
    }

    void ShowDoor(Scene s, bool on)
    {
        if (s.tc != null) s.tc.ShowFullModel(on || SeatedDrivers.Shows(s.car));
        if (s.car.Rig.lod) s.car.Rig.lod.ForceLOD(on && s.kind != Kind.Evicted ? 0 : -1);
    }

    /// The scene is over, well or not: everybody goes on with normal life.
    bool End(Scene s)
    {
        Scuffle.End(s);
        if (s.key) { s.key = false; Lock(s.car); }                                     // he was at the pavement before he thought of it
        bool alive = s.car.Alive(), player = alive && (s.car == Game.PlayerCar || (PlayerOnFoot.Instance && PlayerOnFoot.Instance.Car == s.car));
        if (s.entry.Busy)
        {
            s.entry.Abort();
            if (alive && !player) DoorMover.Of(s.car).Move(0f, 0.4f);
        }
        if (s.body != null && s.body.w != null && PedestrianManager.Instance) PedestrianManager.Instance.Release(s.body);
        if (alive && s.kind != Kind.Evicted) ShowDoor(s, false);                       // a car the player took keeps its full model
        if (s.tc != null) s.tc.busy = false;
        return false;
    }
}
