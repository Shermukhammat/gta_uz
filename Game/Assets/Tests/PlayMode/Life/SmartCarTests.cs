using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// A car that knows it is stolen: it locks him in, drives to the police by itself, and he can kick its door open on the way.
public class SmartCarTests : StreetBench
{
    static readonly Vector3 Place = new Vector3(-30f, 0.05f, 55f), Lane = new Vector3(-68.25f, 0f, -45f);      // on the pavement; on the road, looking north
    static readonly Vector3 Near = new Vector3(20f, 0f, 54f), Far = new Vector3(58f, 0f, -20f);                 // the police: round one corner (150 m), round two (310 m)
    PoliceForce force; readonly List<string> said = new List<string>(), spoken = new List<string>(); Action<Speech.Line, Vector3> ears;

    IEnumerator Town(Vector3 station, int cars = 0, bool crew = false)
    {
        HotPlates.Forget(); DayClock.Set(12f);
        yield return Make(cars, 0, Place, before: () =>
        {
            force = world.AddComponent<PoliceForce>(); force.carSpec = catalog[0]; if (crew) force.officer = MakeOfficer();
            Health.Restore(); Wanted.Set(0); said.Clear(); spoken.Clear(); Toast.Show = said.Add; Speech.Said += ears = (l, p) => spoken.Add(l.id);
        });
        traffic.parked = 0;
        var all = new List<RoadNetwork.Poi>(Game.Roads.pois ?? new RoadNetwork.Poi[0]) { new RoadNetwork.Poi { name = "Posbonlar", type = PoiType.Police, pos = station } }; Game.Roads.pois = all.ToArray();
        yield return Wait(0.5f);
    }

    [TearDown] public void Quiet() { Toast.Show = null; Speech.Said -= ears; Wanted.Set(0); Health.Restore(); HotPlates.Forget(); Autopilot.End(); Work.Hide(); }

    GameObject MakeOfficer()
    {
        var p = MakePerson("officer"); var b = p.gameObject.AddComponent<CharacterController>(); b.height = 1.76f; b.radius = 0.27f; b.center = new Vector3(0f, 0.9f, 0f); b.stepOffset = 0.32f; b.minMoveDistance = 0f; p.gameObject.AddComponent<Officer>().person = p; p.gameObject.SetActive(false); return p.gameObject;
    }

    /// He sits in a car of somebody else that guards itself, on the road.
    ICar Tesla(Vector3 at, bool his = false)
    {
        var s = UnityEngine.Object.Instantiate(catalog[0]); s.id = s.name = "tesla";
        var c = BoxCar.Make(s); c.Teleport(at + Vector3.up * 0.05f, Quaternion.identity); if (his) CarPapers.Of(c).mine = true;
        player.BeginInCar(c); return c;
    }

    IEnumerator Caught(ICar car)
    {
        GameInput.Touch.throttle = 1f; yield return Until(() => Autopilot.On, 15f, "it notices"); GameInput.Touch.Release();
        Assert.AreEqual(Autopilot.Stage.Drives, Autopilot.Now); Assert.AreSame(car, Game.PlayerCar);
    }

    /// Presses the button for the door so many times a second.
    IEnumerator Taps(float often, float seconds, Func<bool> until = null)
    {
        float t = 0f, next = 0f;
        while (t < seconds && !(until != null && until())) { if (t >= next) { next += 1f / often; GameInput.Touch.enterExit = true; } t += Time.deltaTime; yield return null; }
    }

    // ------------------------------------------------------------------------ it notices, and drives
    [UnityTest, Timeout(90000)]
    public IEnumerator AShortWayOnItDrivesToThePoliceByItself()
    {
        yield return Town(Near); var car = Tesla(Lane); Vector3 from = car.transform.position; yield return Caught(car);
        Assert.That((car.transform.position - from).magnitude, Is.InRange(23f, 36f), "a short way on"); Assert.Contains("say_d_tesla_1", spoken); Assert.AreEqual(1, said.Count, string.Join("|", said));
        // His pedals and his wheel do nothing any more.
        GameInput.Touch.brake = 1f; GameInput.Touch.steer = 1f; GameInput.Touch.handbrake = true;
        yield return Wait(4f); Assert.Contains("say_d_tesla_3", spoken); Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now); Assert.AreEqual(PlayerMode.Driving, Game.Mode);
        Assert.Greater((car.transform.position - from).magnitude, 45f, "it does not obey him"); Assert.AreEqual(0, Wanted.Stars, "it brings him: nobody has to look for him");
        int was = Autopilot.Metres; Assert.That(was, Is.InRange(20, 160)); var there = new List<CrowdSim.Threat>(); traffic.Threats(there); Assert.AreEqual(1, there.Count, "people see one car, not two");
        yield return Until(() => Autopilot.Now == Autopilot.Stage.There, 70f, "it arrives"); GameInput.Touch.Release();
        Vector3 p = car.transform.position; Assert.AreEqual(64.75f, p.z, 0.7f, "in the lane at the kerb"); Assert.That(p.x, Is.InRange(16f, 30f), "in front of the door"); Assert.Less(car.SpeedKmh, 2f); Assert.IsFalse(car.EngineOn);
        yield return Wait(1f); Assert.AreEqual(1, Wanted.Stars); int known = 0; foreach (var c in traffic.Cars) if (c.car == car) known++; Assert.AreEqual(1, known, "no second car");
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator ItFindsItsWayThroughTheTraffic()
    {
        yield return Town(Far, 12); traffic.ClearAround(Lane, 14f); var car = Tesla(Lane); yield return Caught(car); float t = 0f, worst = 0f;
        while (Autopilot.Now == Autopilot.Stage.Drives && t < 200f) { t += Time.deltaTime; worst = Mathf.Max(worst, car.ForwardSpeed); yield return null; }
        Assert.AreEqual(Autopilot.Stage.There, Autopilot.Now, $"after {t:0} s it is {Autopilot.Now}, {Autopilot.Metres} m"); Assert.AreEqual(64.75f, car.transform.position.x, 0.7f); Assert.That(car.transform.position.z, Is.InRange(-32f, -14f));
        Assert.That(worst, Is.InRange(12f, 24f), "it is in a hurry, but no racing car");
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator PutOnAnotherStreetItFindsAnotherWay()
    {
        yield return Town(Near); var car = Tesla(Lane); yield return Caught(car); yield return Wait(1f);
        car.Teleport(new Vector3(68.25f, 0.05f, 30f), Quaternion.Euler(0f, 180f, 0f));                       // the other side of the town, heading south
        yield return Until(() => Autopilot.Now == Autopilot.Stage.There, 150f, $"it arrives"); Assert.Less((car.transform.position - Near).magnitude, 22f);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator ALongWayCanBeCutShort()
    {
        yield return Town(Far, 6); var car = Tesla(Lane); yield return Caught(car); yield return Wait(1f); Assert.IsTrue(Autopilot.CanHurry, $"{Autopilot.Metres} m"); Vector3 was = car.transform.position;
        Autopilot.Hurried = true; yield return Wait(1.5f); Assert.Greater((car.transform.position - was).magnitude, 60f, "what lies between is not shown");
        Assert.That(Autopilot.Metres, Is.InRange(70, 190)); Assert.IsFalse(Autopilot.CanHurry); Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now);
        yield return Until(() => Autopilot.Now == Autopilot.Stage.There, 60f, "and then it arrives");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HisOwnOneDoesWhatHeWants()
    {
        yield return Town(Near); var car = Tesla(Lane, true); Vector3 from = car.transform.position; GameInput.Touch.throttle = 1f; yield return Wait(7f);
        Assert.Greater((car.transform.position - from).magnitude, 60f); Assert.IsFalse(Autopilot.On); Assert.AreEqual(0, spoken.Count);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhereThereIsNoRoadItStopsAndCallsThem()
    {
        yield return Town(Near); var car = Tesla(new Vector3(0f, 0f, -45f)); GameInput.Touch.throttle = 1f;             // the middle of the block, no street near
        yield return Until(() => Autopilot.On, 25f, "it does not let him have his way for ever"); GameInput.Touch.Release(); GameInput.Touch.throttle = 1f; yield return Wait(6f);
        Assert.AreEqual(Autopilot.Stage.Stands, Autopilot.Now); Assert.Less(car.SpeedKmh, 2f); Assert.AreEqual(1, Wanted.Stars); yield return Press(() => GameInput.Touch.enterExit = true); yield return Wait(1f);
        Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now, "its doors are locked");
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator HeldUpForTooLongItCallsThemToo()
    {
        yield return Town(Near); var car = Tesla(Lane); yield return Caught(car);
        var w = new GameObject("Wall") { layer = Layers.Building }; w.transform.SetParent(world.transform); w.AddComponent<BoxCollider>().size = new Vector3(30f, 4f, 1f); w.transform.position = car.transform.position + new Vector3(0f, 2f, 26f);
        yield return Wait(8f); Assert.AreEqual(Autopilot.Stage.Drives, Autopilot.Now, "it waits for a while"); yield return Until(() => Autopilot.Now == Autopilot.Stage.Stands, 45f, "then it gives up"); yield return Wait(0.3f); Assert.AreEqual(1, Wanted.Stars);
    }

    // ------------------------------------------------------------------------ the door
    [UnityTest, Timeout(90000)]
    public IEnumerator HeKicksTheDoorOpenAndRollsOut()
    {
        yield return Town(Far); var car = Tesla(Lane); yield return Caught(car); yield return Wait(1f); float t = Time.time;
        yield return Taps(5f, 12f, () => player.Now != PlayerOnFoot.State.Driving); Assert.That(Time.time - t, Is.InRange(1.5f, 4.5f), "it takes some kicks"); Vector3 left = player.transform.position; float v = car.ForwardSpeed;
        Assert.AreEqual(PlayerOnFoot.State.Down, player.Now); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode); Assert.IsFalse(Autopilot.On); Assert.IsFalse(Work.On); Assert.IsNull(player.Car);
        Assert.Less(car.transform.InverseTransformPoint(left).x, -0.9f, "on the side of his door"); Assert.IsTrue(DoorMover.Of(car).Opens, "the door flies open");
        yield return Wait(0.5f); Assert.AreEqual(1, Wanted.Stars, "the car tells them where he is"); Wanted.Set(0); Assert.AreEqual(Mathf.Clamp(100f - Mathf.Max(0f, v - 4f) * 3f, 1f, 100f), Health.Now, 8f);
        yield return Wait(2f); Assert.Less(DoorMover.Of(car).Open, 0.02f, "shut again"); Assert.Greater((car.transform.position - left).magnitude, 15f, "it drives on without him"); Assert.IsFalse(SeatedDrivers.Shows(car), "nobody sits in it");
        var papers = CarPapers.Of(car); Assert.IsTrue(papers.locked); Assert.AreEqual(CarPapers.Work(car.Spec), papers.wires, 0.01f); yield return Until(() => player.Now == PlayerOnFoot.State.Walking, 5f, "he gets up");
        yield return Until(() => traffic.Find(car) != null && traffic.Find(car).use == TrafficCar.Use.Left, 90f, "the empty car arrives"); Assert.AreEqual(64.75f, car.transform.position.x, 0.8f); Assert.IsNull(car.Driver);
    }

    /// Looks at the end of every picture, when all bones are where one sees them.
    [DefaultExecutionOrder(900)] class Late : MonoBehaviour { public Action look; void LateUpdate() => look?.Invoke(); }

    /// What one sees of it: his hand pulls at the door, his left foot goes against it, and it gives a little every time but stays locked.
    [UnityTest, Timeout(60000)]
    public IEnumerator HisFootGetsToTheDoorAndItGivesALittle()
    {
        RealHero(); yield return Town(Far); var car = Tesla(Lane); yield return Caught(car); yield return Wait(1f);
        var hips = player.person.head.parent.parent.parent.parent; Transform foot = hips.Find("ThighL").Find("ShinL").Find("FootL"), hand = player.person.armL[2]; var door = DoorMover.Of(car);
        Vector3 In(Transform t) => car.transform.InverseTransformPoint(t.position);
        float side = car.Rig.bounds.min.x, rest = In(foot).x; Assert.Less(Vector3.Distance(hand.position, door.Door.TransformPoint(door.Pull)), 0.2f, "his hand is at the door"); Assert.Greater(rest - side, 0.25f);
        float near = rest, high = In(foot).y, open = 0f, jump = 0f; Vector3 last = In(foot); int shut = 0;
        world.AddComponent<Late>().look = () => { Vector3 f = In(foot); near = Mathf.Min(near, f.x); high = Mathf.Max(high, f.y); jump = Mathf.Max(jump, (f - last).magnitude); last = f; open = Mathf.Max(open, door.Open); if (open > 0f && door.Open <= 0f) shut++; };
        yield return Press(() => GameInput.Touch.enterExit = true); yield return Wait(0.7f);
        Assert.That(near - side, Is.InRange(0.17f, 0.27f), "the sole is at the lining of the door"); Assert.That(high, Is.InRange(car.Rig.driverSeat.y - 0.2f, car.Rig.driverSeat.y + 0.1f)); Assert.Less(jump, 0.35f, "it swings, it does not jump");
        Assert.That(open, Is.InRange(0.01f, 0.12f), "the door gives"); Assert.Greater(shut, 3, "and springs back"); Assert.IsFalse(door.Opens); Assert.AreEqual(rest, last.x, 0.06f, "his leg is back"); Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HesitatingHelpsNothing()
    {
        yield return Town(Far); var car = Tesla(Lane); yield return Caught(car); yield return Wait(5f); yield return Taps(0.8f, 7f);
        Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now); Assert.AreEqual(1, spoken.FindAll(s => s == "say_d_tesla_2").Count, string.Join("|", spoken)); yield return Wait(1.5f); Assert.IsFalse(Work.On, "the ring is gone when he gives up");
    }

    // ------------------------------------------------------------------------ the police
    [UnityTest, Timeout(90000)]
    public IEnumerator TheyWaitForHimAndTakeHim()
    {
        yield return Town(Far, 0, true); var car = Tesla(Lane); bool taken = false; Arrest.Happened += () => taken = true; yield return Caught(car); Assert.AreEqual(0, force.Cars, "not yet");
        yield return Until(() => force.Cars == 1, 60f, "a car waits there"); Vector3 at = Vector3.zero; foreach (var c in UnityEngine.Object.FindObjectsByType<PoliceCar>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) at = c.transform.position;
        Assert.That(64.75f - at.x, Is.InRange(3.5f, 7.5f), "beside the road, not on it"); Assert.Greater(Autopilot.Metres, 60); Assert.AreEqual(0, Wanted.Stars); yield return Wait(0.5f); Assert.AreEqual(2, force.Officers);
        yield return Until(() => Autopilot.Now == Autopilot.Stage.There, 60f, "he is brought"); Assert.AreEqual(2, force.Officers, "they have waited"); Assert.Less((at - car.transform.position).magnitude, 20f); float t = Time.time;
        yield return Until(() => taken, 12f, "they take him"); Assert.Greater(Time.time - t, 3f, "he had a moment to run");
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator WhoIsQuickCanRun()
    {
        yield return Town(Near, 0, true); var car = Tesla(Lane); yield return Caught(car); yield return Until(() => Autopilot.Now == Autopilot.Stage.There, 70f, "he is brought"); Assert.IsTrue(said.Exists(s => s.Contains("ochildi")), string.Join("|", said));
        yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => Game.Mode == PlayerMode.OnFoot, 4f, "the door opens like every other"); Assert.IsFalse(Autopilot.On); yield return Until(() => CarPapers.Of(car).locked, 6f, "it locks itself again");
    }

    // ------------------------------------------------------------------------ how it can end otherwise
    [UnityTest, Timeout(60000)]
    public IEnumerator TheMenuEndsIt()
    {
        yield return Town(Far); var car = Tesla(Lane); yield return Caught(car); yield return Wait(1f); yield return Taps(4f, 0.6f); Assert.IsTrue(Work.On);
        player.Hide(); yield return Wait(0.3f); Assert.IsFalse(Autopilot.On); Assert.IsFalse(Work.On); Assert.IsNull(car.Driver); Assert.IsNull(traffic.Find(car).agent);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator OnItsRoofItLetsHimOut()
    {
        yield return Town(Far); var car = Tesla(Lane); yield return Caught(car); yield return Wait(0.5f);
        car.Teleport(car.transform.position + Vector3.up * 1.6f, Quaternion.Euler(0f, 0f, 180f)); yield return Wait(3f); Assert.IsFalse(Autopilot.On);
        yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => Game.Mode == PlayerMode.OnFoot, 5f, "he gets out");
    }
}
