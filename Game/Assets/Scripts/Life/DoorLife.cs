using System.Collections.Generic;
using UnityEngine;

/// Little scenes with car doors, where the player can see them: somebody parks, gets out and walks away; somebody walks to
/// a parked car, gets in and drives off; the driver of a car the player takes gets out first.
[DefaultExecutionOrder(-80)]
public class DoorLife : MonoBehaviour
{
    public static DoorLife Instance { get; private set; }

    [Tooltip("Scenes at the same time.")]
    public int most = 2;
    [Tooltip("Seconds between two scenes.")]
    public float every = 11f;
    [Tooltip("Where they happen, metres from the player.")]
    public float nearest = 9f, farthest = 42f;

    enum Kind : byte { Arrive, Depart, Evicted }
    enum Stage : byte { Coming, Resting, Out, Leaving, Walking, In, Starting }

    class Scene
    {
        public Kind kind; public Stage stage;
        public TrafficCar tc; public ICar car;
        public PedestrianManager.Body body;
        public readonly CarEntry entry = new CarEntry();
        public float t; public int look;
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
        s.entry.LeaveOpen = true;
        scenes.Add(s);
        return s.entry;
    }

    /// The one who gets out there, as a witness of it.
    public PedestrianManager.Seer Owner(CarEntry entry)
    {
        foreach (var s in scenes) if (s.entry == entry && s.body != null && PedestrianManager.Instance) return PedestrianManager.Instance.SeerOf(s.body);
        return null;
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        for (int i = scenes.Count - 1; i >= 0; i--) if (!Play(scenes[i], dt)) scenes.RemoveAt(i);

        var traffic = TrafficManager.Instance; var people = PedestrianManager.Instance;
        if ((next -= dt) > 0f || !traffic || traffic.Sim == null || !people || people.Sim == null) return;
        next = 1.4f;
        if (scenes.Count >= most || Game.FocusVelocity.sqrMagnitude > 90f) return;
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
        bool carGone = !s.car.Alive() || !s.car.transform.gameObject.activeInHierarchy;
        // The player took the car, or a crash moved it.
        bool changed = s.tc != null && s.kind != Kind.Evicted && s.stage != Stage.Coming && s.stage != Stage.Leaving && s.tc.use != TrafficCar.Use.Parked;
        if (!people || carGone || changed || (s.body != null && (s.body.w == null || !s.body.w.active || !s.body.person))) return End(s);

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
                WalkAway(s, people);
                Next(s, Stage.Leaving);
                return true;

            case Stage.Leaving:
                if (!s.body.w.arrived && s.t < 25f) return true;
                if (s.kind == Kind.Arrive) Arrived++;
                return End(s);

            case Stage.Walking:
                if (s.body.w.state > WalkerState.Errand) return s.t < 40f || End(s);      // jumped aside or fell: goes on afterwards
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

    /// Around the car to the pavement.
    void WalkAway(Scene s, PedestrianManager people)
    {
        s.body.entry = null;
        var w = s.body.w; var t = s.car.transform; var b = s.car.Rig.bounds;
        w.pos = s.body.t.position; w.dir = s.body.t.forward;
        Vector3 goal = t.TransformPoint(new Vector3(b.max.x + 1.5f, 0f, b.min.z + 0.4f));
        if (s.kind == Kind.Evicted)
        {
            int n = people.Sim.NearestNode(w.pos, 40f);
            if (n >= 0) goal = Game.Roads.walk[n].pos;
        }
        CarDoorway.RouteAround(s.car, w.pos, goal, way);
        if (s.kind == Kind.Evicted) way.Insert(0, t.TransformPoint(new Vector3(b.min.x - 1.35f, 0f, s.car.Rig.driverSeat.z - 0.25f)));     // out of the player's way first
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
