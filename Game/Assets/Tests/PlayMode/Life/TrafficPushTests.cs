using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// My car touches the cars of the traffic: they wake up at every touch, give way by their weight and then behave like cars with
/// a driver again. On the test town, with the real cars of the game. Runs without Unity too (Tools/sim).
public class TrafficPushTests
{
    GameObject world;
    TrafficManager traffic;
    CarController mine;
    float gas, brake, steer;

    static CarSpec Spec(string id)
    {
#if UNITY_EDITOR
        var s = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<CarSpec>($"Assets/Data/Cars/{id}.asset"));
        if (!s.prefab) s.prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");
        return s;
#else
        return null;
#endif
    }

    IEnumerator Make(int cars, int parked, string id = "nexia2", params string[] others)
    {
        Time.captureDeltaTime = 1f / 50f;
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(600f, 1f, 600f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = new Vector3(0f, 40f, 0f); cam.transform.rotation = Quaternion.Euler(-60f, 0f, 0f);
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = TestTown.Build(); root.SetActive(true);
        world.AddComponent<SignalController>();
        traffic = world.AddComponent<TrafficManager>(); traffic.count = cars; traffic.parked = parked; traffic.Seed = 7; traffic.catalog = new List<CarSpec>();
        foreach (var o in others.Length > 0 ? others : new[] { "cobalt", "spark", "damas" }) { var s = Spec(o); s.trafficShare = 1f; traffic.catalog.Add(s); }
        mine = Object.Instantiate(Spec(id).prefab).GetComponent<CarController>(); mine.Teleport(new Vector3(0f, 0.05f, 0f), Quaternion.identity);
        mine.Driver = new PlayerDriver(); Game.Drive(mine);
        GameInput.Scripted = () => { GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Touch.steer = steer; };
        yield return null;
    }

    [TearDown]
    public void Clean()
    {
        GameInput.Scripted = null; GameInput.Touch.Release(); gas = brake = steer = 0f; both.Clear();
        Time.captureDeltaTime = 0f;
        if (world) Object.DestroyImmediate(world);
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        CarRegistry.Kept.Clear();
        Game.ShowMenu(null);
    }

    readonly Dictionary<TrafficCar, int> both = new Dictionary<TrafficCar, int>();

    /// Waits, and looks at every frame: a car on rails has no physics, one with physics is not on rails. (For one step after a touch it may be both.)
    IEnumerator Wait(float seconds, System.Action each = null)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            foreach (var c in traffic.Cars)
            {
                both.TryGetValue(c, out int n); both[c] = n = (c.use == TrafficCar.Use.Lane || c.use == TrafficCar.Use.Parked) && c.car.Simulated ? n + 1 : 0;
                Assert.Less(n, 3, $"{c.go.name}: {c.use} but has physics");
            }
            each?.Invoke();
            yield return null;
        }
    }

    IEnumerator Find(System.Predicate<TrafficCar> what, float seconds, System.Action<TrafficCar> found)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            foreach (var c in traffic.Cars) if (what(c)) { found(c); yield break; }
            yield return null;
        }
        Assert.Fail("no such car in " + seconds + " s");
    }

    /// Puts my car behind another one, bumper to bumper with this gap. side = metres to the right of its middle.
    void Behind(TrafficCar c, float gap, float side = 0f)
    {
        var t = c.go.transform; var b = c.rig.bounds; var m = mine.Rig.bounds;
        mine.Teleport(t.TransformPoint(new Vector3(side, 0.03f, b.min.z - gap - m.max.z)), t.rotation);
    }

    TrafficSim Sim => traffic.Sim;

    static float Along(Vector3 from, Transform t, Vector3 way) => Vector3.Dot(t.position - from, way);

    [UnityTest, Timeout(300000)]
    public IEnumerator AParkedCarGivesWayToASlowPush()
    {
        yield return Make(0, 1);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Parked, 5f, c => other = c);
        Behind(other, 0.15f); yield return Wait(0.6f);
        Vector3 from = other.Position, way = other.go.transform.forward;
        gas = 1f; yield return Wait(4f);
        Debug.Log($"[PUSH] parked {other.spec.id}: {Along(from, other.go.transform, way):F1} m in 4 s, now {other.use}");
        Assert.Greater(Along(from, other.go.transform, way), 3f, "metres it moved"); Assert.AreEqual(TrafficCar.Use.Left, other.use);
        Assert.IsNull(other.car.Driver, "nobody sits in it");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator AParkedCarGivesWayWhenICreepAgainstIt()
    {
        yield return Make(0, 1);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Parked, 5f, c => other = c);
        Behind(other, 0.03f); yield return Wait(0.6f);
        Vector3 from = other.Position, way = other.go.transform.forward;
        gas = 0.3f; yield return Wait(1f); gas = 1f; yield return Wait(3f);
        Debug.Log($"[PUSH] crept against a parked {other.spec.id}: {Along(from, other.go.transform, way):F1} m, now {other.use}");
        Assert.Greater(Along(from, other.go.transform, way), 2f, "metres it moved"); Assert.AreEqual(TrafficCar.Use.Left, other.use);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator AParkedCarSwaysWhenILeanOnItsSide()
    {
        yield return Make(0, 1);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Parked, 5f, c => other = c);
        // Beside it, 12 cm between the doors, a little behind; then I drive off and steer into it.
        var t = other.go.transform; float side = other.rig.bounds.extents.x + mine.Rig.bounds.extents.x + 0.12f;
        mine.Teleport(t.TransformPoint(new Vector3(-side, 0.03f, -2f)), t.rotation); yield return Wait(0.6f);
        Vector3 from = t.position, start = mine.transform.position, way = t.forward, right = t.right;
        gas = 0.5f; steer = 0.6f; yield return Wait(3f);
        Debug.Log($"[PUSH] leaned on the side of a parked {other.spec.id}: it moved {Vector3.Dot(t.position - from, right):F2} m sideways, my car got {Along(start, mine.transform, way):F1} m on, {other.use}");
        Assert.AreEqual(TrafficCar.Use.Left, other.use, "it never woke up"); Assert.Greater((t.position - from).magnitude, 0.1f, "metres it moved");
        Assert.Greater(Along(start, mine.transform, way), 1.5f, "metres my car got on");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator NothingWakesUpWhileIOnlyStandNextToIt()
    {
        yield return Make(0, 1);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Parked, 5f, c => other = c);
        Behind(other, 0.12f); yield return Wait(3f);
        Assert.AreEqual(TrafficCar.Use.Parked, other.use);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator APushedCarPushesTheNextOne()
    {
        yield return Make(0, 2);
        yield return Wait(0.5f);
        var two = new List<TrafficCar>(); foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Parked) two.Add(c);
        Assert.AreEqual(2, two.Count);
        // The second one stands 20 cm behind the first, both parked, and I behind them.
        var a = two[0]; var b = two[1]; var t = a.go.transform;
        Vector3 at = t.TransformPoint(new Vector3(0f, 0f, a.rig.bounds.min.z - 0.2f - b.rig.bounds.max.z));
        b.go.transform.SetPositionAndRotation(at, t.rotation); b.body.position = at; b.body.rotation = t.rotation;
        Behind(b, 0.2f); yield return Wait(0.6f);
        Vector3 fromA = a.Position, fromB = b.Position, way = t.forward;
        gas = 1f; yield return Wait(4f);
        Debug.Log($"[PUSH] two in a row: {b.spec.id} {Along(fromB, b.go.transform, way):F1} m, {a.spec.id} in front of it {Along(fromA, a.go.transform, way):F1} m");
        Assert.Greater(Along(fromB, b.go.transform, way), 1f, "the first one"); Assert.Greater(Along(fromA, a.go.transform, way), 0.8f, "the one in front of it");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ACarThatDrivesGivesWayWhenIPressAgainstItsSide()
    {
        yield return Make(12, 0);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Lane && c.agent.v > 6f && c.agent.s > 15f && c.Length < 6f && Sim.net.lanes[c.agent.lane].length - c.agent.s > 45f && !Sim.net.lanes[c.agent.lane].IsConnector, 60f, c => other = c);
        // I drive beside it, as fast, and steer into it.
        var t = other.go.transform; float side = other.rig.bounds.extents.x + mine.Rig.bounds.extents.x + 0.25f;
        Vector3 right = t.right, way = t.forward;
        mine.Teleport(t.TransformPoint(new Vector3(-side, 0.03f, 0f)), t.rotation); mine.Roll(way * other.agent.v);
        Vector3 from = other.Position; bool woke = false; float most = 0f;
        gas = 0.4f; steer = 0.5f; yield return Wait(1.2f, () => { woke |= other.use == TrafficCar.Use.Physics; most = Mathf.Max(most, Vector3.Dot(other.Position - from, right)); });
        gas = 0f; steer = 0f;
        Debug.Log($"[PUSH] pressed against the side of a driving {other.spec.id}: woke {woke}, moved {most:F2} m to the right, {other.use}");
        Assert.IsTrue(woke, "it never woke up"); Assert.Greater(most, 0.15f, "metres it was pressed aside");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ICanGetPastTheCornerOfAParkedCar()
    {
        yield return Make(0, 1);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Parked, 5f, c => other = c);
        float side = -(other.rig.bounds.extents.x + mine.Rig.bounds.extents.x - 0.15f);
        Behind(other, 0.2f, side); yield return Wait(0.6f);
        Vector3 from = mine.transform.position, way = other.go.transform.forward;
        gas = 1f; yield return Wait(4f);
        Debug.Log($"[PUSH] past the corner of a parked {other.spec.id}: {Along(from, mine.transform, way):F1} m in 4 s");
        Assert.Greater(Along(from, mine.transform, way), 5f, "metres my car got on");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ADriverAtARedLightIsShovedAndDrivesOnLater()
    {
        yield return Make(10, 0);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.Light && c.agent.v < 0.05f && c.Length < 6f, 60f, c => other = c);
        Behind(other, 0.15f); yield return Wait(0.3f);
        Vector3 from = other.Position, way = other.go.transform.forward; float touched = 0f;
        gas = 0.6f; yield return Wait(2.5f, () => { if (other.use == TrafficCar.Use.Physics) touched += Time.deltaTime; });
        Debug.Log($"[PUSH] {other.spec.id} at a red light: {Along(from, other.go.transform, way):F1} m in 2.5 s, now {other.use}, with physics for {touched:F1} s");
        Assert.Greater(Along(from, other.go.transform, way), 0.8f, "metres it moved"); Assert.AreEqual(TrafficCar.Use.Physics, other.use);
        Assert.AreSame(other, other.car.Driver, "the driver is still in it");
        // I back off: he waits a little and drives on.
        gas = 0f; brake = 1f; yield return Wait(1f); brake = 0f;
        float back = -1f, fast = 0f, jump = 0f; Vector3 last = other.Position;
        for (float t = 0f; t < 40f && (back < 0f || fast < 3f); t += Time.deltaTime)
        {
            if (back < 0f && other.use == TrafficCar.Use.Lane) back = t;
            if (other.agent != null) { fast = Mathf.Max(fast, other.agent.v); jump = Mathf.Max(jump, (other.Position - last).magnitude - other.agent.v * Time.deltaTime); }
            last = other.Position; yield return null;
        }
        Debug.Log($"[PUSH] back in its lane {back:F1} s later, then {fast:F1} m/s, biggest jump {jump * 100f:F1} cm");
        Assert.GreaterOrEqual(back, 0f, "never back in its lane"); Assert.Greater(fast, 3f, "it does not drive on"); Assert.Less(jump, 0.06f, "it must not jump to its lane");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator PushedFromTheFrontADriverRollsBackAndNotFurther()
    {
        yield return Make(10, 0);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.Light && c.agent.v < 0.05f && c.Length < 6f, 60f, c => other = c);
        var t = other.go.transform; Vector3 way = t.forward;
        mine.Teleport(t.TransformPoint(new Vector3(0f, 0.03f, other.rig.bounds.max.z + 0.2f + mine.Rig.bounds.max.z)), t.rotation * Quaternion.Euler(0f, 180f, 0f)); yield return Wait(0.3f);
        Vector3 from = t.position; gas = 0.7f; yield return Wait(2f);
        float pushed = -Along(from, t, way), fastest = 0f;
        // I back off. He must stop, not go on in reverse by himself.
        gas = 0f; brake = 1f; yield return Wait(1f); from = t.position; yield return Wait(1f, () => fastest = Mathf.Max(fastest, -Vector3.Dot(other.body.linearVelocity, way)));
        Debug.Log($"[PUSH] {other.spec.id} pushed from the front: {pushed:F1} m back, then {-Along(from, t, way):F2} m more, at most {fastest:F2} m/s");
        Assert.Greater(pushed, 0.6f); Assert.Less(-Along(from, t, way), 0.2f); Assert.Less(fastest, 0.6f);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator AHitIntoTheSideTurnsItAndItStaysOnTheGround()
    {
        yield return Make(12, 0, "nexia2", "cobalt");
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Lane && c.agent.v > 7f && c.agent.s > 15f && Sim.net.lanes[c.agent.lane].length - c.agent.s > 45f && !Sim.net.lanes[c.agent.lane].IsConnector, 60f, c => other = c);
        var t = other.go.transform; Vector3 right = t.right, way = t.forward; float v = other.agent.v;
        // My nose comes from the left at 50 km/h and meets its rear half in half a second.
        Vector3 at = t.position + way * (v * 0.5f - 1.4f) - right * (7f + mine.Rig.bounds.max.z + other.rig.bounds.extents.x); at.y = 0.05f;
        mine.Teleport(at, Quaternion.LookRotation(right)); mine.Roll(right * 14f);
        float up = 0f, aside = 0f, yaw = 0f, y0 = t.position.y; Vector3 from = t.position; bool woke = false;
        yield return Wait(3f, () => { woke |= other.use != TrafficCar.Use.Lane; up = Mathf.Max(up, t.position.y - y0); aside = Mathf.Max(aside, Vector3.Dot(t.position - from, right)); yaw = Mathf.Max(yaw, Vector3.Angle(t.forward, way)); });
        Debug.Log($"[PUSH] hit into the side at 50: {aside:F1} m aside, turned by up to {yaw:F0} deg, {up:F2} m up, {other.use}, mine {mine.SpeedKmh:F0} km/h");
        Assert.IsTrue(woke); Assert.Greater(aside, 1f); Assert.Greater(yaw, 15f); Assert.Less(up, 0.7f, "it must not fly");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator PushedCarsFallAsleepAgainAndWakeAtTheNextTouch()
    {
        yield return Make(0, 1);
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Parked, 5f, c => other = c);
        Behind(other, 0.1f); yield return Wait(0.3f);
        gas = 1f; yield return Wait(1.5f); gas = 0f; brake = 1f; yield return Wait(1.2f); brake = 0f;
        Assert.IsTrue(other.car.Simulated, "still rolling"); yield return Wait(5f);
        Assert.IsFalse(other.car.Simulated, "it costs nothing while nobody touches it"); Assert.AreEqual(TrafficCar.Use.Left, other.use);
        Behind(other, 0.05f); yield return Wait(0.3f); Vector3 from = other.Position, way = other.go.transform.forward;
        gas = 1f; yield return Wait(2f);
        Assert.Greater(Along(from, other.go.transform, way), 0.5f, "pushed again");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator AHitFromBehindThrowsTheOtherCarForwardAndLeavesMeRolling()
    {
        yield return Make(10, 0, "nexia2", "cobalt");
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.Light && c.agent.v < 0.05f && c.agent.s > 20f, 60f, c => other = c);
        Behind(other, 6f); Vector3 way = other.go.transform.forward; mine.Roll(way * 11f);
        float most = 0f, after = -1f; bool warned = false;
        yield return Wait(1.6f, () => { most = Mathf.Max(most, Vector3.Dot(other.car.Simulated ? other.body.linearVelocity : Vector3.zero, way)); if (after < 0f && most > 1f) after = Vector3.Dot(mine.Body.linearVelocity, way); warned |= other.hazard; });
        Debug.Log($"[PUSH] hit at 40 km/h: the other one gets {most * 3.6f:F0} km/h, mine still has {after * 3.6f:F0}, hazard lights {warned}, {other.use}");
        Assert.Greater(most, 4f, "m/s of the hit car"); Assert.Less(most, 10f); Assert.Greater(after, 2f, "my car must not stop like at a wall"); Assert.IsTrue(warned, "hazard lights after a hard hit");
        yield return Wait(3f); Assert.AreNotEqual(TrafficCar.Use.Lane, other.use, "nobody drives on three seconds after such a hit");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ADriverWhoLosesAWheelStopsForGood()
    {
        yield return Make(10, 0, "nexia2", "cobalt");
        TrafficCar other = null; yield return Find(c => c.use == TrafficCar.Use.Lane && c.agent.v > 6f && c.agent.s > 15f && !Sim.net.lanes[c.agent.lane].IsConnector, 60f, c => other = c);
        // My nose at its tail at 60 km/h, and the crash takes a rear wheel.
        Behind(other, 0.3f); mine.Roll(other.go.transform.forward * 17f);
        for (float t = 0f; t < 3f && !other.car.Simulated; t += Time.deltaTime) yield return null;
        Assert.IsTrue(other.car.Simulated, "touched"); ((CarController)other.car).LoseWheel(3); gas = 0f; brake = 0.6f;
        yield return Wait(1f); Assert.AreEqual(TrafficCar.Use.Wreck, other.use); Assert.IsTrue(other.hazard);
        for (float t = 0f; t < 6f; t += Time.deltaTime) { brake = mine.ForwardSpeed > 0.5f ? 1f : 0f; yield return null; }
        Vector3 stands = other.Position; yield return Wait(3f);
        Debug.Log($"[PUSH] {other.spec.id} without a rear wheel: {other.use}, moved {(other.Position - stands).magnitude:F2} m in the last 3 s, awake {other.car.Simulated}, my car {mine.SpeedKmh:F1} km/h");
        Assert.Less((other.Position - stands).magnitude, 0.3f, "it stands"); Assert.AreEqual(TrafficCar.Use.Wreck, other.use);
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator AWildDriveThroughTheTrafficBreaksNothing()
    {
        yield return Make(20, 8, "nexia2", "cobalt", "spark", "damas", "malibu2", "tracker");
        yield return Wait(4f);
        var r = new System.Random(7); float next = 0f, high = 0f, most = 0f, stuck = 0f, worst = 0f; int hits = 0, wrecks = 0; var seen = new HashSet<TrafficCar>();
        System.Action<CarImpact> hit = i => { if (i.speed > 1f) hits++; }; mine.Impact += hit;
        TrafficCar goal = null;
        for (float t = 0f; t < 90f; t += Time.deltaTime)
        {
            // Goes for the closest car, full gas, and backs up for a moment every now and then.
            if (t > next) { next = t + 2.5f + (float)r.NextDouble() * 3f; goal = null; float best = 1e9f; foreach (var c in traffic.Cars) { float d = (c.Position - mine.transform.position).sqrMagnitude * (float)(0.6 + r.NextDouble()); if (d < best) { best = d; goal = c; } } brake = r.NextDouble() < 0.25 ? 1f : 0f; }
            if (goal != null && goal.go) { Vector3 l = mine.transform.InverseTransformPoint(goal.Position); steer = Mathf.Clamp(Mathf.Atan2(l.x, l.z) * 1.6f, -1f, 1f) * (brake > 0f ? -1f : 1f); }
            gas = brake > 0f ? 0f : 1f;
            int awake = 0;
            foreach (var c in traffic.Cars) { if (c.car.Simulated) awake++; Vector3 p = c.Position; Assert.IsFalse(float.IsNaN(p.x) || float.IsNaN(p.y)); high = Mathf.Max(high, p.y); if (c.use == TrafficCar.Use.Wreck && seen.Add(c)) wrecks++; }
            most = Mathf.Max(most, awake);
            stuck = mine.SpeedKmh < 1.5f ? stuck + Time.deltaTime : 0f; worst = Mathf.Max(worst, stuck);
            yield return Wait(0.001f);
        }
        mine.Impact -= hit;
        Debug.Log($"[PUSH] 90 s through the traffic: {hits} hits, {wrecks} wrecks, at most {most:F0} cars with physics, highest car {high:F2} m, longest time without moving {worst:F1} s");
        Assert.Greater(hits, 2); Assert.Less(high, 1.5f, "a car flew"); Assert.Less(worst, 10f, "stuck");
    }
}
