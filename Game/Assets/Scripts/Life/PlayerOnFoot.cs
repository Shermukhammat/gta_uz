using System;
using UnityEngine;

/// The player as a person: one of two heroes who walks, runs, jumps, opens the door of any car close by, drives and gets
/// out again. Tells everybody else through Game.Drive and Game.Walk.
[RequireComponent(typeof(CharacterController))]
[DefaultExecutionOrder(-50)]
public partial class PlayerOnFoot : MonoBehaviour
{
    public enum State : byte { Hidden, Posing, Walking, Air, ToDoor, GettingIn, Driving, Stopping, GettingOut, Fading, Down, Sitting, Scene, Breaking }

    public static PlayerOnFoot Instance { get; private set; }
    public static readonly string[] HeroNames = { "Bolta", "Aziza" };

    [Tooltip("The heroes in the order of HeroNames, children of Visual.")]
    public Person[] heroes = new Person[0];
    public Person person;                            // the hero in use
    [Tooltip("Child that holds the model. Eased over kerbs, the camera follows it.")]
    public Transform visual;
    public ChaseCamera chaseCamera;                  // may be null
    public Func<ICarDriver> MakeDriver;              // who drives the car when the player sits in it

    [Header("Moving, m/s")]
    public float walkSpeed = 1.6f;
    public float jogSpeed = 3.7f;
    public float sprintSpeed = 5.9f;
    public float acceleration = 10f, braking = 14f;
    public float jumpSpeed = 4.4f, gravity = 14f;

    [Header("Cars")]
    public float reach = 2.8f;                       // metres to the body of the car
    public float exitLimitKmh = 25f;

    public State Now { get; private set; } = State.Hidden;
    public ICar Car { get; private set; }            // the car the player is in, getting into or out of
    /// The car he has driven last. It may be gone.
    public static ICar Last { get; private set; }
    /// A car is within reach right now.
    public bool CanEnter { get; private set; }
    public float Speed => speed;
    public int Hero { get; private set; }
    /// The camera looks through the player's eyes: his head is hidden, the shadow stays.
    public bool FirstPerson { get; private set; }
    /// Between the eyes of the player. Set as ChaseCamera.eye.
    public Transform Eye { get; private set; }

    CharacterController body;
    readonly CarEntry entry = new CarEntry();
    CarEntry leaver;                                 // the driver who gets out of the car the player takes
    Transform cam;
    HandReach reachOf; HandReach hands => reachOf ? reachOf : reachOf = person ? HandReach.Of(person) : null;
    ICar near; bool nearRight;
    float speed, fall, ease, timer, airTime, nextLook, stepped, sideways, eyeBob, eyeInHead, changedMind;
    Vector3 slide, lastWay;
    bool grounded, right, driving, shown, backwards;
    int leaverLook = -1, wantedHero = -1, step;
    bool byDoor;                                     // the driver's door can be used
    readonly System.Collections.Generic.List<Vector3> way = new System.Collections.Generic.List<Vector3>(6);
    SurfaceType floor;
    ICarDriver stopper;
    ChaseCamera heard;
    Vector3 flight; bool mustFly, flying, stopped;    // thrown out through the windscreen
    float roll, rollTo, dip, spin, turns;             // turns = degrees that he still rolls over the road
    Collider[] shell; float shellEnd; Transform shellOf;

    void Awake()
    {
        Instance = this;
        body = GetComponent<CharacterController>();
        if (!visual && person) visual = person.transform;
        gameObject.layer = Layers.Player;
        Eye = new GameObject("Eye").transform; Eye.SetParent(transform, false); Eye.localPosition = new Vector3(0f, 1.6f, 0f);
        if (heroes.Length == 0 && person) heroes = new[] { person };
        Dress(0);
        if (Now == State.Hidden) Show(false);
    }

    void OnDestroy()
    {
        if (Instance == this) { Instance = null; Last = null; }
        if (heard) heard.FirstPersonChanged -= LookThroughEyes;
    }

    // ======================================================================== the heroes
    /// 0 = Bolta, 1 = Aziza. Also while the game runs.
    public void SetHero(int i)
    {
        if (heroes.Length == 0) return;
        i = Mathf.Clamp(i, 0, heroes.Length - 1);
        if (i == Hero && person == heroes[i]) return;
        if (entry.Busy || Now == State.Scene) { wantedHero = i; return; }             // not halfway through a car door
        bool flies = rides; Dress(i);
        if (flies) { RideIn(plane, seatAt, stickOf, stickAt, leverOf, leverAt); return; }
        if (Now == State.Driving || Now == State.Stopping) Sit();
        else if (person) person.Do(PersonAction.Idle, 0f);
    }

    void Dress(int i)
    {
        Hero = i; wantedHero = -1;
        if (heroes.Length == 0) return;
        person = heroes[Mathf.Clamp(i, 0, heroes.Length - 1)];
        foreach (var h in heroes) if (h) h.gameObject.SetActive(h == person);
        reachOf = HandReach.Of(person);
        person.SetLook(0); person.SetVisible(shown); person.ShowHead(!FirstPerson);
        body.height = person.height + 0.02f; body.center = new Vector3(0f, person.height * 0.5f + 0.03f, 0f);
    }

    void LookThroughEyes(bool on)
    {
        FirstPerson = on;
        if (person) person.ShowHead(!on);
        sideways = 0f;
    }

    /// The camera tells when it moves into the head. Works whenever the game sets or changes the camera.
    void HearCamera()
    {
        if (heard == chaseCamera) return;
        if (heard) heard.FirstPersonChanged -= LookThroughEyes;
        heard = chaseCamera;
        if (!heard) { LookThroughEyes(false); return; }
        heard.eye = Eye;
        heard.FirstPersonChanged += LookThroughEyes;
        LookThroughEyes(heard.FirstPerson);
    }

    // ======================================================================== for the game flow
    /// Stands there with a calm look, for the start menu. No input, no collisions. Ends with BeginInCar, BeginOnFoot or Hide.
    public void Pose(Vector3 pos, float yaw)
    {
        LeaveSeat();
        Show(true);
        PutAt(pos, Quaternion.Euler(0f, yaw, 0f));
        Now = State.Posing; CanEnter = false; near = null;
        if (person) person.Do(PersonAction.Idle, 0f);
    }

    /// The player already sits in this car (from the menu into the game).
    public void BeginInCar(ICar car)
    {
        if (car == null) return;
        LeaveSeat();
        if (TrafficManager.Instance) TrafficManager.Instance.Release(car);
        if (SeatedDrivers.Instance) SeatedDrivers.Instance.Drop(car);
        Car = car; CarPapers.Of(car).Unlock(); CarPapers.Of(car).taken = true;
        Show(true);
        Sit();
        TakeWheel();
        Now = State.Driving;
    }

    public void BeginOnFoot(Vector3 pos, float yaw)
    {
        LeaveSeat();
        Show(true);
        PutAt(pos, Quaternion.Euler(0f, yaw, 0f));
        StartWalking();
    }

    /// Back to the menu: nobody to see, the car is switched off.
    public void Hide()
    {
        var old = Car;
        LeaveSeat();
        if (old.Alive()) old.Driver = null;
        LeftCar.SwitchOff();
        Show(false);
        Now = State.Hidden; CanEnter = false; near = null;
    }

    bool rides, seen; Transform plane, stickOf, leverOf; Vector3 seatAt, stickAt, leverAt;

    /// He sits in a plane that somebody else flies: one sees him there, his hands go with the stick and the lever (a point on each), and nothing else is asked of him.
    public void RideIn(Transform plane, Vector3 seat, Transform stick, Vector3 stickHold, Transform lever, Vector3 leverHold)
    {
        Hide(); if (!person) return;
        this.plane = plane; seatAt = seat; stickOf = stick; stickAt = stickHold; leverOf = lever; leverAt = leverHold;
        rides = seen = true; transform.SetParent(plane, false); transform.localPosition = seat - Vector3.up * (person.seatHip * person.scale); transform.localRotation = Quaternion.identity;
        person.SetVisible(true); if (person.Action != PersonAction.Sit) person.Do(PersonAction.Sit, 0f);
        hands.Hold(0, lever, leverHold, 0.02f); hands.Hold(1, stick, stickHold, 0.02f);
    }

    /// whole = seen from outside. Through his own eyes one sees only his arms and legs, and that only in a cockpit that is made for it.
    public void ShowRider(bool whole, bool cockpit) { if (!rides || !person) return; person.ShowHead(whole); bool on = whole || cockpit; if (seen == on) return; seen = on; person.SetVisible(on); }

    void LeaveSeat()
    {
        if (Autopilot.On && Car.Alive() && TrafficManager.Instance) TrafficManager.Instance.Adopt(Car);
        EndTrap(); StopPull();
        scene = null; part = 0; StopEntry(); dragged = false; draggedOut = null;
        if (hands) hands.LetAll(0f);
        LeaveShell(); mustFly = flying = false; roll = dip = spin = turns = 0f;
        leaver = null; leaverLook = -1;
        if (transform.parent) transform.SetParent(null, true);
        transform.localScale = Vector3.one;
        if (visual) { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; }
        Car = null; driving = false; speed = fall = ease = sideways = 0f; slide = Vector3.zero;
        if (wantedHero >= 0) Dress(wantedHero);
    }

    void Show(bool on)
    {
        if (rides && person) person.ShowHead(!FirstPerson);
        shown = on; rides = false;
        if (person) person.SetVisible(on);
        if (body) body.enabled = false;
    }

    void PutAt(Vector3 p, Quaternion turn)
    {
        body.enabled = false;
        Vector3 f = turn * Vector3.forward; f.y = 0f;
        transform.SetPositionAndRotation(p + Vector3.up * 0.02f, Quaternion.LookRotation(f.sqrMagnitude > 0.01f ? f : Vector3.forward, Vector3.up));
        Physics.SyncTransforms();
    }

    void StartWalking()
    {
        Now = State.Walking; Car = null;
        body.enabled = true; grounded = true; airTime = 0f; nextLook = Time.time + 0.4f;
        if (person && person.Action != PersonAction.Move) person.Do(PersonAction.Idle, 0.15f);
        FollowMe();
    }

    void FollowMe()
    {
        IAmOnFoot();
        if (chaseCamera) chaseCamera.Follow(visual ? visual : transform, true);
    }

    void IAmOnFoot() { if (Game.Focus != transform || Game.Mode != PlayerMode.OnFoot) Game.Walk(transform); }

    /// Into the car or out of it: the camera decides from where that is seen.
    void ShowClimbing(ICar car, bool getsIn) { if (chaseCamera) chaseCamera.Climb(visual ? visual : transform, car, getsIn); }

    // ======================================================================== every frame
    void Update()
    {
        HearCamera();
        if (Game.Paused) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        LeftCar.Tick(Game.Focus ? Game.Focus.position : transform.position, Now == State.Walking || Now == State.Air ? null : Car);
        if (mustFly) FlyOut();
        if (wiring && Now != State.Driving) StopWiring();
        switch (Now)
        {
            case State.Walking:
            case State.Air:
                LookForCars();
                if (GameInput.EnterExitDown && CanEnter && Now == State.Walking) { GoToCar(); break; }
                Move(dt);
                WatchCars();
                break;
            case State.ToDoor: WalkToDoor(dt); break;
            case State.Breaking: AtTheWindow(dt); break;
            case State.GettingIn: GetIn(dt); break;
            case State.Driving: Drive(dt); break;
            case State.Stopping: StopFirst(dt); break;
            case State.GettingOut: GetOut(dt); break;
            case State.Down: LieDown(dt); break;
            case State.Scene: PlayScene(dt); break;
            case State.Sitting: if (GameInput.Move.magnitude > 0.35f || GameInput.JumpDown || GameInput.EnterExitDown) StandUp(); break;
        }
        if (visual && (Now == State.Walking || Now == State.Air || Now == State.ToDoor))
        {
            ease *= Mathf.Exp(-13f * dt);
            visual.localPosition = new Vector3(0f, ease, 0f);
            visual.localRotation = Quaternion.Euler(0f, sideways, 0f);
        }
    }

    /// The eyes: calm while walking, exactly in the head while climbing in and out.
    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (shown && (wiring || bow > 0f) && !Game.Paused) Bow(dt);
        if (shown && Kicks && !Game.Paused) KickPose(dt);
        if (!person || !shown || Now == State.Driving) return;
        Vector3 feet = visual ? visual.position : transform.position, head = person.EyeNow();
        bool climbing = Now == State.GettingIn || Now == State.GettingOut || Now == State.Down || Now == State.Sitting || (Now == State.Scene && Arrest.Held);
        eyeInHead = Mathf.MoveTowards(eyeInHead, climbing ? 1f : 0f, dt * 5f);
        eyeBob = Mathf.Lerp(eyeBob, Mathf.Clamp(head.y - feet.y - person.eye.y, -0.12f, 0.08f), 1f - Mathf.Exp(-12f * dt));
        Vector3 calm = feet + new Vector3(0f, person.eye.y + eyeBob * 0.5f, 0f);
        Eye.position = Vector3.Lerp(calm, head, eyeInHead);
        Eye.rotation = transform.rotation;
    }

    // ------------------------------------------------------------------------ on foot
    void Move(float dt)
    {
        if (!cam) { var c = Camera.main; if (c) cam = c.transform; }
        Vector3 f = cam ? cam.forward : Vector3.forward; f.y = 0f;
        f = f.sqrMagnitude > 1e-4f ? f.normalized : transform.forward;
        Vector2 m = GameInput.Move;
        float push = m.magnitude, want = 0f;
        Vector3 way = f * m.y + new Vector3(f.z, 0f, -f.x) * m.x;
        if (push > 0.08f)
            want = GameInput.Run ? sprintSpeed : push < 0.55f ? Mathf.Lerp(0.7f, walkSpeed, push / 0.5f) : Mathf.Lerp(walkSpeed, jogSpeed, (push - 0.55f) / 0.4f);

        Vector3 dir = transform.forward;
        if (FirstPerson)
        {
            // Through his own eyes: the body looks where the camera looks and steps sideways or backwards.
            transform.rotation = Quaternion.LookRotation(f, Vector3.up);
            float to = want > 0f ? Mathf.Atan2(m.x, m.y) * Mathf.Rad2Deg : 0f;
            bool back = Mathf.Abs(to) > 100f;
            if (want > 0f) { dir = way.normalized; if (Mathf.Abs(to) > 50f) want = Mathf.Min(want, back ? walkSpeed * 1.2f : jogSpeed); lastWay = dir; backwards = back; }
            else dir = lastWay.sqrMagnitude > 0.1f ? lastWay : f;
            float twist = back ? Mathf.DeltaAngle(180f, to) : to;
            sideways = Mathf.MoveTowards(sideways, Mathf.Clamp(twist, -65f, 65f), 400f * dt);
        }
        else if (want > 0f)
        {
            // Turning takes longer at speed, and a full turn needs a short stop first.
            float angle = Vector3.SignedAngle(transform.forward, way, Vector3.up);
            float rate = Mathf.Lerp(760f, 320f, speed / sprintSpeed) * (Now == State.Air ? 0.25f : 1f);
            if (Mathf.Abs(angle) > 125f && speed > 2.4f) want = 0.6f;
            transform.Rotate(0f, Mathf.Clamp(angle, -rate * dt, rate * dt), 0f);
            dir = transform.forward; backwards = false;
        }
        if (!FirstPerson) { sideways = Mathf.MoveTowards(sideways, 0f, 400f * dt); backwards = false; }
        if (Now == State.Walking) speed = Mathf.MoveTowards(speed, want, (want > speed ? acceleration : braking) * dt);

        // Ground, gravity, jump
        bool onGround = Ground(out Vector3 normal);
        if (Now == State.Walking && GameInput.JumpDown && onGround) { fall = jumpSpeed; Leap(PersonAction.Jump, "jump"); onGround = false; }
        if (onGround && fall <= 0f)
        {
            if (Now == State.Air) Land();
            fall = -2.5f; airTime = 0f;
        }
        else
        {
            fall -= gravity * dt; airTime += dt;
            if (Now == State.Walking && airTime > 0.16f && fall < -3.2f) { Now = State.Air; if (person) person.Do(PersonAction.Jump, 0.25f, 0.3f); }
        }

        // Too steep to stand on: slides off.
        if (onGround && normal.y < 0.68f) slide = Vector3.MoveTowards(slide, new Vector3(normal.x, 0f, normal.z).normalized * 4.5f, 12f * dt);
        else slide = Vector3.MoveTowards(slide, Vector3.zero, 18f * dt);

        Vector3 go = dir * speed + slide;
        if (onGround && fall <= 0f && slide == Vector3.zero) go = Vector3.ProjectOnPlane(go, normal);      // follows a slope instead of hopping down
        float y0 = transform.position.y, planned = (go.y + fall) * dt;
        Vector3 before = transform.position;
        body.Move((go + Vector3.up * fall) * dt);
        float moved = transform.position.y - y0;
        if (onGround && fall <= 0f && moved > Mathf.Max(0f, go.y * dt) + 0.02f) ease -= moved - Mathf.Max(0f, go.y * dt);   // up a kerb: the model follows softly
        else if (onGround && fall <= 0f && moved < planned - 0.02f) ease += Mathf.Min(0.2f, planned - moved);
        ease = Mathf.Clamp(ease, -0.35f, 0.35f);
        // Walking against a wall: legs slow down too.
        Vector3 real = transform.position - before; real.y = 0f;
        float shownSpeed = Mathf.Min(speed, real.magnitude / Mathf.Max(dt, 1e-4f) + 0.35f);
        if (Now == State.Walking) { if (person) person.Walk(backwards ? -shownSpeed : shownSpeed, dt); Steps(shownSpeed); }

        if (transform.position.y < -25f || floor == SurfaceType.Water) Rescue();
    }

    bool Ground(out Vector3 normal)
    {
        normal = Vector3.up;
        float r = body.radius * 0.92f;
        Vector3 c = transform.position + Vector3.up * (r + 0.12f);
        grounded = Physics.SphereCast(c, r, Vector3.down, out var hit, 0.12f + (fall <= 0f ? 0.2f : 0.03f), Layers.StaticMask | (1 << Layers.Car) | 1, QueryTriggerInteraction.Ignore);
        if (!grounded) return false;
        // The sphere touches a kerb edge at an angle: the real slope is that of the face below.
        normal = hit.normal;
        if (normal.y < 0.9f && Physics.Raycast(transform.position + Vector3.up * 0.4f, Vector3.down, out var below, 0.75f, Layers.StaticMask | (1 << Layers.Car) | 1, QueryTriggerInteraction.Ignore)) normal = below.normal;
        floor = Surfaces.Of(hit.collider);
        return true;
    }

    void Leap(PersonAction a, string sound)
    {
        Now = State.Air; airTime = 0f;
        if (person) person.Do(a, 0.08f);
        Sfx.Play(sound, transform.position, 0.6f);
    }

    void Land()
    {
        float hard = -fall;
        Now = State.Walking;
        Sfx.Play("land", transform.position, Mathf.Clamp01(hard / 9f));
        if (hard > 11.5f) { Knock(transform.forward * (speed * 0.6f), 1.4f); return; }
        if (hard > 5.5f && speed < 2.5f && person) person.Do(PersonAction.Land, 0.08f);
        speed *= hard > 6f ? 0.5f : 0.85f;
    }

    /// One sound per foot, by surface.
    void Steps(float v)
    {
        if (!person || person.Action != PersonAction.Move || !grounded) return;
        float p = person.StepPhase * 2f, half = Mathf.Floor(p);
        if (half == stepped) return;
        stepped = half;
        string id = floor == SurfaceType.Grass ? "step_grass" : Surfaces.IsLoose(floor) ? "step_soft" : "step_hard";
        Sfx.Play(id, transform.position, Mathf.Lerp(0.25f, 0.7f, v / sprintSpeed), 0.94f + 0.12f * UnityEngine.Random.value);
    }

    void Rescue()
    {
        Vector3 p = CarDoorway.NearestPavement(transform.position);
        PutAt(p, transform.rotation);
        floor = SurfaceType.Asphalt; speed = 0f; fall = 0f; slide = Vector3.zero;
        StartWalking();
    }

    // ------------------------------------------------------------------------ hit by a car
    void WatchCars()
    {
        var all = CarRegistry.All;
        Vector3 me = transform.position;
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; if (!c.Alive() || !c.Rig) continue;
            var t = c.transform; if ((t.position - me).sqrMagnitude > 64f) continue;
            var agent = TrafficManager.Instance ? TrafficManager.Instance.Find(c)?.agent : null;
            Vector3 v = agent != null && !agent.physical ? agent.dir * agent.v : c.Body ? c.Body.linearVelocity : Vector3.zero;
            Vector3 l = t.InverseTransformPoint(me + Vector3.up * 0.5f);
            var b = c.Rig.bounds;
            float x = b.extents.x + 0.3f - Mathf.Abs(l.x - b.center.x), z = b.extents.z + 0.3f - Mathf.Abs(l.z - b.center.z);
            if (x < 0f || z < 0f || l.y > b.max.y || v.sqrMagnitude < 0.5f) continue;
            Vector3 rel = v - transform.forward * speed;
            if (v.magnitude > 3.2f && Vector3.Dot(rel, me - t.position) > 0f)
            {
                Knock(Vector3.ClampMagnitude(new Vector3(v.x, 0f, v.z) * 0.8f, 11f), 2f);
                Sfx.Play("bump", me + Vector3.up, 0.8f);
                return;
            }
            // Slow car: pushes the player along.
            Vector3 side = x < z ? t.right * Mathf.Sign(l.x) : t.forward * Mathf.Sign(l.z);
            body.Move(new Vector3(side.x, 0f, side.z) * (Mathf.Min(x, z) + 0.02f));
        }
    }

    /// On a bench: feet on the ground below the seat, looking to the front. Any move of the stick gets him up again.
    public void SitOn(Vector3 pos, Vector3 front)
    {
        if (Now != State.Walking) return;
        speed = fall = ease = sideways = 0f; slide = Vector3.zero; CanEnter = false; near = null;
        PutAt(pos, Quaternion.LookRotation(front));
        if (visual) { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; }
        Now = State.Sitting;
        if (person) person.Do(PersonAction.Sit, 0.35f);
    }

    void StandUp()
    {
        PutAt(transform.position + transform.forward * 0.5f, transform.rotation);
        StartWalking();
    }

    /// Thrown over by an explosion.
    public void Blast(Vector3 push) { if (Now == State.Walking) Knock(push, 1.5f); }

    // ------------------------------------------------------------------------ through the windscreen
    /// A hard crash without an airbag. It happens in the next frame: the crash itself is reported in the middle of a physics step.
    public void ThrowOut(Vector3 speed) { if (Now == State.Driving && Car.Alive()) { flight = speed; mustFly = true; } }

    /// Out over the bonnet, head first. The car he left does not touch him until he is past its roof.
    void FlyOut()
    {
        mustFly = false;
        if (Now != State.Driving || !Car.Alive()) return;
        var old = Car; var rig = old.Rig; var c = old.transform;
        Vector3 from = new Vector3(rig.driverSeat.x, rig.driverEye.y - 0.2f, rig.driverSeat.z + 0.35f); shellEnd = rig.driverEye.z + 1f;
        foreach (var p in rig.pieces) if (p.part == CarPart.WindF) { from.y = p.center.y - 0.06f; shellEnd = p.center.z + 0.45f; }
        SwitchOff(old);
        LeaveSeat();
        Show(true);
        PutAt(c.TransformPoint(from), c.rotation);
        body.enabled = true;
        shellOf = c; shell = c.GetComponentsInChildren<Collider>();
        foreach (var x in shell) if (x && x.enabled) Physics.IgnoreCollision(body, x, true);
        Now = State.Down; CanEnter = false; near = null; right = true; timer = 3.9f;
        flying = true; stopped = false; slide = new Vector3(flight.x, 0f, flight.z); fall = flight.y;
        roll = dip = spin = 0f; rollTo = flight.magnitude > 10f ? (UnityEngine.Random.value < 0.5f ? -360f : 360f) : 0f;
        if (person) person.Do(PersonAction.Fall, 0.03f, 0.42f);
        FollowMe();
    }

    void Fly(float dt)
    {
        fall = Mathf.Max(fall - 9.8f * dt, -25f); slide *= Mathf.Exp(-0.12f * dt);
        var touched = body.Move((slide + Vector3.up * fall) * dt);
        if (shell != null && (!shellOf || shellOf.InverseTransformPoint(transform.position).z > shellEnd + body.radius || Vector3.Distance(shellOf.position, transform.position) > 6f)) LeaveShell();
        if ((touched & CollisionFlags.Sides) != 0 && !stopped && slide.magnitude > 1.5f)
        {
            // Into a wall: he drops along it, so that he does not lie with his head inside.
            Sfx.Play("bump", transform.position + Vector3.up * 0.3f, 1f, 0.8f);
            stopped = true; slide *= -0.1f; fall = Mathf.Min(fall, 0.5f); spin = UnityEngine.Random.value < 0.5f ? -85f : 85f; rollTo = roll;
        }
        roll = Mathf.MoveTowards(roll, rollTo, 460f * dt);
        dip = Mathf.Lerp(dip, Mathf.Atan2(-fall, Mathf.Max(3f, slide.magnitude)) * Mathf.Rad2Deg * 0.7f, 1f - Mathf.Exp(-7f * dt));
        if (fall < 0f && shell == null && Ground(out _))
        {
            flying = false; timer = 3.9f; fall = -2f;
            Sfx.Play("land", transform.position, 1f, 0.8f); Sfx.Play("rub", transform.position, 0.5f, 1.3f);
        }
        if (transform.position.y < -25f) { LeaveShell(); flying = false; Rescue(); }
    }

    /// The lying body turns around its own middle while it flies, and comes to rest face down.
    void Tumble(float dt)
    {
        if (!visual) return;
        if (turns != 0f) { float t = Mathf.MoveTowards(turns, 0f, Mathf.Max(150f, Mathf.Abs(turns) * 1.9f) * dt); roll += turns - t; turns = t; }
        if (spin != 0f) { float s = Mathf.MoveTowards(spin, 0f, 260f * dt); transform.Rotate(0f, spin - s, 0f); spin = s; }
        if (!flying && turns == 0f) { roll = Mathf.MoveTowards(roll, Mathf.Round(roll / 360f) * 360f, 700f * dt); dip = Mathf.MoveTowards(dip, 0f, 260f * dt); }
        Vector3 middle = new Vector3(0f, 0.16f, 0.8f); Quaternion q = Quaternion.Euler(dip, 0f, roll);
        visual.localRotation = q; visual.localPosition = middle - q * middle;
    }

    void LeaveShell()
    {
        if (shell == null) return;
        foreach (var x in shell) if (x) Physics.IgnoreCollision(body, x, false);
        shell = null; shellOf = null;
    }

    void Knock(Vector3 push, float seconds)
    {
        Now = State.Down; slide = push; timer = seconds + 2.1f; speed = 0f; fall = 0f;
        bool front = Vector3.Dot(push, transform.forward) >= 0f;
        if (push.sqrMagnitude > 0.5f) transform.rotation = Quaternion.LookRotation(front ? push : -push, Vector3.up);
        right = front;                                     // which way it fell, for getting up
        if (person) person.Do(front ? PersonAction.Fall : PersonAction.FallBack, 0.06f);
        flying = false; roll = dip = spin = turns = 0f;
    }

    void LieDown(float dt)
    {
        if (roll != 0f || dip != 0f || spin != 0f || turns != 0f || flying) Tumble(dt);
        if (flying) { Fly(dt); return; }
        if (shell != null && (!shellOf || (shellOf.position - transform.position).sqrMagnitude > 36f || timer < 1.9f)) LeaveShell();        // the car he rolled out of is gone
        if (Health.Down) timer = Mathf.Max(timer, 2.2f);                  // stays down until the screen is dark (Downfall)
        slide = Vector3.MoveTowards(slide, Vector3.zero, 7.5f * dt);
        fall = Mathf.Max(fall - gravity * dt, -20f);
        if (Ground(out _) && fall < 0f) fall = -2f;
        body.Move((slide + Vector3.up * fall) * dt);
        float before = timer;
        timer -= dt;
        if (before > 2.1f && timer <= 2.1f && person) person.Do(right ? PersonAction.GetUp : PersonAction.GetUpBack, 0.15f);
        if (timer <= 0f) { Now = State.Walking; slide = Vector3.zero; }
    }

    // ------------------------------------------------------------------------ into the car
    void LookForCars()
    {
        if (Time.time < nextLook) { if (near != null && !near.Alive()) { near = null; CanEnter = false; } return; }
        nextLook = Time.time + 0.12f;
        near = CarDoorway.FindNearest(transform.position, reach, out nearRight);
        CanEnter = near != null;
    }

    void GoToCar()
    {
        Car = near; right = nearRight; slide = Vector3.zero; CanEnter = false; changedMind = 0f;
        byDoor = CarDoorway.DoorCanOpen(Car);
        if (byDoor) right = false;
        else if (!CarDoorway.DoorIsFree(Car, right) && CarDoorway.DoorIsFree(Car, !right)) right = !right;
        if (TrafficManager.Instance) TrafficManager.Instance.HoldStill(Car);
        Plan();
        Now = State.ToDoor;
    }

    /// The way around the car to the door.
    void Plan()
    {
        CarDoorway.RouteAround(Car, transform.position, byDoor ? CarEntry.HandlePlace(Car) : CarDoorway.DoorPoint(Car, right), way, 0.42f);
        float metres = 0f; Vector3 at = transform.position;
        foreach (var p in way) { metres += Vector3.Distance(at, p); at = p; }
        step = 0; timer = metres / 2.4f + 1.1f;
    }

    void WalkToDoor(float dt)
    {
        if (!CarStillThere()) return;
        if (TrafficManager.Instance) TrafficManager.Instance.HoldStill(Car);
        timer -= dt;
        // The car still rolls: aim at where the door is now.
        way[way.Count - 1] = byDoor ? CarEntry.HandlePlace(Car) : CarDoorway.DoorPoint(Car, right);
        bool last = step == way.Count - 1;
        Vector3 to = way[step] - transform.position; to.y = 0f;
        float d = to.magnitude;
        // Pulling the stick away for a moment: changed his mind.
        changedMind = GameInput.Move.magnitude > 0.7f && Against(to) ? changedMind + dt : 0f;
        if (changedMind > 0.3f) { Now = State.Walking; Car = null; nextLook = Time.time + 0.3f; return; }
        if (d < (last ? 0.16f : 0.4f)) { if (!last) { step++; return; } StartEntry(); return; }
        if (timer <= 0f)
        {
            if (last && d < 1.1f) StartEntry(); else EnterInTheDark();
            return;
        }
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to, Vector3.up), 720f * dt);
        if (chaseCamera) chaseCamera.LookAt(Car.transform.TransformPoint(Car.Rig.driverSeat), dt);
        float quick = GameInput.Run ? sprintSpeed * 0.8f : jogSpeed;
        speed = Mathf.MoveTowards(speed, last ? Mathf.Clamp(d * 4f, 0.9f, quick) : quick, 14f * dt);
        body.Move((Vector3.ClampMagnitude(to / d * (speed * dt), d)) + Vector3.down * (3f * dt));
        sideways = Mathf.MoveTowards(sideways, 0f, 400f * dt);
        if (person) person.Walk(speed, dt);
        Steps(speed);
    }

    bool Against(Vector3 to)
    {
        if (!cam) return false;
        Vector3 f = cam.forward; f.y = 0f; f.Normalize();
        Vector2 m = GameInput.Move;
        Vector3 want = f * m.y + new Vector3(f.z, 0f, -f.x) * m.x;
        return Vector3.Dot(want.normalized, to.normalized) < -0.35f;
    }

    bool CarStillThere()
    {
        if (Car.Alive() && Car.transform.gameObject.activeInHierarchy) return true;
        LeaveSeat();
        StartWalking();
        return false;
    }

    /// It is not his car: whoever sees it calls the police (PoliceForce). owner = the one he puts out.
    void Steal(PedestrianManager.Seer owner)
    {
        var papers = CarPapers.Of(Car); if (!papers.Strange) return;
        papers.taken = true; Miss(Car);
        Crime.Report(CrimeKind.StoleCar, Car.transform.position, Car, owner);
    }

    /// Whoever it belongs to notices it some hours later, also when nobody has seen anything.
    static void Miss(ICar car) => HotPlates.Missed(CarPapers.Number(car), UnityEngine.Random.Range(3f, 6f));

    /// Everybody else lets go of the car. Returns the driver who sits in it, or -1.
    int TakeOver()
    {
        int look = TrafficManager.Instance ? TrafficManager.Instance.Release(Car) : -1;
        Car.Driver = stopper ??= new StopDriver();
        if (CarPapers.Of(Car).wires > 0f) Car.Ignition = false;
        return look;
    }

    void StartEntry()
    {
        if (TrafficManager.Instance && TrafficManager.Instance.DrivesOff(Car)) { Now = State.Walking; Car = null; near = null; nextLook = Time.time + 1f; speed = 0f; return; }
        if (CarPapers.Of(Car).locked) { BreakIn(); return; }
        if (!byDoor) { EnterInTheDark(); return; }
        Enter();
    }

    void Enter()
    {
        Now = State.GettingIn; driving = false; speed = 0f; sideways = 0f; ease = 0f; leaver = null;
        body.enabled = false;
        if (visual) { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; }
        leaverLook = TakeOver();
        entry.StartIn(person, transform, Car, GameInput.Run ? 1.5f : 1f);
        entry.SeatTaken = leaverLook >= 0;
        ShowClimbing(Car, true);
    }

    void GetIn(float dt)
    {
        if (!CarStillThere()) return;
        // Somebody sits there: as soon as the door is open he has to come out.
        if (leaverLook >= 0) { PullDriver(dt); if (Now != State.GettingIn) return; }
        if (entry.SeatTaken && leaverLook < 0 && (leaver == null || leaver.Clear)) entry.SeatTaken = false;
        entry.Haste = GameInput.Run ? 1.5f : Mathf.Max(1f, entry.Haste);
        bool busy = entry.Step(dt);
        if (entry.Seated && !driving) TakeWheel();
        if (busy) return;
        if (!driving) { LeaveSeat(); StartWalking(); return; }
        Sit();
        Now = State.Driving;
        if (wantedHero >= 0) SetHero(wantedHero);
    }

    /// No door to use (bus, wall): a short fade, then the player sits.
    void EnterInTheDark()
    {
        Now = State.Fading; body.enabled = false; speed = 0f;
        if (person) person.Do(PersonAction.Idle, 0.15f);
        ShortFade.Run(() =>
        {
            if (Now != State.Fading || !CarStillThere()) return;
            int look = TakeOver();
            if (look >= 0 && DoorLife.Instance && DoorMover.Has(Car)) DoorMover.Of(Car).ShutNow();
            if (SeatedDrivers.Instance) SeatedDrivers.Instance.Drop(Car);
            Sfx.Play("door_close", Car.transform.position + Vector3.up, 0.9f);
            Sit();
            Steal(look >= 0 && DoorLife.Instance ? DoorLife.Instance.PutOut(Car, look) : null);
            TakeWheel();
            Now = State.Driving;
        });
    }

    /// Place on the seat, in the car's own space. The model's origin is at its feet, the hips are above it.
    Vector3 SeatPoint() => Car.Rig.driverSeat - Vector3.up * (person ? person.seatHip * person.scale : 0.46f);

    void Sit()
    {
        body.enabled = false;
        transform.SetParent(Car.Rig.body ? Car.Rig.body : Car.transform, true);
        transform.SetPositionAndRotation(Car.transform.TransformPoint(SeatPoint()), Car.transform.rotation);
        if (visual) { visual.localPosition = Vector3.zero; visual.localRotation = Quaternion.identity; }
        ease = sideways = 0f;
        if (!person) return;
        if (person.Action != PersonAction.Sit) person.Do(PersonAction.Sit, 0.15f);
        hands.Drive(Car.Rig.steeringWheel, 0.25f);
    }

    void TakeWheel()
    {
        driving = true; CanEnter = false; Last = Car; Steal(null);
        GiveWheel();
        Game.Drive(Car);
        if (chaseCamera) chaseCamera.Follow(Car.transform, false);
    }

    // ------------------------------------------------------------------------ out of the car
    void Drive(float dt)
    {
        if (!CarStillThere()) return;
        Wire(dt);
        if (Trapped(dt) || !GameInput.EnterExitDown) return;
        if (Car.SpeedKmh > exitLimitKmh) { Toast.Say("Avval sekinlang"); return; }
        Car.Driver = stopper ??= new StopDriver();
        Now = State.Stopping; timer = 0f;
    }

    void StopFirst(float dt)
    {
        if (!CarStillThere()) return;
        timer += dt;
        bool hinged = DoorMover.Has(Car);
        if (Car.SpeedKmh > (hinged ? 3f : 5f) && timer < 2.4f) return;
        var old = Car;
        if (hinged && CarDoorway.DoorCanOpen(old))
        {
            SwitchOff(old);
            transform.SetParent(null, true);
            Now = State.GettingOut; body.enabled = false;
            entry.StartOut(person, transform, old, GameInput.Run ? 1.5f : 1.1f);
            IAmOnFoot(); ShowClimbing(old, false);
            return;
        }
        // Wall next to the door, a bus, or the car lies on its side: a short fade and he stands beside it.
        Now = State.Fading;
        ShortFade.Run(() =>
        {
            if (Now != State.Fading) return;
            if (!old.Alive()) { LeaveSeat(); Rescue(); return; }
            Vector3 place = CarDoorway.ExitPlace(old), away = place - old.transform.position;
            SwitchOff(old);
            LeaveSeat();
            PutAt(place, Quaternion.LookRotation(new Vector3(away.x, 0f, away.z).sqrMagnitude > 0.01f ? new Vector3(away.x, 0f, away.z) : Vector3.forward));
            Sfx.Play("door_close", place + Vector3.up, 0.9f);
            StartWalking();
        });
    }

    /// He lets go of the car. Its engine stays as it is: who wants it off presses the button before he gets out.
    void SwitchOff(ICar old)
    {
        if (old is CarController c) c.LeaveRunning();
        old.Driver = null; LeftCar.Leave(old);
        if (hands) hands.LetAll(0.12f);
        if (TrafficManager.Instance) TrafficManager.Instance.Adopt(old);
        EndTrap();
    }

    /// Its owner has torn the door open and pulls him out. Returns the scene, so that the other one sees when the doorway is free; null = he does not sit there.
    public CarEntry DragOut(ICar car, Action after = null)
    {
        if (Now != State.Driving || Car != car || !car.Alive() || Health.Down || Autopilot.Locked) return null;
        SwitchOff(car);
        transform.SetParent(null, true);
        Now = State.GettingOut; body.enabled = false; dragged = true;
        entry.StartOut(person, transform, car, 1.5f); entry.LeaveOpen = true;
        IAmOnFoot(); ShowClimbing(car, false); draggedOut = after;
        return entry;
    }
    bool dragged; Action draggedOut;              // what comes then instead of the fall

    /// Somebody tore at him and has let go: both hands belong to the steering wheel again.
    public void HoldWheel() { if (Now == State.Driving && hands && Car.Alive()) hands.Drive(Car.Rig.steeringWheel, 0.25f); }

    void GetOut(float dt)
    {
        if (!Car.Alive()) { LeaveSeat(); StartWalking(); return; }
        entry.Haste = GameInput.Run ? 1.5f : Mathf.Max(1f, entry.Haste);
        bool busy = entry.Step(dt);
        // Wants to walk already: the door falls shut behind him.
        if (busy && entry.Now == CarEntry.Phase.Away && GameInput.Move.magnitude > 0.35f) { entry.WalkOff(); busy = false; }
        if (busy) return;
        var then = dragged ? draggedOut : null;
        Vector3 at = transform.position, thrown = dragged ? (Car.transform.forward * 0.5f - Car.transform.right).normalized * 4.6f : Vector3.zero; Quaternion turn = transform.rotation; dragged = false;
        LeaveSeat();
        PutAt(at, turn);
        speed = 0.5f;
        StartWalking();
        if (then != null) { then(); return; }
        if (thrown != Vector3.zero) { Knock(thrown, 0.9f); Sfx.Play("bump", at + Vector3.up * 0.4f, 0.8f, 0.9f); }
        if (wantedHero >= 0) SetHero(wantedHero);
    }
}
