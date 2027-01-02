using System.Collections.Generic;
using UnityEngine;

/// Fills the streets around Game.Focus with NPC cars, parked cars and the cars the player leaves behind.
/// TrafficSim decides, this class owns the car objects: pool, spawning out of sight, moving, lamps, horn, crashes.
/// Calm traffic is moved without physics. Just before a bump a car gets its real physics back, and when it has
/// calmed down it returns to its lane.
[DefaultExecutionOrder(-100)]
public partial class TrafficManager : MonoBehaviour
{
    public static TrafficManager Instance { get; private set; }

    [Tooltip("Car models on the street. Weight = CarSpec.trafficShare.")]
    public List<CarSpec> catalog = new List<CarSpec>();
    [Tooltip("Number of moving cars. -1 = from the quality profile.")]
    public int count = -1;
    [Tooltip("Number of parked cars. -1 = half of the moving ones.")]
    public int parked = -1;
    [Header("Where cars appear (metres from the player)")]
    public float nearest = 90f;
    public float farthest = 220f;
    public float clearRadius = 25f;            // never closer than this to any other car
    [Header("Crashes")]
    [Tooltip("From this speed (m/s) a bump against something that is not a car wakes the physics. Other cars always do.")]
    public float bumpSpeed = 1.2f;
    [Tooltip("So many cars with physics at once when traffic pushes traffic. The player's own car wakes every car it touches.")]
    public int maxPhysics = 8;

    public TrafficSim Sim { get; private set; }
    public IReadOnlyList<TrafficCar> Cars => cars;
    /// Script time of the traffic in milliseconds: one physics step, one frame (smoothed).
    public float StepCost { get; private set; }
    public float FrameCost { get; private set; }

    readonly List<TrafficCar> cars = new List<TrafficCar>(48);          // everything in use
    /// Cars with physics that do not belong to the traffic but may bump into it: the police.
    public readonly List<ICar> others = new List<ICar>(4);
    readonly List<TrafficCar> pool = new List<TrafficCar>(32);
    readonly HashSet<int> emptied = new HashSet<int>();                 // parking places the player took a car from
    readonly HashSet<int> reserved = new HashSet<int>();                // parking places that are the player's or a shop's
    KerbPlace[] kerb;                                                   // one per parking place, filled when needed
    readonly List<int> beside = new List<int>(16);
    readonly List<int> lanes = new List<int>(256);
    readonly List<int> spots = new List<int>(32);
    Transform poolRoot;
    Camera cam;
    Vector3 focus, lanesAt = new Vector3(1e9f, 0f, 0f), lastFocus;
    int fixedTick, made;
    float fillUntil;
    System.Random rnd;

    /// The same traffic every time, for tests.
    public int Seed { set => rnd = new System.Random(value); }

    int WantedCars => count >= 0 ? count : Mathf.Max(3, Mathf.RoundToInt(Quality.Now.trafficCars * DayClock.Cars));       // late at night the streets are empty
    int WantedParked => parked >= 0 ? parked : Quality.Now.trafficCars / 2;

    void Awake()
    {
        Instance = this;
        rnd = new System.Random(System.Environment.TickCount);
        poolRoot = new GameObject("TrafficPool").transform;
        poolRoot.SetParent(transform, false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    bool Prepare()
    {
        if (Sim != null) return true;
        if (!Game.Roads || Game.Roads.lanes.Length == 0) return false;
        var lights = SignalController.Instance;
        if (!lights) lights = new GameObject("SignalController").AddComponent<SignalController>();
        if (!lights.Prepare()) return false;
        Sim = new TrafficSim(Game.Roads, lights.Clock, rnd.Next());
        FillNow();
        return true;
    }

    /// Lets cars appear anywhere for a moment, also in view. For the start and after the player was moved far away.
    public void FillNow(float seconds = 1.5f) => fillUntil = Time.time + seconds;

    // ======================================================================== for others
    /// Removes calm traffic and parked cars around a place at once. left = also cars that the player left there.
    public void ClearAround(Vector3 pos, float radius, bool left = false)
    {
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var c = cars[i];
            if (c.use == TrafficCar.Use.Left && !left || c.car == Game.PlayerCar || CarRegistry.Kept.Contains(c.car)) continue;
            if ((c.Position - pos).sqrMagnitude < radius * radius) Recycle(c);
        }
    }

    /// Cars that the player left within these metres.
    public void LeftAround(Vector3 pos, float radius, List<ICar> into)
    {
        foreach (var c in cars) if (c.use == TrafficCar.Use.Left && c.car != Game.PlayerCar && !CarRegistry.Kept.Contains(c.car) && (c.Position - pos).sqrMagnitude < radius * radius) into.Add(c.car);
    }

    /// Nobody of the city parks here any more (a number of RoadNetwork.parking). Who stands there goes away.
    public void Reserve(int spot)
    {
        if (!reserved.Add(spot)) return;
        for (int i = cars.Count - 1; i >= 0; i--) if (cars[i].spot == spot && cars[i].use == TrafficCar.Use.Parked) Recycle(cars[i]);
    }

    /// Could the player see something the size of a car there?
    public bool Seen(Vector3 p) { if (!cam) cam = Camera.main; return cam && Seen(p, Flat(p - cam.transform.position)); }

    /// A car the player left behind: it stays where it is and is forgotten when it is far away and out of sight.
    public void Adopt(ICar car)
    {
        if (!car.Alive() || CarRegistry.Kept.Contains(car)) return;
        var c = Find(car);
        if (c == null) { c = new TrafficCar(car, car.Spec); cars.Add(c); }
        if (c.agent != null) { Sim.Remove(c.agent); c.agent = null; }
        c.use = TrafficCar.Use.Left; c.spot = -1; c.calm = 0f; c.hazard = false; c.busy = false;
        c.errand = c.nobody = c.goesOn = false; c.shutAt = 0f;
        c.ShowFullModel(true);
    }

    /// The player has sold a car of the street: it is not seen again. He must have got out.
    public void Remove(ICar car)
    {
        if (!car.Alive() || car == Game.PlayerCar || CarRegistry.Kept.Contains(car)) return;
        Adopt(car); Recycle(Find(car));
    }

    /// A car of somebody else (TrafficCar.home) drives along in the traffic from here on: it stops at lights and lets people cross like every other
    /// car, and costs as little. Release() takes it out again. false = no room in this place.
    public bool Join(TrafficCar c, int lane, float s)
    {
        if (Sim == null || c.home == null || Find(c.car) != null || s < c.tail + 1f || !Sim.IsFree(lane, s, c.nose, c.tail)) return false;
        c.go.SetActive(true); c.Fresh(); c.busy = c.parkedNow = c.taken = false; c.spot = -1; c.steadyLamps = Lamps.Head | Lamps.Tail;
        c.ShowFullModel(false);
        Enter(c, lane, s);
        return true;
    }

    /// The player takes this car: traffic lets go of it. Returns the look of the driver who sat in it, or -1.
    public int Release(ICar car)
    {
        var c = Find(car);
        if (c == null) return -1;
        bool driver = !c.nobody && (c.use == TrafficCar.Use.Lane || c.use == TrafficCar.Use.Physics || c.use == TrafficCar.Use.Wreck);
        if (c.use == TrafficCar.Use.Parked && c.spot >= 0) emptied.Add(c.spot);
        float speed = c.agent != null ? c.agent.v : 0f;
        Forget(c); c.busy = false;
        c.car.Driver = null;
        c.go.transform.SetParent(null, true);
        SetPhysics(c, true, speed);
        if (c.rig.body) c.rig.body.localRotation = c.bodyRest;
        CarController.Light(c.car, Lamps.None);
        c.taken = true;
        c.ShowFullModel(true);
        cars.Remove(c);
        return driver ? c.driverLook : -1;
    }

    public TrafficCar Find(ICar car)
    {
        for (int i = 0; i < cars.Count; i++) if (cars[i].car == car) return cars[i];
        return null;
    }

    /// Stops the car for the player who wants to get in. Call it every frame while he walks to the door.
    public void HoldStill(ICar car)
    {
        var c = Find(car);
        if (c == null || (c.agent != null && c.agent.rush > 0f)) return;
        c.shock = Mathf.Max(c.shock, 1.5f);
        if (c.agent != null) c.agent.hold = Mathf.Max(c.agent.hold, 1.5f);
    }

    /// He has his hand on the door of a car that somebody drives. Who is quick and has a free road does not wait for him: true = gone.
    public bool DrivesOff(ICar car)
    {
        var c = Find(car);
        if (c == null || c.nobody || c.use != TrafficCar.Use.Lane || c.agent == null || !c.agent.free || !OwnerRules.Quick(c.driverLook)) return false;
        c.shock = c.agent.hold = 0f; c.agent.rush = 6f;
        Sfx.Play("horn", c.Position + Vector3.up, 0.8f, c.hornPitch);
        var p = PedestrianManager.Instance ? PedestrianManager.Instance.KindOf(c.driverLook) : null;
        if (p) { var voice = Speech.Of(p.female, p.pace < 1.05f, c.driverLook, out float pitch); Speech.Shout(Say.Owner, voice, c.Position + Vector3.up * 1.2f, pitch, 0.8f); }
        return true;
    }

    // ======================================================================== the kerb
    /// A parking place right beside an outer lane: cars can drive in and out by themselves.
    public struct KerbPlace { public byte state; public int lane; public float s, x; }      // state: 1 = usable, 2 = somewhere else

    public bool AtKerb(int spot, out KerbPlace k)
    {
        if (kerb == null || kerb.Length != Game.Roads.parking.Length) kerb = new KerbPlace[Game.Roads.parking.Length];
        if (kerb[spot].state == 0) kerb[spot] = LookAt(spot);
        k = kerb[spot];
        return k.state == 1;
    }

    KerbPlace LookAt(int spot)
    {
        var p = Game.Roads.parking[spot]; var net = Game.Roads;
        Vector3 f = Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward;
        var k = new KerbPlace { state = 2 };
        net.LanesNear(p.pos, 12f, beside);
        foreach (int id in beside)
        {
            var l = net.lanes[id];
            if (l.IsConnector || l.right >= 0 || l.next.Length == 0 || l.Project(p.pos, out float s) > 22f || s < 13.5f || s > l.length - 13.5f) continue;
            l.Sample(s, out var c, out var d);
            float x = Vector3.Dot(p.pos - c, new Vector3(d.z, 0f, -d.x));
            if (Vector3.Dot(d, f) > 0.97f && x > 2.2f && x < 4.3f) k = new KerbPlace { state = 1, lane = id, s = s, x = x };
        }
        return k;
    }

    /// Is the strip at the kerb from a to b metres (along the car, 0 = middle of the place) free of cars?
    bool StripFree(int spot, float a, float b, TrafficCar except)
    {
        var p = Game.Roads.parking[spot];
        Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, p.yaw, 0f));
        for (int i = 0; i < CarRegistry.All.Count; i++)
        {
            var c = CarRegistry.All[i];
            if (!c.transform || (except != null && c == except.car)) continue;
            Vector3 l = back * (c.transform.position - p.pos);
            if (Mathf.Abs(l.y) < 2.5f && Mathf.Abs(l.x) < 1.9f && l.z > a && l.z < b) return false;
        }
        return true;
    }

    /// Finds a driver who can park close to the player where he can be seen, and sends him there. Null = nobody right now.
    public TrafficCar ParkSomebody(float minDistance, float maxDistance)
    {
        if (Sim == null) return null;
        var all = Game.Roads.parking;
        int start = rnd.Next(Mathf.Max(1, all.Length));
        for (int n = 0; n < all.Length; n++)
        {
            int i = (start + n) % all.Length;
            float d = Flat(all[i].pos - focus);
            if (d < minDistance || d > maxDistance || !InView(all[i].pos) || !AtKerb(i, out var k) || !SpotFree(i)) continue;
            foreach (var c in cars)
            {
                var g = c.agent;
                if (c.use != TrafficCar.Use.Lane || c.home != null || c.errand || g.kerb != KerbMove.None || c.Length > 5.8f || !DoorMover.Has(c.car)) continue;
                float s = k.s + c.frontZ - c.rig.bounds.center.z, way = Sim.WayTo(g, k.lane, s);
                if (way < TrafficSim.ParkDistance(g.v) || way > 75f || s > Sim.roads.stopLine[k.lane] - 4f || !StripFree(i, -9.5f, 5f, c)) continue;
                Sim.Park(g, k.lane, s, k.x - 0.02f);
                c.spot = i; c.busy = true; c.parkedNow = false;
                return c;
            }
        }
        return null;
    }

    /// A parked car close to the player that could drive off, or null.
    public TrafficCar ReadyToLeave(float minDistance, float maxDistance)
    {
        if (Sim == null || cars.Count == 0) return null;
        int start = rnd.Next(cars.Count);
        for (int n = 0; n < cars.Count; n++)
        {
            var c = cars[(start + n) % cars.Count];
            if (c.use != TrafficCar.Use.Parked || c.spot < 0 || c.busy || c.Length > 5.8f || !DoorMover.Has(c.car)) continue;
            float d = Flat(c.Position - focus);
            if (d < minDistance || d > maxDistance || !InView(c.Position) || !AtKerb(c.spot, out _) || !StripFree(c.spot, 1f, 9.5f, c)) continue;
            if (Vector3.Dot(c.go.transform.forward, Quaternion.Euler(0f, Game.Roads.parking[c.spot].yaw, 0f) * Vector3.forward) < 0.95f || !CarDoorway.DoorCanOpen(c.car)) continue;
            return c;
        }
        return null;
    }

    /// The parked car gets a driver, waits for a gap in the traffic and drives off.
    public bool PullOut(TrafficCar c, int look)
    {
        if (Sim == null || c == null || c.use != TrafficCar.Use.Parked || c.spot < 0 || !AtKerb(c.spot, out var k)) return false;
        var t = c.go.transform;
        Vector3 axle = t.TransformPoint(new Vector3(0f, 0f, c.frontZ));
        var l = Sim.net.lanes[k.lane];
        l.Project(axle, out float s); l.Sample(s, out var mid, out var d);
        axle.y = mid.y;
        c.agent = Sim.AddAtKerb(k.lane, s, Vector3.Dot(axle - mid, new Vector3(d.z, 0f, -d.x)), axle, t.forward, c.halfWidth, c.frontZ - c.rearZ, c.nose, c.tail);
        c.sim = Sim; c.driverLook = look; c.use = TrafficCar.Use.Lane; c.spot = -1; c.busy = false; c.car.Driver = c; CarPapers.Of(c.car).Unlock();
        SetPhysics(c, false, 0f);
        return true;
    }

    /// Somebody sits down in a car that stands about in the street and drives on: its owner has got it back.
    public bool DriveOn(ICar car, int look)
    {
        var c = Find(car); if (Sim == null || c == null || c.use != TrafficCar.Use.Left) return false;
        var t = c.go.transform; Vector3 axle = t.TransformPoint(new Vector3(0f, 0f, c.frontZ));
        int lane = Game.Roads.NearestLane(axle, 25f, out float s, t.forward); if (lane < 0) return false;
        SetPhysics(c, true, 0f);
        c.agent = Sim.Add(lane, s, c.halfWidth, c.frontZ - c.rearZ, c.nose, c.tail, 0f); c.agent.physical = true; c.sim = Sim;
        c.use = TrafficCar.Use.Physics; c.driverLook = look; c.calm = c.lost = c.shock = 0f; c.hazard = c.busy = false; c.car.Driver = c; CarPapers.Of(c.car).Unlock();
        Sim.Follow(c.agent, axle, t.forward, 0f);
        return true;
    }

    /// A car has stopped at the kerb: engine off.
    void Standing(TrafficCar c)
    {
        Sim.Remove(c.agent); c.agent = null;
        c.use = TrafficCar.Use.Parked; c.parkedNow = true; c.car.Driver = null; c.steadyLamps = Lamps.None; CarController.Light(c.car, Lamps.None);
        if (c.rig.body) c.rig.body.localRotation = c.bodyRest;
        for (int w = 0; w < 4; w++) c.rig.PoseWheel(w, 0f, 0f, c.spin);
    }

    bool InView(Vector3 p)
    {
        if (!cam) return false;
        Vector3 l = cam.transform.InverseTransformPoint(p);
        float w = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * cam.aspect;
        return l.z > 4f && Mathf.Abs(l.x) < l.z * w * 0.9f;
    }

    // ======================================================================== pool
    CarSpec PickSpec(bool forParking)
    {
        float sum = 0f;
        foreach (var s in catalog) if (s && s.prefab && !(forParking && s.size.z > 6f)) sum += Mathf.Max(0f, s.trafficShare);
        float r = (float)rnd.NextDouble() * sum;
        foreach (var s in catalog)
        {
            if (!s || !s.prefab || (forParking && s.size.z > 6f)) continue;
            r -= Mathf.Max(0f, s.trafficShare);
            if (r <= 0f) return s;
        }
        return null;
    }

    /// A car from the pool, or a new one. New ones are made one at a time so that the game does not stutter.
    TrafficCar Take(bool forParking)
    {
        var spec = PickSpec(forParking);
        if (!spec) return null;
        int pick = -1;
        for (int i = pool.Count - 1; i >= 0; i--)
        {
            if (!pool[i].go) { pool.RemoveAt(i); if (pick > i) pick--; continue; }
            if (pool[i].spec == spec) { pick = i; break; }
        }
        TrafficCar c = null;
        if (pick < 0 && cars.Count + pool.Count >= WantedCars + WantedParked + 2 && pool.Count > 0) pick = rnd.Next(pool.Count);
        if (pick >= 0 && forParking && pool[pick].Length > 6f) return null;
        if (pick >= 0) { c = pool[pick]; pool.RemoveAt(pick); CarLook.Of(c.car)?.Renew(); CarPapers.Renew(c.car); }         // the same car again, but nobody shall know: another number
        else
        {
            var go = Instantiate(spec.prefab, poolRoot);
            go.name = spec.id + " " + ++made;
            var car = go.GetComponent<ICar>();
            if (car == null || !car.Rig) { Debug.LogError($"[Traffic] prefab {spec.prefab.name} has no ICar or CarRig"); Destroy(go); return null; }
            c = new TrafficCar(car, spec);
            c.ShowFullModel(false);
        }
        c.go.SetActive(true);
        c.Fresh();
        c.busy = c.parkedNow = false;
        c.driverLook = rnd.Next(1000);
        var colours = c.spec ? c.spec.paints : null;
        if (colours != null && colours.Length > 0) c.rig.SetPaint(colours[PaintIndex(colours.Length)]);
        c.steadyLamps = rnd.NextDouble() < 0.3 ? Lamps.Head | Lamps.Tail : Lamps.None;
        return c;
    }

    /// The first colours in the list are the common ones.
    int PaintIndex(int n) => Mathf.Min(n - 1, (int)(n * Mathf.Pow((float)rnd.NextDouble(), 1.7f)));

    void Forget(TrafficCar c)
    {
        if (c.agent != null && Sim != null) Sim.Remove(c.agent);
        c.agent = null; c.spot = -1;
    }

    void Recycle(TrafficCar c)
    {
        Forget(c);
        cars.Remove(c);
        if (!c.go || CarRegistry.Kept.Contains(c.car) || c.car == Game.PlayerCar) return;
        c.car.Driver = null;
        if (c.rig.DoorOpen > 0f) DoorMover.Of(c.car).ShutNow();
        if (SeatedDrivers.Instance) SeatedDrivers.Instance.Drop(c.car);
        SetPhysics(c, false, 0f);
        CarController.Light(c.car, Lamps.None);
        c.ShowFullModel(false);
        c.use = TrafficCar.Use.Pool;
        if (c.home != null) { c.home(c); return; }
        c.go.SetActive(false);
        c.go.transform.SetParent(poolRoot, true);
        pool.Add(c);
    }

    void SetPhysics(TrafficCar c, bool on, float speed)
    {
        if (c.car.Simulated == on) return;
        Vector3 v = c.go.transform.forward * speed;
        c.car.Simulated = on;
        if (on && !c.body.isKinematic) { c.body.linearVelocity = v; c.body.angularVelocity = Vector3.zero; }
    }

    // ======================================================================== spawning
    void Manage()
    {
        if (!cam) cam = Camera.main;
        if ((focus - lastFocus).sqrMagnitude > 120f * 120f) FillNow();              // the player was moved
        lastFocus = focus;
        if ((focus - lanesAt).sqrMagnitude > 25f * 25f) { lanesAt = focus; Game.Roads.LanesNear(focus, farthest, lanes); }

        bool filling = Time.time < fillUntil;
        int moving = 0, standing = 0;
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var c = cars[i];
            if (!c.go) { Forget(c); cars.RemoveAt(i); continue; }
            if (CarRegistry.Kept.Contains(c.car) && c.use == TrafficCar.Use.Left) { cars.RemoveAt(i); continue; }   // now in the garage
            if (TooFar(c)) { Recycle(c); continue; }
            // Nobody drives it and nothing has pushed it for a while: it sleeps until the next touch.
            if (c.car.Simulated && (c.use == TrafficCar.Use.Left && c.car.Driver == null || c.use == TrafficCar.Use.Wreck) && c.car.SpeedKmh < 0.5f && (c.calm > 2f || Flat(c.Position - focus) > 70f)) SetPhysics(c, false, 0f);
            if (c.use == TrafficCar.Use.Parked) standing++; else if (c.use != TrafficCar.Use.Left) moving++;
        }
        int tries = filling ? 6 : 1;
        for (int i = 0; i < tries && moving < WantedCars; i++) if (SpawnOnLane(filling)) moving++;
        for (int i = 0; i < tries && standing < WantedParked; i++) if (SpawnParked(filling)) standing++;
    }

    bool TooFar(TrafficCar c)
    {
        Vector3 p = c.Position;
        float d = Flat(p - focus);
        if (c.use == TrafficCar.Use.Left) return d > farthest + 60f && !Seen(p, d);
        if (p.y < -30f) return true;
        if (d > farthest + 110f) return true;
        if (d < 35f || c.busy) return false;
        bool behind = Vector3.Dot(p - focus, Game.FocusVelocity) < 0f && Game.FocusVelocity.sqrMagnitude > 100f;
        float limit = c.use == TrafficCar.Use.Parked ? 170f : behind ? 130f : farthest + 30f;
        bool useless = c.agent != null && (c.agent.atRoadEnd || (c.agent.stopped > 45f && c.agent.why != HoldReason.Light && c.agent.why != HoldReason.Obstacle));
        bool broken = c.use == TrafficCar.Use.Wreck && c.lost > 12f;
        int extra = 0;
        if (d > nearest && c.home == null && !c.errand) foreach (var x in cars) if (x.use == TrafficCar.Use.Lane) extra++;        // a guest takes the place of one of ours
        if (d < limit && !useless && !broken && extra <= WantedCars) return false;
        return !Seen(p, d);
    }

    static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    /// Could the player see something the size of a car at p? Buildings hide it.
    bool Seen(Vector3 p, float distance)
    {
        if (!cam || distance > cam.farClipPlane) return false;
        Vector3 e = cam.transform.position, to = p + Vector3.up * 0.9f - e;
        Vector3 local = cam.transform.InverseTransformDirection(to);
        if (local.z < -3f) return false;
        float h = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), w = h * cam.aspect;
        if (Mathf.Abs(local.x) > Mathf.Max(0f, local.z) * w * 1.1f + 5f || Mathf.Abs(local.y) > Mathf.Max(0f, local.z) * h * 1.2f + 5f) return false;
        return !Physics.Linecast(e, p + Vector3.up * 1.6f, 1 << Layers.Building, QueryTriggerInteraction.Ignore);
    }

    /// Nobody around, and nobody sees it appear.
    bool MayAppear(Vector3 p, bool filling)
    {
        float d = Flat(p - focus);
        if (d > farthest || d < (filling ? 32f : 55f)) return false;
        for (int i = 0; i < CarRegistry.All.Count; i++)
        {
            var c = CarRegistry.All[i];
            if (c.transform && (c.transform.position - p).sqrMagnitude < clearRadius * clearRadius) return false;
        }
        foreach (var c in CarRegistry.Kept)
            if (c.Alive() && (c.transform.position - p).sqrMagnitude < clearRadius * clearRadius) return false;
        if (filling) return true;
        if (Seen(p, d)) return d > 195f;                                             // a few pixels in the haze
        return d > nearest || Physics.Linecast(focus + Vector3.up * 1.6f, p + Vector3.up * 1.6f, 1 << Layers.Building);
    }

    bool SpawnOnLane(bool filling)
    {
        if (lanes.Count == 0) return false;
        var net = Game.Roads;
        for (int t = 0; t < 8; t++)
        {
            var l = net.lanes[lanes[rnd.Next(lanes.Count)]];
            if (l.IsConnector || l.next.Length == 0 || l.length < 18f) continue;
            float s = 6f + (float)rnd.NextDouble() * (l.length - 14f);
            l.Sample(s, out var p, out _);
            Vector3 v = Game.FocusVelocity;
            if (v.sqrMagnitude > 64f && rnd.NextDouble() < 0.75 && Vector3.Dot((p - focus).normalized, v.normalized) < 0.25f) continue;   // driving fast: ahead
            if (!MayAppear(p, filling)) continue;
            var c = Take(false);
            if (c == null) return false;
            if ((c.Length > 6.5f && !Sim.SuitsLong(l.id)) || s < c.tail + 1f || !Sim.IsFree(l.id, s, c.nose, c.tail)) { Recycle(c); continue; }
            Enter(c, l.id, s);
            return true;
        }
        return false;
    }

    /// It is on this lane now and drives.
    void Enter(TrafficCar c, int lane, float s)
    {
        c.agent = Sim.Add(lane, s, c.halfWidth, c.frontZ - c.rearZ, c.nose, c.tail);
        c.sim = Sim;
        c.use = TrafficCar.Use.Lane;
        c.go.transform.SetParent(null, true);
        c.car.Driver = c;
        SetPhysics(c, false, 0f);
        cars.Add(c);
        Place(c, true);
    }

    bool SpawnParked(bool filling)
    {
        var all = Game.Roads.parking;
        if (all.Length == 0) return false;
        for (int t = 0; t < 8; t++)
        {
            int i = rnd.Next(all.Length);
            if (emptied.Contains(i) || ((i * 7919) & 1023) > 660 || Flat(all[i].pos - focus) > 150f || !SpotFree(i)) continue;
            // Parking places are closer together than 25 m, so only strangers count here.
            if (!MayPark(all[i].pos, filling)) continue;
            var c = Take(true);
            if (c == null) return false;
            c.use = TrafficCar.Use.Parked; c.spot = i;
            c.go.transform.SetParent(null, true);
            c.car.Driver = null;
            SetPhysics(c, false, 0f);
            Vector3 p = all[i].pos;
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) p = hit.point;
            var q = Quaternion.Euler(0f, all[i].yaw + (rnd.NextDouble() < 0.3 ? 180f : 0f), 0f);
            c.go.transform.SetPositionAndRotation(p, q); c.body.position = p; c.body.rotation = q;
            c.steadyLamps = Lamps.None; CarController.Light(c.car, Lamps.None);
            CarPapers.Lock(c.car, (float)rnd.NextDouble(), (float)rnd.NextDouble());
            cars.Add(c);
            return true;
        }
        return false;
    }

    bool SpotFree(int spot)
    {
        if (reserved.Contains(spot)) return false;
        foreach (var c in cars) if (c.spot == spot) return false;
        return true;
    }

    bool MayPark(Vector3 p, bool filling)
    {
        float d = Flat(p - focus);
        for (int i = 0; i < CarRegistry.All.Count; i++)
        {
            var car = CarRegistry.All[i];
            if (!car.transform) continue;
            float r = (car.transform.position - p).sqrMagnitude;
            if (r > clearRadius * clearRadius) continue;
            var mine = Find(car);
            if (mine == null || mine.use != TrafficCar.Use.Parked || r < 9f) return false;
        }
        foreach (var k in CarRegistry.Kept) if (k.Alive() && (k.transform.position - p).sqrMagnitude < clearRadius * clearRadius) return false;
        return filling ? d > 14f : d > 40f && !Seen(p, d);
    }

    // ======================================================================== every physics step
    void FixedUpdate()
    {
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        Tick();
        StepCost = Mathf.Lerp(StepCost, Milliseconds(t0), 0.05f);
    }

    static Vector2 Flat2(Vector3 v) => new Vector2(v.x, v.z);
    static float Milliseconds(long since) => (System.Diagnostics.Stopwatch.GetTimestamp() - since) * 1000f / System.Diagnostics.Stopwatch.Frequency;

    void Tick()
    {
        if (!Prepare()) return;
        float dt = Time.fixedDeltaTime;
        for (int i = cars.Count - 1; i >= 0; i--) if (!cars[i].go) { Forget(cars[i]); cars.RemoveAt(i); }     // destroyed by somebody else
        focus = Game.Focus ? Game.Focus.position : cam ? cam.transform.position : Vector3.zero;
        Sim.focus = focus; Sim.useFocus = true;
        if (fixedTick++ % 10 == 0) { Manage(); Errands(); }

        // Who is in the way of the traffic?
        Sim.obstacles.Clear(); Sim.crossers.Clear();
        if (PedestrianManager.Instance) PedestrianManager.Instance.Report(Sim);
        LeaveHimBehind();
        var mine = Game.PlayerCar;
        var self = mine.Alive() ? Find(mine) : null;                                // the car he sits in drives by itself: it is traffic like the others
        if (mine.Alive() && !(self != null && self.use == TrafficCar.Use.Physics && self.lost <= 0f))
            AddObstacle(mine.transform, mine.Body, mine.Rig ? mine.Rig.bounds : new Bounds(Vector3.up * 0.7f, new Vector3(1.7f, 1.4f, 4.4f)), self != null && self.agent != null ? self.agent.index + 1 : 0);
        for (int i = 0; i < CarRegistry.All.Count; i++)                             // cars nobody drives (left, garage, others)
        {
            var c = CarRegistry.All[i];
            if (c == mine || !c.transform || !c.Rig || Flat(c.transform.position - focus) > farthest) continue;
            var t = Find(c);
            if (t != null && (t.use == TrafficCar.Use.Lane || t.use == TrafficCar.Use.Parked)) continue;
            if (t != null && t.use == TrafficCar.Use.Physics && t.lost <= 0f) continue;
            AddObstacle(c.transform, c.Body, c.Rig.bounds, t != null && t.agent != null ? t.agent.index + 1 : 0);
        }

        foreach (var j in Jet.All)                                                  // a plane that came down on the street
            if (j && !j.Broken && j.Height < 2.5f && Flat(j.transform.position - focus) < farthest)
                AddObstacle(j.transform, null, new Bounds(Vector3.zero, new Vector3(Mathf.Min(j.wide + 1.5f, 4f) * 2f, 2f, j.length * 0.9f)));

        for (int i = 0; i < cars.Count; i++)
        {
            var c = cars[i];
            if (c.touched) Bumped(c);
            if (c.use == TrafficCar.Use.Physics) TrackPhysics(c, dt, mine);
            else if (c.car.Simulated && (c.use == TrafficCar.Use.Left || c.use == TrafficCar.Use.Wreck)) c.calm = Moves(c) ? 0f : c.calm + dt;
        }
        WakeBeforeBump(mine);
        Sim.Step(dt, 2);
        for (int i = 0; i < cars.Count; i++)
        {
            var c = cars[i];
            if (c.use != TrafficCar.Use.Lane) continue;
            Place(c, false);
            if (c.agent.kerb == KerbMove.Done && c.agent.v < 0.02f) Standing(c);
        }

        foreach (var g in Sim.honks)
            foreach (var c in cars) if (c.agent == g) Sfx.Play("horn", c.Position + Vector3.up, 0.8f, c.hornPitch);
        Sim.honks.Clear();
    }

    void AddObstacle(Transform t, Rigidbody b, Bounds size, int owner = 0)
    {
        Vector3 f = t.forward; f.y = 0f;
        Sim.obstacles.Add(new TrafficSim.Obstacle
        {
            pos = t.TransformPoint(new Vector3(size.center.x, 0f, size.center.z)), dir = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward,
            vel = b && !b.isKinematic ? b.linearVelocity : Vector3.zero, halfLength = size.extents.z, halfWidth = size.extents.x, owner = owner
        });
    }

    /// Moves a calm car to where the simulation has it.
    void Place(TrafficCar c, bool jump)
    {
        var g = c.agent;
        float baseLine = c.frontZ - c.rearZ, k = Mathf.Clamp01(-c.rearZ / baseLine);
        Vector3 p = g.front - g.dir * c.frontZ;
        p.y = Mathf.Lerp(g.rearY, g.front.y, k);
        if (jump || (Time.time > c.nextGround && (p - focus).sqrMagnitude < 90f * 90f))
        {
            // The lane data and the real road surface can differ by a few centimetres.
            c.nextGround = Time.time + 0.25f;
            float to = Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, out var hit, 2.4f, Layers.GroundMask, QueryTriggerInteraction.Ignore) ? hit.point.y - p.y : 0f;
            c.groundFix = jump ? to : Mathf.MoveTowards(c.groundFix, to, 0.05f);
        }
        p.y += c.groundFix;
        Vector3 f = g.dir; f.y = (g.front.y - g.rearY) / baseLine;
        var q = Quaternion.LookRotation(f, Vector3.up);
        if (jump) { c.go.transform.SetPositionAndRotation(p, q); c.body.position = p; c.body.rotation = q; }
        else { c.body.MovePosition(p); c.body.MoveRotation(q); }
    }

    // ======================================================================== crashes
    /// Gives a car its physics back just before something touches it, so that both react correctly. A car without physics is a wall.
    void WakeBeforeBump(ICar player)
    {
        if (player.Alive() && player.Body) WakeAround(player.transform, player.Rig, player.Body.linearVelocity, Pressing(player), null, int.MaxValue);
        int awake = 0;
        for (int i = 0; i < cars.Count; i++) if (cars[i].car.Simulated) awake++;
        foreach (var o in others)
            if (o.Alive() && o.Body && o.Body.linearVelocity.sqrMagnitude > 0.04f) awake += WakeAround(o.transform, o.Rig, o.Body.linearVelocity, Pressing(o), null, maxPhysics - awake);
        for (int i = 0; i < cars.Count; i++)
            if (cars[i].car.Simulated && cars[i].body.linearVelocity.sqrMagnitude > 0.04f)
                awake += WakeAround(cars[i].go.transform, cars[i].rig, cars[i].body.linearVelocity, Vector2.zero, cars[i], maxPhysics - awake);
    }

    /// Where the wheels of a car push it, length 0..1.
    static Vector2 Pressing(ICar c)
    {
        var i = c.Input; Vector3 f = c.transform.forward * (c.Gear < 0 ? -Mathf.Max(i.throttle, i.brake) : i.throttle);
        return new Vector2(f.x, f.z);
    }

    int WakeAround(Transform t, CarRig rig, Vector3 vel, Vector2 press, TrafficCar self, int most)
    {
        if (most <= 0) return 0;
        var me = BumpRules.Shape.Of(t, rig); Vector3 at = t.position; int woken = 0;
        float reach = me.Reach + 12f + vel.magnitude * 0.3f; reach *= reach;
        for (int i = 0; i < cars.Count && woken < most; i++)
        {
            var c = cars[i];
            if (c == self || c.car.Simulated) continue;
            Vector3 r = c.Position - at;
            if (r.x * r.x + r.z * r.z > reach || Mathf.Abs(r.y) > 3f) continue;
            Vector3 rel = c.agent != null ? vel - c.agent.dir * c.agent.v : vel;
            if (!BumpRules.Meets(me, BumpRules.Shape.Of(c.go.transform, c.rig), new Vector2(rel.x, rel.z), press)) continue;
            Wake(c); woken++;
        }
        return woken;
    }

    /// Real physics from now on. Also right for a car that got them from somebody else (the car that hit it).
    void Wake(TrafficCar c)
    {
        SetPhysics(c, true, c.use == TrafficCar.Use.Lane ? c.agent.v : 0f);
        c.calm = c.lost = 0f;
        if (c.use == TrafficCar.Use.Parked) { c.use = TrafficCar.Use.Left; c.spot = -1; }                 // nobody inside
        if (c.use != TrafficCar.Use.Lane) return;
        c.use = TrafficCar.Use.Physics;
        var g = c.agent; g.physical = true; g.slide = g.slideFrom = g.offset; g.slid = 0f;            // in the middle of a lane change: on from where it is
        c.car.Driver = c;
    }

    /// An explosion next to it: the car gets its physics, the driver stops.
    public void Shove(ICar car)
    {
        var c = Find(car);
        if (c == null) { car.Simulated = true; return; }
        if (!car.Simulated) Wake(c);
        c.calm = 0f; c.shock = 5f; c.hazard = c.use == TrafficCar.Use.Physics;
    }

    /// Called by CarContact, in the middle of a physics step: both cars still sort out who pushes whom. Bumped() does the rest.
    public void Touched(TrafficCar c, Collision hit)
    {
        if (c == null || Sim == null || c.use == TrafficCar.Use.Pool || c.car == Game.PlayerCar) return;
        if (hit.gameObject.layer == Layers.Ground) return;
        float speed = hit.relativeVelocity.magnitude;
        c.calm = 0f;
        if (speed < bumpSpeed && !(hit.rigidbody && hit.rigidbody.gameObject.layer == Layers.Car)) return;
        c.touched = true; c.hit = Mathf.Max(c.hit, speed);
    }

    /// One step after the touch.
    void Bumped(TrafficCar c)
    {
        float hit = c.hit; c.touched = false; c.hit = 0f;
        if (hit > 2f) CarAlarm.Shake(c.car);
        if (!c.car.Simulated || c.use == TrafficCar.Use.Lane || c.use == TrafficCar.Use.Parked) Wake(c);
        if (c.use != TrafficCar.Use.Physics) return;
        c.shock = Mathf.Max(c.shock, BumpRules.StandsFor(hit, c.Nerve));
        c.hazard |= BumpRules.Warns(hit);
        if (BumpRules.Honks(hit, c.Nerve)) Honk(c);
    }

    void Honk(TrafficCar c)
    {
        if (Time.time < c.nextHorn) return;
        c.nextHorn = Time.time + 2.5f;
        Sfx.Play("horn", c.Position + Vector3.up, 0.9f, c.hornPitch);
    }

    static bool Moves(TrafficCar c) => c.car.Shoved > 0f || c.body.linearVelocity.sqrMagnitude > 0.01f || c.body.angularVelocity.sqrMagnitude > 0.01f;

    void TrackPhysics(TrafficCar c, float dt, ICar mine)
    {
        var t = c.go.transform;
        Vector3 axle = t.TransformPoint(new Vector3(0f, 0f, c.frontZ));
        float off = Sim.Follow(c.agent, axle, t.forward, c.car.ForwardSpeed);
        c.shock = Mathf.Max(0f, c.shock - dt);
        if (c.shock <= 0f) c.hazard = false;
        bool shoved = c.car.Shoved > 0f;
        c.calm = shoved ? 0f : c.calm + dt;
        c.pushed = shoved ? c.pushed + dt : 0f;
        if (c.pushed > BumpRules.Patience(c.Nerve) && c.car.Shoved > 0.05f) Honk(c);
        Sim.net.lanes[c.agent.lane].Sample(c.agent.s, out _, out var lane);
        bool upright = t.up.y > 0.85f, straight = Vector3.Dot(t.forward, lane) > 0.75f;
        bool good = upright && straight && off < 2.4f;
        c.lost = good ? 0f : shoved ? c.lost : c.lost + dt;
        if (!good && c.lost > 1f && Mathf.Repeat(c.lost, 1f) < dt) Sim.Rejoin(c.agent);
        var hurt = CarDamage.Of(c.car);
        if (c.lost > 9f || !upright && c.lost > 3f || hurt && (hurt.Exploded || hurt.Engine < 15f) || Lame(c.car))
        {
            // Broken down: stays with hazard lights until nobody looks.
            Sim.Remove(c.agent); c.agent = null; c.use = TrafficCar.Use.Wreck; c.hazard = true; c.car.Driver = c;
            return;
        }
        if (!good || c.calm < 2.5f || c.shock > 0f || c.car == mine) return;
        if (mine.Alive() && mine.Body)
        {
            // Not onto the rails with somebody at his bumper: he would be a wall again.
            if ((mine.transform.position - t.position).sqrMagnitude < 49f && mine.SpeedKmh > 8f) return;
            if (BumpRules.Meets(BumpRules.Shape.Of(mine.transform, mine.Rig), BumpRules.Shape.Of(t, c.rig), Flat2(mine.Body.linearVelocity) * 4f, Pressing(mine) * 8f)) return;
        }
        float v = Mathf.Max(0f, c.car.ForwardSpeed);                                 // without physics it says nothing about its speed
        SetPhysics(c, false, 0f);
        c.agent.physical = false; c.use = TrafficCar.Use.Lane; c.hazard = false; c.groundFix = 0f;
        c.agent.rearY = c.agent.front.y;
        if (Sim.Rejoin(c.agent)) Sim.Follow(c.agent, axle, t.forward, v);
    }

    // ======================================================================== every frame: what can be seen
    void Update()
    {
        if (Sim == null) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        Animate();
        FrameCost = Mathf.Lerp(FrameCost, Milliseconds(t0), 0.05f);
    }

    void Animate()
    {
        float dt = Time.deltaTime;
        Vector3 eye = cam ? cam.transform.position : focus, look = cam ? cam.transform.forward : Vector3.forward;
        float lampsTo = DayClock.Dark ? 320f : 160f;                                 // at night one sees them from far away
        for (int i = 0; i < cars.Count; i++)
        {
            var c = cars[i];
            if (c.use == TrafficCar.Use.Left || c.use == TrafficCar.Use.Parked) continue;
            Vector3 r = c.Position - eye;
            float d2 = r.sqrMagnitude;
            if (d2 > lampsTo * lampsTo) continue;
            Lights(c);
            if (c.use == TrafficCar.Use.Wreck) c.lost += dt;
            if (c.use != TrafficCar.Use.Lane || d2 > 75f * 75f || (Vector3.Dot(r, look) < 0f && d2 > 60f)) continue;
            var g = c.agent;
            c.spin = Mathf.Repeat(c.spin + g.v * dt / Mathf.Max(0.1f, c.rig.wheelRadius) * Mathf.Rad2Deg, 360f);
            for (int w = 0; w < 4; w++) c.rig.PoseWheel(w, 0f, w < 2 ? g.steer : 0f, c.spin);
            if (c.FullModel) c.rig.TurnSteeringWheel(g.steer * 7f);
            if (!c.rig.body || d2 > 45f * 45f) continue;
            float side = g.v * g.v * Mathf.Tan(g.steer * Mathf.Deg2Rad) / g.wheelbase;
            float k = 1f - Mathf.Exp(-6f * dt);
            c.lean = Mathf.Lerp(c.lean, Mathf.Clamp(side * 0.55f, -3.2f, 3.2f), k);
            c.pitch = Mathf.Lerp(c.pitch, Mathf.Clamp(-g.a * 0.5f, -1.6f, 2.4f), k);
            c.rig.body.localRotation = c.bodyRest * Quaternion.Euler(c.pitch, 0f, c.lean);
        }
    }

    void Lights(TrafficCar c)
    {
        var on = c.steadyLamps | Lamps.Day;
        if (DayClock.IsDark(DayClock.Hour, Mathf.Repeat(c.hornPitch * 31f, 1f) * 0.5f - 0.1f)) on |= Lamps.Head | Lamps.Tail;        // one driver after the other
        bool blink = Mathf.Repeat(Time.time * 1.45f + c.hornPitch * 7f, 1f) < 0.55f;
        int side = c.agent != null ? c.agent.turn : 0;
        if (c.hazard) on |= Lamps.SignalL | Lamps.SignalR | (blink ? Lamps.Left | Lamps.Right : Lamps.None);
        else if (side < 0) on |= Lamps.SignalL | (blink ? Lamps.Left : Lamps.None);
        else if (side > 0) on |= Lamps.SignalR | (blink ? Lamps.Right : Lamps.None);
        bool brakes = c.shock > 0f || c.use == TrafficCar.Use.Wreck || (c.agent != null && (c.agent.a < -0.6f || (c.agent.v < 0.3f && c.agent.wantA < 0.1f)));
        if (brakes) on |= Lamps.Brake;
        CarController.Light(c.car, on);
    }

    /// A wheel is gone: no driver goes on with that.
    static bool Lame(ICar c) => c is CarController k && k.WheelsOff != 0;

    /// Cars that people have to watch out for. Used by PedestrianManager.
    public void Threats(List<CrowdSim.Threat> to)
    {
        var p = Game.PlayerCar;
        if (p.Alive() && p.Body) AddThreat(to, p.transform, p.Body.linearVelocity, p.Rig);
        for (int i = 0; i < cars.Count; i++)
        {
            var c = cars[i];
            if (c.car != p && (c.use == TrafficCar.Use.Physics || c.use == TrafficCar.Use.Wreck || c.use == TrafficCar.Use.Left))
                if (c.car.Simulated && c.body.linearVelocity.sqrMagnitude > 1f) AddThreat(to, c.go.transform, c.body.linearVelocity, c.rig);
        }
    }

    static void AddThreat(List<CrowdSim.Threat> to, Transform t, Vector3 vel, CarRig rig)
    {
        var b = rig ? rig.bounds : new Bounds(Vector3.up * 0.7f, new Vector3(1.7f, 1.4f, 4.4f));
        Vector3 f = t.forward; f.y = 0f;
        to.Add(new CrowdSim.Threat { pos = t.TransformPoint(new Vector3(b.center.x, 0f, b.center.z)), dir = f.normalized, vel = vel, halfLength = b.extents.z, halfWidth = b.extents.x });
    }
}
