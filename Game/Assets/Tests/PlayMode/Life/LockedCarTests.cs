using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// Parked cars are locked: he breaks the window, the alarm howls, he connects the wires, and only then the engine runs.
public class LockedCarTests : StreetBench
{
    static readonly Vector3 Start = new Vector3(-30f, 0.05f, 55f);          // on the pavement
    readonly List<CrimeKind> crimes = new List<CrimeKind>(); readonly List<string> heard = new List<string>();
    TrafficCar target;

    void Note(CrimeKind k, Vector3 at, ICar c) => crimes.Add(k);
    void Hear(string id, Vector3 at, float volume, float pitch) => heard.Add(id);

    [TearDown] public void Quiet() { Crime.Happened -= Note; Sfx.At = null; Wanted.Set(0); Health.Restore(); }

    /// A street with parked cars. The hero stands at the driver's door of one of them, and it is locked.
    IEnumerator Town(CarPapers.Howl alarm = CarPapers.Howl.None, bool walk = true)
    {
        yield return Make(0, 0, Start, before: () => { world.AddComponent<PoliceForce>(); Health.Restore(); Wanted.Set(0); });
        crimes.Clear(); heard.Clear(); Crime.Happened += Note; Sfx.At = Hear; target = null;
        float t = 0f;
        while (target == null && t < 6f)
        {
            t += Time.deltaTime; yield return null;
            foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Parked && DoorMover.Has(c.car) && CarDoorway.DoorCanOpen(c.car)) target = c;
        }
        Assert.IsNotNull(target, "no parked car");
        var p = CarPapers.Of(target.car); p.locked = true; p.alarm = alarm; p.wires = 2.2f;
        if (walk) yield return ToTheDoor();
    }

    IEnumerator ToTheDoor()
    {
        Vector3 door = CarEntry.HandlePlace(target.car);
        player.BeginOnFoot(new Vector3(door.x, 0.05f, door.z), 0f); yield return Wait(0.4f);
        Assert.IsTrue(player.CanEnter, "he stands at the door");
    }

    PedestrianManager.Body Somebody(Vector3 at)
    {
        Vector3 dir = target.Position - at; dir.y = 0f;
        var b = crowd.Appear(7 + crowd.Count * 13, at, dir.normalized); Assert.IsNotNull(b); crowd.Release(b); crowd.count = crowd.Count;
        return b;
    }

    static IEnumerator Enter() => Press(() => GameInput.Touch.enterExit = true);

    bool Driving => player.Now == PlayerOnFoot.State.Driving;

    [UnityTest, Timeout(60000)]
    public IEnumerator MostParkedCarsAreLockedAndNewerOnesHaveAnAlarm()
    {
        yield return Make(0, 0, Start); traffic.parked = 0;
        var car = BoxCar.Make(catalog[0]); var bus = BoxCar.Make(catalog[3]); var dice = new System.Random(3);
        foreach (bool young in new[] { false, true })
        {
            catalog[0].airbags = young ? 2 : 0; int locked = 0, siren = 0, horn = 0;
            for (int i = 0; i < 1000; i++)
            {
                CarPapers.Lock(car, (float)dice.NextDouble(), (float)dice.NextDouble()); var p = CarPapers.Of(car);
                if (p.locked) { locked++; Assert.Greater(p.wires, 1.5f); Assert.Less(p.wires, 5f); } else { Assert.AreEqual(0f, p.wires, "the key is in it"); Assert.AreEqual(CarPapers.Howl.None, p.alarm); }
                if (p.alarm == CarPapers.Howl.Siren) siren++; else if (p.alarm == CarPapers.Howl.Horn) horn++;
            }
            Assert.That(locked, Is.InRange(800, 920)); Assert.AreEqual(young ? locked : 0, horn);
            if (young) Assert.AreEqual(0, siren); else Assert.That(siren, Is.InRange(300, 480));
        }
        catalog[0].airbags = 0;
        CarPapers.Lock(bus, 0f, 0f); Assert.IsFalse(CarPapers.Of(bus).locked, "nobody can break into a bus by its door");
        CarPapers.Of(car).mine = true; CarPapers.Lock(car, 0f, 0f); Assert.IsFalse(CarPapers.Of(car).locked, "his own car opens for him");
        CarPapers.Of(car).mine = false; CarPapers.Lock(car, 0f, 0f); CarPapers.Renew(car); Assert.IsFalse(CarPapers.Of(car).locked); Assert.AreEqual(0f, CarPapers.Of(car).wires);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator ParkedCarsOfTheTownAreLocked()
    {
        int all = 0, locked = 0;
        for (int town = 1; town < 9; town++)
        {
            if (town > 1) { Clean(); yield return null; }
            yield return Make(0, 0, Start, before: () => traffic.Seed = town * 31); yield return Wait(1f);
            foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Parked) { all++; if (CarPapers.Of(c.car).locked) locked++; }
        }
        Assert.GreaterOrEqual(all, 8); Assert.Greater(locked, all / 2, $"{locked} of {all}");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HeBreaksTheWindowAndConnectsTheWires()
    {
        yield return Town(); var papers = CarPapers.Of(target.car);
        Assert.IsTrue(player.Locked, "the button shows that it is locked"); Assert.AreEqual(0, crimes.Count);
        yield return Enter();
        yield return Until(() => player.Now == PlayerOnFoot.State.Breaking, 2f, "he stands at the window");
        Assert.IsTrue(papers.locked); yield return Until(() => !papers.locked, 1.5f, "the window breaks");
        Assert.Contains("glass", heard); CollectionAssert.AreEqual(new[] { CrimeKind.BrokeIn }, crimes);
        float t = 0f; while (!Driving && t < 8f) { t += Time.deltaTime; Assert.IsFalse(target.car.EngineOn, "nobody has started it yet"); yield return null; }
        Assert.IsTrue(Driving, "he sits in it"); Assert.AreEqual(PlayerMode.Driving, Game.Mode);
        yield return Wait(1f); Assert.IsFalse(target.car.EngineOn, "without the key it does not start"); Assert.IsTrue(Work.On, "the ring shows how far he is"); Assert.That(Work.Progress, Is.InRange(0.25f, 0.75f));
        float moved = 0f; Vector3 at = target.Position; GameInput.Scripted = () => { GameInput.Touch.throttle = 1f; GameInput.Touch.engine = true; };
        yield return Wait(0.6f); moved = (target.Position - at).magnitude; Assert.Less(moved, 0.15f); Assert.IsFalse(target.car.EngineOn, "the button for the engine needs a key as well");
        GameInput.Scripted = null; GameInput.Touch.Release();
        yield return Until(() => target.car.EngineOn, 2f, "then it runs"); Assert.IsFalse(Work.On); Assert.Contains("spark", heard);
        at = target.Position; GameInput.Scripted = () => GameInput.Touch.throttle = 1f; yield return Wait(3f); Assert.Greater((target.Position - at).magnitude, 3f, "and he drives away");
        CollectionAssert.AreEqual(new[] { CrimeKind.BrokeIn }, crimes, "one theft, one report");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator AnAlarmIsHeardBehindWalls([Values(CarPapers.Howl.None, CarPapers.Howl.Horn, CarPapers.Howl.Siren)] CarPapers.Howl alarm)
    {
        yield return Town(alarm);
        var t0 = target.go.transform; Vector3 side = -t0.right;
        var w = new GameObject("Wall") { layer = Layers.Building }; w.transform.SetParent(world.transform); w.AddComponent<BoxCollider>().size = new Vector3(0.4f, 5f, 40f);
        w.transform.SetPositionAndRotation(t0.position + side * 9f + Vector3.up * 2f, t0.rotation); Physics.SyncTransforms();
        Somebody(t0.position + side * 20f);
        yield return Enter(); yield return Until(() => crimes.Count > 0, 4f, "he has broken in"); yield return Wait(0.5f);
        Assert.AreEqual(alarm != CarPapers.Howl.None, CarAlarm.Rings(target.car)); Assert.AreEqual(alarm != CarPapers.Howl.None, Witness.On, "only an alarm is heard behind a wall");
        yield return Until(() => target.car.EngineOn, 12f, "the engine runs"); yield return Wait(0.2f); Assert.IsFalse(CarAlarm.Rings(target.car), "and the alarm is quiet");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator TheAlarmEndsByItself()
    {
        yield return Town(CarPapers.Howl.Siren, false);
        Assert.IsTrue(CarAlarm.Ring(target.car, 3f)); yield return Wait(2.5f); Assert.IsTrue(CarAlarm.Rings(target.car)); yield return Wait(0.8f); Assert.IsFalse(CarAlarm.Rings(target.car));
        CarPapers.Of(target.car).alarm = CarPapers.Howl.None; Assert.IsFalse(CarAlarm.Ring(target.car, 3f), "this one has none"); Assert.IsFalse(CarAlarm.Rings(target.car));
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HeGetsOutInBetweenAndTheRestWaitsForHim()
    {
        yield return Town(); var papers = CarPapers.Of(target.car);
        yield return Enter(); yield return Until(() => Driving && Work.On, 12f, "he sits at the wires"); yield return Wait(1f);
        yield return Enter(); yield return Until(() => player.Now == PlayerOnFoot.State.Walking, 6f, "he is out again"); Assert.IsFalse(Work.On, "nothing goes on without him");
        float rest = papers.wires; Assert.That(rest, Is.InRange(0.6f, 1.7f)); yield return Wait(1f); Assert.AreEqual(rest, papers.wires);
        Assert.IsTrue(player.CanEnter); Assert.IsFalse(player.Locked, "the window is broken already"); yield return Enter();
        yield return Until(() => Driving, 9f, "he sits in it again"); Assert.IsFalse(target.car.EngineOn); yield return Until(() => target.car.EngineOn, rest + 0.5f, "the rest was enough");
        CollectionAssert.AreEqual(new[] { CrimeKind.BrokeIn }, crimes);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WithoutRoomAtTheDoorHeComesInFromTheOtherSide()
    {
        yield return Town(walk: false); var t0 = target.go.transform; var box = target.rig.bounds;
        var w = new GameObject("Wall") { layer = Layers.Building }; w.transform.SetParent(world.transform); w.AddComponent<BoxCollider>().size = new Vector3(0.4f, 2.5f, 4f);
        w.transform.SetPositionAndRotation(t0.TransformPoint(new Vector3(box.min.x - 0.6f, 1.2f, target.rig.driverSeat.z)), t0.rotation); Physics.SyncTransforms();
        Vector3 at = t0.TransformPoint(new Vector3(box.max.x + 0.7f, 0f, target.rig.driverSeat.z)); player.BeginOnFoot(new Vector3(at.x, 0.05f, at.z), 0f); yield return Wait(0.4f);
        yield return Enter(); yield return Until(() => Driving, 9f, "he sits in the car"); CollectionAssert.AreEqual(new[] { CrimeKind.BrokeIn }, crimes); Assert.Contains("glass", heard);
        Assert.IsFalse(target.car.EngineOn); yield return Until(() => target.car.EngineOn, 4f, "the engine runs");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator ABumpedCarHowlsAndNobodyIsBlamed()
    {
        yield return Town(CarPapers.Howl.Horn, false); Somebody(target.Position + new Vector3(8f, 0f, 3f));
        var t = target.go.transform; var mine = BoxCar.Make(catalog[0]); CarPapers.Of(mine).mine = true;
        mine.Teleport(t.position - t.forward * 11f + Vector3.up * 0.05f, t.rotation); player.BeginInCar(mine); mine.Body.linearVelocity = t.forward * 6f;
        yield return Until(() => CarAlarm.Rings(target.car), 4f, "it howls"); yield return Wait(1f); Assert.AreEqual(0, crimes.Count); Assert.IsFalse(Witness.On); Assert.AreEqual(0, Wanted.Stars);
    }

    [UnityTest, Timeout(200000)]
    public IEnumerator WhoParksLocksHisCarAndWhoComesBackOpensIt()
    {
        yield return Make(18, 24, new Vector3(-138f, 0.05f, 4f)); heard.Clear(); Sfx.At = Hear;
        traffic.parked = 6; var doors = DoorLife.Instance; doors.most = 2; doors.every = 1.5f; doors.farthest = 55f; doors.nearest = 4f;
        var cam = Camera.main; float t = 0f; var before = new Dictionary<TrafficCar, bool>(); int shut = 0, open = 0;
        while (t < 190f && (shut < 2 || open < 2))
        {
            t += Time.deltaTime;
            cam.transform.position = player.transform.position + Vector3.up * 6f; cam.transform.rotation = Quaternion.Euler(20f, Mathf.Floor(t / 5f) % 2f * 180f, 0f);
            foreach (var c in traffic.Cars)
            {
                bool now = CarPapers.Of(c.car).locked;
                if (c.use == TrafficCar.Use.Lane) Assert.IsFalse(now, "nobody drives a locked car");
                if (before.TryGetValue(c, out bool was) && was != now && c.use == TrafficCar.Use.Parked) { if (now) shut++; else open++; }
                before[c] = now;
            }
            yield return null;
        }
        Assert.GreaterOrEqual(shut, 2, $"locked by their drivers: {shut}, opened: {open}, parked {doors.Arrived}, left {doors.Departed}"); Assert.GreaterOrEqual(open, 2);
        Assert.IsTrue(heard.Contains("car_lock") || heard.Contains("car_beep")); Assert.IsTrue(heard.Contains("car_unlock") || heard.Contains("car_beeps"));
    }
}
