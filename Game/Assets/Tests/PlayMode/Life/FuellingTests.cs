using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// Filling that one can watch, from the first press to driving on: the hero gets out and does it, the man of the station does it for gas, and the plug stays in
/// the car when he walks away. With the real cars and people of the game, runs without Unity too (Tools/sim; there the hero only waits at the door of his car).
public class FuellingTests
{
    GameObject world;
    Chargers chargers; PlayerOnFoot hero; Fuelling play; ChaseCamera chase; PedestrianManager people;
    Stations.Station[] real;
    readonly List<string> said = new List<string>();
    string som;
    static readonly Vector3 Gas = new Vector3(0f, 0f, 200f), Post = new Vector3(60f, 0f, -200f);

    static T Load<T>(string path) where T : Object
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
        return null;
#endif
    }

    static Person Body(string who) => Object.Instantiate(Load<GameObject>($"Assets/People/Prefabs/{who}.prefab")).GetComponent<Person>();

    [SetUp]
    public void Make()
    {
        som = PlayerPrefs.GetString("som", null); Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(5000000, "sinov");
        said.Clear(); Toast.Show = said.Add; Health.Restore(); Wanted.Set(0);
        Time.captureDeltaTime = 1f / 30f;
        real = Stations.All;
        Stations.All = new[]
        {
            new Stations.Station { name = "Sinov", at = Gas, yaw = 90f, gas = Fuel.Propane },
            new Stations.Station { name = "Sinov", at = Post, yaw = 180f, charges = true },
        };
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(1800f, 1f, 1800f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = new Vector3(0f, 3f, 100f);
        chase = cam.gameObject.AddComponent<ChaseCamera>();
        var roads = TestTown.Build(); var places = new List<RoadNetwork.ParkingSpot>(roads.parking);
        for (int i = -1; i <= 1; i++) places.Add(new RoadNetwork.ParkingSpot { pos = Post + new Vector3(i * 2.6f, 0f, 0f), yaw = 180f });
        roads.parking = places.ToArray();
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = roads; root.SetActive(true);
        world.AddComponent<SignalController>();
        var traffic = world.AddComponent<TrafficManager>(); traffic.count = 0; traffic.parked = 0; traffic.catalog = new List<CarSpec> { Load<CarSpec>("Assets/Data/Cars/damas.asset") };
        people = world.AddComponent<PedestrianManager>(); people.prefabs = new[] { Load<GameObject>("Assets/People/Prefabs/m_worker.prefab").GetComponent<Person>() };
        var g = new GameObject("Player"); g.transform.SetParent(world.transform);
        var cc = g.AddComponent<CharacterController>(); cc.height = 1.76f; cc.radius = 0.27f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.32f; cc.minMoveDistance = 0f;
        hero = g.AddComponent<PlayerOnFoot>(); hero.MakeDriver = () => new PlayerDriver(); hero.person = Body("bolta"); hero.person.transform.SetParent(g.transform, false);
        var s = new GameObject("Shops"); s.SetActive(false); s.transform.SetParent(world.transform); chargers = s.AddComponent<Chargers>();
        play = s.AddComponent<Fuelling>(); play.hero = hero; play.chase = chase; play.chargers = chargers; play.toolMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit")) { enableInstancing = true }; if (!Hose.Rubber) Hose.Rubber = play.toolMaterial;
        s.AddComponent<PumpTools>().toolMaterial = play.toolMaterial; s.SetActive(true);
    }

    [TearDown]
    public void Clean()
    {
        Stations.All = real; Toast.Show = null; Wanted.Set(0);
        if (world) Object.DestroyImmediate(world);
        foreach (var p in Object.FindObjectsByType<PlayerOnFoot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        foreach (var p in Object.FindObjectsByType<Person>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        CarRegistry.Kept.Clear();
        Wallet.Pay(Wallet.Money, "sinov"); if (long.TryParse(som, out long m)) Wallet.Add(m, "sinov");
        Game.ShowMenu(null); Time.captureDeltaTime = 0f;
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

    /// Waits until it is so, and says how long that took. each = what must be true in every picture until then.
    IEnumerator Until(System.Func<bool> so, float most, string what, System.Action each = null)
    {
        took = 0f;
        while (!so()) { Assert.Less(took, most, what); each?.Invoke(); yield return null; took += Time.deltaTime; }
        yield return null;                                                      // what was thrown away in this picture is gone in the next
    }
    float took;

    CarController Car(string id, Vector3 at, float yaw)
    {
        var spec = Load<CarSpec>($"Assets/Data/Cars/{id}.asset"); var c = Object.Instantiate(Load<GameObject>($"Assets/Prefabs/Cars/{id}.prefab")).GetComponent<CarController>();
        c.spec = spec; c.Init(); c.Teleport(at, Quaternion.Euler(0f, yaw, 0f)); return c;
    }

    /// He sits in this car at the pumps (or before a post), the engine off as the page has it.
    IEnumerator Arrive(string id, Stations.Station s, int bay, float yaw = 0f, int kit = 0)
    {
        var b = Stations.Bays(s, Game.Roads)[bay]; car = Car(id, b.pos, b.yaw + yaw); yield return Wait(0.3f);
        var f = CarFuel.Of(car); f.sheet.kit = kit; f.sheet.petrol = car.spec.tank * 0.7f; f.sheet.power = car.spec.battery * 0.7f; if (kit != 0) f.sheet.gas = Fuels.Full(car.spec, f.sheet, (Fuel)kit) * 0.7f;
        hero.BeginInCar(car); yield return Wait(0.5f); car.Ignition = false;
        Assert.AreEqual(PlayerOnFoot.State.Driving, hero.Now);
    }
    CarController car;

    bool Inside => hero.transform.IsChildOf(car.transform);
    static int Things(string name) { int n = 0; foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (f.name == name) n++; return n; }

    [UnityTest, Timeout(300000)]
    public IEnumerator HeFillsPetrolWithHisOwnHands()
    {
        foreach (var id in new[] { "nexia2", "damas" })
        {
            yield return Arrive(id, Stations.All[0], 0); Vector3 stood = car.transform.position;
            yield return Until(() => PumpTools.Shown > 0, 60f, "nozzles hang at the pumps");                     // it looks where he is twice a second of real time, and a test runs faster
            Fuelling.Paged = true; int hung = PumpTools.Shown; Assert.GreaterOrEqual(hung, 24, "nozzles hang at the pumps");
            Assert.IsTrue(Fuelling.Bring(Stations.All[0], car, Fuel.Petrol), id); Assert.IsTrue(Fuelling.Playing); Assert.IsTrue(Fuelling.Comes(Fuel.Petrol)); Assert.IsFalse(Fuelling.In(Fuel.Petrol));
            yield return Until(() => Fuelling.In(Fuel.Petrol), 14f, "the nozzle is in the car", () => { Assert.AreEqual(PlayerMode.Driving, Game.Mode, "a taxi ride must not end here"); Assert.AreSame(car, Game.PlayerCar); });
            Assert.IsFalse(Inside, "he is outside"); Assert.AreEqual(1, Things("Tool")); Assert.AreEqual(1, Things("Hose")); Assert.Less(Vector3.Distance(hero.transform.position, car.transform.TransformPoint(car.Rig.fill)), 1.25f, "he stands at it");
            Assert.IsFalse(car.Ignition); Assert.AreEqual(hung - 1, PumpTools.Shown, "its place at the pump is empty");
            float came = took; yield return Wait(0.3f); yield return Calm(hero.person, 1.2f, id); Assert.IsTrue(Fuelling.In(Fuel.Petrol), "it stays there while it runs");
            Assert.IsTrue(Fuelling.Bring(Stations.All[0], car, Fuel.Petrol), "the same again"); yield return Wait(0.2f);
            Fuelling.Back(); Assert.IsFalse(Fuelling.In(Fuel.Petrol)); Assert.IsTrue(Fuelling.Playing, "one sees how he hangs it back");
            yield return Until(() => !Fuelling.Playing, 17f, "he sits again");
            Debug.Log($"[FILL] {id}: the nozzle is in after {came:F1} s, he sits {took:F1} s after the last drop");
            Assert.AreEqual(PlayerOnFoot.State.Driving, hero.Now); Assert.IsTrue(Inside); Assert.IsTrue(car.Driver is PlayerDriver); Assert.IsTrue(car.Ignition); Assert.AreEqual(0, Things("Tool") + Things("Hose") + Things("Flap"));
            Assert.AreEqual(hung, PumpTools.Shown, "it hangs there again"); Assert.Less(Vector3.Distance(stood, car.transform.position), 0.1f, "nobody moved the car");
            hero.Hide(); Object.Destroy(car.gameObject); yield return null;
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator InAHurryItIsThereAtOnce()
    {
        yield return Arrive("cobalt", Stations.All[0], 1); Fuelling.Paged = true;
        Assert.IsTrue(Fuelling.Bring(Stations.All[0], car, Fuel.Petrol)); yield return Wait(0.5f);
        Fuelling.Hurry(); yield return Until(() => Fuelling.In(Fuel.Petrol), 1f, "in the dark");
        yield return Wait(1f); Fuelling.Back(); yield return Wait(0.5f);
        Fuelling.Hurry(); yield return Until(() => !Fuelling.Playing, 1f, "and back"); Assert.AreEqual(PlayerOnFoot.State.Driving, hero.Now); Assert.IsTrue(car.Ignition);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator TheManOfTheStationFillsGas()
    {
        yield return Arrive("nexia3", Stations.All[0], 1, 0f, (int)Fuel.Propane);
        yield return Until(() => Man(), 4f, "he comes to work"); var man = Man(); Vector3 post = man.transform.position; yield return Wait(1f);
        Assert.Less(Vector3.Distance(post, man.transform.position), 0.05f, "he waits");
        for (float t = 0f; t < 6f; t += Time.deltaTime) { Fuelling.Expect(Stations.All[0], car); yield return null; }
        Assert.IsFalse(Fuelling.Playing, "nobody asked him yet"); Assert.Greater(Vector3.Distance(post, man.transform.position), 0.8f, "but he went to the hose");
        Fuelling.Paged = true; Assert.IsTrue(Fuelling.Bring(Stations.All[0], car, Fuel.Propane)); Assert.IsTrue(Fuelling.Playing); Assert.IsFalse(Fuelling.Comes(Fuel.Petrol));
        bool open = false; yield return Until(() => Fuelling.In(Fuel.Propane), 9f, "the gas is on", () => open |= CarDoors.Opened(car, CarPart.Hood));
        Debug.Log($"[FILL] gas after {took:F1} s");
        Assert.IsTrue(open, "the kapot is open"); Assert.IsTrue(Inside, "the customer stays in his car"); yield return Wait(0.3f); yield return Calm(man, 1.7f, "the man");
        Fuelling.Back(); Assert.IsTrue(car.Driver is PlayerDriver d && d.hold, "not with the man before his car");
        yield return Until(() => !Fuelling.Playing, 4f, "the kapot is shut"); Assert.IsFalse(CarDoors.Opened(car, CarPart.Hood)); Assert.IsTrue(car.Driver is PlayerDriver e && !e.hold); Assert.IsTrue(car.Ignition, "he can go");
        yield return Until(() => Things("Tool") == 0 && Vector3.Distance(post, man.transform.position) < 0.1f, 14f, "the man goes home");
    }

    /// While it runs in he stands still: no steps on the spot, and he does not slide.
    static IEnumerator Calm(Person p, float seconds, string who)
    {
        Vector3 at = p.transform.position; float yaw = p.transform.eulerAngles.y;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            Assert.AreEqual(PersonAction.Idle, p.Action, who + " stands while it fills"); Assert.Less(Vector3.Distance(at, p.transform.position), 0.01f, who + " stays there"); Assert.Less(Mathf.Abs(Mathf.DeltaAngle(yaw, p.transform.eulerAngles.y)), 0.5f, who + " does not turn");
            yield return null;
        }
    }

    /// The one at the pumps: on the streets of the town walk others like him.
    Person Man() { foreach (var p in Object.FindObjectsByType<Person>(FindObjectsSortMode.None)) if (p != hero.person && p.gameObject.activeInHierarchy && p.name.Contains("m_worker") && (p.transform.position - Gas).sqrMagnitude < 144f) return p; return null; }

    [UnityTest, Timeout(300000)]
    public IEnumerator HePlugsItInWalksAwayAndPullsItOutAgain()
    {
        yield return Arrive("tesla", Stations.All[1], 1, 180f);
        Assert.IsTrue(Chargers.Can(car)); Assert.IsTrue(Fuelling.Plug(car)); Assert.IsFalse(Chargers.Fills(car), "not before it is in");
        yield return Until(() => Chargers.Fills(car), 13f, "the plug is in"); Debug.Log($"[FILL] plug in after {took:F1} s");
        yield return Until(() => !Fuelling.Playing, 1.5f, "and he is free");
        Assert.AreEqual(PlayerOnFoot.State.Walking, hero.Now); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode); Assert.IsTrue(car.Driver == null); Assert.AreEqual(1, Things("Tool"), "the cable stays"); Assert.AreEqual(1, said.Count); Assert.AreEqual(2, PumpTools.Shown, "two posts are free");
        yield return Wait(1f); Assert.AreEqual(1, Things("Tool")); Assert.IsTrue(Fuelling.Socket(car, out var at)); Assert.Less(Vector3.Distance(at, hero.transform.position), 0.3f, "here he can pull it out");
        float had = CarFuel.Of(car).sheet.power; yield return Wait(3f); Assert.Less(CarFuel.Of(car).sheet.power, had, "it charges");
        Assert.IsTrue(Fuelling.Unplug(car)); yield return Until(() => !Chargers.Holds(car), 3f, "pulled"); Assert.AreEqual(1, Things("Tool"), "now in his hand");
        yield return Until(() => !Fuelling.Playing, 9f, "hung up"); Assert.AreEqual(PlayerOnFoot.State.Walking, hero.Now); Assert.AreEqual(0, Things("Tool") + Things("Hose") + Things("Flap"));
        // Out of the seat: he gets out for it, and in again.
        hero.BeginInCar(car); yield return Wait(0.5f); Assert.IsTrue(chargers.Begin(car)); yield return Wait(0.7f); Assert.AreEqual(1, Things("Tool"), "a car that charges has a cable, whoever put it in");
        Assert.IsTrue(Fuelling.Unplug(car)); yield return Until(() => !Fuelling.Playing, 20f, "he sits again"); Assert.AreEqual(PlayerOnFoot.State.Driving, hero.Now); Assert.IsFalse(Chargers.Holds(car)); Assert.AreEqual(0, Things("Tool"));
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ThePoliceEndsIt()
    {
        yield return Arrive("gentra", Stations.All[0], 0);
        Assert.IsTrue(Fuelling.Bring(Stations.All[0], car, Fuel.Petrol)); yield return Until(() => !Inside, 5f, "he is out"); yield return Wait(1.5f);
        Wanted.Set(2); yield return Wait(0.2f);
        Assert.IsFalse(Fuelling.Playing); Assert.AreEqual(PlayerOnFoot.State.Walking, hero.Now, "he can run"); Assert.AreEqual(0, Things("Tool") + Things("Hose")); Assert.IsTrue(car.Driver == null); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode);
        Assert.IsFalse(Fuelling.Bring(Stations.All[0], car, Fuel.Petrol), "nobody fills a wanted man"); Assert.IsFalse(Fuelling.Plug(car));
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator WhereHeCannotWalkItIsNotPlayed()
    {
        yield return Arrive("nexia2", Stations.All[0], 0);
        car.Teleport(car.transform.position, car.transform.rotation * Quaternion.Euler(0f, 90f, 0f)); yield return Wait(0.3f);
        Assert.IsFalse(Fuelling.Bring(Stations.All[0], car, Fuel.Petrol), "it stands across"); Assert.AreEqual(PlayerOnFoot.State.Driving, hero.Now);
        Assert.IsFalse(Fuelling.Bring(Stations.All[0], car, Fuel.Propane), "the man neither");
    }
}
