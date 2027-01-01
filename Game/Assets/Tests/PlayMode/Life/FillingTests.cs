using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// Charging that goes on by itself, and the tow truck. With the real cars of the game, runs without Unity too (Tools/sim).
public class FillingTests
{
    GameObject world;
    HomeGarage garage;
    Chargers chargers;
    Transform hero;
    CarCatalog shop;
    Stations.Station[] real;
    readonly List<string> said = new List<string>();
    string cars, som;
    static readonly string[] Kinds = { "nexia2", "cobalt", "tesla", "chazor" };
    static readonly Vector3 Home = new Vector3(-20f, 0f, 0f), Gas = new Vector3(0f, 0f, 200f), Post = new Vector3(60f, 0f, -200f), Street = new Vector3(0f, 0.05f, 60f);

    static CarSpec Spec(string id)
    {
#if UNITY_EDITOR
        var s = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<CarSpec>($"Assets/Data/Cars/{id}.asset"));
        if (!s.prefab) s.prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");
        s.id = id;
        return s;
#else
        return null;
#endif
    }

    [SetUp]
    public void Make()
    {
        cars = PlayerPrefs.GetString("cars", null); som = PlayerPrefs.GetString("som", null);
        PlayerPrefs.DeleteKey("cars");
        MyCars.Forget(); Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(5000000000, "sinov");
        said.Clear(); Toast.Show = said.Add;
        Health.Restore(); Wanted.Set(0);
        Time.captureDeltaTime = 1f / 25f;

        real = Stations.All;
        Stations.All = new[]
        {
            new Stations.Station { name = "Sinov", at = Gas, yaw = 90f, gas = Fuel.Propane },
            new Stations.Station { name = "Sinov", at = Post, yaw = 180f, charges = true },
            new Stations.Station { name = "Uzoq", at = Gas + new Vector3(0f, 0f, 400f), gas = Fuel.Methane },
        };
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(1800f, 1f, 1800f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = new Vector3(0f, 40f, 0f); cam.transform.rotation = Quaternion.Euler(-60f, 0f, 0f);
        var roads = TestTown.Build();
        var places = new List<RoadNetwork.ParkingSpot>(roads.parking);
        for (int i = -1; i <= 1; i++) places.Add(new RoadNetwork.ParkingSpot { pos = Post + new Vector3(i * 2.6f, 0f, 0f), yaw = 180f });
        roads.parking = places.ToArray();
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = roads; root.SetActive(true);
        world.AddComponent<SignalController>();
        var traffic = world.AddComponent<TrafficManager>(); traffic.count = 0; traffic.parked = 0; traffic.catalog = new List<CarSpec> { Spec("damas") };
        hero = new GameObject("Hero").transform; hero.SetParent(world.transform); hero.position = Home + new Vector3(4f, 0f, 20f);
        if (!shop)
        {
            shop = ScriptableObject.CreateInstance<CarCatalog>();
            shop.cars = System.Array.ConvertAll(Kinds, Spec);
            for (int i = 0; i < Kinds.Length; i++) { shop.cars[i].price = 50000000; shop.cars[i].displayName = Kinds[i]; }
        }
        var g = new GameObject("Home"); g.SetActive(false); g.transform.SetParent(world.transform);
        garage = g.AddComponent<HomeGarage>(); garage.catalog = shop;
        for (int i = 0; i < 3; i++) { var s = new GameObject("Spot" + (i + 1)).transform; s.SetParent(g.transform); s.position = Home + new Vector3(3.75f * i, 0f, 0f); garage.spots[i] = s; }
        g.SetActive(true);
        chargers = g.AddComponent<Chargers>();
        Game.Walk(hero);
    }

    [TearDown]
    public void Clean()
    {
        Stations.All = real;
        Toast.Show = null;
        if (world) Object.DestroyImmediate(world);
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        CarRegistry.Kept.Clear();
        MyCars.Forget();
        if (string.IsNullOrEmpty(cars)) PlayerPrefs.DeleteKey("cars"); else PlayerPrefs.SetString("cars", cars);
        Wallet.Pay(Wallet.Money, "sinov"); if (long.TryParse(som, out long m)) Wallet.Add(m, "sinov");
        Game.ShowMenu(null);
        Time.captureDeltaTime = 0f;
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }
    static float Off(ICar c, Vector3 p) => Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(p.x, p.z));
    void Sit(ICar c, Vector3 at, float yaw = 0f) { c.Teleport(at, Quaternion.Euler(0f, yaw, 0f)); c.Driver = new PlayerDriver(); Game.Drive(c); }
    void GetOut(Vector3 to) { var c = Game.PlayerCar; hero.position = to; Game.Walk(hero); c.Driver = null; }

    OwnCar Buy(string id)
    {
        Assert.AreEqual(MyCars.Deal.Done, MyCars.Buy(shop.Find(id), Color.red, Plates.New(), out var o));
        garage.Refresh(Home);
        return o;
    }
    ICar Living(OwnCar o) { var c = garage.Of(o); Assert.IsTrue(c.Alive(), o.car + " is not there"); return c; }
    static void Empty(OwnCar o) { var s = MyCars.Spec(o); o.fuel.petrol = s.tank; o.fuel.power = s.battery; }

    [UnityTest]
    public IEnumerator ChargingGoesOnWhileHeWalksAwayAndTheCarWaitsForHim()
    {
        var o = Buy("tesla"); yield return Wait(0.3f);
        var c = Living(o); Empty(o); Sit(c, Post, 180f); yield return Wait(0.3f);
        long had = Wallet.Money, all = Chargers.Price(c, out int minutes);
        Assert.That(minutes, Is.InRange(2, 4)); Assert.That(all, Is.InRange(100000, 250000), "50 to 80 kWh at 2 500");
        Assert.IsTrue(chargers.Begin(c)); Assert.IsTrue(Chargers.Fills(c));
        yield return Wait(1f);
        GetOut(Post + new Vector3(0f, 0f, -500f)); yield return Wait(1f);
        Assert.AreSame(c, garage.Of(o), "it does not go home without its power"); Assert.Less(Off(c, Post), 0.5f);
        chargers.Step(60f); yield return Wait(0.3f);
        Assert.That(Chargers.Percent(c), Is.InRange(20, 60)); Assert.Greater(had - Wallet.Money, 20000, "paid while it goes");
        for (int i = 0; i < 4; i++) chargers.Step(60f);
        yield return Wait(0.3f);
        Assert.AreEqual(100, Chargers.Percent(c)); Assert.IsFalse(Chargers.Fills(c));
        Assert.AreEqual(all, had - Wallet.Money, 200, "as it was said before");
        StringAssert.Contains("zaryadlandi", said[said.Count - 1]);
        yield return Wait(1f);
        Assert.IsTrue(garage.Of(o).Alive(), "it waits at the post"); Assert.Less(Off(garage.Of(o), Post), 0.5f);
        chargers.Step(700f); yield return Wait(1f);
        Assert.IsFalse(garage.Of(o).Alive(), "after ten minutes it comes home like every car he leaves behind");
    }

    [UnityTest]
    public IEnumerator ChargingEndsWithTheMoneyWithStopAndWhenHeDrivesOff()
    {
        var o = Buy("tesla"); yield return Wait(0.3f);
        var c = Living(o); Empty(o); Sit(c, Post, 180f); yield return Wait(0.3f);
        Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(1000, "sinov");
        Assert.IsFalse(chargers.Begin(c), "1 000 so‘m is not one kWh");
        Wallet.Add(49000, "sinov");
        Assert.IsTrue(chargers.Begin(c)); Assert.AreEqual(50000, Chargers.Price(c, out _) , 200);
        for (int i = 0; i < 4; i++) chargers.Step(60f);
        Assert.IsFalse(Chargers.Fills(c)); Assert.Less(Wallet.Money, 200); StringAssert.Contains("Pul tugadi", said[said.Count - 1]);
        float got = c.Spec.battery - o.fuel.power; Assert.AreEqual(20f, got, 0.2f, "50 000 so‘m are 20 kWh");
        Wallet.Add(1000000, "sinov");
        Assert.IsTrue(chargers.Begin(c)); chargers.Step(10f); long before = Wallet.Money; chargers.Stop(c);
        Assert.IsFalse(Chargers.Fills(c)); Assert.Less(Wallet.Money, before + 1); StringAssert.Contains("to‘xtadi", said[said.Count - 1]);
        float now = o.fuel.power; chargers.Step(30f); Assert.AreEqual(now, o.fuel.power);
        Assert.IsTrue(chargers.Begin(c)); c.Teleport(Post + new Vector3(0f, 0f, 3f), Quaternion.identity); chargers.Step(0.1f);
        Assert.IsFalse(Chargers.Fills(c), "the plug came off");
        o.fuel.power = 0f; Assert.IsFalse(chargers.Begin(c), "full");
    }

    [UnityTest]
    public IEnumerator TheTowTruckBringsEveryCarWhereItCanBeFilled()
    {
        foreach (var id in new[] { "cobalt", "tesla" })
        {
            var o = Buy(id); yield return Wait(0.3f);
            var c = Living(o); Sit(c, Street); yield return Wait(0.3f);
            Assert.IsFalse(Evacuator.Needed(c), "it is full");
            Empty(o); yield return Wait(0.3f);
            Assert.AreEqual(Fuel.None, CarFuel.Of(c).Now); Assert.IsTrue(Evacuator.Needed(c));
            Wanted.Set(2); Assert.IsFalse(Evacuator.Needed(c), "not with the police behind him"); Wanted.Set(0);
            long had = Wallet.Money; string word = Evacuator.Bring(c); yield return Wait(0.3f);
            Assert.AreEqual(had - Evacuator.Price, Wallet.Money);
            var bay = id == "tesla" ? Post : Gas; Assert.Less(Off(c, bay), 12f, id); StringAssert.Contains(id == "tesla" ? "zaryad" : "AYOQSH", word);
            var at = Stations.Free(id == "tesla" ? Stations.All[1] : Stations.All[0], Game.Roads, c, c.transform.position);
            Assert.Less(Off(c, at.pos), 0.4f, "in a place"); Assert.Less(Mathf.Abs(Mathf.DeltaAngle(at.yaw, c.transform.eulerAngles.y)), 4f);
            Assert.AreEqual(Fuel.None, CarFuel.Of(c).Now, "he fills it himself");
            GetOut(Home + new Vector3(3f, 0f, 12f));
        }
    }

    [UnityTest]
    public IEnumerator WithoutMoneyTheDriverGivesHimALittle()
    {
        var o = Buy("cobalt"); yield return Wait(0.3f);
        var c = Living(o); Sit(c, Street); yield return Wait(0.3f); Empty(o); yield return Wait(0.3f);
        Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(70000, "sinov");
        Assert.AreEqual(70000, Evacuator.Cost); StringAssert.Contains("5 l", Evacuator.Bring(c));
        Assert.AreEqual(0, Wallet.Money); Assert.AreEqual(5f, Fuels.Left(c.Spec, o.fuel, Fuel.Petrol), 0.01f);
        yield return Wait(0.2f); Assert.AreEqual(Fuel.Petrol, CarFuel.Of(c).Now); Assert.IsFalse(Evacuator.Needed(c));
    }

    [UnityTest]
    public IEnumerator TheTowTruckFindsAFreePump()
    {
        var o = Buy("cobalt"); yield return Wait(0.3f);
        var c = Living(o); Sit(c, Street); yield return Wait(0.3f);
        var first = Stations.Free(Stations.All[0], Game.Roads, c, Street);
        var other = Object.Instantiate(shop.Find("nexia2").prefab).GetComponent<ICar>(); other.Teleport(first.pos, Quaternion.Euler(0f, first.yaw, 0f)); yield return Wait(0.2f);
        var second = Stations.Free(Stations.All[0], Game.Roads, c, Street);
        Assert.Greater(Vector3.Distance(first.pos, second.pos), 3f, "that one is taken");
        Empty(o); yield return Wait(0.2f); Evacuator.Bring(c); yield return Wait(0.2f);
        Assert.Less(Off(c, second.pos), 0.4f); Assert.IsTrue(other.Alive()); Assert.Less(Off(other, first.pos), 0.4f, "nobody is thrown out");
    }

    [UnityTest]
    public IEnumerator TheRepairShopFitsGas()
    {
        var o = Buy("cobalt"); var ev = Buy("tesla"); yield return Wait(0.3f);
        var c = Living(o); Sit(c, Street); yield return Wait(0.3f);
        long had = Wallet.Money; float petrolOnly = CarFuel.Of(c).Rest;
        Assert.IsTrue(RepairShop.Fit(c, Fuel.Propane)); Assert.AreEqual(Fuels.KitPrice(Fuel.Propane), had - Wallet.Money);
        Assert.AreEqual(Fuel.Propane, CarFuel.Of(c).Now, "it drives on gas at once"); Assert.AreEqual(0.5f, CarFuel.Of(c).Level, 0.02f); Assert.Greater(CarFuel.Of(c).Rest, petrolOnly + 3f, "the petrol stays");
        Assert.IsFalse(RepairShop.Fit(c, Fuel.Propane), "it has it already"); Assert.IsFalse(RepairShop.Fit(c, Fuel.Petrol));
        Assert.IsTrue(RepairShop.Fit(c, Fuel.Methane)); Assert.AreEqual((int)Fuel.Methane, o.fuel.kit, "in his papers too");
        Assert.Less(Fuels.MinuteCost(c.Spec, o.fuel, Fuel.Methane), Fuels.MinuteCost(c.Spec, o.fuel, Fuel.Petrol) * 0.6f, "gas is cheap");
        Wallet.Pay(Wallet.Money, "sinov"); Assert.IsFalse(RepairShop.Fit(c, Fuel.Propane)); Assert.AreEqual((int)Fuel.Methane, o.fuel.kit); Wallet.Add(1000000000, "sinov");
        Assert.IsFalse(RepairShop.Fit(Living(ev), Fuel.Propane), "not into an electric car"); Assert.AreEqual(1000000000, Wallet.Money);
    }

    [UnityTest]
    public IEnumerator TheNearestPlaceIsOneThatHelps()
    {
        yield return null;
        var s = shop.Find("chazor");
        var t = new FuelSheet { power = s.battery };
        Assert.AreSame(Stations.All[1], Stations.Nearest(Post, s, t));
        Assert.AreSame(Stations.All[1], Stations.Nearest(Gas, s, t), "the tank of the hybrid is full, only its battery is empty");
        t = new FuelSheet { petrol = s.tank };
        Assert.AreSame(Stations.All[0], Stations.Nearest(Post, s, t));
        var old = shop.Find("cobalt"); t = new FuelSheet { kit = (int)Fuel.Methane, gas = 17f };
        Assert.AreSame(Stations.All[2], Stations.Nearest(Gas, old, t), "only that one has methane");
        Assert.AreSame(Stations.All[0], Stations.Nearest(Gas, old, new FuelSheet()), "a full car: the nearest one it could use");
    }
}
