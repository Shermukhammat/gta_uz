using System.Collections.Generic;
using UnityEngine;

/// Puts NPC people on the pavements around the player: walkers, groups at bus stops and shops, drivers who lost their car.
/// CrowdSim decides, this class owns the models: pool, spawning out of sight, height of the ground, animation.
[DefaultExecutionOrder(-90)]
public class PedestrianManager : MonoBehaviour
{
    public static PedestrianManager Instance { get; private set; }

    public Person[] prefabs = new Person[0];
    [Tooltip("Number of people. -1 = from the quality profile.")]
    public int count = -1;
    [Header("Where people appear (metres from the player)")]
    public float nearest = 26f;
    public float farthest = 95f;
    [Range(0f, 1f)] public float standing = 0.3f;     // part of the people that stands at bus stops and shops

    public CrowdSim Sim { get; private set; }
    public int Count => bodies.Count;
    public IReadOnlyList<Body> Bodies => bodies;
    /// Script time of the people in milliseconds per frame (smoothed).
    public float FrameCost { get; private set; }

    /// One person on the street: model and brain.
    public class Body
    {
        public Person person; public Transform t; public Walker w;
        public Person kind;                  // the prefab it was made from
        public int look;
        public CarEntry entry;               // busy with a car door: DoorLife moves it
        public bool held;                    // works at a place (Hire) and is moved by it; false again as soon as something drives him away
        internal bool Led => entry != null || held;
        public float health = 100f;
        internal bool flinch;                // already shows the blow it got
        internal float downAt;               // Time.time when he was shot down
        /// Somebody has thrown him out of his car and he lies there (DoorLife moves him).
        public bool lies, onFace;
        internal WalkerState shown; internal StandStyle style; internal float ground;
        internal Seer seer; internal float keep;      // as a witness; stays on the street until this time
    }

    /// Somebody as long as he is on this street. A Body is used again for the next person, this is not: so nobody takes the next one for him.
    public sealed class Seer
    {
        internal readonly Body body;
        internal Seer(Body b) { body = b; }
        public bool Here => body.seer == this && body.w != null;
        public Vector3 At => body.t.position;
        public Vector3 Head => body.t.position + Vector3.up * (body.person.height + 0.1f);
        public Person Who => body.person;
        public int Look => body.look;
    }

    readonly List<Body> bodies = new List<Body>(32);
    readonly List<Body> pool = new List<Body>(32);
    readonly List<int> nodes = new List<int>(64);
    Transform poolRoot;
    Camera cam;
    Vector3 focus, lastFocus;
    float fillUntil, nextManage;
    int frame;
    System.Random rnd;

    int Wanted => count >= 0 ? count : Mathf.Max(1, Mathf.RoundToInt(Quality.Now.people * DayClock.People));

    void Awake()
    {
        Instance = this;
        Bullets.Flew += HeardShot;
        rnd = new System.Random(System.Environment.TickCount ^ 0x5bd1);
        poolRoot = new GameObject("PeoplePool").transform;
        poolRoot.SetParent(transform, false);
        Physics.IgnoreLayerCollision(Layers.Car, Layers.Ped, true);     // CrowdSim handles hits: a person must not stop a car like a pole
    }

    void OnDestroy() { Bullets.Flew -= HeardShot; if (Instance == this) Instance = null; }

    bool Prepare()
    {
        if (Sim != null) return true;
        if (!Game.Roads || Game.Roads.walk.Length < 2 || prefabs.Length == 0) return false;
        var traffic = TrafficManager.Instance;
        if (traffic && traffic.isActiveAndEnabled && traffic.Sim == null) return false;      // starts a moment later
        Sim = new CrowdSim(Game.Roads, traffic ? traffic.Sim : null, rnd.Next());
        FillNow();
        return true;
    }

    /// Lets people appear anywhere for a moment, also in view.
    public void FillNow(float seconds = 1f) => fillUntil = Time.time + seconds;

    // ======================================================================== for others
    /// Tells the traffic about people on the road.
    public void Report(TrafficSim traffic)
    {
        if (Sim != null)
        {
            Sim.Report(traffic.crossers);
            foreach (var w in Sim.people)
                if (w.active && w.OnRoad)
                    traffic.obstacles.Add(new TrafficSim.Obstacle { pos = w.pos, dir = w.dir, vel = w.state == WalkerState.Cross || w.state == WalkerState.Errand ? w.dir * w.speed : Vector3.zero, halfLength = 0.3f, halfWidth = 0.3f, person = true });
        }
        if (Game.Mode == PlayerMode.OnFoot && Game.Focus)
        {
            Vector3 v = Game.FocusVelocity; v.y = 0f;
            traffic.obstacles.Add(new TrafficSim.Obstacle { pos = Game.Focus.position, dir = Game.Focus.forward, vel = v.sqrMagnitude < 100f ? v : Vector3.zero, halfLength = 0.35f, halfWidth = 0.35f, person = true });
        }
    }

    /// A random person who just stands there (idle or waving). Belongs to the caller, who destroys it.
    public GameObject MakeStanding(Vector3 pos, float yaw)
    {
        var prefab = Pick(false);
        if (!prefab) return null;
        var p = Instantiate(prefab, pos, Quaternion.Euler(0f, yaw, 0f));
        p.name = "StandingPerson";
        p.SetLook(rnd.Next(100));
        if (p.capsule) p.capsule.enabled = true;
        p.Do(rnd.NextDouble() < 0.6 ? PersonAction.Wave : PersonAction.Idle, 0f, (float)rnd.NextDouble() * 2f);
        return p.gameObject;
    }

    /// The person behind a number: always the same model. Used for drivers, so the one you see in the car is the one who gets out.
    public Person KindOf(int look)
    {
        float sum = 0f, r = Mathf.Repeat(look * 0.61803399f, 1f);
        foreach (var p in prefabs) if (p && !p.child) sum += p.share;
        r *= sum;
        foreach (var p in prefabs) { if (!p || p.child) continue; r -= p.share; if (r <= 0f) return p; }
        return prefabs.Length > 0 ? prefabs[0] : null;
    }

    /// Puts this person somewhere, for example on a car seat. Moved by the caller until Release.
    public Body Appear(int look, Vector3 pos, Vector3 dir)
    {
        if (!Prepare()) return null;
        var b = Take(KindOf(look), look);
        if (b == null) return null;
        b.w = Sim.AddAt(pos, dir, b.person.pace, 0f);
        if (b.w == null) { Recycle(b); return null; }
        b.w.state = WalkerState.Errand; b.w.arrived = true;
        Show(b, true);
        return b;
    }

    /// A grown-up who walks along the pavement close to this place, or null. He belongs to the caller until Release.
    public Body Borrow(Vector3 pos, float radius)
    {
        if (Sim == null) return null;
        Body best = null; float bestD = radius * radius;
        foreach (var b in bodies)
        {
            if (b.w == null || b.entry != null || b.person.child || b.w.state != WalkerState.Walk || b.w.hurry > 0f || b.w.path.Count > 0) continue;
            float d = (b.w.pos - pos).sqrMagnitude;
            if (d < bestD) { bestD = d; best = b; }
        }
        return best;
    }

    /// Somebody who works at a place. The caller moves him until he lets him go (Release, Vanish) or until a shot, a blow or a car drives him away: then held is false.
    /// null = he would appear before the eyes of the player.
    public Body Hire(Person kind, int look, Vector3 pos, Vector3 dir)
    {
        if (!kind || !Prepare()) return null;
        float d = Flat(pos - focus); if (!MayWork(d, Seen(pos, d), Time.time < fillUntil)) return null;
        foreach (var x in bodies) if (x.w != null && (x.w.pos - pos).sqrMagnitude < 0.8f) return null;
        var b = Take(kind, look); if (b == null) return null;
        b.w = Sim.AddAt(pos, dir, b.person.pace, 0f);
        if (b.w == null) { Recycle(b); return null; }
        b.w.state = WalkerState.Errand; b.w.arrived = true; Show(b, true); b.held = true;
        return b;
    }

    /// Who works at a place may appear there sooner than people on the street: from 45 m on he is a few pixels between the pumps, and when the player was put
    /// there a moment ago (tow truck, loading) he has been there all the time.
    public static bool MayWork(float metres, bool seen, bool justCame) => justCame ? metres > 1.2f : metres > (seen ? 45f : 14f);

    /// Back to normal life on the pavement.
    public void Release(Body b)
    {
        b.entry = null; b.held = false;
        if (b.w != null && b.w.active) { Sim.Release(b.w); b.shown = (WalkerState)255; }
    }

    /// Gone from the street, for example into a car.
    public void Vanish(Body b) { b.entry = null; b.held = false; if (bodies.Contains(b)) Recycle(b); }

    /// Everybody close by runs away.
    public void Frighten(Vector3 pos, float radius)
    {
        if (Sim == null) return;
        for (int i = 0; i < bodies.Count; i++) if (bodies[i].held && (bodies[i].w.pos - pos).sqrMagnitude < radius * radius) Release(bodies[i]);
        foreach (var w in Sim.people)
            if (w.active && w.state <= WalkerState.Stand && (w.pos - pos).sqrMagnitude < radius * radius) Sim.Flee(w, pos, 3f + (float)rnd.NextDouble() * 4f);
    }

    // ======================================================================== shots
    float heardAt = -9f;

    /// Shots are heard a long way off: everybody around the gun and around the place it hits runs.
    void HeardShot(Vector3 from, Vector3 to, bool byPlayer)
    {
        if (Time.time - heardAt < 0.25f) return;
        heardAt = Time.time;
        Frighten(from, 45f); Frighten(to, 14f);
    }

    /// A bullet of the player hit somebody. Other people's bullets only frighten.
    public void Hit(Body b, in Shot shot)
    {
        if (Sim == null || b.w == null || b.w.down || b.entry != null && !b.lies) return;
        if (b.lies) { HitLying(b, shot); return; }
        if (b.held) Release(b);
        if (!shot.byPlayer) { Sim.Flee(b.w, shot.from, 6f); return; }
        bool first = b.health >= 100f;
        b.health -= shot.damage;
        if (first || b.health <= 0f) Crime.Report(CrimeKind.HurtPerson, b.w.pos, null, SeerOf(b));
        if (b.health > 0f)
        {
            Sim.Flee(b.w, shot.from, 12f);
            if (shot.byHand)                                                              // reels back before he runs
            {
                Vector3 d = shot.dir; d.y = 0f;
                b.w.stagger = 0.75f; b.w.push = d.normalized * (shot.push * 0.03f); b.w.dir = -d.normalized; b.flinch = false;
                Frighten(b.w.pos, 9f);
            }
            return;
        }
        b.downAt = Time.time;
        Sim.Down(b.w, shot.dir, 1.2f);
        if (b.person.capsule) b.person.capsule.enabled = false;
    }

    /// He lies already: he stays as he is, and after a bullet for good.
    void HitLying(Body b, in Shot shot)
    {
        if (!shot.byPlayer) return;
        bool first = b.health >= 100f; b.health -= shot.damage; if (first || b.health <= 0f) Crime.Report(CrimeKind.HurtPerson, b.w.pos, null, SeerOf(b));
        if (b.health > 0f) return;
        b.lies = false; b.entry = null; b.downAt = Time.time; Sim.Down(b.w, shot.dir, 0f); b.w.fellForward = b.onFace; b.shown = WalkerState.Fallen;
        if (b.person.capsule) b.person.capsule.enabled = false;
    }

    // ======================================================================== who saw it
    public Seer SeerOf(Body b) => b == null || b.w == null ? null : b.seer ??= new Seer(b);

    /// Everybody who sees what happens there, the nearest first. heard = a noise: it needs no free sight.
    public void Seers(Vector3 at, float radius, bool heard, List<Seer> found, int most = 4)
    {
        found.Clear();
        while (found.Count < most)
        {
            Body best = null; float near = radius * radius;
            foreach (var b in bodies)
            {
                if (b.w == null || b.w.down || b.seer != null && found.Contains(b.seer)) continue;
                float d = (b.w.pos - at).sqrMagnitude;
                if (d < near && (heard || Sees(b, at, d))) { near = d; best = b; }
            }
            if (best == null) return;
            found.Add(SeerOf(best));
        }
    }

    /// In front of him as far as one looks along a street, behind his back only what happens close by.
    static bool Sees(Body b, Vector3 at, float d2)
    {
        Vector3 to = at - b.w.pos; to.y = 0f;
        if (d2 > 14f * 14f && Vector3.Dot(to, b.w.dir) < -0.2f * to.magnitude) return false;
        return !Physics.Linecast(b.t.position + Vector3.up * 1.55f, at + Vector3.up * 1.2f, 1 << Layers.Building, QueryTriggerInteraction.Ignore);
    }

    /// Can he phone now?
    public PoliceCall.Mood MoodOf(Seer s)
    {
        if (!s.Here) return PoliceCall.Mood.Gone;
        var b = s.body; var w = b.w;
        if (w.down) return PoliceCall.Mood.Down;
        return b.entry != null || w.state == WalkerState.Cross || w.state > WalkerState.Stand || w.hurry > 0f || w.stagger > 0f ? PoliceCall.Mood.Runs : PoliceCall.Mood.Fine;
    }

    /// He stops and looks there; phone = and tells it on the phone. To be called as long as it lasts.
    public void Stare(Seer s, Vector3 at, bool phone)
    {
        if (!s.Here) return;
        var b = s.body; b.keep = Time.time + 0.5f;
        if (MoodOf(s) != PoliceCall.Mood.Fine) return;
        if (b.held) Release(b);
        b.w.state = WalkerState.Stand; b.w.stand = phone ? StandStyle.Phone : StandStyle.Idle; b.w.look = at; b.w.timer = 0.4f;
    }

    /// He calls something out, always with the same voice. Returns how long it takes, 0 = nothing.
    public float Shout(Body b, Say say, float volume = 1f)
    {
        if (b?.w == null) return 0f;
        var voice = Speech.Of(b.person.female, b.person.pace < 1.05f, b.look, out float pitch);
        return Speech.Shout(say, voice, b.t.position + Vector3.up * (b.person.height - 0.1f), pitch, volume);
    }
    public float Shout(Seer s, Say say, float volume = 1f) => s.Here ? Shout(s.body, say, volume) : 0f;

    /// Runs away from there, whatever he was doing.
    public void Chase(Seer s, Vector3 from, float seconds) { if (!s.Here) return; if (s.body.held) Release(s.body); Sim.Flee(s.body.w, from, seconds); }

    // ======================================================================== pool
    Person Pick(bool grownUp)
    {
        float sum = 0f;
        foreach (var p in prefabs) if (p && !(grownUp && p.child)) sum += p.share;
        float r = (float)rnd.NextDouble() * sum;
        foreach (var p in prefabs) { if (!p || (grownUp && p.child)) continue; r -= p.share; if (r <= 0f) return p; }
        return prefabs.Length > 0 ? prefabs[0] : null;
    }

    /// kind = null: anybody.
    Body Take(Person kind, int look)
    {
        Body b = null;
        if (kind) { foreach (var x in pool) if (x.kind == kind) { b = x; break; } }
        else if (pool.Count > 0 && bodies.Count + pool.Count >= Wanted) b = pool[rnd.Next(pool.Count)];
        if (b != null) pool.Remove(b);
        else
        {
            if (!kind) kind = Pick(false);
            if (!kind) return null;
            if (pool.Count > 10) { Destroy(pool[0].person.gameObject); pool.RemoveAt(0); }      // enough spare people
            var p = Instantiate(kind, poolRoot);
            b = new Body { person = p, t = p.transform, kind = kind };
            p.gameObject.AddComponent<CityPerson>().body = b;
        }
        b.look = look; b.entry = null; b.lies = false; b.held = false; b.health = 100f; b.seer = null; b.keep = 0f;
        b.person.gameObject.SetActive(true);
        b.person.SetLook(look);
        b.person.SetVisible(true);
        bodies.Add(b);
        return b;
    }

    void Recycle(Body b)
    {
        if (b.w != null) Sim.Remove(b.w);
        b.w = null;
        bodies.Remove(b);
        b.person.gameObject.SetActive(false);
        b.t.SetParent(poolRoot, true);
        pool.Add(b);
    }

    // ======================================================================== spawning
    static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    bool Seen(Vector3 p, float distance)
    {
        if (!cam) return false;
        Vector3 e = cam.transform.position, to = p + Vector3.up - e, local = cam.transform.InverseTransformDirection(to);
        if (local.z < -1f || distance > cam.farClipPlane) return false;
        float h = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad), w = h * cam.aspect, z = Mathf.Max(0f, local.z);
        if (Mathf.Abs(local.x) > z * w * 1.1f + 1.5f || Mathf.Abs(local.y) > z * h * 1.2f + 2f) return false;
        return !Physics.Linecast(e, p + Vector3.up * 1.7f, 1 << Layers.Building, QueryTriggerInteraction.Ignore);
    }

    bool MayAppear(Vector3 p, bool filling)
    {
        float d = Flat(p - focus);
        if (d > farthest || d < (filling ? 6f : 14f)) return false;
        foreach (var b in bodies) if (b.w != null && (b.w.pos - p).sqrMagnitude < 0.8f) return false;
        if (filling) return true;
        return !Seen(p, d) ? d > (cam && Vector3.Dot(p - cam.transform.position, cam.transform.forward) < 0f ? 14f : nearest) : d > farthest * 0.82f;
    }

    void Manage()
    {
        nextManage = Time.time + 0.2f;
        if (!cam) cam = Camera.main;
        if ((focus - lastFocus).sqrMagnitude > 80f * 80f) FillNow();
        lastFocus = focus;
        bool filling = Time.time < fillUntil;
        for (int i = bodies.Count - 1; i >= 0; i--)
        {
            var b = bodies[i];
            if (!b.person) { if (b.w != null) Sim.Remove(b.w); bodies.RemoveAt(i); continue; }
            if (b.Led) continue;
            float d = Flat(b.w.pos - focus);
            if (b.w.down && (Time.time - b.downAt > 60f || Time.time - b.downAt > 15f && !Seen(b.w.pos, d))) { Recycle(b); continue; }
            bool fast = Game.FocusVelocity.sqrMagnitude > 64f && Vector3.Dot(b.w.pos - focus, Game.FocusVelocity) < 0f;
            bool extra = bodies.Count > Wanted && d > 20f;
            if (Time.time < b.keep && d < farthest + 45f) continue;                     // he phones the police
            if (d > farthest + 45f || ((d > farthest + 12f || (fast && d > 35f) || extra) && !Seen(b.w.pos, d))) Recycle(b);
        }
        for (int i = 0; i < (filling ? 5 : 1) && bodies.Count < Wanted; i++)
        {
            if (rnd.NextDouble() < standing && SpawnGroup(filling)) continue;
            SpawnWalker(filling);
        }
    }

    bool SpawnWalker(bool filling)
    {
        var net = Game.Roads;
        net.WalkNodesNear(focus, farthest, nodes);
        if (nodes.Count == 0) return false;
        for (int t = 0; t < 8; t++)
        {
            int a = nodes[rnd.Next(nodes.Count)];
            var links = net.walk[a].links;
            if (links.Length == 0) continue;
            int b = links[rnd.Next(links.Length)];
            if (Sim.IsCrossing(a, b)) continue;                                    // never on the road
            float k = (float)rnd.NextDouble();
            Vector3 p = Vector3.Lerp(net.walk[a].pos, net.walk[b].pos, k);
            Vector3 v = Game.FocusVelocity;
            if (v.sqrMagnitude > 36f && rnd.NextDouble() < 0.8 && Vector3.Dot((p - focus).normalized, v.normalized) < 0.2f) continue;
            if (!MayAppear(p, filling)) continue;
            var body = Take(null, rnd.Next(1000));
            if (body == null) return false;
            body.w = Sim.Add(a, b, k, body.person.pace * (0.9f + 0.2f * (float)rnd.NextDouble()));
            Show(body, true);
            return true;
        }
        return false;
    }

    /// One to three people at a bus stop, a shop or another place with visitors.
    bool SpawnGroup(bool filling)
    {
        var pois = Game.Roads.pois;
        if (pois.Length == 0) return false;
        for (int t = 0; t < 6; t++)
        {
            var poi = pois[rnd.Next(pois.Length)];
            if (poi.type == PoiType.Garage || poi.type == PoiType.Fuel || poi.type == PoiType.Charge || poi.type == PoiType.Landmark || poi.type == PoiType.Hangar || poi.type == PoiType.Race || poi.type == PoiType.Thieves) continue;
            if (Flat(poi.pos - focus) > farthest || Near(poi.pos, 6f) > 0) continue;
            int n = Mathf.Min(1 + rnd.Next(3), Wanted - bodies.Count);
            Quaternion q = Quaternion.Euler(0f, poi.yaw, 0f);
            Vector3 mid = poi.pos + q * new Vector3((float)rnd.NextDouble() * 3f - 1.5f, 0f, 1.2f);
            int node = Sim.NearestNode(mid, 30f);
            if (node < 0 || Mathf.Abs(Game.Roads.walk[node].pos.y - mid.y) > 1.5f || !MayAppear(mid, filling)) continue;
            bool bus = poi.type == PoiType.BusStop;
            float turn = (float)rnd.NextDouble() * 360f, time = 25f + 50f * (float)rnd.NextDouble();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = bus ? mid + q * new Vector3((i - (n - 1) * 0.5f) * 1.1f, 0f, 0.3f * ((i * 5) % 3 - 1))
                                : mid + Quaternion.Euler(0f, turn + i * 360f / n, 0f) * new Vector3(0f, 0f, n == 1 ? 0f : 0.62f);
                Vector3 look = bus ? p + q * Vector3.forward * 5f + q * Vector3.right * (i % 2 == 0 ? 2f : -3f) : n == 1 ? p + q * Vector3.forward * 4f : mid;
                var style = bus ? (i == 1 ? StandStyle.Phone : StandStyle.WaitBus) : n > 1 ? StandStyle.Chat : StandStyle.Phone;
                var body = Take(null, rnd.Next(1000));
                if (body == null) return i > 0;
                body.w = Sim.AddStanding(p, look, style, time + i, body.person.pace);
                if (body.w == null) { Recycle(body); return i > 0; }
                Show(body, true);
            }
            return true;
        }
        return false;
    }

    int Near(Vector3 p, float radius)
    {
        int n = 0;
        foreach (var b in bodies) if (b.w != null && (b.w.pos - p).sqrMagnitude < radius * radius) n++;
        return n;
    }

    // ======================================================================== every frame
    void FixedUpdate()
    {
        if (!Prepare()) return;
        // Cars that could hit somebody
        Sim.threats.Clear();
        if (TrafficManager.Instance) TrafficManager.Instance.Threats(Sim.threats);
        else if (Game.PlayerCar.Alive() && Game.PlayerCar.Rig)
        {
            var c = Game.PlayerCar;
            Sim.threats.Add(new CrowdSim.Threat { pos = c.transform.position, dir = c.transform.forward, vel = c.Body.linearVelocity, halfLength = c.Rig.bounds.extents.z, halfWidth = c.Rig.bounds.extents.x });
        }
    }

    void Update()
    {
        if (Sim == null) return;
        long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
        Tick();
        FrameCost = Mathf.Lerp(FrameCost, (System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000f / System.Diagnostics.Stopwatch.Frequency, 0.05f);
    }

    void Tick()
    {
        focus = Game.Focus ? Game.Focus.position : cam ? cam.transform.position : Vector3.zero;
        Sim.focus = focus; Sim.useFocus = true;
        Sim.playerOnFoot = Game.Mode == PlayerMode.OnFoot && Game.Focus;
        if (Sim.playerOnFoot) Sim.player = Game.Focus.position;
        if (Time.time > nextManage) Manage();

        frame++;
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        Vector3 eye = cam ? cam.transform.position : focus, look = cam ? cam.transform.forward : Vector3.forward;
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            if (b.w == null || !b.person) continue;
            if (b.held && Runs(b.w.pos)) Release(b);
            if (b.Led) { b.w.pos = b.t.position; b.w.dir = b.t.forward; b.w.speed = 0f; b.w.carry = 0f; b.ground = b.w.pos.y; continue; }
            Vector3 r = b.w.pos - eye;
            float d2 = r.sqrMagnitude;
            bool behind = Vector3.Dot(r, look) < -1f;
            int every = behind || d2 > 75f * 75f ? 3 : d2 > 45f * 45f ? 2 : 1;
            b.w.carry += dt;
            if (every > 1 && (frame + i) % every != 0) continue;
            float step = b.w.carry; b.w.carry = 0f;
            Sim.Step(b.w, step);
            Show(b, false, step, d2);
        }
        foreach (var h in Sim.hits) Struck(h);
        Sim.hits.Clear();
    }

    /// Does a car come at this place? From here on he looks after himself like everybody on the street.
    bool Runs(Vector3 p)
    {
        for (int i = 0; i < Sim.threats.Count; i++)
        {
            var c = Sim.threats[i]; float v = c.vel.magnitude; if (v < 2.2f) continue;
            Vector3 to = p - c.pos, way = c.vel / v; float ahead = Vector3.Dot(to, way), aside = Mathf.Abs(Vector3.Dot(to, Vector3.Cross(Vector3.up, way)));
            if (ahead > 0f && ahead < c.halfLength + 0.6f + v * 0.7f && aside < c.halfWidth + 0.25f) return true;
        }
        return false;
    }

    void Show(Body b, bool now, float dt = 0f, float d2 = 0f)
    {
        var w = b.w; var p = b.person;
        // Height of the ground: rays only close to the camera.
        if (now || d2 < 45f * 45f)
        {
            bool hit = Physics.Raycast(w.pos + Vector3.up * 1.1f, Vector3.down, out var h, 2.6f, Layers.GroundMask, QueryTriggerInteraction.Ignore);
            float y = hit ? h.point.y : w.pos.y;
            b.ground = now ? y : Mathf.MoveTowards(b.ground, y, dt * 1.6f + Mathf.Abs(y - b.ground) * dt * 8f);
        }
        else b.ground = Mathf.MoveTowards(b.ground, w.pos.y, dt * 2f);
        b.t.SetPositionAndRotation(new Vector3(w.pos.x, b.ground, w.pos.z), Quaternion.LookRotation(w.dir, Vector3.up));
        if (now) { b.t.SetParent(null, true); b.shown = (WalkerState)255; }

        if (p.capsule)
        {
            float solidTo = Arsenal.Now ? 90f : 8f;                                       // bullets need something to hit
            bool solid = Game.Mode == PlayerMode.OnFoot && w.state < WalkerState.Fallen && (w.pos - focus).sqrMagnitude < solidTo * solidTo;
            if (p.capsule.enabled != solid) p.capsule.enabled = solid;
        }
        if (w.stagger > 0f && w.state < WalkerState.Fallen)
        {
            if (!b.flinch) { b.flinch = true; p.Do(PersonAction.Dodge, 0.05f); }
            b.shown = (WalkerState)255; return;
        }
        bool changed = b.shown != w.state || (w.state == WalkerState.Stand && b.style != w.stand);
        b.shown = w.state; b.style = w.stand;
        switch (w.state)
        {
            case WalkerState.Walk: case WalkerState.Cross: case WalkerState.WaitToCross: case WalkerState.Errand: p.Walk(w.speed, Mathf.Max(dt, 0.001f)); break;
            case WalkerState.Stand:
                if (!changed || w.speed > 0.15f) { if (w.speed > 0.15f) { p.Walk(w.speed, Mathf.Max(dt, 0.001f)); b.shown = (WalkerState)255; } break; }
                p.Do(w.stand == StandStyle.Phone ? PersonAction.Phone : w.stand == StandStyle.LookAround ? PersonAction.LookAround : w.stand == StandStyle.WaitBus ? PersonAction.WaitBus :
                     w.stand == StandStyle.Chat ? PersonAction.Chat : w.stand == StandStyle.Wave ? PersonAction.Wave : PersonAction.Idle, now ? 0f : 0.35f, (w.phase % 7f));
                break;
            case WalkerState.Dodge: if (changed) p.Do(PersonAction.Dodge, 0.08f); break;
            case WalkerState.Fallen: if (changed) p.Do(w.fellForward ? PersonAction.Fall : PersonAction.FallBack, 0.06f); break;
            case WalkerState.GetUp: if (changed) p.Do(w.fellForward ? PersonAction.GetUp : PersonAction.GetUpBack, 0.12f); break;
        }
    }

    /// A car hit somebody: it loses a little speed, people around run.
    void Struck(CrowdSim.Hit h)
    {
        Sfx.Play("bump", h.who.pos + Vector3.up, Mathf.Clamp01(h.speed / 12f + 0.3f));
        Frighten(h.who.pos, 14f);
        var c = Game.PlayerCar;
        if (c.Alive() && c.Body && !c.Body.isKinematic && (c.transform.position - h.who.pos).sqrMagnitude < 25f)
        {
            c.Body.AddForce(-c.Body.linearVelocity.normalized * (60f * Mathf.Min(h.speed, 20f)), ForceMode.Impulse);
            if (h.speed > 6f && !Autopilot.On) Crime.Report(CrimeKind.HurtPerson, h.who.pos, c);           // not his fault when it drives by itself
        }
    }
}
