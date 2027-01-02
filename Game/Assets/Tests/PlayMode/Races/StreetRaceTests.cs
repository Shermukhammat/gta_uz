using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// A street race from the line-up to the money, in the real streets of the city (laid flat), with real cars and traffic.
/// Runs without Unity too (Tools/sim).
public class StreetRaceTests
{
    GameObject world; StreetRace race; TrafficManager traffic; Transform hero; PlayerDriver hands; CarController car;
    readonly List<string> said = new List<string>(), heard = new List<string>();
    readonly List<CrimeKind> crimes = new List<CrimeKind>();
    string som, book; float hour;
    static RoadNetwork flat; static CarCatalog shop;

    static T Load<T>(string path) where T : Object
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
        return null;
#endif
    }

    static CarSpec Spec(string id)
    {
        var s = Object.Instantiate(Load<CarSpec>($"Assets/Data/Cars/{id}.asset")); if (!s.prefab) s.prefab = Load<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");
        s.id = id; return s;
    }

    /// The streets of the city without hills: cars can drive there on one plate.
    static RoadNetwork Streets()
    {
        if (flat) return flat;
        var city = Load<RoadNetwork>("Assets/Data/City/Roads.asset"); flat = ScriptableObject.CreateInstance<RoadNetwork>(); flat.hideFlags = HideFlags.HideAndDontSave;
        Vector3 Low(Vector3 p) { p.y = 0f; return p; }
        flat.lanes = System.Array.ConvertAll(city.lanes, l => new RoadNetwork.Lane { id = l.id, points = System.Array.ConvertAll(l.points, Low), width = l.width, speedKmh = l.speedKmh, next = l.next, left = l.left, right = l.right, junction = l.junction, group = l.group, turn = l.turn, street = l.street });
        flat.junctions = city.junctions; flat.parking = new RoadNetwork.ParkingSpot[0]; return flat;
    }

    [SetUp]
    public void Keep()
    {
        som = PlayerPrefs.GetString("som", null); book = PlayerPrefs.GetString("race.sinov", null); PlayerPrefs.DeleteKey("race.sinov"); hour = DayClock.Hour; DayClock.Set(22f);
        Wallet.Add(50000000, "sinov"); said.Clear(); heard.Clear(); crimes.Clear(); Toast.Show = said.Add; Sfx.Flat = (id, v) => heard.Add(id);
        Health.Restore(); Wanted.Set(0); Crime.Happened += Note;
    }
    void Note(CrimeKind k, Vector3 p, ICar c) => crimes.Add(k);

    [TearDown]
    public void Clean()
    {
        Crime.Happened -= Note; Toast.Show = null; Sfx.Flat = null; GameInput.Touch.Release();
        if (world) Object.DestroyImmediate(world);
        foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        DayClock.Set(hour); Wallet.Pay(Wallet.Money, "sinov"); if (long.TryParse(som, out long m)) Wallet.Add(m, "sinov");
        if (string.IsNullOrEmpty(book)) PlayerPrefs.DeleteKey("race.sinov"); else PlayerPrefs.SetString("race.sinov", book);
        Radar.Gps.Clear(); Game.ShowMenu(null); Time.captureDeltaTime = 0f;
    }

    static RacePlan Plan(float police = 0f, bool early = false) => new RacePlan { id = "sinov", name = "Sinov", text = "", through = Races.Of("xiyobon").through, laps = 1, fee = 1000000, prize = 6000000, skill = 0.8f, police = police, early = early, ease = 0.18f };

    void Make(string id)
    {
        Time.captureDeltaTime = 1f / 25f; world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform); floor.transform.localScale = new Vector3(2400f, 1f, 2400f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = new Vector3(0f, 300f, 0f); cam.transform.rotation = Quaternion.Euler(-80f, 0f, 0f);
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = Streets(); root.SetActive(true);
        world.AddComponent<SignalController>();
        if (!shop) { shop = ScriptableObject.CreateInstance<CarCatalog>(); shop.hideFlags = HideFlags.HideAndDontSave; shop.cars = System.Array.ConvertAll(new[] { "nexia2", "cobalt", "lacetti", "gentra", "spark" }, Spec); }
        traffic = world.AddComponent<TrafficManager>(); traffic.count = 1; traffic.parked = 0; traffic.Seed = 11; traffic.catalog = new List<CarSpec> { shop.cars[4] };
        hero = new GameObject("Hero").transform; hero.SetParent(world.transform); hero.position = new Vector3(6f, 0f, 90f);
        var spec = Spec(id); car = Object.Instantiate(spec.prefab, hero.position, Quaternion.identity).GetComponent<CarController>(); car.gameObject.SetActive(true); car.Simulated = true;
        hands = new PlayerDriver(); car.Driver = hands;
        var g = new GameObject("StreetRace"); g.transform.SetParent(world.transform); race = g.AddComponent<StreetRace>(); race.catalog = shop; race.hands = hands; race.others = 4;
        Game.Drive(car);
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }
    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }
    List<ICar> All() { var l = new List<ICar>(); foreach (var r in race.field) l.Add(r.car); l.Add(car); return l; }

    IEnumerator ToTheStart() { for (float t = 0f; t < 8f && race.Now != StreetRace.Stage.Race; t += Time.deltaTime) yield return null; Assert.AreEqual(StreetRace.Stage.Race, race.Now); }

    [UnityTest]
    public IEnumerator EverybodyStandsUntilTheLastBeep()
    {
        Make("nexia2"); yield return Wait(0.3f);
        long money = Wallet.Money; var plan = Plan(); Assert.IsNull(StreetRace.NoStart(plan)); Assert.IsFalse(StreetRace.Busy);
        Assert.IsTrue(race.Begin(plan, 1f)); Assert.IsTrue(StreetRace.Busy);
        Assert.AreEqual(money - plan.fee, Wallet.Money, "the fee"); Assert.AreEqual(4, race.field.Count); Assert.AreEqual(StreetRace.Stage.Grid, race.Now);
        GameInput.Touch.throttle = 1f; yield return Wait(0.6f);
        var cars = All(); var at = new List<Vector3>(); foreach (var c in cars) at.Add(c.transform.position);
        for (int i = 0; i < cars.Count; i++) for (int k = 0; k < i; k++) Assert.Greater(Flat(at[i], at[k]), 3.6f, "nobody stands inside another car");
        for (int i = 0; i < cars.Count; i++) { race.Run.course.Anywhere(at[i], out float side); int n = race.Run.course.Near(race.Run.course.Anywhere(at[i], out side)); Assert.Less(Vector3.Angle(cars[i].transform.forward, race.Run.course.way[n]), 8f, "looks along the street"); }
        Assert.AreEqual(5, race.Run.Me.place, "he starts as the last one");
        yield return Wait(3.3f);
        Assert.AreEqual(StreetRace.Stage.Count, race.Now); Assert.Greater(race.Left, 0f);
        for (int i = 0; i < cars.Count; i++) Assert.Less(Flat(at[i], cars[i].transform.position), 0.2f, cars[i].transform.name + " waits");
        yield return Wait(0.9f);
        Assert.AreEqual(StreetRace.Stage.Race, race.Now); Assert.AreEqual("race_beep race_beep race_beep race_go", string.Join(" ", heard));
        yield return Wait(3f);
        for (int i = 0; i < cars.Count; i++) Assert.Greater(Flat(at[i], cars[i].transform.position), 8f, cars[i].transform.name + " drives");
        Assert.IsTrue(Radar.Gps.Active, "the way is on the radar");
    }

    [UnityTest, Timeout(600000)]
    public IEnumerator FromTheStartToTheMoney()
    {
        Make("cobalt"); yield return Wait(0.3f);
        long money = Wallet.Money; var plan = Plan(); StreetRace.Outcome came = null; int calls = 0; race.Arrived = o => { came = o; calls++; };
        Assert.IsTrue(race.Begin(plan)); Assert.AreNotEqual(1, traffic.count, "less traffic"); yield return ToTheStart();
        hands.auto = new RaceDriver("", race.Run.course, car.Spec, 1f, race.Run.Me.metres) { go = true };
        int gates = race.Run.gates.Length;
        for (float t = 0f; t < 150f && came == null && race.Now != StreetRace.Stage.Off; t += Time.deltaTime) yield return null;
        Assert.IsNotNull(came, $"he arrives; he is at {race.Run?.Me.metres:0} of {race.Run?.Finish:0} m, {string.Join("; ", said)}"); Assert.AreEqual(StreetRace.Stage.Over, race.Now);
        Assert.AreEqual(gates - 1, heard.FindAll(h => h == "race_gate").Count, "every gate");
        Assert.AreEqual(5, came.rows.Length); var names = new HashSet<string>(); int me = 0;
        for (int i = 0; i < 5; i++) { var r = came.rows[i]; Assert.AreEqual(i + 1, r.place); names.Add(r.name); if (r.me) { me++; Assert.AreEqual(came.place, r.place); Assert.AreEqual(came.time, r.time, 0.01f); } if (i > 0 && r.time > 0f) Assert.GreaterOrEqual(r.time, came.rows[i - 1].time - 0.01f, "the later places need longer"); }
        Assert.AreEqual(1, me); Assert.AreEqual(5, names.Count);
        Assert.AreEqual(RaceRun.Prize(plan, came.place), came.won); Assert.AreEqual(money - plan.fee + came.won, Wallet.Money); Assert.IsTrue(came.record);
        Assert.IsTrue(RaceBook.Best("sinov", out int place, out float time)); Assert.AreEqual(came.place, place); Assert.AreEqual(came.time, time, 0.01f);
        yield return Wait(4f);
        Assert.AreEqual(1, calls, "told once"); Assert.Greater(car.SpeedKmh, 15f, "he rolls on behind the page"); Assert.Less(car.SpeedKmh, 75f);
        race.Leave(null);
        Assert.AreEqual(StreetRace.Stage.Off, race.Now); Assert.IsNull(hands.auto); Assert.AreEqual(1, traffic.count, "the traffic is back"); Assert.IsFalse(Radar.Gps.Active);
        car.Teleport(new Vector3(-700f, 0.1f, -830f), Quaternion.identity); yield return Wait(1.2f);
        Assert.AreEqual(0, Racers(), "the others are gone");
    }

    static int Racers() { int n = 0; foreach (var c in CarRegistry.All) if (c.Alive() && c.transform.name.StartsWith("Racer")) n++; return n; }

    [UnityTest]
    public IEnumerator WhoGetsOutIsOut()
    {
        Make("nexia2"); yield return Wait(0.2f); Assert.IsTrue(race.Begin(Plan())); yield return ToTheStart(); yield return Wait(1f);
        hero.position = car.transform.position + Vector3.right * 3f; Game.Walk(hero); car.Driver = null; yield return Wait(0.2f);
        Assert.AreEqual(StreetRace.Stage.Off, race.Now); Assert.IsFalse(hands.hold); Assert.AreEqual(0, race.field.Count); Assert.AreEqual("Mashinadan tushdingiz, poyga tugadi", said[said.Count - 1]);
        Assert.AreEqual(4, Racers(), "the others are still on the street"); yield return Wait(2f);
        bool moving = false; foreach (var c in CarRegistry.All) moving |= c.Alive() && c.transform.name.StartsWith("Racer") && c.SpeedKmh > 20f; Assert.IsTrue(moving, "they drive on");
    }

    [UnityTest]
    public IEnumerator NobodyRacesByDayOrHunted()
    {
        Make("nexia2"); yield return Wait(0.2f); var plan = Plan();
        DayClock.Set(12f); Assert.AreEqual("Poygalar kechasi o‘tadi", StreetRace.NoStart(plan)); Assert.IsFalse(race.Begin(plan)); DayClock.Set(2f); Assert.IsNull(StreetRace.NoStart(plan));
        Wanted.Set(1); Assert.AreEqual("Avval posbonlardan qutuling", StreetRace.NoStart(plan)); Wanted.Set(0);
        long all = Wallet.Money; Wallet.Pay(all, "sinov"); Assert.AreEqual("Pul yetmaydi", StreetRace.NoStart(plan)); Assert.IsFalse(race.Begin(plan)); Wallet.Add(all, "sinov");
        Game.Walk(hero); Assert.AreEqual("Poygaga mashinada keling", StreetRace.NoStart(plan)); Assert.AreEqual(all, Wallet.Money);
    }

    [UnityTest]
    public IEnumerator TheButtonBringsHimBackToTheCourse()
    {
        Make("nexia2"); yield return Wait(0.2f); Assert.IsFalse(race.PutBack(), "no race"); Assert.IsTrue(race.Begin(Plan())); yield return ToTheStart(); yield return Wait(0.5f);
        car.Teleport(car.transform.position + Vector3.right * 90f, Quaternion.Euler(0f, 120f, 0f)); yield return Wait(1f);
        Assert.Greater(race.Run.Lost, 0.5f); Assert.IsTrue(race.PutBack()); yield return Wait(0.3f);
        float s = race.Run.course.Anywhere(car.transform.position, out float side); Assert.Less(Mathf.Abs(side), 7f); Assert.AreEqual(0f, race.Run.Lost); Assert.Less(Vector3.Angle(car.transform.forward, race.Run.course.way[race.Run.course.Near(s)]), 15f);
        for (float t = 0f; t < 1f; t += Time.deltaTime) yield return null;
        car.Teleport(car.transform.position + Vector3.right * 90f, Quaternion.identity); yield return Wait(RaceRun.Patience + 1.5f);
        Assert.AreEqual(StreetRace.Stage.Off, race.Now, "too long away"); StringAssert.Contains("Yo‘ldan chiqib", said[said.Count - 1]);
    }

    [UnityTest]
    public IEnumerator ThePoliceComeDuringOrAfterTheRace([Values(true, false)] bool early)
    {
        Make("nexia2"); yield return Wait(0.2f); Assert.IsTrue(race.Begin(Plan(1f, early))); yield return ToTheStart();
        hands.auto = new RaceDriver("", race.Run.course, car.Spec, 1f, race.Run.Me.metres) { go = true };
        bool came = false; race.Arrived = o => came = true;
        for (float t = 0f; t < 150f && !came && race.Now != StreetRace.Stage.Off; t += Time.deltaTime) yield return null;
        Assert.IsTrue(came); int during = crimes.FindAll(k => k == CrimeKind.StreetRace).Count; Assert.AreEqual(early ? 1 : 0, during);
        race.Leave(null); yield return Wait(3f); Assert.AreEqual(1, crimes.FindAll(k => k == CrimeKind.StreetRace).Count); Assert.IsTrue(said.Contains(early ? "Kimdir posbonlarni chaqirdi!" : "Posbonlar! Tarqaling!"));
    }

    [UnityTest]
    public IEnumerator AWreckIsOutAndStaysInTheCity()
    {
        Make("nexia2"); yield return Wait(0.2f); Assert.IsTrue(race.Begin(Plan())); yield return ToTheStart(); yield return Wait(2f);
        var r = race.field[1]; var wreck = r.car; CarDamage.Of(wreck).Explode(); yield return Wait(0.3f);
        Assert.IsTrue(r.racer.gone); Assert.AreEqual(3, race.field.Count); Assert.AreEqual(5, race.Run.all.Count, "he is still in the list"); Assert.AreEqual(5, r.racer.place);
        race.Clear(); yield return null; Assert.IsTrue(wreck.Alive(), "the wreck belongs to the traffic now"); Assert.AreEqual(1, Racers());
    }
}
