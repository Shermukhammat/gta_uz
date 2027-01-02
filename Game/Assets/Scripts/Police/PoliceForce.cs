using System.Collections.Generic;
using UnityEngine;

/// Listens for crimes, gives and takes the wanted stars, sends police cars and officers and arrests the player. What no officer saw himself
/// the police only know when somebody has told them on the phone (PoliceCall). One object in the scene, filled in by GameBuilder.
/// An invented city police: no real badges or names.
[DefaultExecutionOrder(-60)]
public partial class PoliceForce : MonoBehaviour
{
    public CarSpec carSpec;
    public Color paint = new Color(0.035f, 0.075f, 0.22f);
    public GameObject lightBar, officer;
    public WeaponSpec pistol, smg;
    public AudioClip siren;

    /// Trouble needed for each star.
    public static readonly float[] Steps = { 10f, 40f, 90f, 160f, 260f };
    const float SeeFar = 85f;

    readonly List<PoliceCar> cars = new List<PoliceCar>(4), spareCars = new List<PoliceCar>(4);
    readonly List<Officer> officers = new List<Officer>(8), spare = new List<Officer>(8);
    readonly List<int> lanes = new List<int>(128);
    LaneRoute routes; RoadNetwork routesOf;
    Camera cam;
    float trouble, hidden, nextThink, nextCar, nextOut;
    int starsBefore;
    Vector3 lastSeen; bool known;
    readonly PoliceCall call = new PoliceCall();
    readonly List<PedestrianManager.Seer> seers = new List<PedestrianManager.Seer>(4);
    float rumour, since; int scares;                     // trouble people saw that was not worth a call; when the first star came; how often the caller ran away

    public int Cars => cars.Count;
    public int Officers { get { int n = 0; foreach (var o in officers) if (!o.IsDown) n++; return n; } }

    public static PoliceForce Instance { get; private set; }
    void Awake() { Instance = this; Crime.Happened += OnCrime; call.Ask = who => PedestrianManager.Instance && who is PedestrianManager.Seer s ? PedestrianManager.Instance.MoodOf(s) : PoliceCall.Mood.Gone; }
    void OnDestroy() { Crime.Happened -= OnCrime; Witness.Hide(); Squad.Cars.Clear(); HotPlates.Here = null; if (Instance == this) Instance = null; }

    /// He is on the phone with them, or will be.
    public bool Hears(PedestrianManager.Seer who) => call.Now != PoliceCall.Stage.None && ReferenceEquals(call.Caller, who);

    /// He has got his car back: he does not call them any more.
    public void Settled(PedestrianManager.Seer who) { if (who != null) call.Forget(who); }

    /// It is over (he was at the station or in the hospital): nobody tells them old things any more.
    public void Quiet() { call.Stop(); numbers.Clear(); rumour = trouble = 0f; scares = 0; Witness.Hide(); }

    // ======================================================================== the stars
    public static float Weight(CrimeKind k) => k switch { CrimeKind.ShotsFired => 3f, CrimeKind.HurtPerson => 14f, CrimeKind.StoleCar => 12f, CrimeKind.BrokeIn => 12f, CrimeKind.HitPoliceCar => 14f, CrimeKind.StreetRace => 42f, _ => 26f };

    public static int StarsFor(float trouble)
    {
        int n = 0;
        foreach (float s in Steps) if (trouble >= s) n++;
        return n;
    }

    void OnCrime(CrimeKind kind, Vector3 where, ICar car)
    {
        if (Game.Mode == PlayerMode.Menu || Health.Down) return;
        bool alarm = kind == CrimeKind.BrokeIn && CarAlarm.Rings(car), loud = kind == CrimeKind.ShotsFired || alarm;
        string number = (kind == CrimeKind.StoleCar || kind == CrimeKind.BrokeIn) && car.Alive() ? CarPapers.Number(car) : null;
        // They were there themselves. (A street race: somebody at a window has called them before.)
        if (kind == CrimeKind.HitPoliceCar || kind == CrimeKind.HurtOfficer || kind == CrimeKind.StreetRace || PoliceSee(where, loud)) { Note(number); Know(Weight(kind), where, kind == CrimeKind.HurtOfficer ? 2 : 0, 1.5f); return; }
        var people = PedestrianManager.Instance; if (!people) return;
        people.Seers(where, alarm ? 55f : loud ? 70f : 45f, loud, seers);
        if (Crime.Victim is PedestrianManager.Seer him && him.Here && !seers.Contains(him)) seers.Insert(0, him);
        if (seers.Count == 0) return;                                                     // nobody saw it: nobody knows
        if (Wanted.Stars > 0) { Note(number); Know(Weight(kind), where, 0, 1.5f); return; }             // they look for him already: people only have to shout it
        bool calls = call.Now != PoliceCall.Stage.None;
        if (!calls) { rumour += Weight(kind); if (StarsFor(rumour) == 0) return; }
        var first = seers[0]; foreach (var s in seers) if (people.MoodOf(s) == PoliceCall.Mood.Fine) { first = s; break; }
        call.Saw(first, calls ? Weight(kind) : rumour, where, Random.Range(1f, 2.2f), Random.Range(4f, 6.5f));
        foreach (var s in seers) call.Also(s);
        Note(number);
        if (!calls) { rumour = 0f; scares = 0; }
    }

    /// The police know it now. until = seconds before the first car sets out.
    void Know(float weight, Vector3 where, int least, float until)
    {
        if (call.Now != PoliceCall.Stage.None) { weight += call.Trouble; call.Stop(); }
        foreach (string n in numbers) HotPlates.Told(n);
        numbers.Clear();
        if (Wanted.Stars > 0) trouble = Mathf.Max(trouble, Steps[Wanted.Stars - 1]);
        trouble = Mathf.Min(trouble + weight, Steps[4] + 60f);
        int stars = Mathf.Max(StarsFor(trouble), least);
        if (stars > Wanted.Stars) { if (Wanted.Stars == 0) { Sfx.Play2D("wanted"); since = Time.time; nextCar = Time.time + until; } Wanted.Set(stars); }
        lastSeen = where; known = true; hidden = 0f;
    }

    bool PoliceSee(Vector3 where, bool loud)
    {
        foreach (var o in officers) if (o && !o.IsDown && Near(o.transform.position, where, 80f, loud)) return true;
        foreach (var c in cars) if (c && c.aboard > 0 && Near(c.transform.position, where, loud ? 80f : 60f, loud)) return true;
        foreach (var c in beat) if (c && Near(c.transform.position, where, loud ? 80f : 60f, loud)) return true;
        return false;
    }

    static bool Near(Vector3 eye, Vector3 there, float far, bool heard) => (eye - there).sqrMagnitude < far * far && (heard || !Physics.Linecast(eye + Vector3.up * 1.4f, there + Vector3.up * 1.2f, 1 << Layers.Building, QueryTriggerInteraction.Ignore));

    /// The one who saw it: he stares, he phones, he runs away when the hero comes close, and in the end the police know it.
    void Listen(float dt)
    {
        var people = PedestrianManager.Instance;
        if (call.Now == PoliceCall.Stage.None || !people || Health.Down) { call.Stop(); numbers.Clear(); rumour = Mathf.MoveTowards(rumour, 0f, dt * 0.5f); Witness.Hide(); return; }
        if (call.Caller is PedestrianManager.Seer near && Game.Mode == PlayerMode.OnFoot && call.Ask(near) == PoliceCall.Mood.Fine && (near.At - Game.Focus.position).sqrMagnitude < 2.6f * 2.6f)
        {
            people.Chase(near, Game.Focus.position, 5f);
            if (++scares >= 2) { scares = 0; call.Drop(); }
        }
        bool told = false; var before = call.Now; var who = call.Caller;
        if (call.Now != PoliceCall.Stage.None && call.Step(dt)) told = true;
        if (told) { Know(call.Trouble, call.Where, 0, Random.Range(4f, 7f)); Witness.Hide(); return; }
        if (!(call.Caller is PedestrianManager.Seer s) || call.Ask(s) == PoliceCall.Mood.Gone) { Witness.Hide(); return; }
        bool phones = call.Now == PoliceCall.Stage.Phoning;
        people.Stare(s, (Game.Focus.position - s.At).sqrMagnitude < 3600f ? Game.Focus.position : call.Where, phones);
        Witness.Show(phones, call.Progress, s.Head);
        if (phones && (before != PoliceCall.Stage.Phoning || !ReferenceEquals(who, s))) Phone(s);
    }

    static void Phone(PedestrianManager.Seer s)
    {
        Toast.Say("Kimdir posbonlarga qo‘ng‘iroq qilyapti");
        PedestrianManager.Instance.Shout(s, Say.Call);
    }

    void Watch(float dt)
    {
        if (starsBefore > 0 && Wanted.Stars == 0) trouble = 0f;                       // paid for: the next small thing starts from zero again
        starsBefore = Wanted.Stars;
        if (Wanted.Stars == 0) { trouble = Mathf.MoveTowards(trouble, 0f, dt * 0.5f); hidden = 0f; known = false; if (Arrest.Progress > 0f) Arrest.Set(0f); return; }
        if (!known) { known = true; lastSeen = Game.Focus.position; }
        bool seen = false;
        Vector3 p = Game.Focus.position + Vector3.up * 1.3f;
        foreach (var o in officers) if (!o.IsDown && o.Sees) { seen = true; break; }
        if (!seen)
            foreach (var c in cars)
                if (c.aboard > 0 && !c.goingHome && (c.transform.position - p).sqrMagnitude < SeeFar * SeeFar && !Physics.Linecast(c.transform.position + Vector3.up * 1.4f, p, 1 << Layers.Building, QueryTriggerInteraction.Ignore)) { seen = true; break; }
        float giveUp = 16f + 8f * Wanted.Stars;
        // Before the first car is on its way nobody looks for him: that time does not count.
        if (seen) { hidden = 0f; lastSeen = Game.Focus.position; Recognise(Game.PlayerCar); } else if (cars.Count + officers.Count > 0 || Time.time > since + 16f) hidden += dt;
        Wanted.See(seen, hidden / giveUp);
        if (hidden >= giveUp) { trouble = 0f; Wanted.Set(0); blindUntil = Time.time + 10f; Toast.Say("Posbonlar sizni yo‘qotdi"); }
    }

    /// An officer beside a player who stands still, or beside his stopped car, for a moment: caught.
    void Seize(float dt)
    {
        bool still = Game.Mode == PlayerMode.OnFoot ? Game.FocusVelocity.magnitude < 2.2f : Game.PlayerCar.Alive() && Game.PlayerCar.SpeedKmh < 5f;
        bool close = false;
        float reach = Game.Mode == PlayerMode.OnFoot ? 2.2f : 3.2f;
        foreach (var o in officers) if (!o.IsDown && (o.transform.position - Game.Focus.position).sqrMagnitude < reach * reach) close = true;
        if (Wanted.Stars > 0 && still && close && !Health.Down) Arrest.Set(Arrest.Progress + dt / 2.6f);
        else if (Arrest.Progress > 0f) Arrest.Set(Arrest.Progress - dt / 1.5f);
    }

    // ======================================================================== cars and officers
    int MostCars => Quality.Tier == QualityTier.Low ? 1 : Quality.Tier == QualityTier.Medium ? 2 : 3;
    int WantedCarsNow => Wanted.Stars == 0 ? 0 : Mathf.Min(MostCars, Wanted.Stars < 2 ? 1 : Wanted.Stars < 4 ? 2 : 3);

    void Update()
    {
        if (!Game.Focus || !Game.Roads || Game.Paused) return;
        if (Game.Mode == PlayerMode.Menu) { if (cars.Count + officers.Count + beat.Count > 0) Clear(); trouble = rumour = 0f; call.Stop(); Witness.Hide(); return; }
        float dt = Time.deltaTime;
        if (!cam) cam = Camera.main;
        Seize(dt); Listen(dt);
        if (Time.time < nextThink) return;
        float since = 0.2f + Mathf.Min(0.2f, Time.time - nextThink); nextThink = Time.time + 0.2f;
        Watch(since); Dismiss();

        bool hunt = Wanted.Stars > 0;
        int coming = 0;
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var c = cars[i];
            if (!c || !c.car.Alive()) { cars.RemoveAt(i); continue; }
            var hurt = CarDamage.Of(c.car);
            if (c.car == Game.PlayerCar) { LetGo(c, false); continue; }                // the player took it
            if (hurt && hurt.Exploded) { LetGo(c, true); continue; }
            if (c.waits) { AtTheWheel(c, c.aboard == 2); c.Wail(false); continue; }
            c.goingHome = !hunt && c.aboard > 0 && Outside(c) == 0;
            AtTheWheel(c, c.aboard == 2 || c.goingHome);
            c.Wail(hunt);
            float d = Flat(c.transform.position - Game.Focus.position);
            bool lost = d > 260f || (d > 110f && (c.goingHome || Time.time - c.bornAt > 40f)) || (c.goingHome && d > 45f) || (!hunt && c.aboard == 0 && d > 60f)
                || (hunt && c.aboard == 2 && d > 50f && c.NoCloser > 5f);           // held up in traffic out of sight: another one comes from elsewhere
            if (lost && !Seen(c.transform.position, d)) { Store(c); continue; }
            if (hunt && c.aboard > 0) { coming++; if (c.Stopped && c.Away < 45f && Time.time > nextOut) StepOut(c); }
            else if (hunt && Outside(c) > 0) coming++;
        }
        for (int i = officers.Count - 1; i >= 0; i--)
        {
            var o = officers[i];
            if (!o) { officers.RemoveAt(i); continue; }
            float d = Flat(o.transform.position - Game.Focus.position);
            if (o.Back && o.home && cars.Contains(o.home)) { o.home.aboard++; Sfx.Play("door_close", o.transform.position + Vector3.up, 0.7f); Store(o); continue; }
            if (o.home && o.home.waits && !o.IsDown) continue;
            if (o.IsDown ? o.DownFor > 60f || (o.DownFor > 15f && !Seen(o.transform.position, d)) : d > 130f || (d > 40f && (!hunt || !o.home) && !Seen(o.transform.position, d))) Store(o);
        }
        if (hunt && coming < WantedCarsNow && cars.Count < MostCars + 1 && Time.time > nextCar) { nextCar = Time.time + (SendCar() ? 5f : 0.6f); }
        Beat(since, hunt);
    }

    static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    int Outside(PoliceCar c) { int n = 0; foreach (var o in officers) if (o.home == c && !o.IsDown) n++; return n; }

    bool Seen(Vector3 p, float distance)
    {
        if (!cam || distance > 230f) return false;
        Vector3 v = cam.WorldToViewportPoint(p + Vector3.up);
        if (v.z < -3f || v.z > 0f && (v.x < -0.1f || v.x > 1.1f)) return false;
        return !Physics.Linecast(cam.transform.position, p + Vector3.up * 1.5f, 1 << Layers.Building, QueryTriggerInteraction.Ignore);
    }

    /// A police car on a street out of sight, not too far from where the player was seen last.
    bool SendCar()
    {
        if (!carSpec || !carSpec.prefab) return false;
        var net = Game.Roads;
        if (routesOf != net) { routes = new LaneRoute(net); routesOf = net; }
        // People on the street tell which way he went: for the first seconds the cars still come to where he is now.
        net.LanesNear(hidden < 12f ? Game.Focus.position : lastSeen, 170f, lanes);
        if (lanes.Count == 0) return false;
        // Of a few places the one with the shortest way to him.
        Vector3 goal = hidden < 12f ? Game.Focus.position : lastSeen, bestAt = default, bestDir = default;
        float best = 420f;
        for (int t = 0, tried = 0; t < 30 && tried < 6; t++)
        {
            var l = net.lanes[lanes[Random.Range(0, lanes.Count)]];
            if (l.IsConnector || l.next.Length == 0 || l.length < 16f) continue;
            l.Sample(Random.Range(6f, l.length - 6f), out var p, out var dir);
            float d = Flat(p - Game.Focus.position);
            if (d < 75f || d > 190f || !Clear(p) || (Seen(p, d) && d < 170f)) continue;
            tried++;
            float m = PoliceCar.Route(routes, net, l.id, l.Project(p, out float at) < 1f ? at : 0f, goal, way);
            if (m >= 0f && m < best) { best = m; bestAt = p; bestDir = dir; }
        }
        if (best >= 420f) return false;
        var c = NewCar();
        c.transform.gameObject.SetActive(true);
        c.car.Simulated = true;
        c.car.Teleport(bestAt, Quaternion.LookRotation(bestDir));
        Hunt(c, bestDir * 11f);                                      // already on its way
        return true;
    }

    /// From now on it drives after him, as fast as this.
    void Hunt(PoliceCar c, Vector3 speed)
    {
        var net = Game.Roads;
        if (routesOf != net) { routes = new LaneRoute(net); routesOf = net; }
        if (c.car is CarController own) own.Roll(speed); else c.car.Body.linearVelocity = speed;
        c.enabled = true;
        c.Begin(routes, siren);
        c.car.Driver = c;
        CarController.Light(c.car, Lamps.Head | Lamps.Tail);
        cars.Add(c); AtTheWheel(c, true);
        if (TrafficManager.Instance) TrafficManager.Instance.others.Add(c.car);
    }
    static readonly List<int> way = new List<int>(64);

    static bool Clear(Vector3 p)
    {
        foreach (var c in CarRegistry.All) if (c.Alive() && (c.transform.position - p).sqrMagnitude < 100f) return false;
        return true;
    }

    PoliceCar NewCar()
    {
        if (spareCars.Count > 0) { var s = spareCars[spareCars.Count - 1]; spareCars.RemoveAt(spareCars.Count - 1); if (s) return s; }
        var go = Instantiate(carSpec.prefab); go.name = "Police car";
        var c = go.AddComponent<PoliceCar>();
        c.car = go.GetComponent<ICar>();
        CarPapers.Of(c.car).police = true;
        c.car.Rig.SetPaint(paint);
        if (lightBar)
        {
            var on = c.car.Rig.body ? c.car.Rig.body : go.transform;
            var bar = Instantiate(lightBar, on);
            bar.transform.position = go.transform.TransformPoint(new Vector3(0f, Roof(go, c.car.Rig), -0.05f));
            c.lights = bar.GetComponent<LightBar>();
        }
        c.street = new TrafficCar(c.car, carSpec) { home = Home, crew = officer ? officer.GetComponent<Person>() : null };
        return c;
    }

    /// Height of the roof in the middle of the car.
    static float Roof(GameObject go, CarRig rig)
    {
        Physics.SyncTransforms();
        float top = rig.bounds.max.y, best = -1f;
        foreach (var c in go.GetComponentsInChildren<Collider>())
            if (!c.isTrigger && c.Raycast(new Ray(go.transform.TransformPoint(new Vector3(0f, top + 1f, -0.05f)), -go.transform.up), out var hit, 2f)) best = Mathf.Max(best, go.transform.InverseTransformPoint(hit.point).y);
        return best > top * 0.8f ? Mathf.Min(best, top) : top;
    }

    void StepOut(PoliceCar c)
    {
        nextOut = Time.time + 0.45f; if (!officer) return;      // (a test street without officers)
        bool left = c.aboard == 2;
        Vector3 l = c.car.Rig.driverDoor; if (!left) l.x = -l.x;
        Vector3 at = c.transform.TransformPoint(l);
        if (Physics.CheckCapsule(at + Vector3.up * 0.6f, at + Vector3.up * 1.5f, 0.22f, (1 << Layers.Building) | (1 << Layers.Prop))) { l.x = -l.x; at = c.transform.TransformPoint(l); }
        if (Physics.Raycast(at + Vector3.up * 1.2f, Vector3.down, out var hit, 3f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) at = hit.point;
        Officer o = null;
        while (spare.Count > 0 && !o) { o = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1); }
        if (!o) o = Instantiate(officer).GetComponent<Officer>();
        c.aboard--; if (left) AtTheWheel(c, false);
        o.Begin(c, Wanted.Stars >= 4 && smg ? smg : pistol, at + Vector3.up * 0.03f, Game.Focus.position - at);
        officers.Add(o);
        Sfx.Play("door_open", at + Vector3.up, 0.8f);
    }

    void Store(Officer o) { officers.Remove(o); o.gameObject.SetActive(false); o.home = null; if (spare.Count < 6) spare.Add(o); else Destroy(o.gameObject); }

    void Forget(PoliceCar c)
    {
        cars.Remove(c); if (SeatedDrivers.Instance) SeatedDrivers.Instance.more.Remove(c.street);
        if (TrafficManager.Instance) TrafficManager.Instance.others.Remove(c.car);
        foreach (var o in officers) if (o.home == c) o.home = null;
    }

    void Store(PoliceCar c)
    {
        AtTheWheel(c, false); Forget(c); c.Wail(false); c.car.Driver = null; c.enabled = false;
        var hurt = CarDamage.Of(c.car);
        if (hurt && hurt.Hurt || spareCars.Count >= 2) { Destroy(c.gameObject); return; }   // a dented one is replaced by a new one
        c.gameObject.SetActive(false);
        spareCars.Add(c);
    }

    /// The car stays in the city without its crew: burnt out, or the player drives it now.
    void LetGo(PoliceCar c, bool wreck)
    {
        AtTheWheel(c, false); Forget(c); c.Wail(false); c.enabled = false; c.street.taken = true;
        if (!wreck) HotPlates.Told(CarPapers.Number(c.car));                       // they know their own car
        if (wreck && TrafficManager.Instance) TrafficManager.Instance.Adopt(c.car);
    }

    void Clear()
    {
        for (int i = officers.Count - 1; i >= 0; i--) if (officers[i]) Store(officers[i]);
        for (int i = cars.Count - 1; i >= 0; i--) if (cars[i]) Store(cars[i]);
        for (int i = beat.Count - 1; i >= 0; i--) if (beat[i]) { if (TrafficManager.Instance) TrafficManager.Instance.Release(beat[i].car); Store(beat[i]); }
        officers.Clear(); cars.Clear(); beat.Clear(); Squad.Cars.Clear(); HotPlates.Here = null; HotPlates.Look = 0f;
    }
}
