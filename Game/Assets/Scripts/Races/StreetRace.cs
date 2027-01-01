using System;
using System.Collections.Generic;
using UnityEngine;
using Random = UnityEngine.Random;

/// A street race from the line-up to the prize: puts the cars on the grid, counts down, tells everybody when to go, pays, and sometimes brings the
/// police. Who is where and who wins: RaceRun. The way: RaceCourse. The others: RaceDriver. Lights on the road: RaceGates. Screen: RaceHud, Menus.
[DefaultExecutionOrder(-40)]
public class StreetRace : MonoBehaviour
{
    public static StreetRace Instance { get; private set; }
    /// A race is on, or its result is on the screen: no other race, no shops.
    public static bool Busy => Instance && Instance.Now != Stage.Off;

    public CarCatalog catalog;                 // the cars the others may have
    public Material glow;                      // the gates of light
    public PlayerDriver hands;                 // holds the player's car at the line, and drives it when he has arrived
    public int others = -1;                    // how many, -1 = from the quality
    public bool quiet;                         // nobody calls the police: for films

    public enum Stage : byte { Off, Grid, Count, Race, Over }
    public Stage Now { get; private set; }
    public RacePlan Plan { get; private set; }
    public RaceRun Run { get; private set; }
    /// Seconds until the start while everybody stands there.
    public float Left { get; private set; }
    public event Action Changed;               // another stage

    public class Row { public int place; public string name, car; public float time; public bool me; }
    public class Outcome { public RacePlan plan; public int place; public float time; public long won; public bool record; public Row[] rows; }
    public Outcome Result { get; private set; }
    /// The player has arrived: show him what came out.
    public Action<Outcome> Arrived;

    public class Rival
    {
        public ICar car; public RaceDriver driver; public RaceRun.Racer racer;
        internal LOD[] full; internal float flat;            // the whole model, for the day he sits in it; seconds on the roof or stuck
    }
    public readonly List<Rival> field = new List<Rival>(5);
    readonly List<Rival> leaving = new List<Rival>(8);

    const float Counts = 3.4f, PageAfter = 1.6f;             // seconds from the light to the start; from the finish to the page
    readonly Dictionary<string, RaceCourse> courses = new Dictionary<string, RaceCourse>();
    RoadNetwork from; LaneRoute routes;
    RaceGates gates;
    ICar car;
    float dark, pageIn, callAt, scatter, nextLook; int beeps, usual = -1, shownGate = -1;

    void Awake() { Instance = this; Game.PlayerCarChanged += OnCar; }
    void OnDestroy() { Game.PlayerCarChanged -= OnCar; if (Instance == this) Instance = null; }

    // ------------------------------------------------------------------ before the start
    /// Made when it is needed for the first time. null = this city has no such streets.
    public RaceCourse Course(RacePlan p)
    {
        if (from != Game.Roads) { courses.Clear(); from = Game.Roads; routes = from ? new LaneRoute(from) : null; }
        if (!from) return null;
        if (!courses.TryGetValue(p.id, out var c)) courses[p.id] = c = RaceCourse.Make(from, routes, p.through, p.laps > 0);
        return c;
    }

    /// Why he can't drive this race now, for the button. null = he can.
    public static string NoStart(RacePlan p)
    {
        if (Game.Mode != PlayerMode.Driving || !Game.PlayerCar.Alive()) return "Poygaga mashinada keling";
        if (Wanted.Stars > 0) return "Avval posbonlardan qutuling";
        if (!Races.Open(DayClock.Hour)) return "Poygalar kechasi o‘tadi";
        return Wallet.Money < p.fee ? "Pul yetmaydi" : null;
    }

    /// He pays, and everybody stands at the line. darkness = seconds until he can see again.
    public bool Begin(RacePlan p, float darkness = 0f)
    {
        var course = Course(p);
        if (course == null || NoStart(p) != null || !Wallet.Pay(p.fee, "Poyga: " + p.name)) return false;
        Clear(true);
        car = Game.PlayerCar; Plan = p; Run = new RaceRun(p, course); Result = null;
        var rnd = new System.Random(Random.Range(0, int.MaxValue)); int n = others >= 0 ? others : Quality.Tier == QualityTier.Low ? 3 : 4;

        var traffic = TrafficManager.Instance; Vector3 start = course.Point(RaceRun.Line - 16f);
        if (traffic) { usual = traffic.count; traffic.count = Mathf.Max(2, Mathf.RoundToInt(Quality.Now.trafficCars * DayClock.Cars * 0.4f)); traffic.ClearAround(start, 48f, true); }

        var cars = RaceField.Pick(catalog ? catalog.cars : new CarSpec[0], car.Spec, n, rnd); var names = RaceField.Call(cars.Count, rnd);
        for (int k = 0; k < cars.Count; k++) field.Add(NewRival(cars[k], names[k], k));
        Stand(car, cars.Count, out float metres); Run.Add("Siz", car.Spec, metres, true);
        hands.hold = true; hands.auto = null; Radar.Gps.Clear();
        callAt = quiet || Random.value >= p.police ? -1f : p.early ? Run.Finish * Random.Range(0.35f, 0.75f) : float.MaxValue;      // -1 = nobody calls, MaxValue = after the race
        dark = darkness; Left = Counts; beeps = 0; shownGate = -1; scatter = -1f;
        if (!gates) gates = RaceGates.Make(transform, glow);
        gates.Show(Run);
        Go(Stage.Grid); return true;
    }

    Rival NewRival(CarSpec spec, string name, int place)
    {
        var go = Instantiate(spec.prefab); go.name = "Racer " + name; var r = new Rival { car = go.GetComponent<ICar>() };
        if (spec.paints.Length > 0) r.car.Rig.SetPaint(spec.paints[Random.Range(0, spec.paints.Length)]);
        Light(r); go.SetActive(true); r.car.Simulated = true;
        Stand(r.car, place, out float metres);
        r.driver = new RaceDriver(name, Run.course, spec, Plan.skill, metres); r.racer = Run.Add(name, spec, metres); r.car.Driver = r.driver;
        r.car.Rig.SetLamps(Lamps.Head | Lamps.Tail);
        if (TrafficManager.Instance) TrafficManager.Instance.others.Add(r.car);
        return r;
    }

    void Stand(ICar c, int place, out float metres)
    {
        metres = RaceRun.Grid(Run.course, place, out float side); c.Teleport(Run.course.Point(metres, side), Quaternion.LookRotation(Run.course.way[Run.course.Near(metres)]));
    }

    /// Nobody looks into a racer's car: without the seats and the see-through windows, like the other cars of the city.
    static void Light(Rival r)
    {
        var lod = r.car.Rig ? r.car.Rig.lod : null; if (!lod) return;
        var all = lod.GetLODs(); if (all.Length < 3) return;
        var less = new LOD[all.Length - 1]; Array.Copy(all, 1, less, 0, less.Length); r.full = all; Show(r, less, false);
    }

    static void Show(Rival r, LOD[] lods, bool inside)
    {
        r.car.Rig.lod.SetLODs(lods);
        foreach (var x in r.full[0].renderers)
        {
            bool also = false; for (int i = 1; i < r.full.Length; i++) also |= Array.IndexOf(r.full[i].renderers, x) >= 0;
            if (x && !also) x.enabled = inside;
        }
    }

    void Go(Stage s) { Now = s; Changed?.Invoke(); }

    // ------------------------------------------------------------------ while it runs
    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        if (leaving.Count > 0) Farewell(dt);
        if (scatter > 0f && (scatter -= dt) <= 0f) { Toast.Say("Posbonlar! Tarqaling!"); Crime.Report(CrimeKind.StreetRace, Game.Focus.position, Game.PlayerCar); }
        switch (Now)
        {
            case Stage.Grid: if ((dark -= dt) <= 0f) Go(Stage.Count); break;
            case Stage.Count: CountDown(dt); break;
            case Stage.Race: case Stage.Over: Watch(dt); break;
        }
    }

    void CountDown(float dt)
    {
        Left -= dt; int want = Left > 3f ? 0 : 3 - Mathf.FloorToInt(Left);                     // 3, 2, 1
        if (Left > 0f) { if (want > beeps) { beeps = want; Sfx.Play2D("race_beep"); } return; }
        Sfx.Play2D("race_go"); hands.hold = false; Left = 0f;
        foreach (var r in field) r.driver.go = true;
        Run.Go(); Go(Stage.Race);
    }

    void Watch(float dt)
    {
        for (int i = field.Count - 1; i >= 0; i--)
        {
            var r = field[i];
            if (!r.car.Alive() || r.car.Driver != r.driver) { r.racer.gone = true; Forget(r); field.RemoveAt(i); continue; }      // burnt out: a wreck of the city now
            r.racer.metres = r.driver.Metres; r.driver.hurry = Run.Hurry(r.racer); r.driver.home = r.racer.Home; Mind(r, dt);
        }
        if (!car.Alive()) { Leave(null); return; }
        Run.Step(dt, car.transform.position, car.Body.linearVelocity);
        if (Now == Stage.Over) { if (pageIn > 0f && (pageIn -= dt) <= 0f) Arrived?.Invoke(Result); return; }
        if (Run.Me.gone) { Leave("Yo‘ldan chiqib ketdingiz, poyga siz uchun tugadi"); return; }
        if (Run.Me.Home) { Finish(); return; }
        if (Run.Next != shownGate) { if (shownGate >= 0) Sfx.Play2D("race_gate", 0.7f); shownGate = Run.Next; gates.Show(Run); }
        if (callAt > 0f && Run.Me.metres > callAt) { callAt = -1f; Toast.Say("Kimdir posbonlarni chaqirdi!"); Crime.Report(CrimeKind.StreetRace, car.transform.position, car); }
        if (Time.time >= nextLook) { nextLook = Time.time + 0.5f; Line(); }
    }

    /// The way on the radar: the next kilometre of the course.
    void Line()
    {
        var c = Run.course; var g = Radar.Gps; g.path.Clear(); float end = Mathf.Min(Run.Finish, Run.Me.metres + 1000f);
        for (float s = Run.Me.metres; s < end; s += s < Run.Me.metres + 200f ? 6f : 14f) g.path.Add(c.Point(s));
        g.path.Add(c.Point(end)); g.Follow(c.Point(Run.Finish), Run.Finish - Run.Me.metres);
    }

    /// Somebody who lies on his roof or can't get on comes back to the road when nobody looks, else he is out.
    void Mind(Rival r, float dt)
    {
        if (r.racer.gone || r.racer.Home) return;
        if (r.car is CarController k && k.WheelsOff != 0) { GiveUp(r); return; }
        var t = r.car.transform; bool bad = t.up.y < 0.4f || r.driver.Held > 5f || Mathf.Abs(r.driver.Side) > 25f || t.position.y < Run.course.at[Run.course.Near(r.racer.metres)].y - 6f;
        r.flat = bad ? r.flat + dt : 0f; if (r.flat < 1f) return;
        Vector3 to = Run.course.Point(r.racer.metres);
        if (!Seen(t.position) && !Seen(to) && Free(to, r.car)) { r.flat = 0f; r.driver.Move(r.racer.metres); r.car.Teleport(to, Quaternion.LookRotation(Run.course.way[Run.course.Near(r.racer.metres)])); if (r.car is CarController own) own.Roll(t.forward * 9f); }
        else if (r.flat > 14f) GiveUp(r);
    }

    static void GiveUp(Rival r) { r.racer.gone = true; r.driver.go = false; if (r.car.Rig) r.car.Rig.SetLamps(Lamps.Left | Lamps.Right | Lamps.Tail); }

    static bool Seen(Vector3 p) => TrafficManager.Instance && TrafficManager.Instance.Seen(p);
    static bool Free(Vector3 p, ICar but) { foreach (var c in CarRegistry.All) if (c != but && c.Alive() && (c.transform.position - p).sqrMagnitude < 49f) return false; return true; }

    /// The button that puts his car back on the street: here it goes back to the course. false = no race.
    public bool PutBack()
    {
        if (Now != Stage.Race) return false;
        float s = Run.Me.metres; int i = Run.course.Near(s); float side = Run.course.right[i] * 0.6f; if (!Free(Run.course.Point(s, side), car)) side = -Run.course.left[i] * 0.6f;
        Vector3 p = Run.course.Point(s, side); if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(p, 7f, true);
        car.Teleport(p, Quaternion.LookRotation(Run.course.way[i])); return true;
    }

    // ------------------------------------------------------------------ the end
    void Finish()
    {
        var me = Run.Me; long won = RaceRun.Prize(Plan, me.place); var rows = new Row[Run.all.Count];
        for (int i = 0; i < rows.Length; i++) { var r = Run.all[i]; rows[i] = new Row { place = i + 1, name = r.name, car = r.car.displayName, time = Run.Expected(r), me = r.player }; }
        Result = new Outcome { plan = Plan, place = me.place, time = me.time, won = won, rows = rows, record = RaceBook.Note(Plan.id, me.place, me.time) };
        if (won > 0) Wallet.Add(won, $"Poyga: {me.place}-o‘rin");
        Sfx.Play2D(me.place <= 3 ? "race_won" : "race_lost"); gates.Hide(); Radar.Gps.Clear();
        hands.auto = new RaceDriver("", Run.course, car.Spec, 0.6f, me.metres) { go = true, home = true };
        pageIn = PageAfter; Go(Stage.Over);
    }

    /// He has seen the result, gives up, or something happened to him. The others drive on and away.
    public void Leave(string word)
    {
        if (Now == Stage.Off) return;
        bool over = Now == Stage.Over, hunted = over && callAt == float.MaxValue; Free();
        foreach (var r in field) { r.driver.go = !r.racer.gone; r.driver.home = true; leaving.Add(r); }
        field.Clear(); if (hunted) scatter = 2.5f;
        if (word != null) Toast.Say(word);
        Go(Stage.Off);
    }

    void Free()
    {
        if (hands != null) { hands.hold = false; hands.auto = null; }
        if (gates) gates.Hide(); Radar.Gps.Clear();
        if (TrafficManager.Instance && Now != Stage.Off) TrafficManager.Instance.count = usual;
        car = null; callAt = -1f; pageIn = 0f;
    }

    /// Everybody away at once, for the menu and before the next race. Nobody may see it.
    public void Clear(bool again = false)
    {
        bool on = Now != Stage.Off; Free(); scatter = -1f;
        leaving.AddRange(field); field.Clear(); foreach (var r in leaving) Remove(r); leaving.Clear();
        Now = Stage.Off; if (on && !again) Changed?.Invoke();
    }

    static void Forget(Rival r) { if (TrafficManager.Instance) TrafficManager.Instance.others.Remove(r.car); }
    static void Remove(Rival r)
    {
        Forget(r); if (r.car.Alive() && r.car.Driver == r.driver && !ReferenceEquals(r.car, Game.PlayerCar)) Destroy(r.car.transform.gameObject);
    }

    float nextFarewell;
    void Farewell(float dt)
    {
        if (Time.time < nextFarewell) return;
        nextFarewell = Time.time + 0.4f;
        for (int i = leaving.Count - 1; i >= 0; i--)
        {
            var r = leaving[i]; float d = r.car.Alive() && Game.Focus ? Vector3.Distance(r.car.transform.position, Game.Focus.position) : 999f;
            if (d > 350f || d > 55f && !Seen(r.car.transform.position)) { Remove(r); leaving.RemoveAt(i); }
        }
    }

    /// He took the car of a racer: it is a whole car again, and nobody takes it away from under him. Or he got out of his own.
    void OnCar(ICar c)
    {
        foreach (var l in new[] { field, leaving })
            for (int i = l.Count - 1; i >= 0; i--)
                if (c != null && l[i].car == c) { if (l[i].full != null) Show(l[i], l[i].full, true); l[i].racer.gone = true; Forget(l[i]); l.RemoveAt(i); }
        if (Now != Stage.Off && c != car) Leave(Game.Mode == PlayerMode.Menu ? null : "Mashinadan tushdingiz, poyga tugadi");
    }
}
