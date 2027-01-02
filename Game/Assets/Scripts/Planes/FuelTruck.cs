using System.Collections.Generic;
using UnityEngine;

/// The fuel truck of the player's hangar. He asks for it beside his jet (ShopDoors), it drives from its place over the apron to the open door, and a man of the
/// hangar takes the hose to the jet, waits beside it and brings it back. What went in is paid when he pulls it out. Then the truck drives its round home.
/// The player is free meanwhile. This object stands on the ground below the middle of the truck, its nose to +z; its parent is the hall.
[DefaultExecutionOrder(119)]                           // after the animation of the picture: it bends the man's arm to the hose
public class FuelTruck : MonoBehaviour
{
    public Transform[] wheels = new Transform[0];      // the first two steer
    public Material toolMaterial;

    /// Nobody wants it. It drives to a jet. The hose goes in, fuel flows, the hose comes back. It drives home.
    public enum State : byte { Home, Comes, Works, Leaves }
    public State Now { get; private set; }
    public Jet To { get; private set; }
    /// Litres that are in since he plugged it in, and whether it flows.
    public float Gone { get; private set; }
    public bool Flows { get; private set; }
    public static FuelTruck Instance { get; private set; }

    // The truck in its own space, as Blender/planes/truck.py made it.
    public static readonly Vector3 Hook = new Vector3(1.46f, 0.93f, -3.44f), Root = new Vector3(1.46f, 0.70f, -3.70f);
    public const float Half = 1.44f, Long = 3.95f, Axles = -1.79f, Base = 4.40f, Wheel = 0.668f;       // m: half width, half length, the middle of the rear axles, from there to the front one
    public static readonly Vector3[] Wheels = { new Vector3(1.021f, Wheel, 2.612f), new Vector3(-1.027f, Wheel, 2.612f), new Vector3(1.021f, Wheel, -1.057f), new Vector3(-1.027f, Wheel, -1.057f), new Vector3(1.021f, Wheel, -2.514f), new Vector3(-1.027f, Wheel, -2.514f) };
    /// The hose comes out so far to the left of the jet's middle, and the truck stands this far before the doors.
    public const float Beside = 2.6f, Radius = 8f;
    public static readonly Vector3 Place = new Vector3(-40f, 0.02f, 19.6f), Waits = new Vector3(-15.2f, 0.02f, 13.0f);          // in the space of the hall; Waits is the man's
    const float Fast = 5.5f, InBend = 4f, Gas = 1.3f, Brake = 1.5f, Full = 22f;                         // m/s, m/s2, seconds for an empty tank
    const float Patience = 9f;

    TruckLoop loop; float s, speed, steer, rolled, stuck, paid;
    Errand e; FillShow show; HandTool arm; bool left; StationMan man; float nextMan; bool ranAway; Vector3 stood;
    Transform rest, line; AudioSource idle, pull, pump;
    static readonly Collider[] near = new Collider[12];

    Transform Hall => transform.parent;
    void Awake() { Instance = this; loop = new TruckLoop(Place, Place.x, Radius); Put(); }
    void OnDestroy() { if (Instance == this) Instance = null; if (show != null) show.Gone(); }

    void Start()
    {
        idle = Loop("Idle", AudioDirector.Engine("bus", 0)); pull = Loop("Pull", AudioDirector.Engine("bus", 2)); pump = Loop("Pump", AudioDirector.Clip("pump"));
        if (!toolMaterial || !Hose.Rubber) return;
        // The nozzle in its holder with a short loop of hose.
        var g = FuelPlan.Hang(Hook, Vector3.left); rest = Thing("Nozzle", ToolMesh.Of(5), toolMaterial); rest.localPosition = g.at; rest.localRotation = g.turn;
        var r = new Rope(FillShow.Points) { radius = FillShow.Thick(FuelPlan.Kind.Jet), floor = 0.02f }; Vector3 tail = g.P(FuelPlan.Tail), down = g.turn * FuelPlan.TailOut; r.length = 1.15f;
        r.Lay(Root, Vector3.right, tail, down); for (int i = 0; i < 300 && !r.Calm; i++) r.Step(Root, Vector3.right, tail, down, 1f / 60f);
        var skin = new Vector3[FillShow.Fine * FillShow.Round]; FillShow.Draw(r.at, r.radius, skin); var m = new Mesh { name = "Short hose", vertices = skin, triangles = FillShow.Skin(FillShow.Fine) }; m.RecalculateBounds();
        line = Thing("Hose", m, Hose.Rubber);
    }

    Transform Thing(string name, Mesh m, Material mat)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = m;
        var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; return g.transform;
    }

    AudioSource Loop(string name, AudioClip clip) { var a = AudioDirector.NewSource(transform, name, 1f, 5f, 90f); a.loop = true; a.clip = clip; a.volume = 0f; return a; }

    static void Loud(AudioSource a, float want, float pitch, float dt)
    {
        if (!a || !a.clip) return;
        a.volume = Mathf.MoveTowards(a.volume, want, dt * 1.2f); a.pitch = pitch; if (a.volume > 0.003f) { if (!a.isPlaying) a.Play(); } else if (a.isPlaying) a.Stop();
    }

    // ------------------------------------------------------------------ what he can ask for
    /// His jet that he stands beside. null = none.
    public Jet Nearest(Vector3 who)
    {
        Jet best = null; float d = 5f; var h = Hangar.Instance; if (!h) return null;
        foreach (var j in Jet.All) if (j && j.Mine && !j.Flown && !j.Broken && j.AtHome && h.Own(j) != null) { float a = j.Away(who); if (a < d) { d = a; best = j; } }
        return best;
    }

    /// Something for the button beside this jet? Not when it is full, or while the truck is busy with another one.
    public bool Has(Jet j) => j && (j == To || !To && j.tank.Room > j.tank.litres * 0.01f);

    /// It is on its way to this jet, or still has to come home from the last one.
    bool Coming => Now == State.Comes || Now == State.Leaves;
    bool Back => e != null && e.Back;

    /// What the button says. The number: it says something new.
    public long Count(Jet j) => j != To ? JetTank.Cost(j.tank.Room) : Flows ? 1 + (long)(Gone / 50f) : Coming ? -1 : Back ? -3 : -2;

    public string Words(Jet j)
    {
        if (j != To) return "Yoqilg‘i quyish: " + Wallet.Short(JetTank.Cost(j.tank.Room));
        if (Coming) return "Yoqilg‘i mashinasi kelyapti. Tezroq";
        if (Flows) return $"{Mathf.FloorToInt(Gone / 50f) * 50} l, {Wallet.Short(JetTank.Cost(Gone))}. Yetarli";
        return Back ? "Shlang yig‘ishtirilyapti" : "Shlang ulanyapti. Tezroq";
    }

    /// The button beside this jet.
    public void Press(Jet j)
    {
        if (j != To) { Ask(j); return; }
        if (Flows) { Stop(); return; }
        if (!Back) { if (!ShortFade.Running) ShortFade.Run(() => { if (this) Hurry(); }); }
    }

    /// false = he cannot pay, or it is busy.
    public bool Ask(Jet j)
    {
        if (!j || To || Now == State.Comes || Now == State.Works || j.port == Vector3.zero) return false;
        if (JetTank.For(Wallet.Money) < Mathf.Min(50f, j.tank.Room)) { Sfx.Play2D("ui_back"); Toast.Say("Pul yetmaydi, yana " + Wallet.Som(JetTank.Cost(Mathf.Min(50f, j.tank.Room)) - Wallet.Money) + " kerak"); return false; }
        To = j; j.Held = true; Gone = 0f; stuck = 0f; stood = j.transform.position; if (j.roof) j.roof.Want(false, false);
        if (Now == State.Home) Send(j);                                          // else it comes when it is home from the last one
        return true;
    }

    void Send(Jet j) { loop = new TruckLoop(Place, Hall.InverseTransformPoint(j.transform.position).x - Beside - Hook.z, Radius); s = speed = steer = 0f; Now = State.Comes; Put(); }

    /// The hose comes back, and he pays.
    public void Stop() { if (e != null && Now == State.Works) { Flows = false; e.Return(); } }

    /// In the dark: everything until the fuel flows.
    void Hurry()
    {
        if (!To) return;
        if (Now == State.Leaves) { home = null; if (man != null && man.Here) { man.Stand(man.home.at, man.home.yaw, 0f, 60f); man.Halt(); } Send(To); }
        if (Now == State.Comes) { s = loop.There; speed = steer = 0f; Put(); Work(); }
        if (Now == State.Works && e != null) { e.Skip(); for (int i = 0; i < 40 && e != null && e.Hurry && e.Runs; i++) e.Step(60f); }
    }

    // ------------------------------------------------------------------ going on
    void Update()
    {
        if (Game.Paused) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f); Man(dt);
        if (To && (!To.AtHome || To.Broken || To.Flown || !To.gameObject.activeInHierarchy || (To.transform.position - stood).sqrMagnitude > 0.25f)) { if (Now == State.Leaves) { To.Held = false; To = null; } else Away(); }
        if (!To && (Now == State.Comes || Now == State.Works)) Away();
        switch (Now)
        {
            case State.Comes: if (Drive(loop.There, dt)) { if (ShortWay()) Alone(); else Work(); } break;
            case State.Works: Fill(dt); break;
            case State.Leaves: if (Drive(loop.Whole, dt)) { s = 0f; Now = State.Home; Put(); if (To) Send(To); } break;
        }
        bool on = Now != State.Home; float k = speed / Fast;
        Loud(idle, on ? 0.55f * (1f - 0.6f * k) : 0f, 0.95f + 0.25f * k, dt); Loud(pull, on ? 0.6f * k : 0f, 0.62f + 0.4f * k, dt); Loud(pump, Flows ? 0.7f : 0f, 1f, dt);
    }

    /// One picture on its way. true = it is there.
    bool Drive(float goal, float dt)
    {
        float left = goal - s; if (left <= 0.01f) { s = goal; speed = 0f; return true; }
        loop.At(s + 1.5f, out _, out float soon); loop.At(s, out _, out float bend);
        float want = Mathf.Min(Mathf.Min(soon != 0f || bend != 0f ? InBend : Fast, TruckLoop.Brakes(left, Brake)), TruckLoop.Brakes(Free() - 1.2f, 2.5f));
        speed = Mathf.MoveTowards(speed, Mathf.Max(want, left < 0.3f && want > 0f ? 0.15f : 0f), (want < speed ? 4f : Gas) * dt);
        stuck = speed < 0.05f ? stuck + dt : 0f; if (stuck > Patience) { stuck = 0f; Toast.Say("Yoqilg‘i mashinasi o‘ta olmayapti: yo‘lni bo‘shating"); }
        float ds = Mathf.Min(left, speed * dt); s += ds; rolled += ds / Wheel * Mathf.Rad2Deg;
        steer = Mathf.MoveTowards(steer, Mathf.Atan(bend * Base) * Mathf.Rad2Deg, 45f * dt); Put(); return false;
    }

    /// Metres before its nose where nothing stands: no car, no plane, not the player, nobody.
    float Free()
    {
        const float Look = 7f; Vector3 middle = transform.TransformPoint(new Vector3(0f, 1.3f, Long + Look * 0.5f + 0.1f)); float best = 99f; loop.At(s + 5f, out _, out float bend);
        if (bend != 0f) middle -= transform.right * 1.2f;
        int n = Physics.OverlapBoxNonAlloc(middle, new Vector3(Half + 0.25f, 0.9f, Look * 0.5f), near, transform.rotation, 1 << Layers.Car | 1 << Layers.Prop | 1 << Layers.Player | 1 << Layers.Ped, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            if (near[i].transform.IsChildOf(transform)) continue;
            best = Mathf.Min(best, Mathf.Max(0f, transform.InverseTransformPoint(near[i].ClosestPoint(transform.TransformPoint(new Vector3(0f, 1.3f, Long)))).z - Long));
        }
        return best;
    }

    /// The middle of its rear axles is on the line, and it turns about that.
    void Put()
    {
        var at = loop.At(s, out float yaw, out _); Quaternion q = Quaternion.Euler(0f, yaw, 0f);
        transform.localPosition = at + Vector3.right * Axles - q * Vector3.forward * Axles; transform.localRotation = q;
        for (int i = 0; i < wheels.Length; i++) if (wheels[i]) { bool other = wheels[i].localPosition.x < 0f; wheels[i].localRotation = Quaternion.Euler(0f, (i < 2 ? steer : 0f) + (other ? 180f : 0f), 0f) * Quaternion.Euler(other ? -rolled % 360f : rolled % 360f, 0f, 0f); }
    }

    // ------------------------------------------------------------------ the hose
    bool ShortWay() => man == null || !man.Here || !toolMaterial || !Hose.Rubber;

    /// Nobody is there to do it: it is done in the dark.
    void Alone()
    {
        Now = State.Works; e = null; ShortFade.Run(() => { if (!this || !To) return; Gone = To.tank.Pour(Mathf.Min(To.tank.Room, JetTank.For(Wallet.Money))); Pay(); Leave(); });
    }

    FuelPlan Plan()
    {
        Transform t = transform, j = To.transform; float ground = Hall.TransformPoint(Place).y; var others = new List<WalkWay.Block>(4);
        foreach (var x in Jet.All) if (x && !x.Flown && (x.transform.position - Hall.position).sqrMagnitude < 90f * 90f) others.Add(new WalkWay.Block(x.transform.TransformPoint(new Vector3(0f, 0f, 1f)), x.transform.eulerAngles.y, Mathf.Max(0.55f, Mathf.Abs(x.port.x) - 0.06f), x.length * 0.5f));
        Vector3 into = t.TransformDirection(Vector3.left);
        return FuelPlan.Jet(t.TransformPoint(Hook), into, t.TransformPoint(Root), new WalkWay.Block(t.position, t.eulerAngles.y, Half, Long), j, To.port, To.portOut, others, ground);
    }

    void Work()
    {
        Now = State.Works; Flows = took = false; paid = 0f; if (ShortWay()) { Alone(); return; }
        var p = Plan(); if (!p.ok) { Alone(); return; }
        e = new Errand(p, man, Errand.Job.Gas, false, false, man.home) { asked = true, Sound = Loudly, In = () => Flows = true, Off = () => { Flows = false; Pay(); } };
        arm = new HandTool(man.person); show = new FillShow(p, null, toolMaterial, p.hangs);
    }

    static void Loudly(string id, Vector3 at, float loud) => Sfx.Play(id, at, loud);

    void Fill(float dt)
    {
        if (e == null) return;
        if (man == null || !man.Here) { Drop(); Toast.Say("Xodim qochib ketdi, shlang uzildi"); Pay(); Leave(); return; }
        if (Flows)
        {
            var t = To.tank; float most = JetTank.For(Wallet.Money) - Gone; Gone += t.Pour(Mathf.Min(t.litres / Full * dt, Mathf.Max(0f, most))); To.Flight.dry = t.Empty;
            if (t.Share >= 1f || most <= 0f) { Toast.Say(t.Share >= 1f ? "Bak to‘ldi" : "Pul shunga yetdi"); Stop(); }
        }
        bool more = e.Step(dt); took |= e.Taken; if (more && !(took && !e.Taken && e.Hold <= 0f)) return;
        var goes = e; Drop(); home = more ? goes : null; Leave();
    }
    bool took; Errand home;                                   // the truck may go already while he walks back

    void Pay()
    {
        long som = JetTank.Cost(Gone - paid); paid = Gone; if (som <= 0) return;
        som = System.Math.Min(som, Wallet.Money); Wallet.Pay(som, "Samolyot yoqilg‘isi"); Sfx.Play2D("cash"); Toast.Say($"{Mathf.RoundToInt(Gone)} litr: {Wallet.Som(som)}");
        var h = Hangar.Instance; if (h && To) MyJets.Burnt(h.Own(To), 1f - To.tank.Share, false);
    }

    void Drop()
    {
        if (show != null) { show.Gone(); show = null; } if (left && man != null && man.Here) HandReach.Of(man.person).Let(0, 0.15f); left = false; e = null; arm = null; Flows = false;
    }

    void Leave() { if (To) To.Held = false; To = null; Now = State.Leaves; speed = 0f; }

    /// The jet is gone, or he is far away: everything stands at its place again.
    void Away() { if (Gone > paid) Pay(); Drop(); home = null; if (To) To.Held = false; To = null; Now = State.Home; s = speed = steer = 0f; Put(); }

    // ------------------------------------------------------------------ the man
    void Man(float dt)
    {
        if (man != null && !man.Here) { man.Leave(); man = null; home = null; ranAway = true; }
        if (man != null && e == null)
        {
            if (home != null) { if (!home.Step(dt)) home = null; }
            else man.Wait(dt);
        }
        if (Time.time < nextMan || !Game.Focus) return;
        nextMan = Time.time + 0.5f; float d = Vector3.Distance(Game.Focus.position, Hall.position); bool open = MyJets.Open && Game.Mode != PlayerMode.Menu;
        if (d > 170f) ranAway = false;
        if (man != null && (d > 150f || !open) && e == null) { man.Leave(); man = null; home = null; }
        if (man == null && open && !ranAway && d < 120f) man = StationMan.Come(new FuelPlan.Place(Hall.TransformPoint(Waits), Hall.eulerAngles.y + 200f));
    }

    void LateUpdate()
    {
        if (rest && rest.gameObject.activeSelf == (show != null)) { rest.gameObject.SetActive(show == null); line.gameObject.SetActive(show == null); }
        if (e == null || show == null || man == null || !man.Here) return;
        float dt = Game.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f); arm.Hold(e.Tool, e.Hold); show.Step(e.Tool, e.Flap, dt);
        if (left == e.Left) return;
        left = e.Left; var h = HandReach.Of(man.person); if (left) h.Hold(0, To.transform, To.transform.InverseTransformPoint(e.LeftAt), 0.2f); else h.Let(0, 0.2f);
    }
}
