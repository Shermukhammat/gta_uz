using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// The whole life system in play mode, on the test town with box cars.
public class LifePlayTests
{
    GameObject world;
    TrafficManager traffic; PedestrianManager crowd; PlayerOnFoot player;
    List<CarSpec> catalog;

    /// before = what has to stand there before the first car appears.
    IEnumerator Make(int cars, int people, Vector3 start, bool withPlayer = true, System.Action before = null)
    {
        Time.captureDeltaTime = 1f / 30f;
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(600f, 1f, 600f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = start + new Vector3(0f, 3f, -6f);
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = TestTown.Build(); root.SetActive(true);
        catalog = BoxCar.Catalog(world.transform);
        world.AddComponent<SignalController>();
        traffic = world.AddComponent<TrafficManager>(); traffic.catalog = catalog; traffic.count = cars; traffic.parked = 4; traffic.Seed = 11;
        crowd = world.AddComponent<PedestrianManager>(); crowd.prefabs = new[] { MakePerson("walker") }; crowd.count = people;
        world.AddComponent<DoorLife>().every = 1e6f; DoorLife.Instance.most = 0; world.AddComponent<SeatedDrivers>();
        if (withPlayer)
        {
            var g = new GameObject("Player"); g.transform.SetParent(world.transform);
            var cc = g.AddComponent<CharacterController>(); cc.height = 1.76f; cc.radius = 0.27f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.32f; cc.minMoveDistance = 0f;
            player = g.AddComponent<PlayerOnFoot>(); player.person = MakePerson("player"); player.person.transform.SetParent(g.transform, false); player.visual = player.person.transform; player.person.gameObject.SetActive(true);
            player.BeginOnFoot(start, 0f);
        }
        before?.Invoke();
        yield return null;
    }

    Person MakePerson(string name)
    {
        var g = new GameObject(name); g.transform.SetParent(world.transform, false);
        var p = g.AddComponent<Person>(); p.renderers = new Renderer[0];
        g.SetActive(name == "player");
        return p;
    }

    [TearDown]
    public void Clean()
    {
        GameInput.Scripted = null; GameInput.Touch.Release();
        Time.captureDeltaTime = 0f;
        if (world) Object.DestroyImmediate(world);
        // Whoever got out of a car stands in the scene by himself, no longer under World, and would open the doors of the next test.
        foreach (var p in Object.FindObjectsByType<PlayerOnFoot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        foreach (var c in Object.FindObjectsByType<BoxCar>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        foreach (var p in Object.FindObjectsByType<Person>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        CarRegistry.Kept.Clear();
        Game.ShowMenu(null);
    }

    static IEnumerator Wait(float seconds) { float t = 0f; while (t < seconds) { t += Time.deltaTime; yield return null; } }

    /// People of the city on the street around this place. (The whole crowd stays as big as it is: when somebody gets out, another one far away goes.)
    static int Around(Vector3 at, float radius) { int n = 0; foreach (var p in Object.FindObjectsByType<CityPerson>(FindObjectsSortMode.None)) if ((p.transform.position - at).sqrMagnitude < radius * radius) n++; return n; }

    int Moving() { int n = 0; foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane || c.use == TrafficCar.Use.Physics) n++; return n; }

    [UnityTest, Timeout(300000)]
    public IEnumerator FullStreetRunsCleanAndCheap()
    {
        yield return Make(22, 24, new Vector3(-30f, 0.05f, 55f));
        yield return Wait(8f);
        Assert.AreEqual(22, Moving(), "cars"); Assert.AreEqual(24, crowd.Count, "people");
        int overlaps = 0, wakes = 0; float t = 0f; long garbage = 0; int frames = 0;
        var seen = new HashSet<TrafficCar>();
        var gc = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame");
        while (t < 60f)
        {
            t += Time.deltaTime; frames++;
            garbage += gc.LastValue;
            if (frames % 6 == 0)
                foreach (var a in traffic.Cars)
                {
                    if (a.use == TrafficCar.Use.Physics && seen.Add(a)) wakes++;
                    if (a.agent == null) continue;
                    foreach (var b in traffic.Cars) if (b != a && b.agent != null && b.agent.index > a.agent.index && LifeChecks.Overlap(a.agent, b.agent)) overlaps++;
                }
            yield return null;
        }
        gc.Dispose();
        Debug.Log($"[Life] 22 cars + 24 people, 60 s: overlaps {overlaps}, physics wake-ups {wakes}, script time per 20 ms step {traffic.StepCost * 1000f:F0} us, per frame cars {traffic.FrameCost * 1000f:F0} us, people {crowd.FrameCost * 1000f:F0} us, garbage {garbage / Mathf.Max(1, frames)} B per frame (whole editor)");
        Assert.AreEqual(0, overlaps); Assert.AreEqual(22, Moving(), "still 22 cars"); Assert.AreEqual(24, crowd.Count);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator CarsNeverAppearCloseToOtherCars()
    {
        // The garage car first: the traffic fills the streets in the very first frame, and it cannot keep away from a car that comes later.
        BoxCar kept = null;
        yield return Make(14, 0, new Vector3(-30f, 0.05f, 55f), before: () => { kept = BoxCar.Make(catalog[0]); kept.Teleport(new Vector3(-70f, 0.1f, 0f), Quaternion.identity); CarRegistry.Kept.Add(kept); });
        float t = 0f; var known = new Dictionary<TrafficCar, TrafficCar.Use>(); int born = 0; float closest = 999f;
        while (t < 60f)
        {
            t += Time.deltaTime;
            foreach (var c in traffic.Cars)
            {
                if (known.TryGetValue(c, out var use) && use != TrafficCar.Use.Pool) { known[c] = c.use; continue; }
                known[c] = c.use; born++;
                if (c.use != TrafficCar.Use.Lane) continue;
                // Parked cars may stand beside the lane, they appear by the same rules but closer.
                foreach (var o in CarRegistry.All) if (o != c.car && traffic.Find(o)?.use != TrafficCar.Use.Parked) closest = Mathf.Min(closest, (o.transform.position - c.Position).magnitude);
            }
            foreach (var c in new List<TrafficCar>(known.Keys)) if (c.use == TrafficCar.Use.Pool) known[c] = TrafficCar.Use.Pool;
            yield return null;
        }
        Debug.Log($"[Life] {born} cars appeared, closest to another car {closest:F1} m");
        Assert.Greater(born, 13); Assert.Greater(closest, 23f);
        Assert.IsTrue(kept && kept.gameObject.activeSelf); Assert.IsNull(traffic.Find(kept)); Assert.IsNull(kept.Driver);
        Assert.Less((kept.transform.position - new Vector3(-70f, 0f, 0f)).magnitude, 1f, "garage car was moved");
        traffic.Adopt(kept); Assert.IsNull(traffic.Find(kept), "Adopt must ignore garage cars");
        traffic.ClearAround(kept.transform.position, 60f);
        Assert.IsTrue(kept.gameObject.activeSelf);
        foreach (var c in traffic.Cars) Assert.Greater((c.Position - kept.transform.position).magnitude, 60f);
    }

    IEnumerator Press(System.Action set) { bool done = false; GameInput.Scripted = () => { if (!done) { set(); done = true; } }; yield return null; yield return null; GameInput.Scripted = null; }

    [UnityTest, Timeout(300000)]
    public IEnumerator PlayerTakesATrafficCarAndLeavesIt()
    {
        yield return Make(14, 6, new Vector3(-30f, 0.05f, 55f));
        yield return Wait(6f);
        // A car that waits at a red light, seen from the pavement side of its rear.
        TrafficCar target = null; float t = 0f;
        while (target == null && t < 60f)
        {
            t += Time.deltaTime;
            foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.Light && c.agent.v < 0.05f && c.Length < 6f && CarDoorway.DoorCanOpen(c.car)) target = c;
            yield return null;
        }
        Assert.IsNotNull(target, "nobody waits at a light");
        var beside = target.car.transform.TransformPoint(new Vector3(target.rig.bounds.max.x + 1f, 0f, target.rig.bounds.min.z + 0.8f));
        player.BeginOnFoot(new Vector3(beside.x, 0.05f, beside.z), 0f);
        yield return Wait(0.6f);
        Assert.IsTrue(player.CanEnter);
        var door = target.rig;
        float widest = 0f, entered = 0f;
        int people = Around(target.car.transform.position, 7f), most = 0;
        yield return Press(() => GameInput.Touch.enterExit = true);
        t = 0f; while (Game.Mode != PlayerMode.Driving && t < 9f) { t += Time.deltaTime; widest = Mathf.Max(widest, door.DoorOpen); most = Mathf.Max(most, Around(target.car.transform.position, 7f)); if (entered == 0f && player.Now == PlayerOnFoot.State.GettingIn) entered = t; yield return null; }
        Debug.Log($"[Life] at the door after {entered:F2} s, in the driver's seat after {t:F2} s, door opened to {widest:F2}, people beside the car {people} -> {most}");
        Assert.Greater(widest, 0.98f, "the door must open");
        Assert.AreEqual(PlayerMode.Driving, Game.Mode); Assert.AreSame(target.car, Game.PlayerCar); Assert.IsTrue(target.car.Simulated); Assert.IsNull(traffic.Find(target.car));
        Assert.Greater(most, people, "the old driver must be on the street");
        yield return Wait(1f);
        Assert.Less(door.DoorOpen, 0.01f, "the door must be closed again"); Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now);
        // Drive 40 m, then leave.
        GameInput.Scripted = () => GameInput.Touch.throttle = 1f;
        Vector3 from = target.car.transform.position;
        t = 0f; while ((target.car.transform.position - from).magnitude < 40f && t < 15f) { t += Time.deltaTime; yield return null; }
        Assert.Greater((target.car.transform.position - from).magnitude, 39f, "drives away");
        GameInput.Scripted = null; GameInput.Touch.throttle = 0f;
        yield return Press(() => GameInput.Touch.enterExit = true);
        if (Game.Mode == PlayerMode.Driving) { GameInput.Scripted = () => GameInput.Touch.brake = target.car.ForwardSpeed > 2f ? 1f : 0f; yield return Wait(4f); GameInput.Scripted = null; GameInput.Touch.brake = 0f; yield return Press(() => GameInput.Touch.enterExit = true); }
        yield return Wait(4f);
        Assert.AreEqual(PlayerMode.OnFoot, Game.Mode); Assert.AreEqual(PlayerOnFoot.State.Walking, player.Now);
        Assert.AreEqual(TrafficCar.Use.Left, traffic.Find(target.car).use, "traffic looks after the car");
        Assert.IsNull(target.car.Driver);
        Assert.Less(Mathf.Abs(player.transform.position.y), 0.25f); Assert.Less(door.DoorOpen, 0.01f, "door closed after leaving");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator GettingInAndOutTakesTwoSeconds()
    {
        yield return Make(0, 0, new Vector3(-30f, 0.05f, 55f));
        var car = BoxCar.Make(catalog[0]); car.Teleport(new Vector3(0f, 0.1f, 20f), Quaternion.Euler(0f, 30f, 0f));
        yield return Wait(0.6f);
        foreach (bool hurry in new[] { false, true })
        {
            Vector3 p = CarEntry.HandlePlace(car);
            player.BeginOnFoot(new Vector3(p.x, 0.05f, p.z), 0f);
            yield return Wait(0.5f);
            Assert.IsTrue(player.CanEnter);
            GameInput.Scripted = () => { GameInput.Touch.run = hurry; };
            GameInput.Touch.enterExit = true;
            float t = 0f, sat = 0f, open = 0f, step = 0f; Vector3 last = player.transform.position;
            while (player.Now != PlayerOnFoot.State.Driving && t < 8f)
            {
                yield return null; t += Time.deltaTime; open = Mathf.Max(open, car.Rig.DoorOpen);
                step = Mathf.Max(step, (player.transform.position - last).magnitude / Time.deltaTime); last = player.transform.position;
                if (sat == 0f && Game.Mode == PlayerMode.Driving) sat = t;
            }
            float shut = car.Rig.DoorOpen;
            yield return Wait(0.3f);
            Vector3 seat = car.transform.InverseTransformPoint(player.transform.position);
            GameInput.Touch.enterExit = true;
            float o = 0f; while (player.Now != PlayerOnFoot.State.Walking && o < 8f) { yield return null; o += Time.deltaTime; }
            GameInput.Scripted = null; GameInput.Touch.Release();
            Debug.Log($"[Life] {(hurry ? "in a hurry" : "normal")}: in {t:F2} s (control after {sat:F2} s), out {o:F2} s, door {open:F2} -> {shut:F2}, fastest slide {step:F1} m/s, on the seat {seat}");
            Assert.Greater(open, 0.99f); Assert.Less(shut, 0.01f); Assert.Less(t, hurry ? 2f : 2.8f); Assert.Less(o, hurry ? 2f : 2.8f); Assert.Less(car.Rig.DoorOpen, 0.01f); Assert.Less(step, 5f, "no jumps");
            Assert.Less(Mathf.Abs(seat.x - car.Rig.driverSeat.x), 0.03f);
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator HeroesCanBeChangedAtAnyTime()
    {
        yield return Make(0, 0, new Vector3(-30f, 0.05f, 55f));
        var other = MakePerson("player"); other.transform.SetParent(player.transform, false); other.scale = 0.94f; other.height = 1.65f;
        player.heroes = new[] { player.person, other };
        CollectionAssert.AreEqual(new[] { "Bolta", "Aziza" }, PlayerOnFoot.HeroNames);
        player.Pose(new Vector3(3f, 0f, 3f), 90f);
        Assert.AreEqual(PlayerOnFoot.State.Posing, player.Now);
        GameInput.Touch.move = Vector2.up; yield return Wait(0.5f); GameInput.Touch.Release();
        Assert.Less((player.transform.position - new Vector3(3f, 0f, 3f)).magnitude, 0.1f, "no input while posing");
        player.SetHero(1); Assert.AreSame(other, player.person); Assert.IsFalse(player.heroes[0].gameObject.activeSelf); Assert.IsTrue(other.gameObject.activeSelf);
        player.BeginOnFoot(new Vector3(3f, 0.05f, 3f), 0f); yield return Wait(0.3f);
        player.SetHero(0); Assert.AreEqual(0, player.Hero); Assert.AreEqual(PlayerOnFoot.State.Walking, player.Now);
        var car = BoxCar.Make(catalog[0]); car.Teleport(new Vector3(0f, 0.1f, 20f), Quaternion.identity);
        player.BeginInCar(car); yield return Wait(0.3f); player.SetHero(1); yield return null;
        Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now); Assert.AreEqual(PersonAction.Sit, player.person.Action); Assert.AreEqual(PlayerMode.Driving, Game.Mode);
        player.SetHero(7); Assert.AreEqual(1, player.Hero);
        player.Hide(); Assert.AreEqual(PlayerOnFoot.State.Hidden, player.Now);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator CityPeopleUseCarDoors()
    {
        yield return Make(18, 24, new Vector3(-138f, 0.05f, 4f));
        traffic.parked = 6;
        var doors = DoorLife.Instance; doors.most = 2; doors.every = 1.5f; doors.farthest = 55f; doors.nearest = 4f;
        var cam = Camera.main; float t = 0f; int overlaps = 0; float open = 0f;
        while (t < 200f && (doors.Arrived < 3 || doors.Departed < 3))
        {
            t += Time.deltaTime;
            // The player stands at the kerb and looks up and down the street.
            cam.transform.position = player.transform.position + Vector3.up * 6f; cam.transform.rotation = Quaternion.Euler(20f, Mathf.Floor(t / 5f) % 2f * 180f, 0f);
            if (Time.frameCount % 5 == 0)
                foreach (var a in traffic.Cars)
                {
                    open = Mathf.Max(open, a.rig.DoorOpen);
                    foreach (var b in traffic.Cars)
                    {
                        if (a == b || a.go.GetInstanceID() > b.go.GetInstanceID() || (a.Position - b.Position).sqrMagnitude > 60f) continue;
                        if (Physics.ComputePenetration(a.go.GetComponentInChildren<BoxCollider>(), a.go.transform.position, a.go.transform.rotation, b.go.GetComponentInChildren<BoxCollider>(), b.go.transform.position, b.go.transform.rotation, out _, out float deep) && deep > 0.04f) { overlaps++; if (overlaps < 4) Debug.Log($"[Life] touch {a.use}/{a.agent?.kerb} {b.use}/{b.agent?.kerb} at {a.Position} deep {deep:F2}"); }
                    }
                }
            yield return null;
        }
        Debug.Log($"[Life] in {t:F0} s: {doors.Arrived} drivers parked and walked away, {doors.Departed} people got in and drove off, touches {overlaps}, people {crowd.Count}, widest door {open:F2}");
        Assert.GreaterOrEqual(doors.Arrived, 1); Assert.GreaterOrEqual(doors.Departed, 1); Assert.AreEqual(0, overlaps); Assert.Greater(open, 0.99f);
        yield return Wait(12f);
        foreach (var c in traffic.Cars) if (!c.busy) Assert.Less(c.rig.DoorOpen, 0.01f, "all doors closed");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator LeavingACarAlwaysFindsAPlace()
    {
        yield return Make(0, 0, new Vector3(-30f, 0.05f, 55f));
        var car = BoxCar.Make(catalog[0]);
        var places = new (string name, System.Action build, Vector3 at, Quaternion turn)[]
        {
            ("open street", () => { }, new Vector3(0f, 0.1f, 20f), Quaternion.identity),
            ("wall on the driver's side", () => Wall(new Vector3(-1.05f, 1.5f, 40f), new Vector3(0.2f, 3f, 8f)), new Vector3(0f, 0.1f, 40f), Quaternion.identity),
            ("walls on both sides", () => { Wall(new Vector3(-1.05f, 1.5f, 60f), new Vector3(0.2f, 3f, 8f)); Wall(new Vector3(1.05f, 1.5f, 60f), new Vector3(0.2f, 3f, 8f)); }, new Vector3(0f, 0.1f, 60f), Quaternion.identity),
            ("on the roof", () => { }, new Vector3(20f, 1.5f, 20f), Quaternion.Euler(0f, 30f, 178f)),
            ("on the side", () => { }, new Vector3(20f, 1.2f, 40f), Quaternion.Euler(0f, 30f, 92f)),
            ("closed box", () => { foreach (var d in new[] { Vector3.left, Vector3.right, Vector3.forward, Vector3.back }) Wall(new Vector3(40f, 1.5f, 40f) + d * 2.7f, new Vector3(d.x != 0f ? 0.2f : 5.6f, 3f, d.z != 0f ? 0.2f : 5.6f)); }, new Vector3(40f, 0.1f, 40f), Quaternion.identity)
        };
        foreach (var p in places)
        {
            p.build(); Physics.SyncTransforms();
            car.Teleport(p.at, p.turn);
            player.BeginInCar(car);
            yield return Wait(1.5f);
            Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now, p.name);
            yield return Press(() => GameInput.Touch.enterExit = true);
            float t = 0f; while (player.Now != PlayerOnFoot.State.Walking && t < 6f) { t += Time.deltaTime; yield return null; }
            Assert.AreEqual(PlayerOnFoot.State.Walking, player.Now, p.name);
            yield return Wait(0.5f);
            Vector3 at = player.transform.position;
            bool inside = Physics.CheckCapsule(at + Vector3.up * 0.45f, at + Vector3.up * 1.4f, 0.2f, (1 << Layers.Building) | (1 << Layers.Car));
            Debug.Log($"[Life] exit, {p.name}: {(at - car.transform.position).magnitude:F1} m from the car, height {at.y:F2}");
            Assert.IsFalse(inside, p.name + ": stands inside something"); Assert.Less(Mathf.Abs(at.y), 0.4f, p.name);
            player.Hide();
        }
    }

    void Wall(Vector3 at, Vector3 size)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.layer = Layers.Building; g.transform.SetParent(world.transform); g.transform.position = at; g.transform.localScale = size;
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator BumpedCarReactsAndReturnsToItsLane()
    {
        yield return Make(14, 0, new Vector3(-30f, 0.05f, 55f));
        yield return Wait(6f);
        TrafficCar target = null;
        foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane && c.agent.v > 5f && c.Length < 6f && Game.Roads.lanes[c.agent.lane].length - c.agent.s > 50f && c.agent.s > 25f && !Game.Roads.lanes[c.agent.lane].IsConnector) target = c;
        Assert.IsNotNull(target);
        var mine = BoxCar.Make(catalog[0]);
        mine.Teleport(target.Position - target.agent.dir * 9f + Vector3.up * 0.05f, Quaternion.LookRotation(target.agent.dir));
        player.BeginInCar(mine);
        mine.Body.linearVelocity = target.agent.dir * (target.agent.v + 5f);
        float t = 0f, hit = -1f, back = -1f, top = 0f, up = 0f;
        while (t < 30f)
        {
            t += Time.deltaTime;
            if (hit < 0f && target.use == TrafficCar.Use.Physics) hit = t;
            if (hit >= 0f) { top = Mathf.Max(top, target.body.linearVelocity.magnitude); up = Mathf.Max(up, target.Position.y); }
            if (hit >= 0f && t > hit + 1f && back < 0f && target.use == TrafficCar.Use.Lane) back = t;
            if (hit >= 0f && t > hit + 0.4f) { GameInput.Touch.brake = mine.ForwardSpeed > 1f ? 1f : 0f; GameInput.Touch.handbrake = true; }
            if (back > 0f && t > back + 4f) break;
            yield return null;
        }
        GameInput.Touch.Release();
        Debug.Log($"[Life] bump: awake after {hit:F1} s, top speed {top:F1} m/s, highest {up:F2} m, back in lane after {back - hit:F1} s, now {target.use} v={(target.agent != null ? target.agent.v : -1f):F1}");
        Assert.Greater(hit, 0f, "must get its physics back"); Assert.Less(up, 0.8f, "must not jump"); Assert.Greater(back, 0f, "must return to its lane"); Assert.Less(top, 26f);
    }
}
