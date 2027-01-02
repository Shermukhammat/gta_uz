using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// The number of a stolen car: who knows it, who reads it in the street, and what follows.
public class HotCarTests : StreetBench
{
    static readonly Vector3 Place = new Vector3(-30f, 0.05f, 55f), Lane = new Vector3(-68.25f, 0f, 0f);     // on the pavement; on the road, looking north
    PoliceForce force; readonly List<string> said = new List<string>();

    IEnumerator Town(int cars = 0, bool patrols = false)
    {
        HotPlates.Forget(); DayClock.Set(12f);
        yield return Make(cars, 0, Place, before: () => { force = world.AddComponent<PoliceForce>(); force.carSpec = catalog[0]; force.patrols = patrols; Health.Restore(); Wanted.Set(0); said.Clear(); Toast.Show = said.Add; });
        traffic.parked = 0;
        yield return Wait(0.5f);
    }

    [TearDown] public void Quiet() { Toast.Show = null; Wanted.Set(0); Health.Restore(); HotPlates.Forget(); }

    PedestrianManager.Body Somebody(Vector3 at, Vector3 looks)
    {
        Vector3 dir = looks - at; dir.y = 0f;
        var b = crowd.Appear(7 + crowd.Count * 13, at, dir.normalized); Assert.IsNotNull(b); crowd.Release(b); crowd.count = crowd.Count;
        return b;
    }

    /// A car of somebody else with open doors. The hero stands beside it, or sits in it already.
    ICar Stranger(Vector3 at, bool inside)
    {
        var c = BoxCar.Make(catalog[0]); c.Teleport(at + Vector3.up * 0.05f, Quaternion.identity);
        if (inside) { player.BeginInCar(c); return c; }
        player.BeginOnFoot(new Vector3(at.x - 1.5f, 0.05f, at.z + 0.2f), 90f); return c;
    }

    PoliceCar Beat { get { foreach (var c in traffic.Cars) if (c.go.TryGetComponent<PoliceCar>(out var p)) return p; return null; } }

    // ------------------------------------------------------------------------ who knows it
    [UnityTest, Timeout(60000)]
    public IEnumerator TheCallerTellsTheNumber()
    {
        yield return Town(); var car = Stranger(Place + Vector3.right * 2f, false); string n = CarPapers.Number(car);
        Assert.IsTrue(Plates.Valid(n), n); Assert.AreEqual(n, CarPapers.Number(car), "it keeps its number");
        Somebody(Place + new Vector3(12f, 0f, 0f), Place); Crime.Report(CrimeKind.StoleCar, Place, car);
        yield return Wait(2.5f); Assert.IsFalse(HotPlates.Hot(n), "nobody has told it yet");
        yield return Until(() => Wanted.Stars > 0, 9f, "he tells it"); Assert.IsTrue(HotPlates.Hot(n));
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoIsStoppedTellsNothing()
    {
        yield return Town(); var car = Stranger(Place + Vector3.right * 2f, false); string n = CarPapers.Number(car);
        var b = Somebody(Place + new Vector3(10f, 0f, 0f), Place); Crime.Report(CrimeKind.StoleCar, Place, car);
        yield return Until(() => Witness.Phones, 4f, "he phones");
        crowd.Hit(b, new Shot { from = b.t.position - b.t.forward, point = b.t.position + Vector3.up, dir = b.t.forward, damage = 200f, push = 30f, byPlayer = true, byHand = true });
        yield return Wait(10f); Assert.AreEqual(0, Wanted.Stars); Assert.IsFalse(HotPlates.Hot(n));
        // Somebody tells about something else later: that car is not in it.
        Somebody(Place + new Vector3(-9f, 0f, 0f), Place); Crime.Report(CrimeKind.HurtPerson, Place);
        yield return Until(() => Wanted.Stars > 0, 12f, "another call"); Assert.IsFalse(HotPlates.Hot(n));
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator NobodySawItButTheOwnerMissesHisCar()
    {
        yield return Town(); var car = Stranger(Place + Vector3.right * 2f, false); string n = CarPapers.Number(car); yield return Wait(0.5f);
        yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => player.Now == PlayerOnFoot.State.Driving, 9f, "he sits in it");
        yield return Wait(1f); Assert.AreEqual(0, Wanted.Stars); Assert.IsFalse(HotPlates.Hot(n), "nobody knows it"); Assert.IsTrue(HotPlates.Listed(n));
        DayClock.Skip(2.5f); Assert.IsFalse(HotPlates.Hot(n)); DayClock.Skip(4f); Assert.IsTrue(HotPlates.Hot(n), "some hours later");
        yield return Wait(0.5f); Assert.AreEqual(n, HotPlates.Here, "the screen shows it"); Assert.AreEqual(1, said.FindAll(s => s.Contains("qidiruvda")).Count, string.Join("|", said));
    }

    // ------------------------------------------------------------------------ patrols
    IEnumerator Patrol()
    {
        yield return Until(() => Beat, 20f, "a patrol");
        var t = traffic.Find(Beat.car); Assert.AreEqual(TrafficCar.Use.Lane, t.use); Assert.IsFalse(Beat.car.Simulated, "it costs as little as every other car"); Assert.AreEqual(0, force.Cars, "it chases nobody");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator APatrolDrivesPastHimLikeEverybody()
    {
        yield return Town(6, true); Stranger(Lane, true); force.PatrolNow(); yield return Patrol();
        float nearest = 999f, t = 0f; int inTheCity = 0;
        while (t < 90f && nearest > 30f && Beat) { t += Time.deltaTime; nearest = Mathf.Min(nearest, (Beat.transform.position - player.Car.transform.position).magnitude); int n = 0; foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane) n++; inTheCity = Mathf.Max(inTheCity, n); yield return null; }
        Assert.Less(nearest, 31f, "its way leads past him"); Assert.LessOrEqual(inTheCity, 7, "it is one of the cars of the street"); Assert.AreEqual(0, Wanted.Stars, "this number is clean"); Assert.AreEqual(0f, HotPlates.Look);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator ItReadsTheNumberAndComesAfterHim()
    {
        yield return Town(0, true); var car = Stranger(Lane, true); string n = CarPapers.Number(car); HotPlates.Told(n); force.PatrolNow(); yield return Patrol();
        var patrol = Beat; float most = 0f, far = 0f, t = 0f;
        while (t < 90f && Wanted.Stars == 0) { t += Time.deltaTime; if (HotPlates.Look > 0f && far == 0f) far = (patrol.transform.position - car.transform.position).magnitude; most = Mathf.Max(most, HotPlates.Look); yield return null; }
        Assert.AreEqual(1, Wanted.Stars, $"it read it, {most:0.00}"); Assert.That(far, Is.InRange(15f, 39f), "from so far it begins to read"); Assert.Greater(most, 0.5f, "the screen shows it coming");
        yield return Wait(0.5f); Assert.AreEqual(1, force.Cars, "the same car comes after him"); Assert.IsTrue(patrol.car.Simulated); Assert.IsNull(traffic.Find(patrol.car)); Assert.AreSame(patrol, patrol.car.Driver);
        Assert.IsTrue(said.Exists(s => s.Contains("tanidi")), string.Join("|", said));
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator BehindAHouseItReadsNothing()
    {
        yield return Town(0, true); var car = Stranger(Lane + Vector3.forward * 20f, true); HotPlates.Told(CarPapers.Number(car));
        for (int i = -1; i <= 1; i++)
        {
            var w = new GameObject("Wall") { layer = Layers.Building }; w.transform.SetParent(world.transform); w.AddComponent<BoxCollider>().size = i == 0 ? new Vector3(8f, 4f, 0.5f) : new Vector3(0.5f, 4f, 16f);
            w.transform.position = car.transform.position + new Vector3(i * 2.2f, 2f, i == 0 ? -7f : 0f);
        }
        var front = new GameObject("Wall") { layer = Layers.Building }; front.transform.SetParent(world.transform); front.AddComponent<BoxCollider>().size = new Vector3(8f, 4f, 0.5f); front.transform.position = car.transform.position + new Vector3(0f, 2f, 7f); Physics.SyncTransforms();
        force.PatrolNow(); yield return Patrol(); yield return Wait(40f); Assert.AreEqual(0, Wanted.Stars); Assert.AreEqual(0f, HotPlates.Look);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WithItsCrewInsideNobodyGetsIn()
    {
        yield return Town(3, true); Stranger(Place, false); force.PatrolNow(); yield return Patrol(); var c = Beat; float t = 0f;
        while (traffic.Find(c.car).agent.v > 0.1f && t < 15f) { traffic.HoldStill(c.car); t += Time.deltaTime; yield return null; }
        Vector3 beside = c.transform.TransformPoint(new Vector3(-1.3f, 0f, 0.3f));
        Assert.IsNull(CarDoorway.FindNearest(beside, 2.8f, out _), "two officers sit in it");
        foreach (var o in traffic.Cars) if (o.go != c.gameObject && o.agent.v < 1f) { Assert.AreSame(o.car, CarDoorway.FindNearest(o.go.transform.TransformPoint(new Vector3(-1.3f, 0f, 0.3f)), 2.8f, out _)); break; }
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator FarAwayItGoesHomeAndTheNextOneIsTheSameCar()
    {
        yield return Town(0, true); var car = Stranger(Lane + Vector3.back * 60f, true); force.PatrolNow(); yield return Patrol(); var first = Beat;
        car.Teleport(new Vector3(1000f, 0.05f, 1000f), Quaternion.identity);
        yield return Until(() => !Beat, 20f, "it leaves the street"); Assert.IsTrue(first, "the car still exists"); Assert.IsFalse(first.gameObject.activeSelf);
        car.Teleport(Lane + Vector3.back * 60f + Vector3.up * 0.05f, Quaternion.identity); yield return Wait(1f); force.PatrolNow(); yield return Patrol(); Assert.AreSame(first, Beat);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoeverIsNearJoinsTheChase()
    {
        yield return Town(0, true); Stranger(Lane, true); force.PatrolNow(); yield return Patrol(); var c = Beat; float t = 0f;
        while ((c.transform.position - player.Car.transform.position).magnitude > 120f && t < 40f) { t += Time.deltaTime; yield return null; }
        Crime.Report(CrimeKind.HitPoliceCar, c.transform.position, c.car); Assert.AreEqual(1, Wanted.Stars);
        yield return Until(() => force.Cars == 1 && c.car.Simulated, 1f, "it turns on its siren");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator TheChaseMakesItsNumberKnown()
    {
        yield return Town(0, true); var car = Stranger(Lane, true); string n = CarPapers.Number(car); force.PatrolNow(); yield return Patrol(); var c = Beat; float t = 0f;
        while ((c.transform.position - car.transform.position).magnitude > 60f && t < 40f) { t += Time.deltaTime; yield return null; }
        Assert.IsFalse(HotPlates.Hot(n)); Crime.Report(CrimeKind.HitPoliceCar, c.transform.position, c.car);
        yield return Until(() => HotPlates.Hot(n), 6f, "they see what he drives");
        Wanted.Set(0); yield return Wait(1f); Assert.IsTrue(HotPlates.Hot(n), "they do not forget it"); Assert.AreEqual(n, HotPlates.Here);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HisOwnCarIsNeverOnTheList()
    {
        yield return Town(0, true); var car = Stranger(Lane, true); CarPapers.Of(car).mine = true; string n = CarPapers.Number(car); force.PatrolNow(); yield return Patrol(); var c = Beat; float t = 0f;
        while ((c.transform.position - car.transform.position).magnitude > 50f && t < 40f) { t += Time.deltaTime; yield return null; }
        Crime.Report(CrimeKind.HitPoliceCar, c.transform.position, c.car); yield return Wait(4f); Assert.Greater(Wanted.Stars, 0); Assert.IsFalse(HotPlates.Listed(n));
    }
}
