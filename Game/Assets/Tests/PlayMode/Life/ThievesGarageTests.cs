using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// At the thieves' garage with the real cars of the game: who is taken, what a sale leaves behind, and what a new number changes.
public class ThievesGarageTests
{
    GameObject world;
    HomeGarage garage;
    TrafficManager traffic;
    CarCatalog shop;
    Transform hero;
    string cars, som, hot, day;
    static readonly string[] Kinds = { "nexia2", "spark", "cobalt" };
    static readonly Vector3 Yard = new Vector3(40f, 0f, 30f), Home = new Vector3(-20f, 0f, 0f);

    static CarSpec Spec(string id)
    {
#if UNITY_EDITOR
        var s = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<CarSpec>($"Assets/Data/Cars/{id}.asset"));
        if (!s.prefab) s.prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");
        s.id = id; s.displayName = id; s.price = 62900000;
        return s;
#else
        return null;
#endif
    }

    [SetUp] public void Keep()
    {
        cars = PlayerPrefs.GetString("cars", null); som = PlayerPrefs.GetString("som", null); hot = PlayerPrefs.GetString("hot", ""); day = PlayerPrefs.GetString("thieves", "");
        PlayerPrefs.DeleteKey("cars"); MyCars.Forget(); HotPlates.Forget(); Thieves.Forget(); Health.Restore(); Wanted.Set(0);
        Wallet.Pay(Wallet.Money, "sinov"); Wallet.Add(50000000, "sinov");
    }

    [TearDown] public void Clean()
    {
        if (world) Object.DestroyImmediate(world);
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        CarRegistry.Kept.Clear(); MyCars.Forget(); HotPlates.Forget(); PlayerPrefs.SetString("hot", hot); PlayerPrefs.SetString("thieves", day); Thieves.Reset();
        if (string.IsNullOrEmpty(cars)) PlayerPrefs.DeleteKey("cars"); else PlayerPrefs.SetString("cars", cars);
        Wallet.Pay(Wallet.Money, "sinov"); if (long.TryParse(som, out long m)) Wallet.Add(m, "sinov");
        Game.ShowMenu(null); Time.captureDeltaTime = 0f;
    }

    void Make()
    {
        Time.captureDeltaTime = 1f / 25f;
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.layer = Layers.Ground; floor.transform.SetParent(world.transform); floor.transform.localScale = new Vector3(900f, 1f, 900f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(60f, 0f, 0f));
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = TestTown.Build(); root.SetActive(true);
        world.AddComponent<SignalController>();
        shop = ScriptableObject.CreateInstance<CarCatalog>(); shop.cars = System.Array.ConvertAll(Kinds, Spec);
        traffic = world.AddComponent<TrafficManager>(); traffic.count = 0; traffic.parked = 0; traffic.catalog = new List<CarSpec> { shop.cars[1] };
        hero = new GameObject("Hero").transform; hero.SetParent(world.transform); hero.position = Home;
        var g = new GameObject("Home"); g.SetActive(false); g.transform.SetParent(world.transform); garage = g.AddComponent<HomeGarage>(); garage.catalog = shop;
        for (int i = 0; i < 3; i++) { var s = new GameObject("Spot" + (i + 1)).transform; s.SetParent(g.transform); s.position = Home + new Vector3(3.75f * i, 0f, 0f); garage.spots[i] = s; }
        g.SetActive(true); Game.Walk(hero);
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

    /// He sits in a car of the street and has just stopped in front of the garage.
    ICar Took(string id, Color paint)
    {
        var c = Object.Instantiate(shop.Find(id).prefab, Yard, Quaternion.identity).GetComponent<ICar>();
        ((CarController)c).spec = shop.Find(id);                   // the one with a price: GameBuilder writes the prices
        c.Rig.SetPaint(paint); CarPapers.Of(c).taken = true; c.Driver = new PlayerDriver(); Game.Drive(c);
        return c;
    }

    /// The game does this in the dark: he stands beside the door.
    void OnFoot() { var c = Game.PlayerCar; Game.Walk(hero); c.Driver = null; }

    [UnityTest] public IEnumerator TheyPayForACarOfTheStreetAndItIsGone()
    {
        Make(); var c = Took("cobalt", Color.red); yield return Wait(0.3f);
        string number = CarPapers.Number(c); HotPlates.Told(number);
        Assert.AreEqual(Thieves.Answer.Yes, Thieves.Takes(c));
        long pays = Thieves.Pays(c), had = Wallet.Money; Assert.Greater(pays, 10000000);
        OnFoot(); Assert.AreEqual(pays, Thieves.Sell(c)); yield return Wait(0.2f);
        Assert.AreEqual(had + pays, Wallet.Money); Assert.AreEqual(Thieves.Most - 1, Thieves.Left);
        Assert.IsFalse(HotPlates.Listed(number), "nobody finds it any more");
        Assert.IsTrue(!c.Alive() || !c.transform.gameObject.activeInHierarchy, "the car has left the street");
        Assert.AreEqual(1, MyCars.All.Count, "only his gift");
    }

    [UnityTest] public IEnumerator TheFourthCarOfTheDayIsTooMany()
    {
        Make(); for (int i = 0; i < Thieves.Most; i++) Thieves.Took();
        var c = Took("cobalt", Color.red); yield return Wait(0.2f); long had = Wallet.Money;
        Assert.AreEqual(0, Thieves.Sell(c)); Assert.AreEqual(had, Wallet.Money); Assert.IsTrue(c.Alive());
        Assert.AreEqual(Thieves.Deal.Kept, Thieves.Mask(c, Color.blue), "a number he gets at any time");
    }

    [UnityTest] public IEnumerator ANewNumberAndAColourMakeItHis()
    {
        Make(); var c = Took("cobalt", Color.red); yield return Wait(0.3f);
        string old = CarPapers.Number(c); HotPlates.Told(old); long had = Wallet.Money;
        CarDamage.Of(c).Damage(20f);
        Assert.AreEqual(Thieves.Deal.Kept, Thieves.Mask(c, Color.blue)); yield return Wait(0.3f);
        string now = CarPapers.Number(c);
        Assert.AreNotEqual(old, now); Assert.IsTrue(Plates.Valid(now)); Assert.IsFalse(HotPlates.Listed(old)); Assert.IsFalse(HotPlates.Listed(now));
        Assert.AreEqual(Color.blue, c.Rig.Paint); Assert.AreEqual(had - Thieves.Asks(c.Spec.price), Wallet.Money);
        var o = garage.Own(c); Assert.IsNotNull(o, "it has a place in his garage now"); Assert.IsTrue(o.stolen, "but no papers"); Assert.AreEqual(now, o.plate); Assert.AreEqual(Color.blue, o.paint);
        Assert.AreSame(o, MyCars.Now); Assert.IsTrue(c.Driver != null, "he still sits in it"); Assert.AreSame(c, Game.PlayerCar); Assert.AreEqual(80f, CarDamage.Of(c).Health, 1f, "they paint, they do not repair");
        Assert.AreEqual(Thieves.Answer.Yes, Thieves.Takes(c), "without papers he may come again");
        Assert.AreEqual(Thieves.Deal.Kept, Thieves.Mask(c, Color.black)); yield return Wait(0.3f);
        Assert.AreEqual(Color.black, o.paint); Assert.AreNotEqual(now, o.plate); Assert.AreEqual(o.plate, CarPapers.Number(c)); Assert.AreEqual(2, MyCars.All.Count);
    }

    [UnityTest] public IEnumerator WithAFullGarageItStaysACarOfTheStreet()
    {
        Make(); for (int i = 0; i < 2; i++) MyCars.Keep("spark", Plates.New(), Color.white, null, -1); Assert.IsTrue(MyCars.Full);
        var c = Took("cobalt", Color.red); yield return Wait(0.3f); string old = CarPapers.Number(c); HotPlates.Told(old);
        Assert.AreEqual(Thieves.Deal.Done, Thieves.Mask(c, Color.blue));
        Assert.AreNotEqual(old, CarPapers.Number(c)); Assert.AreEqual(Color.blue, c.Rig.Paint); Assert.IsFalse(HotPlates.Hot(CarPapers.Number(c))); Assert.IsNull(garage.Own(c));
    }

    [UnityTest] public IEnumerator WithoutMoneyNothingHappens()
    {
        Make(); Wallet.Pay(Wallet.Money - 1000, "sinov"); var c = Took("cobalt", Color.red); yield return Wait(0.2f); string old = CarPapers.Number(c);
        Assert.AreEqual(Thieves.Deal.Poor, Thieves.Mask(c, Color.blue)); Assert.AreEqual(old, CarPapers.Number(c)); Assert.AreEqual(Color.red, c.Rig.Paint); Assert.AreEqual(1000, Wallet.Money);
    }

    [UnityTest] public IEnumerator HisOwnCarWithoutPapersIsSoldOutOfHisGarage()
    {
        Make(); var o = MyCars.Keep("cobalt", Plates.New(), Color.white, null, -1); var c = garage.Bring(o, Yard, Quaternion.identity); ((CarController)c).spec = shop.Find("cobalt"); c.Driver = new PlayerDriver(); Game.Drive(c); yield return Wait(0.3f);
        long home = MyCars.Worth(o), pays = Thieves.Pays(c), had = Wallet.Money; Assert.Greater(pays, home * 3 / 2, "more than the dealer who comes home");
        OnFoot(); Assert.AreEqual(pays, Thieves.Sell(c)); yield return Wait(0.2f);
        Assert.AreEqual(had + pays, Wallet.Money); Assert.AreEqual(1, MyCars.All.Count); Assert.IsFalse(c.Alive());
    }

    /// The maps only show the yards to somebody who has a reason to go there.
    [UnityTest] public IEnumerator TheMapsShowThemOnlyToSomebodyWithACarForThem()
    {
        Make(); yield return Wait(0.1f); Assert.IsFalse(Thieves.Calls, "on foot with one legal car");
        var c = Took("cobalt", Color.red); yield return Wait(0.2f); Assert.IsTrue(Thieves.Calls, "in a car of the street"); Assert.IsTrue(TownPlaces.Now(TownPlaces.Kind.Thieves));
        CarPapers.Of(c).police = true; Assert.IsFalse(Thieves.Calls, "but not in one of the police");
        OnFoot(); yield return Wait(0.1f); Assert.IsFalse(Thieves.Calls);
        MyCars.Keep("spark", Plates.New(), Color.white, null, -1); Assert.IsTrue(Thieves.Calls, "one without papers waits in his garage"); Assert.IsTrue(TownPlaces.Now(TownPlaces.Kind.Thieves));
    }

    [UnityTest] public IEnumerator LegalCarsAndPoliceCarsAreNotWanted()
    {
        Make(); var gift = garage.Bring(MyCars.All[0], Yard, Quaternion.identity); gift.Driver = new PlayerDriver(); Game.Drive(gift); yield return Wait(0.3f);
        Assert.AreEqual(Thieves.Answer.Papers, Thieves.Takes(gift)); Assert.AreEqual(0, Thieves.Sell(gift)); Assert.AreEqual(Thieves.Deal.No, Thieves.Mask(gift, Color.blue));
        OnFoot(); gift.Teleport(Home, Quaternion.identity);
        var c = Took("cobalt", Color.white); CarPapers.Of(c).police = true; yield return Wait(0.2f);
        Assert.AreEqual(Thieves.Answer.Police, Thieves.Takes(c)); Assert.AreEqual(0, Thieves.Sell(c)); Assert.AreEqual(Thieves.Answer.NoCar, Thieves.Takes(null));
        foreach (Thieves.Answer a in System.Enum.GetValues(typeof(Thieves.Answer))) if (a != Thieves.Answer.Yes) Assert.IsNotEmpty(Thieves.Words(a));
    }
}
