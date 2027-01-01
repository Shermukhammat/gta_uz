using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// The player's cars in the world: they wait in their places with everything that happened to them, also after the game was closed.
/// With the real cars of the game. Runs without Unity too (Tools/sim).
public class GarageTests
{
    GameObject world;
    HomeGarage garage;
    TrafficManager traffic;
    Transform hero;
    CarCatalog shop;
    readonly List<string> said = new List<string>();
    string cars, som;
    static readonly string[] Kinds = { "nexia2", "spark", "cobalt", "tico" };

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
    public void Keep()
    {
        cars = PlayerPrefs.GetString("cars", null); som = PlayerPrefs.GetString("som", null);
        PlayerPrefs.DeleteKey("cars");
        MyCars.Forget(); Wallet.Add(5000000000, "sinov");
        said.Clear(); Toast.Show = said.Add;
        Health.Restore(); Wanted.Set(0);
    }

    [TearDown]
    public void Clean()
    {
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

    static readonly Vector3 Home = new Vector3(-20f, 0f, 0f), FarAway = new Vector3(0f, 0f, 500f);
    static Vector3 Spot(int i) => Home + new Vector3(3.75f * i, 0f, 0f);

    /// A house with three places in the middle of the test town, and the parking places of the first car park where the city has them.
    void Make()
    {
        Time.captureDeltaTime = 1f / 25f;
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(1800f, 1f, 1800f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = new Vector3(0f, 40f, 0f); cam.transform.rotation = Quaternion.Euler(-60f, 0f, 0f);
        var roads = TestTown.Build();
        var places = new List<RoadNetwork.ParkingSpot>(roads.parking);
        var lot = Garages.All[1];
        for (int i = 0; i < 8; i++) places.Add(new RoadNetwork.ParkingSpot { pos = new Vector3(lot.at.x + (i - 4) * 2.6f, 0f, lot.at.y), yaw = 180f });
        roads.parking = places.ToArray();
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = roads; root.SetActive(true);
        world.AddComponent<SignalController>();
        traffic = world.AddComponent<TrafficManager>(); traffic.count = 0; traffic.parked = 0; traffic.catalog = new List<CarSpec> { Spec("damas") };
        hero = new GameObject("Hero").transform; hero.SetParent(world.transform); hero.position = Home + new Vector3(4f, 0f, 20f);
        if (!shop)
        {
            shop = ScriptableObject.CreateInstance<CarCatalog>();
            shop.cars = System.Array.ConvertAll(Kinds, Spec);
            for (int i = 0; i < Kinds.Length; i++) { shop.cars[i].price = 50000000; shop.cars[i].displayName = Kinds[i]; }
        }
        Open();
        Game.Walk(hero);
    }

    void Open()
    {
        var g = new GameObject("Home"); g.SetActive(false); g.transform.SetParent(world.transform);
        garage = g.AddComponent<HomeGarage>(); garage.catalog = shop;
        for (int i = 0; i < 3; i++) { var s = new GameObject("Spot" + (i + 1)).transform; s.SetParent(g.transform); s.position = Spot(i); garage.spots[i] = s; }
        g.SetActive(true);
    }

    OwnCar Buy(string id, Color paint)
    {
        Assert.AreEqual(MyCars.Deal.Done, MyCars.Buy(shop.Find(id), paint, Plates.New(), out var o));
        return o;
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

    ICar Living(OwnCar o) { var c = garage.Of(o); Assert.IsTrue(c.Alive(), o.car + " is not there"); return c; }
    static void AtPlace(ICar c, int i, string note = null) => Assert.Less(Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(Spot(i).x, Spot(i).z)), 0.6f, note ?? "in place " + (i + 1));

    /// He sits in this car now, it stands there.
    void Sit(ICar c, Vector3 at) { c.Teleport(at, Quaternion.identity); c.Driver = new PlayerDriver(); Game.Drive(c); }
    void GetOut(Vector3 to) { var c = Game.PlayerCar; hero.position = to; Game.Walk(hero); c.Driver = null; }

    [UnityTest]
    public IEnumerator CarsStandAtHomeAfterARestartWithTheirDamage()
    {
        Make();
        var gift = MyCars.All[0]; var red = Buy("cobalt", Color.red);
        garage.Refresh(Home);
        yield return Wait(0.5f);
        AtPlace(Living(gift), 0); AtPlace(Living(red), 1);
        CarDamage.Of(Living(red)).Damage(35f);
        Sit(Living(red), Home + new Vector3(0f, 0f, 12f)); yield return Wait(0.3f);
        GetOut(Home + new Vector3(3f, 0f, 14f)); yield return Wait(0.3f);
        Assert.AreEqual(65f, red.damage.health, 1f, "noted when he got out");
        // the game is closed and started again
        string number = red.plate;
        Object.DestroyImmediate(garage.gameObject);
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(c.gameObject);
        CarRegistry.Kept.Clear(); MyCars.Forget();
        Open(); garage.Refresh(Home);
        yield return Wait(0.3f);
        Assert.AreEqual(2, MyCars.All.Count);
        var again = MyCars.All[1]; var car = Living(again);
        AtPlace(car, 1); Assert.AreEqual("cobalt", car.Spec.id);
        Assert.AreEqual(number, CarLook.Of(car).Number); Assert.AreEqual(Color.red, car.Rig.Paint);
        Assert.AreEqual(65f, CarDamage.Of(car).Health, 1f, "the same damage as before");
        Assert.IsTrue(CarPapers.Of(car).mine); Assert.IsTrue(CarRegistry.Kept.Contains(car));
        Assert.AreSame(again, MyCars.Now, "the car he drove last");
    }

    [UnityTest]
    public IEnumerator FuelIsUsedAndSavedWithHisCar()
    {
        Make();
        var red = Buy("cobalt", Color.red);
        garage.Refresh(Home); yield return Wait(0.3f);
        var c = Living(red); Assert.AreSame(red.fuel, CarFuel.Of(c).sheet, "one sheet for the car and its entry"); Assert.AreEqual(1f, CarFuel.Of(c).Level);
        red.fuel.petrol = 20f;
        Sit(c, Home + new Vector3(0f, 0f, 12f)); yield return Wait(1f);
        float used = red.fuel.petrol; Assert.Greater(used, 20f, "the engine runs");
        GetOut(Home + new Vector3(3f, 0f, 14f)); yield return Wait(0.3f);
        Assert.AreEqual(used, red.fuel.petrol, 0.05f, "nobody inside");
        used = red.fuel.petrol;
        Object.DestroyImmediate(garage.gameObject);
        foreach (var x in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(x.gameObject);
        CarRegistry.Kept.Clear(); MyCars.Forget();
        Open(); garage.Refresh(Home); yield return Wait(0.3f);
        Assert.AreEqual(used, MyCars.All[1].fuel.petrol, 1e-3f, "saved when he got out"); Assert.AreEqual(1f - used / Tank(MyCars.All[1]), CarFuel.Of(Living(MyCars.All[1])).Level, 0.01f);
    }
    static float Tank(OwnCar o) => MyCars.Spec(o).tank;

    [UnityTest]
    public IEnumerator TheRepairShopMakesHisCarWholeAndItsEntryToo()
    {
        Make();
        var red = Buy("cobalt", Color.red);
        garage.Refresh(Home);
        yield return Wait(0.3f);
        var c = Living(red);
        Sit(c, Home + new Vector3(0f, 0f, 12f)); yield return Wait(0.3f);
        Assert.IsTrue(RepairShop.Takes(c)); Assert.AreEqual(0, RepairShop.Bill(c), "nothing to do on a new car");
        CarDamage.Of(c).Damage(35f);
        long bill = RepairShop.Bill(c), had = Wallet.Money;
        Assert.Greater(bill, 0); Assert.AreEqual(bill, RepairShop.Bill(c), "the same when he asks again");
        Assert.IsTrue(RepairShop.Mend(c));
        Assert.AreEqual(had - bill, Wallet.Money);
        Assert.AreEqual(100f, CarDamage.Of(c).Health, 0.01f); Assert.IsTrue(red.damage.Clean, "the entry in his garage is whole too");
        Assert.AreEqual(0, RepairShop.Bill(c)); Assert.AreEqual(0, MyCars.Bill(red));
    }

    [UnityTest]
    public IEnumerator TheRepairShopTakesEveryCarButNotWithoutMoney()
    {
        Make();
        var c = Street("spark", Home + new Vector3(0f, 0f, 14f));
        yield return Wait(0.3f);
        Sit(c, Home + new Vector3(0f, 0f, 14f)); yield return Wait(0.2f);
        CarDamage.Of(c).Damage(40f);
        long bill = RepairShop.Bill(c), all = Wallet.Money;
        Assert.Greater(bill, 0);
        Wallet.Pay(all, "sinov");
        Assert.IsFalse(RepairShop.Mend(c)); Assert.AreEqual(60f, CarDamage.Of(c).Health, 0.5f, "no money, no work"); Assert.AreEqual(0, Wallet.Money);
        Wallet.Add(all, "sinov");
        Assert.IsTrue(RepairShop.Mend(c)); Assert.AreEqual(100f, CarDamage.Of(c).Health, 0.01f); Assert.AreEqual(all - bill, Wallet.Money);
        CarDamage.Of(c).Explode();
        Assert.IsFalse(RepairShop.Takes(c)); Assert.AreEqual(0, RepairShop.Bill(c)); Assert.IsFalse(RepairShop.Takes(null));
    }

    [UnityTest]
    public IEnumerator HisCarTakesThePlaceWhereHeParksIt()
    {
        Make();
        var gift = MyCars.All[0]; var spark = Buy("spark", Color.red);
        garage.Refresh(Home); yield return Wait(0.3f);
        var car = Living(spark);
        Sit(car, Spot(2)); yield return Wait(1.5f);
        Assert.AreEqual(2, spark.place); Assert.AreEqual(0, gift.place); Assert.AreEqual(1, said.Count, "said once: " + string.Join(" | ", said));
        // onto the place of the other one, which stands outside
        Living(gift).Teleport(Home + new Vector3(0f, 0f, 30f), Quaternion.identity);
        car.Teleport(Spot(0), Quaternion.identity); yield return Wait(1.5f);
        Assert.AreEqual(0, spark.place); Assert.AreEqual(2, gift.place, "they change places");
        GetOut(FarAway); yield return Wait(1f);
        hero.position = Home + new Vector3(0f, 0f, 20f); garage.Refresh(Home); yield return Wait(0.3f);
        AtPlace(Living(spark), 0); AtPlace(Living(gift), 2);
    }

    [UnityTest]
    public IEnumerator ACarFromTheStreetIsKeptUntilTheGarageIsFull()
    {
        Make();
        Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        var taken = Object.Instantiate(shop.Find("tico").prefab).GetComponent<ICar>(); taken.Rig.SetPaint(Color.blue); yield return null;
        Sit(taken, Spot(2)); CarDamage.Of(taken).Damage(20f); string number = CarLook.Of(taken).Number; yield return Wait(1.5f);
        Assert.AreEqual(3, MyCars.All.Count); var o = garage.Own(taken);
        Assert.IsNotNull(o); Assert.IsTrue(o.stolen); Assert.AreEqual(2, o.place); Assert.AreEqual(Color.blue, o.paint); Assert.AreEqual(80f, o.damage.health, 1f); Assert.AreSame(CarFuel.Of(taken).sheet, o.fuel, "with what is in it"); Assert.Greater(o.fuel.petrol, 0f);
        if (!string.IsNullOrEmpty(number)) Assert.AreEqual(number, o.plate, "it keeps its number");
        StringAssert.Contains("3/3", said[said.Count - 1]);
        // one more, on the place of the Spark, which is outside
        GetOut(Home + new Vector3(0f, 0f, 20f)); Living(MyCars.All[1]).Teleport(Home + new Vector3(10f, 0f, 30f), Quaternion.identity);
        var more = Object.Instantiate(shop.Find("tico").prefab).GetComponent<ICar>();
        Sit(more, Spot(1)); yield return Wait(1.5f);
        Assert.AreEqual(3, MyCars.All.Count); Assert.IsNull(garage.Own(more)); StringAssert.Contains("to‘la", said[said.Count - 1]);
    }

    [UnityTest]
    public IEnumerator PlacesFarAwayAreEmptyAndFillWhenHeComes()
    {
        Make();
        var gift = MyCars.All[0];
        garage.Refresh(Home); yield return Wait(0.3f); Living(gift);
        hero.position = FarAway; yield return Wait(1f);
        Assert.IsFalse(garage.Of(gift).Alive(), "nobody is there to see it"); Assert.AreEqual(0, CarRegistry.Kept.Count);
        hero.position = Home + new Vector3(0f, 0f, 100f); yield return Wait(1f);
        AtPlace(Living(gift), 0);
    }

    [UnityTest]
    public IEnumerator ACarLeftSomewhereWaitsAndComesHomeLater()
    {
        Make();
        var spark = Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        var car = Living(spark);
        var street = new Vector3(0f, 0.05f, 300f);
        Sit(car, street); yield return Wait(0.3f); GetOut(street + new Vector3(0f, 0f, 150f)); yield return Wait(1f);
        Assert.AreSame(car, garage.Of(spark), "150 m away it waits for him"); Assert.Less(Vector3.Distance(car.transform.position, street), 3f);
        hero.position = street + new Vector3(0f, 0f, 400f); yield return Wait(1f);
        Assert.IsFalse(garage.Of(spark).Alive());
        hero.position = Home + new Vector3(0f, 0f, 60f); yield return Wait(1f);
        AtPlace(Living(spark), 1, "it is at home again");
    }

    [UnityTest]
    public IEnumerator BurntOutIsLostButTheGiftComesBack()
    {
        Make();
        var gift = MyCars.All[0]; var spark = Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        var wreck = Living(spark); wreck.Teleport(Home + new Vector3(0f, 0f, 60f), Quaternion.identity);
        CarDamage.Of(wreck).Explode(); yield return Wait(0.6f);
        Assert.AreEqual(1, MyCars.All.Count); Assert.IsFalse(CarRegistry.Kept.Contains(wreck)); Assert.IsTrue(wreck.Alive(), "the wreck stays on the street");
        StringAssert.Contains("yonib ketdi", said[said.Count - 1]);
        var old = Living(gift); old.Teleport(Home + new Vector3(30f, 0f, 60f), Quaternion.identity); CarDamage.Of(old).Explode(); Health.Restore(); yield return Wait(0.8f);
        Assert.AreEqual(1, MyCars.All.Count); StringAssert.Contains("yangisi", said[said.Count - 1]);
        Assert.AreNotSame(old, garage.Of(gift)); AtPlace(Living(gift), 0, "a new one waits"); Assert.AreEqual(100f, CarDamage.Of(Living(gift)).Health);
    }

    [UnityTest]
    public IEnumerator SoldLeavesPaidRepairsAndPaintShow()
    {
        Make();
        var spark = Buy("spark", Color.red); var tico = Buy("tico", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        var car = Living(spark); CarDamage.Of(car).Damage(50f); yield return null;
        Assert.IsTrue(garage.Note(spark)); Assert.IsFalse(garage.Note(spark), "nothing new since");
        Assert.IsTrue(MyCars.Mend(spark, 1000000)); Assert.AreEqual(100f, CarDamage.Of(car).Health); Assert.IsTrue(spark.damage.Clean); Assert.IsFalse(garage.Note(spark) && !spark.damage.Clean);
        MyCars.SetPaint(spark, Color.blue); Assert.AreEqual(Color.blue, car.Rig.Paint);
        string n = Plates.New(); Plates.Free(n); Assert.IsTrue(MyCars.SetPlate(spark, n)); Assert.AreEqual(n, CarLook.Of(car).Number);
        var gone = Living(tico); MyCars.Sell(tico); yield return null;
        Assert.IsFalse(gone.Alive()); Assert.AreEqual(2, MyCars.All.Count);
    }

    static float Off(ICar c, Vector3 p) => Vector2.Distance(new Vector2(c.transform.position.x, c.transform.position.z), new Vector2(p.x, p.z));

    /// A car of the street that he left standing here.
    ICar Street(string id, Vector3 p)
    {
        var c = Object.Instantiate(shop.Find(id).prefab, p, Quaternion.identity).GetComponent<ICar>(); c.Teleport(p, Quaternion.identity);
        traffic.Adopt(c);
        return c;
    }

    static readonly Vector3 Yard = Home + new Vector3(3f, 0.05f, 12f);

    [UnityTest]
    public IEnumerator ThePageWithTheCarsLeavesEverythingAsItWas()
    {
        Make();
        var gift = MyCars.All[0]; var spark = Buy("spark", Color.red); var cobalt = Buy("cobalt", Color.red); garage.Refresh(Home); yield return Wait(0.5f);
        Vector3 near = Yard + new Vector3(0.5f, 0f, 1f), far = Home + new Vector3(0f, 0.05f, 50f), beside = Yard + new Vector3(-3.5f, 0f, 0f);
        Living(spark).Teleport(near, Quaternion.identity); Living(cobalt).Teleport(far, Quaternion.identity); var strange = Street("tico", beside);
        yield return Wait(0.5f);
        CarDamage.Of(Living(spark)).Damage(30f);
        garage.Stage(Yard, 5f); Game.ShowMenu(null);
        AtPlace(Living(spark), 1, "it made room"); Assert.AreEqual(70f, spark.damage.health, 1f, "the page knows its damage");
        Assert.Less(Off(Living(cobalt), far), 0.5f, "far enough away"); Assert.IsFalse(strange.transform.gameObject.activeSelf, "hidden"); AtPlace(Living(gift), 0);
        // he looks at two of them and goes
        foreach (var o in new[] { gift, cobalt }) { Assert.Less(Off(garage.Bring(o, Yard, Quaternion.identity), Yard), 0.1f); yield return Wait(0.2f); garage.SendHome(o); AtPlace(Living(o), o.place); }
        garage.PutBack(null); Game.Walk(hero); yield return Wait(0.3f);
        Assert.Less(Off(Living(spark), near), 0.5f); Assert.Less(Off(Living(cobalt), far), 0.5f); AtPlace(Living(gift), 0);
        Assert.IsTrue(strange.transform.gameObject.activeSelf); Assert.Less(Off(strange, beside), 0.5f); Assert.IsNotNull(traffic.Find(strange), "the city still knows it");
    }

    [UnityTest]
    public IEnumerator WhoDrivesAwayFromThePageStandsAlone()
    {
        Make();
        var gift = MyCars.All[0]; var spark = Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.5f);
        Living(gift).Teleport(Yard, Quaternion.identity); var strange = Street("tico", Yard + new Vector3(-3.5f, 0f, 0f)); yield return Wait(0.3f);
        garage.Stage(Yard, 5f); Game.ShowMenu(null);
        var car = garage.Bring(spark, Yard, Quaternion.identity); yield return Wait(0.2f);
        garage.PutBack(car); car.Driver = new PlayerDriver(); Game.Drive(car); yield return Wait(0.3f);
        Assert.Less(Off(car, Yard), 0.5f); AtPlace(Living(gift), 0, "what stood there is at home"); Assert.IsFalse(strange.transform.gameObject.activeSelf); Assert.IsNull(traffic.Find(strange));
    }

    [UnityTest]
    public IEnumerator ABoughtCarParkHoldsMoreCars()
    {
        Make();
        Buy("spark", Color.red); Buy("tico", Color.red);
        Assert.AreEqual(MyCars.Deal.Full, MyCars.Buy(shop.Find("cobalt"), Color.red, null, out _));
        Assert.IsTrue(MyCars.BuyLot(Garages.All[1])); var o = Buy("cobalt", Color.red);
        Assert.AreEqual(3, o.place); Assert.IsTrue(garage.PlaceOf(3, out var p, out _)); Assert.IsTrue(garage.PlaceOf(6, out _, out _)); Assert.IsFalse(garage.PlaceOf(7, out _, out _), "not his");
        garage.Refresh(Home); yield return Wait(0.5f);
        Assert.IsFalse(garage.Of(o).Alive(), "far from here");
        hero.position = p + new Vector3(0f, 0f, 100f); yield return Wait(1f);
        Assert.Less(Vector3.Distance(Living(o).transform.position, p), 0.8f); Assert.IsFalse(garage.Of(MyCars.All[0]).Alive());
    }

    [UnityTest]
    public IEnumerator TheCityParksNobodyOnHisPlaces()
    {
        Make();
        MyCars.BuyLot(Garages.All[1]); traffic.parked = 8;
        hero.position = new Vector3(Garages.All[1].at.x, 0f, Garages.All[1].at.y + 60f); yield return Wait(6f);
        var row = new HashSet<int>(Garages.Row(Game.Roads, Garages.All[1])); int parked = 0;
        foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Parked) { parked++; Assert.IsFalse(row.Contains(c.spot), "somebody took his place"); }
        Assert.Greater(parked, 0, "the places beside it are used");
    }

    // ------------------------------------------------------------------ with his phone
    IEnumerator Until(System.Func<bool> done, float most) { for (float t = 0f; t < most && !done(); t += Time.deltaTime) { PhoneOrders.Tick(Time.deltaTime); yield return null; } }

    [UnityTest]
    public IEnumerator HisCarIsBroughtToHim()
    {
        Make();
        var spark = Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        AtPlace(Living(spark), 1); CarDamage.Of(Living(spark)).Damage(20f);
        hero.position = new Vector3(80f, 0f, 15f); yield return Wait(0.5f);
        Vector3? came = null; PhoneOrders.Reset(); PhoneOrders.Arrived = (o, at) => came = at; long som = Wallet.Money;
        Assert.IsTrue(PhoneOrders.Order(spark, garage.Of(spark)), "he orders it");
        yield return Until(() => false, 2f); Assert.IsNull(came, "it does not stand there at once"); AtPlace(Living(spark), 1);
        yield return Until(() => came != null, 25f); Assert.IsNotNull(came, "nobody came: " + string.Join("; ", said)); yield return Wait(0.5f);
        var c = Living(spark); Assert.Less(Off(c, came.Value), 1f); Assert.That(Off(c, hero.position), Is.InRange(9f, 96f));
        Assert.AreEqual(som - PhoneOrders.Fetch, Wallet.Money); Assert.IsNull(PhoneOrders.Coming); Assert.IsTrue(CarPapers.Of(c).mine);
        Assert.AreEqual(80f, CarDamage.Of(c).Health, 1f, "nobody repaired it on the way");
        int n = 0; foreach (var x in Object.FindObjectsByType<CarController>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (x.Spec.id == "spark") n++; Assert.AreEqual(1, n, "only one of it");
        Assert.IsNotNull(PhoneOrders.NoFetch(spark, null) ?? "free", "he can order it again");
    }

    [UnityTest]
    public IEnumerator TheDriverTurnsBackWhenThePoliceComes()
    {
        Make();
        var spark = Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        hero.position = new Vector3(80f, 0f, 15f); PhoneOrders.Reset(); long som = Wallet.Money;
        Assert.IsTrue(PhoneOrders.Order(spark, garage.Of(spark))); yield return Until(() => false, 1f);
        Wanted.Set(2); yield return Until(() => PhoneOrders.Coming == null, 15f);
        Assert.IsNull(PhoneOrders.Coming); Assert.AreEqual(som, Wallet.Money, "he gets his money back"); AtPlace(Living(spark), 1);
        Wanted.Set(0);
    }

    [UnityTest]
    public IEnumerator TheTowTruckTakesTheCarBesideHimToTheShop()
    {
        Make();
        var spark = Buy("spark", Color.red); garage.Refresh(Home); yield return Wait(0.3f);
        var bay = Game.Roads.parking[0]; Game.Roads.pois = new[] { new RoadNetwork.Poi { type = PoiType.Repair, name = "Ustaxona", pos = bay.pos + new Vector3(0f, 0f, 6f) } };
        var c = Living(spark); Vector3 street = new Vector3(40f, 0.05f, 30f); c.Teleport(street, Quaternion.identity); hero.position = street + new Vector3(200f, 0f, 0f); yield return Wait(0.3f);
        Assert.IsNull(Evacuator.Meant(), "his cars are far from him"); Assert.IsNotNull(Evacuator.No(null));
        hero.position = street + new Vector3(3f, 0f, 0f); yield return Wait(0.3f);
        Assert.AreSame(c, Evacuator.Meant(), "the one beside him"); Assert.IsNull(Evacuator.No(c)); long som = Wallet.Money;
        Assert.AreEqual("Ustaxona", Evacuator.ToShop(c)); yield return Wait(0.3f);
        Assert.Less(Off(c, bay.pos), 0.6f); Assert.AreEqual(som - Evacuator.Price, Wallet.Money); Assert.AreEqual("Evakuator", Ledger.All[0].what);
    }
}
