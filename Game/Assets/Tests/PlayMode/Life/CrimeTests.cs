using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// From a crime to the police: somebody has to see it, he phones, and only then they know.
public class CrimeTests : StreetBench
{
    static readonly Vector3 Place = new Vector3(-30f, 0.05f, 55f);          // on the pavement
    readonly List<string> said = new List<string>();

    IEnumerator Town(int cars = 0)
    {
        yield return Make(cars, 0, Place, before: () => { world.AddComponent<PoliceForce>(); Health.Restore(); Wanted.Set(0); said.Clear(); Toast.Show = said.Add; });
        traffic.parked = 0;
        yield return Wait(0.5f);
    }

    [TearDown] public void Quiet() { Toast.Show = null; Wanted.Set(0); Health.Restore(); }

    /// Somebody at this place who looks there.
    PedestrianManager.Body Somebody(Vector3 at, Vector3 looks)
    {
        Vector3 dir = looks - at; dir.y = 0f;
        var b = crowd.Appear(7 + crowd.Count * 13, at, dir.normalized); Assert.IsNotNull(b); crowd.Release(b); crowd.count = crowd.Count;
        return b;
    }

    static void Knock(PedestrianManager.Body b) => PedestrianManager.Instance.Hit(b, new Shot { from = b.t.position - b.t.forward, point = b.t.position + Vector3.up, dir = b.t.forward, damage = 200f, push = 30f, byPlayer = true, byHand = true });

    [UnityTest, Timeout(60000)]
    public IEnumerator SomebodySeesItAndPhones()
    {
        yield return Town();
        var b = Somebody(Place + new Vector3(12f, 0f, 0f), Place);
        Crime.Report(CrimeKind.StoleCar, Place);
        Assert.AreEqual(0, Wanted.Stars, "nobody knows it in the same moment");
        yield return Until(() => Witness.On, 0.3f, "somebody saw it"); Assert.IsFalse(Witness.Phones, "first he only stares");
        yield return Until(() => Witness.Phones, 3f, "he phones"); yield return Wait(0.1f);
        Assert.AreEqual(PersonAction.Phone, b.person.Action); Assert.Less((Witness.Head - b.t.position - Vector3.up * 1.8f).magnitude, 0.4f); Assert.AreEqual(1, said.Count, string.Join("|", said));
        yield return Wait(2f); Assert.AreEqual(0, Wanted.Stars, "he still tells it"); Assert.Greater(Witness.Progress, 0.2f);
        yield return Until(() => Wanted.Stars > 0, 6f, "now the police know"); Assert.AreEqual(1, Wanted.Stars); Assert.IsFalse(Witness.On, "he has told everything");
        yield return Until(() => b.w.state == WalkerState.Walk, 3f, "and goes on");
    }

    /// He was at their station, or in the hospital: whoever still stood there with a phone is not listened to any more.
    [UnityTest, Timeout(60000)]
    public IEnumerator WhenItIsOverNobodyTellsOldThings()
    {
        yield return Town();
        var b = Somebody(Place + new Vector3(12f, 0f, 0f), Place); Crime.Report(CrimeKind.StoleCar, Place); yield return Until(() => Witness.Phones, 3f, "he phones");
        PoliceForce.Instance.Quiet(); Assert.IsFalse(Witness.On, "his sign is gone at once");
        yield return Wait(9f); Assert.AreEqual(0, Wanted.Stars, "nobody knows it"); Assert.AreEqual(WalkerState.Walk, b.w.state, "he goes on");
        Crime.Report(CrimeKind.StoleCar, b.t.position); yield return Until(() => Wanted.Stars > 0, 12f, "the next thing counts again");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator NobodySeesItNobodyKnows()
    {
        yield return Town();
        Somebody(Place + new Vector3(70f, 0f, 0f), Place);
        foreach (var k in new[] { CrimeKind.StoleCar, CrimeKind.HurtPerson, CrimeKind.StoleCar }) { Crime.Report(k, Place); yield return Wait(4f); Assert.IsFalse(Witness.On, k.ToString()); }
        yield return Wait(8f);
        Assert.AreEqual(0, Wanted.Stars); Assert.AreEqual(0, said.Count);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WallsHideItButNotItsSound()
    {
        yield return Town();
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.layer = Layers.Building; g.transform.SetParent(world.transform); g.transform.position = Place + new Vector3(8f, 2f, 0f); g.transform.localScale = new Vector3(0.4f, 4f, 30f); Physics.SyncTransforms();
        Somebody(Place + new Vector3(16f, 0f, 0f), Place);
        Crime.Report(CrimeKind.StoleCar, Place); yield return Wait(1f); Assert.IsFalse(Witness.On, "he can't see through a wall");
        for (int i = 0; i < 4; i++) Crime.Report(CrimeKind.ShotsFired, Place);
        yield return Until(() => Witness.On, 1f, "shots are heard");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoLiesOnTheGroundTellsNothing()
    {
        yield return Town();
        var b = Somebody(Place + new Vector3(10f, 0f, 0f), Place);
        Crime.Report(CrimeKind.StoleCar, Place);
        yield return Until(() => Witness.Phones, 4f, "he phones");
        Knock(b);
        yield return Until(() => !Witness.On, 0.5f, "the call is over");
        yield return Wait(12f); Assert.AreEqual(0, Wanted.Stars, "there was nobody else");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator TheNextWitnessTakesOver()
    {
        yield return Town();
        var a = Somebody(Place + new Vector3(8f, 0f, 0f), Place); var b = Somebody(Place + new Vector3(24f, 0f, 0f), Place);
        Crime.Report(CrimeKind.StoleCar, Place);
        yield return Until(() => Witness.Phones, 4f, "he phones"); Assert.Less((Witness.Head - a.t.position).magnitude, 2.2f, "the nearest one calls");
        yield return Wait(2f); Knock(a);
        yield return Until(() => Witness.On && (Witness.Head - b.t.position).magnitude < 2.2f, 0.5f, "the other one saw it too");
        yield return Wait(1.5f); Assert.AreEqual(0, Wanted.Stars, "he begins from the start");
        yield return Until(() => Wanted.Stars > 0, 14f, "and tells it");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoeverComesCloseFrightensHimAway()
    {
        yield return Town();
        var b = Somebody(Place + new Vector3(12f, 0f, 0f), Place);
        Crime.Report(CrimeKind.StoleCar, Place);
        for (int i = 0; i < 2; i++)
        {
            yield return Until(() => Witness.Phones, 14f, "he phones, time " + i);
            player.BeginOnFoot(b.t.position - b.t.forward * 1.6f, 0f); float gone = 0f; Vector3 from = b.t.position;
            yield return Until(() => !Witness.Phones, 1f, "he puts the phone away");
            player.BeginOnFoot(Place - new Vector3(40f, 0f, 0f), 0f);
            while (gone < 2f) { gone += Time.deltaTime; yield return null; }
            Assert.Greater((b.t.position - from).magnitude, 2f, "and runs");
        }
        yield return Wait(14f); Assert.IsFalse(Witness.On, "he doesn't dare a third time"); Assert.AreEqual(0, Wanted.Stars);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator OneShotIsNoCallAndFarAwayTheyStillTell()
    {
        yield return Town();
        var b = Somebody(Place + new Vector3(14f, 0f, 0f), Place);
        Crime.Report(CrimeKind.ShotsFired, Place); yield return Wait(2f); Assert.IsFalse(Witness.On, "one shot into the air");
        Crime.Report(CrimeKind.StoleCar, Place); yield return Until(() => Witness.On, 1f, "a stolen car");
        crowd.Vanish(b); crowd.count = 0;
        yield return Until(() => Wanted.Stars > 0, 12f, "the street is far away by now, but he tells it");
        Assert.IsFalse(Witness.On);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator PuttingADriverOutIsACrimeAndHeCallsHimself()
    {
        yield return Town(14);
        yield return Wait(6f);
        TrafficCar target = null; float t = 0f;
        while (target == null && t < 60f)
        {
            t += Time.deltaTime;
            foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.Light && c.agent.v < 0.05f && c.Length < 6f && CarDoorway.DoorCanOpen(c.car)) target = c;
            yield return null;
        }
        Assert.IsNotNull(target, "nobody waits at a light");
        var crimes = new List<(CrimeKind kind, ICar car, object who)>(); System.Action<CrimeKind, Vector3, ICar> note = (k, p, c) => crimes.Add((k, c, Crime.Victim)); Crime.Happened += note;
        Vector3 door = CarEntry.HandlePlace(target.car); player.BeginOnFoot(new Vector3(door.x, 0.05f, door.z), 0f);
        yield return Wait(0.6f);
        yield return Press(() => GameInput.Touch.enterExit = true);
        yield return Until(() => Game.Mode == PlayerMode.Driving, 9f, "he sits in the car");
        Assert.AreEqual(1, crimes.Count); Assert.AreEqual(CrimeKind.StoleCar, crimes[0].kind); Assert.AreSame(target.car, crimes[0].car); Assert.IsNotNull(crimes[0].who, "the driver himself saw it");
        Assert.AreEqual(0, Wanted.Stars);
        yield return Until(() => Wanted.Stars > 0, 30f, "he calls them"); Assert.AreEqual(1, Wanted.Stars);
        // He gets out and in again: it is his now, nothing new happens.
        yield return Wait(1f); yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => player.Now == PlayerOnFoot.State.Walking, 8f, "out");
        yield return Wait(0.6f); yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => Game.Mode == PlayerMode.Driving, 9f, "in again");
        Assert.AreEqual(1, crimes.Count, "the same car is not stolen twice"); Crime.Happened -= note;
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator AParkedCarIsStolenTooButNotHisOwn()
    {
        yield return Town();
        int crimes = 0; System.Action<CrimeKind, Vector3, ICar> note = (k, p, c) => crimes++; Crime.Happened += note;
        foreach (bool own in new[] { true, false })
        {
            var car = BoxCar.Make(catalog[0]); car.Teleport(Place + new Vector3(own ? 8f : 20f, 0.05f, 0f), Quaternion.identity); CarPapers.Of(car).mine = own;
            yield return Wait(0.4f);
            Vector3 door = CarEntry.HandlePlace(car); player.BeginOnFoot(new Vector3(door.x, 0.05f, door.z), 0f); yield return Wait(0.6f);
            yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => Game.Mode == PlayerMode.Driving, 9f, "he sits in the car");
            Assert.AreEqual(own ? 0 : 1, crimes, own ? "his own car" : "a stranger's car");
        }
        Crime.Happened -= note;
    }
}
