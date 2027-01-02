using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// The player's own hangar at work, with the real jets: buying it, buying a jet, bringing one from the base, losing one, coming back later.
/// Runs without Unity too (Tools/sim).
public class HangarTests
{
    GameObject world;
    Hangar hangar;
    Transform hero;
    readonly List<string> said = new List<string>();
    readonly Dictionary<string, string> kept = new Dictionary<string, string>();
    static readonly string[] Keys = { "cars", "jets", "som" };

    static Jet Model(string id)
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Planes/Prefabs/{id}.prefab").GetComponent<Jet>();
#else
        return null;
#endif
    }

    [SetUp]
    public void Keep()
    {
        foreach (var k in Keys) { kept[k] = PlayerPrefs.GetString(k, null); if (k != "som") PlayerPrefs.DeleteKey(k); }
        MyCars.Forget(); MyJets.Forget(); Wallet.Add(40000000000, "sinov");
        said.Clear(); Toast.Show = said.Add;
        Health.Restore(); Wanted.Set(0);
    }

    [TearDown]
    public void Clean()
    {
        Toast.Show = null;
        if (world) Object.DestroyImmediate(world);
        MyCars.Forget(); MyJets.Forget();
        foreach (var k in Keys) if (string.IsNullOrEmpty(kept[k])) PlayerPrefs.DeleteKey(k); else PlayerPrefs.SetString(k, kept[k]);
        Wallet.Pay(Wallet.Money, "sinov"); if (long.TryParse(kept["som"], out long m)) Wallet.Add(m, "sinov");
        Game.ShowMenu(null);
        Time.captureDeltaTime = 0f;
    }

    static readonly Vector3 Place = new Vector3(200f, 1.8f, 300f);

    /// The floor of the hall with its three places, on a big flat ground; the real one looks to the west like this one.
    void Make()
    {
        Time.captureDeltaTime = 1f / 25f;
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(3000f, 1f, 3000f); floor.transform.position = new Vector3(0f, Place.y - 0.5f, 0f);
        hero = new GameObject("Hero").transform; hero.SetParent(world.transform); hero.position = Place + new Vector3(60f, 0f, 0f);
        // The town is far away, like in the game: the man of the fuel truck has to come all the same.
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = TestTown.Build(); root.SetActive(true);
        Game.Walk(hero);
        Open();
    }

    void Open()
    {
        var g = new GameObject("Hall"); g.SetActive(false); g.transform.SetParent(world.transform); g.transform.SetPositionAndRotation(Place, Quaternion.Euler(0f, 270f, 0f));
        Transform Child(string name, Vector3 at) { var t = new GameObject(name).transform; t.SetParent(g.transform, false); t.localPosition = at; return t; }
        hangar = g.AddComponent<Hangar>();
        hangar.models = new[] { Model("j10"), Model("f35"), Model("su57"), Model("f22") };
        hangar.stands = new[] { Child("Stand1", new Vector3(-8.25f, 0f, -1f)), Child("Stand2", new Vector3(8.25f, 0f, -1f)), Child("Stand3", new Vector3(24.75f, 0f, -1f)) };
        hangar.doors = new[] { Child("Door", new Vector3(8f, 8.2f, 15.7f)) };
        hangar.forSale = new[] { Child("Sign", new Vector3(0f, 11f, 16f)).gameObject };
        g.SetActive(true);
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }

    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    static IEnumerator Until(System.Func<bool> ready, float seconds, string what)
    {
        for (float t = 0f; t < seconds; t += Time.deltaTime) { if (ready()) yield break; yield return null; }
        Assert.Fail($"{what}: not after {seconds} s");
    }

    FuelTruck Truck(bool man)
    {
        Hose.Rubber = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (man)
        {
#if UNITY_EDITOR
            world.AddComponent<PedestrianManager>().prefabs = new[] { UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/Prefabs/m_worker.prefab").GetComponent<Person>() };
#endif
        }
        var g = new GameObject("Fuel truck"); g.SetActive(false); g.transform.SetParent(hangar.transform, false); g.layer = Layers.Prop; var t = g.AddComponent<FuelTruck>(); t.toolMaterial = Hose.Rubber;
        t.wheels = new Transform[FuelTruck.Wheels.Length]; for (int i = 0; i < t.wheels.Length; i++) { t.wheels[i] = new GameObject("Wheel").transform; t.wheels[i].SetParent(g.transform, false); t.wheels[i].localPosition = FuelTruck.Wheels[i]; }
        g.SetActive(true); return t;
    }

    [UnityTest]
    public IEnumerator TheFuelTruckFillsHisJet()
    {
        Make(); Assert.IsTrue(MyCars.BuyLot(Garages.Hangar)); hero.position = hangar.transform.TransformPoint(new Vector3(-8.25f, 0f, 60f)); var truck = Truck(true); yield return Wait(1.2f);
        var o = MyJets.All[0]; var j = hangar.Of(o); Assert.IsTrue(j.Mine); hero.position = j.transform.TransformPoint(new Vector3(-3f, -j.numbers.stand, 4f));
        Assert.AreSame(j, truck.Nearest(hero.position)); Assert.IsFalse(truck.Has(j), "it is full");
        j.Fuel(0.25f); yield return Wait(0.4f); Assert.AreEqual(0.75f, o.used, 0.01f, "written down"); Assert.IsTrue(truck.Has(j)); StringAssert.Contains("quyish", truck.Words(j));
        long had = Wallet.Money, price = JetTank.Cost(j.tank.Room); Vector3 parked = truck.transform.position;
        truck.Press(j); Assert.AreEqual(FuelTruck.State.Comes, truck.Now); Assert.IsTrue(j.Held, "nobody flies away with the hose"); StringAssert.Contains("kelyapti", truck.Words(j));
        yield return Until(() => truck.Now == FuelTruck.State.Works, 30f, "it comes"); Assert.Less(Flat(truck.transform.position, j.transform.position), 23f); Assert.Greater(Flat(truck.transform.position, j.transform.position), 15f);
        yield return Until(() => truck.Flows, 50f, "he plugs it in"); Assert.AreEqual(had, Wallet.Money, "paid afterwards"); yield return Wait(4f); StringAssert.Contains("Yetarli", truck.Words(j)); float now = j.tank.Share; Assert.Greater(now, 0.3f);
        yield return Until(() => j.tank.Share >= 1f, 24f, "full"); yield return Until(() => truck.Now == FuelTruck.State.Leaves, 30f, "the hose is back"); Assert.IsFalse(j.Held);
        Assert.AreEqual(price, had - Wallet.Money, 20000, "the price on the button"); Assert.AreEqual(0f, o.used, 0.001f, "saved");
        yield return Until(() => truck.Now == FuelTruck.State.Home, 60f, "it drives home"); Assert.Less(Flat(parked, truck.transform.position), 0.05f);
    }

    [UnityTest]
    public IEnumerator HeCanStopEarlyAndHurry()
    {
        Make(); Assert.IsTrue(MyCars.BuyLot(Garages.Hangar)); hero.position = hangar.transform.TransformPoint(new Vector3(-8.25f, 0f, 60f)); var truck = Truck(true); yield return Wait(1.2f);
        var j = hangar.Of(MyJets.All[0]); hero.position = j.transform.TransformPoint(new Vector3(-3f, -j.numbers.stand, 4f)); j.Fuel(0f); yield return Wait(0.3f);
        truck.Press(j); yield return Wait(1f); truck.Press(j); yield return Until(() => truck.Flows, 3f, "in the dark it is quick");
        yield return Wait(3f); long had = Wallet.Money; truck.Press(j); Assert.IsFalse(truck.Flows); yield return Until(() => truck.Now == FuelTruck.State.Leaves, 30f, "he brings it back");
        Assert.That(j.tank.Share, Is.InRange(0.05f, 0.4f)); Assert.AreEqual(JetTank.Cost(j.tank.Litres), had - Wallet.Money, 2000);
        // asked again while it is on its way home: it comes once it is there
        truck.Press(j); Assert.AreEqual(FuelTruck.State.Leaves, truck.Now); Assert.IsTrue(j.Held); yield return Until(() => truck.Now == FuelTruck.State.Comes, 60f, "the next one");
        // he goes far away: all is as before
        hero.position = Place + new Vector3(400f, 0f, 0f); yield return Wait(1f); Assert.AreEqual(FuelTruck.State.Home, truck.Now); Assert.IsNull(truck.To);
    }

    [UnityTest]
    public IEnumerator WithoutAManItIsDoneInTheDark()
    {
        Make(); Assert.IsTrue(MyCars.BuyLot(Garages.Hangar)); hero.position = hangar.transform.TransformPoint(new Vector3(-8.25f, 0f, 60f)); var truck = Truck(false); yield return Wait(1f);
        var j = hangar.Of(MyJets.All[0]); hero.position = j.transform.TransformPoint(new Vector3(-3f, -j.numbers.stand, 4f)); j.Fuel(0.5f);
        truck.Press(j); yield return Until(() => truck.Now == FuelTruck.State.Leaves, 40f, "done"); Assert.AreEqual(1f, j.tank.Share); Assert.IsFalse(j.Held);
    }

    /// It stands there on its wheels, nose to the doors.
    void Stands(OwnJet o, int place)
    {
        var j = hangar.Of(o); Assert.IsTrue(j, o.jet + " is not there");
        var s = hangar.stands[place]; Vector3 p = j.transform.position;
        Assert.Less(Flat(p, s.position), 0.1f, $"{o.jet} on place {place + 1}"); Assert.AreEqual(Place.y + j.numbers.stand, p.y, 0.05f, "on its wheels");
        Assert.Greater(Vector3.Dot(j.transform.forward, s.forward), 0.99f, "nose to the doors"); Assert.AreEqual(o.jet, j.id);
    }

    [UnityTest]
    public IEnumerator BuyingItOpensTheDoorsAndAJetStandsInside()
    {
        Make();
        yield return Wait(0.6f);
        Assert.AreEqual(0, Jet.All.Count, "nothing in it before it is his"); Assert.AreEqual(1f, hangar.doors[0].localScale.y, 0.001f, "shut"); Assert.IsTrue(hangar.forSale[0].activeSelf);
        Assert.IsFalse(MyJets.Open);
        Assert.IsTrue(MyCars.BuyLot(Garages.Hangar));
        yield return Wait(0.6f);
        Assert.IsFalse(hangar.forSale[0].activeSelf); Assert.AreEqual(1, MyJets.All.Count); Stands(MyJets.All[0], 0); Assert.AreEqual(MyJets.First, MyJets.All[0].jet);
        yield return Wait(5f);
        Assert.Less(hangar.doors[0].localScale.y, 0.1f, "open");
        Assert.AreEqual(MyJets.Deal.Done, MyJets.Buy("su57", out var second));
        yield return Wait(0.6f);
        Stands(second, 1); Assert.AreEqual(2, Jet.All.Count);
        // he goes away: the doors shut, the jets are put away; he comes back: all there again
        hero.position = Place + new Vector3(400f, 0f, 0f); yield return Wait(6f);
        Assert.AreEqual(1f, hangar.doors[0].localScale.y, 0.001f, "shut behind him"); Assert.AreEqual(0, Jet.All.Count);
        hero.position = Place + new Vector3(150f, 0f, 0f); yield return Wait(0.6f);
        Stands(MyJets.All[0], 0); Stands(second, 1);
        // and after the game was closed
        Object.DestroyImmediate(hangar.gameObject); foreach (var j in new List<Jet>(Jet.All)) Object.DestroyImmediate(j.gameObject);
        MyCars.Forget(); MyJets.Forget();
        Open(); yield return Wait(0.6f);
        Assert.AreEqual(2, MyJets.All.Count); Stands(MyJets.All[0], 0); Stands(MyJets.All[1], 1); Assert.AreEqual("su57", MyJets.All[1].jet);
        // sold: gone at once
        MyJets.Sell(MyJets.All[1]); yield return Wait(0.3f);
        Assert.AreEqual(1, Jet.All.Count);
    }

    [UnityTest]
    public IEnumerator AJetFromTheBaseIsHisOnceItIsRolledIn()
    {
        Make(); Assert.IsTrue(MyCars.BuyLot(Garages.Hangar));
        Vector3 ground = Place + new Vector3(-700f, 0f, 200f);
        var f22 = Object.Instantiate(Model("f22"), ground + Vector3.up * Model("f22").numbers.stand, Quaternion.identity, world.transform);
        yield return Wait(0.6f);
        f22.Take(); Game.Fly(f22.transform);
        Assert.IsFalse(hangar.Reaches(f22), "far away");
        f22.Flight.Place(hangar.transform.TransformPoint(new Vector3(10f, 0f, 42f)), 90f); f22.Fly(0.02f, default);
        Assert.IsTrue(hangar.Reaches(f22), "on the apron");
        f22.Flight.velocity = f22.transform.forward * 8f; Assert.IsFalse(hangar.Reaches(f22), "still rolling"); f22.Flight.velocity = Vector3.zero;
        Assert.IsTrue(hangar.RollIn(f22, out var beside, out _));
        hero.position = beside; Game.Walk(hero); f22.Leave();
        yield return Wait(0.6f);
        Assert.AreEqual(2, MyJets.All.Count); var his = MyJets.All[1]; Stands(his, 1); Assert.IsTrue(his.stolen, "without papers");
        Assert.Less(Flat(f22.transform.position, ground), 0.2f, "the base has a jet again"); Assert.AreNotSame(f22, hangar.Of(his));
        Assert.Less(Flat(beside, hangar.stands[1].position), 9f); Assert.Greater(Flat(beside, hangar.stands[1].position), 5f, "beside the jet, not in it");
        Assert.IsTrue(said.Exists(s => s.Contains("endi sizniki")), string.Join(" | ", said));
        // his own one, flown and brought back, stays the same jet on the same place
        var mine = hangar.Of(his); mine.Take(); Game.Fly(mine.transform);
        mine.Flight.Place(hangar.transform.TransformPoint(new Vector3(-20f, 0f, 45f)), 0f); mine.Fly(0.02f, default);
        yield return Wait(0.4f);
        Assert.IsTrue(hangar.RollIn(mine, out beside, out _)); hero.position = beside; Game.Walk(hero); mine.Leave();
        yield return Wait(0.4f);
        Assert.AreEqual(2, MyJets.All.Count); Assert.AreSame(mine, hangar.Of(his)); Stands(his, 1);
        // no room for a fourth
        Assert.AreEqual(MyJets.Deal.Done, MyJets.Buy("f35", out _));
        f22.Take(); f22.Flight.Place(hangar.transform.TransformPoint(new Vector3(0f, 0f, 42f)), 0f); f22.Fly(0.02f, default);
        Assert.IsTrue(MyJets.Full); Assert.IsFalse(hangar.RollIn(f22, out _, out _)); Assert.AreEqual(3, MyJets.All.Count);
    }

    [UnityTest]
    public IEnumerator ACrashedJetIsLostAndALeftOneComesHome()
    {
        Make(); yield return Wait(0.2f);
        Assert.IsTrue(MyCars.BuyLot(Garages.Hangar)); Assert.AreEqual(MyJets.Deal.Done, MyJets.Buy("f22", out var second));
        yield return Wait(0.6f);
        // left on a field 600 m away: it stays there while he is near it, and is back home when he has gone
        var j = hangar.Of(second); j.Take(); Game.Fly(j.transform);
        Vector3 field = Place + new Vector3(-600f, 0f, 0f); j.Flight.Place(field, 40f); j.Fly(0.02f, default); hero.position = field + Vector3.right * 6f; Game.Walk(hero); j.Leave();
        yield return Wait(1f);
        Assert.AreSame(j, hangar.Of(second)); Assert.Less(Flat(j.transform.position, field), 1f, "it waits where he left it");
        hero.position = Place + new Vector3(40f, 0f, 0f); yield return Wait(1f);
        Stands(second, 1);
        // into the ground
        j = hangar.Of(second); j.Take(); Game.Fly(j.transform);
        j.Flight.Place(field, 0f); j.Flight.position += Vector3.up * 60f; j.Flight.grounded = false; j.Flight.velocity = new Vector3(0f, -90f, 60f);
        for (int i = 0; i < 200 && !j.Broken; i++) { j.Fly(0.04f, new JetInput { pitch = -1f, stunt = true }); yield return null; }
        Assert.IsTrue(j.Broken); Assert.AreEqual(1, MyJets.All.Count); Assert.AreEqual(MyJets.First, MyJets.All[0].jet);
        Game.Walk(hero); j.Leave();
        yield return Wait(0.5f);
        Assert.IsTrue(said.Exists(s => s.Contains("halokatga uchradi")), string.Join(" | ", said));
        yield return Wait(15f);
        Assert.AreEqual(1, Jet.All.Count, "the wreck is gone and no new one stands anywhere");
        Assert.AreEqual(MyJets.Deal.Done, MyJets.Buy("f22", out var third)); yield return Wait(0.6f); Stands(third, 1);
    }
}
