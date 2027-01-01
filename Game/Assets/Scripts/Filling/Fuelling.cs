using System;
using System.Collections.Generic;
using UnityEngine;

/// Fillings one can watch. The page at the pumps and the buttons at the charging posts ask here. When the hero can do it with his own hands, or the man of the
/// station for gas, it is played and seen from a camera beside the car. When not (somebody is after him, no room to walk) it says no, and the one who asked
/// does it the short way. The cables of cars that charge are from here too.
/// Comes after the animation of the picture: it bends arms and backs to the tools.
[DefaultExecutionOrder(119)]
public class Fuelling : MonoBehaviour
{
    public Material toolMaterial;
    public PlayerOnFoot hero;
    public ChaseCamera chase;
    public Chargers chargers;

    /// One filling that goes on, and who is busy with it.
    class Act
    {
        public Errand e; public FillShow show; public Stations.Station at; public ICar car; public Vector3 stood;
        public Person person; public HandTool arm; public bool left, bonnet;
    }
    Act mine, his, seen;                       // the hero's, the one of the man of the station, and which of them the camera shows
    readonly FillView view = new FillView();
    StationMan man; Stations.Station empty;    // empty = its man ran away
    Func<float, bool> part;
    float nextMan, page; Vector3 refused; bool noWay;

    public static Fuelling Instance { get; private set; }
    /// The screen belongs to a filling now: no buttons of the city.
    public static bool Playing => Instance && Instance.seen != null;
    /// A page covers the right side of the picture.
    public static bool Paged { get; set; }

    void Awake() { Instance = this; Paged = false; part = Play; }
    void OnDestroy() { if (Instance == this) Instance = null; }

    // ======================================================================== what others ask for
    static bool Calm(ICar c) => c.Alive() && Wanted.Stars == 0 && !StreetRace.Busy && !Health.Down && !EndScene.Playing && !(c is CarController w && w.Wrecked);

    /// The tool for this fuel comes, and In says when it sits in the car. false = nobody can bring it.
    public static bool Bring(Stations.Station s, ICar c, Fuel f)
    {
        var me = Instance; if (!me || !Calm(c)) return false;
        return Fuels.IsGas(f) ? me.Gas(s, c, true) : me.Petrol(s, c);
    }

    static Act Of(Fuel f) => !Instance ? null : Fuels.IsGas(f) ? Instance.his : Instance.mine;
    public static bool In(Fuel f) { var a = Of(f); return a != null && a.e.Plugged && !a.e.Back; }
    /// Somebody is on the way with it.
    public static bool Comes(Fuel f) { var a = Of(f); return a != null && !a.e.Plugged && !a.e.Back && (a == Instance.mine || a.e.asked); }

    /// The rest of the way in the dark.
    public static void Hurry()
    {
        var me = Instance; if (!me || me.seen == null || ShortFade.Running) return;
        ShortFade.Run(() => { if (me && me.seen != null) me.seen.e.Skip(); });
    }

    /// The page is closed: everything goes back to its place, and he gets in.
    public static void Back()
    {
        Paged = false; var me = Instance; if (!me) return;
        if (me.mine != null) me.mine.e.Return();
        if (me.his != null && me.his.e.asked) me.his.e.Return();
        if (me.seen != null && me.seen == me.his) { if (me.his.e.Touches) me.Hold(true); else me.Seen(); }
    }

    /// A customer with a gas bottle stands at the pumps: the man goes to the hose before he is asked.
    public static void Expect(Stations.Station s, ICar c)
    {
        var me = Instance; if (!me || me.his != null || me.man == null || me.man.of != s || !Calm(c) || me.noWay && (c.transform.position - me.refused).sqrMagnitude < 0.1f) return;
        if (!s.Sells(Fuels.Gas(CarFuel.Of(c).sheet))) return;
        me.noWay = !me.Gas(s, c, false); me.refused = c.transform.position;
    }

    /// He gets out and plugs his car in. Then he is free to go.
    public static bool Plug(ICar c)
    {
        var me = Instance; if (!me || !me.chargers || !Calm(c) || me.mine != null || !me.Post(c, out var p, out var s) || !p.ok) return false;
        return me.Begin(p, s, c, Errand.Job.Plug, true);
    }

    /// He pulls the plug and hangs it back: on foot, or out of the car and in again.
    public static bool Unplug(ICar c)
    {
        var me = Instance; if (!me || !me.chargers || !Calm(c) || me.mine != null || !me.Post(c, out var p, out var s) || !p.ok) return false;
        return me.Begin(p, s, c, Errand.Job.Unplug, c == Game.PlayerCar);
    }

    /// Where his hand finds the plug of a car that hangs at a post: for the button he gets there.
    public static bool Socket(ICar c, out Vector3 at)
    {
        at = default; var me = Instance; if (!me) return false;
        foreach (var k in me.cables) if (k.car == c && k.show != null) { at = k.show.plan.filler.at; return true; }
        return false;
    }

    /// Is the tool of this holder in somebody's hand or in a car? hangs = where it would be.
    public static bool Out(Vector3 hangs)
    {
        var me = Instance; if (!me) return false;
        if (Same(me.mine, hangs) || Same(me.his, hangs)) return true;
        foreach (var k in me.cables) if ((k.hangs - hangs).sqrMagnitude < 0.01f) return true;
        return false;
    }
    static bool Same(Act a, Vector3 hangs) => a != null && a.show != null && (a.show.plan.hangs.at - hangs).sqrMagnitude < 0.01f;

    // ======================================================================== beginning
    readonly List<WalkWay.Block> others = new List<WalkWay.Block>();

    /// The cars that stand around this one.
    List<WalkWay.Block> Near(ICar c)
    {
        others.Clear(); var all = CarRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            var x = all[i]; if (!x.Alive() || x == c || !x.Rig || (x.transform.position - c.transform.position).sqrMagnitude > 144f) continue;
            var b = x.Rig.bounds; others.Add(new WalkWay.Block(x.transform.TransformPoint(b.center), x.transform.eulerAngles.y, b.extents.x, b.extents.z));
        }
        return others;
    }

    static FuelPlan.Shape Shape(ICar c)
    {
        var r = c.Rig; var b = r.bounds; var door = DoorMover.Has(c) ? DoorMover.Of(c) : null;
        var s = FuelPlan.Shape.Of(c.transform.position, c.transform.rotation, b.min, b.max, r.fill, r.fillOut, r.plug, r.plugOut, r.valve, door ? door.EdgeZ : r.driverSeat.z - 0.32f);
        s.bonnet &= CarDoors.Has(c, CarPart.Hood); return s;
    }

    /// The place on the pump: AI-92 green, AI-95 yellow, diesel red.
    static int Hook(CarSpec s) => s.grade == "Dizel" ? 2 : s.grade == "AI-95" ? 1 : 0;

    bool Petrol(Stations.Station s, ICar c)
    {
        var p = FuelPlan.Petrol(s, Shape(c), Hook(c.Spec), Near(c)); if (!p.ok) return false;
        if (mine == null) return Begin(p, s, c, Errand.Job.Fill, true);
        if (mine.car != c || mine.e.job != Errand.Job.Fill) return false;
        mine.e.Change(p); See(mine); return true;
    }

    bool Gas(Stations.Station s, ICar c, bool asked)
    {
        if (his != null && his.car == c && !his.e.Back) { if (asked) { his.e.asked = true; See(his); } return true; }
        if (man == null || !man.Here || man.of != s) return false;
        var p = FuelPlan.Gas(s, Shape(c), Near(c)); if (!p.ok) return false;
        if (his != null) { his.e.Skip(); while (his != null && his.e.Runs) if (!his.e.Step(60f)) Done(his); }      // he was still on the way home from the last one
        his = new Act { e = new Errand(p, man, Errand.Job.Gas, false, false, man.home) { asked = asked, Sound = Loud }, at = s, car = c, stood = c.transform.position, person = man.person };
        Dress(his, p.hangs); if (asked) See(his); return true;
    }

    bool Begin(FuelPlan p, Stations.Station s, ICar c, Errand.Job job, bool fromSeat)
    {
        if (!hero || !hero.person || !hero.Play(part)) return false;
        mine = new Act { e = new Errand(p, hero, job, fromSeat, fromSeat && job != Errand.Job.Plug) { Sound = Loud }, at = s, car = c, stood = c.transform.position, person = hero.person };
        if (job == Errand.Job.Plug) mine.e.In = () => Chargers.Say(chargers.Begin(c));
        if (job == Errand.Job.Unplug) { mine.e.Off = () => chargers.Stop(c); mine.show = Cut(c); }
        if (fromSeat) c.Ignition = false;
        Dress(mine, mine.e.Tool); See(mine); return true;
    }

    void Dress(Act a, FuelPlan.Grip at) { a.arm = new HandTool(a.person); if (a.show == null) a.show = new FillShow(a.e.plan, a.car, toolMaterial, at); }

    /// Plug and socket are heard from Chargers, also when nobody is seen doing it.
    static void Loud(string id, Vector3 at, float loud) { if (id != "plug" && id != "unplug") Sfx.Play(id, at, loud); }

    // ======================================================================== going on
    /// Nothing came between.
    bool Goes(Act a) => a.car.Alive() && (a.car.transform.position - a.stood).sqrMagnitude < 0.25f && Calm(a.car);

    /// One picture of the hero's part. false = it is over.
    bool Play(float dt)
    {
        if (mine == null) return false;
        if (!Goes(mine)) { Drop(mine); hero.Break(); return false; }
        if (mine.e.Step(dt)) return true;
        Done(mine); return false;
    }

    void Update()
    {
        if (mine != null && !hero.Plays(part)) Drop(mine);                       // a page, the hospital or something else has taken him
        if (Game.Paused) return;
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        Man(dt);
    }

    void Man(float dt)
    {
        if (man != null && !man.Here) { if (his != null) Drop(his); man.Leave(); empty = man.of; man = null; }
        if (his != null)
        {
            if (!Goes(his) && !his.e.Back) { if (his.e.Touches) Drop(his); else his.e.Return(); }
            if (his != null && !his.e.Step(dt)) Done(his);
            if (his != null && seen == his && his.e.Back && !his.e.Touches) Seen();
        }
        else if (man != null)
        {
            Vector3 off = man.At - man.home.at; off.y = 0f;
            if (off.sqrMagnitude > 0.01f && last != null) his = new Act { e = new Errand(last, man, Errand.Job.Home, false, false, man.home), car = lastCar, at = man.of };      // he was sent away in the middle of it
            else man.Wait(dt);
        }
        if (Time.time < nextMan) return;
        nextMan = Time.time + 0.5f; if (Game.Mode == PlayerMode.Menu || !Game.Focus) return;
        Vector3 me = Game.Focus.position; Stations.Station near = null; float d = 1e9f;
        foreach (var s in Stations.All) if (!s.charges && s.gas != Fuel.None && (s.at - me).sqrMagnitude < d) { d = (s.at - me).sqrMagnitude; near = s; }
        if (empty != null && (empty != near || d > 150f * 150f)) empty = null;
        if (man != null && (man.of != near || d > 130f * 130f) && his == null) { man.Leave(); man = null; }
        if (man == null && near != null && near != empty && d < 95f * 95f) man = StationMan.Come(near);
    }
    FuelPlan last; ICar lastCar;

    void Done(Act a)
    {
        if (a.e.job == Errand.Job.Plug && a.show != null && a.e.Plugged) { cables.Add(new Cable { car = a.car, show = a.show, hangs = a.show.plan.hangs.at }); a.show = null; }      // it stays as he put it in
        Drop(a);
    }

    /// Hands off, and nothing is left of it.
    void Drop(Act a)
    {
        if (a.show != null) { a.show.Gone(); a.show = null; }
        if (a.left && a.person) HandReach.Of(a.person).Let(0, 0.15f);
        if (a.bonnet && a.car.Alive()) CarDoors.Set(a.car, CarPart.Hood, false);
        if (a == mine) mine = null; if (a == his) { his = null; last = a.e.job == Errand.Job.Home ? null : a.e.plan; lastCar = a.car; }
        if (seen == a) Seen();
    }

    /// What the camera showed is over. The hero may still be outside with a nozzle, otherwise he drives on.
    void Seen()
    {
        seen = null; if (mine != null) { See(mine); return; }
        if (chase) chase.Unwatch();
        Hold(false);
    }

    /// He does not drive off while the man still shuts the bonnet.
    void Hold(bool on)
    {
        if (!Game.PlayerCar.Alive() || !(Game.PlayerCar.Driver is PlayerDriver p)) return;
        p.hold = on; if (!on) Game.PlayerCar.Ignition = true;
    }

    // ======================================================================== what one sees
    void LateUpdate()
    {
        float dt = Game.Paused ? 0f : Mathf.Min(Time.deltaTime, 0.05f);
        if (mine != null) Show(mine, dt);
        if (his != null) Show(his, dt);
        Cables(dt);
        if (seen != null) Look(seen, dt);
        Button();
    }

    void Show(Act a, float dt)
    {
        var e = a.e; if (!a.person) return;
        if (a.show != null)
        {
            if (a.show.plan != e.plan) a.show.Take(e.plan, e.Tool);
            a.arm.Hold(e.Tool, e.Hold); a.show.Step(e.Tool, e.Flap, dt);
        }
        if (!a.car.Alive()) return;
        if (a.left != e.Left)
        {
            a.left = e.Left; var h = HandReach.Of(a.person);
            if (e.Left) h.Hold(0, a.car.transform, a.car.transform.InverseTransformPoint(e.LeftAt), 0.2f); else h.Let(0, 0.2f);
        }
        if (a.bonnet != e.Bonnet) { a.bonnet = e.Bonnet; CarDoors.Set(a.car, CarPart.Hood, e.Bonnet); }
    }

    const float Fov = 50f;
    const int Walls = 1 << Layers.Building | 1 << Layers.Prop | 1;
    static readonly RaycastHit[] hits = new RaycastHit[12];

    void See(Act a) { if (seen == a) return; seen = a; page = Paged ? 1f : 0f; view.Begin(a.e.plan, a == mine, (p, q) => Blocked(a.e.plan, p, q)); }

    /// Something of the city between two points which the plan does not know: a wall, a tree.
    static bool Blocked(FuelPlan plan, Vector3 from, Vector3 to)
    {
        if (Physics.CheckSphere(from, 0.09f, Walls, QueryTriggerInteraction.Ignore)) return true;
        Vector3 way = to - from; int n = Physics.RaycastNonAlloc(from, way.normalized, hits, way.magnitude, Walls, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++)
        {
            bool known = false; var p = new Vector2(hits[i].point.x, hits[i].point.z);
            foreach (var b in plan.blocks) if (b.Away(p) < 0.12f) { known = true; break; }
            if (!known) return true;
        }
        return false;
    }

    /// A camera on a stand that turns after him. Beside a page he is in the middle of what is left of the picture.
    void Look(Act a, float dt)
    {
        if (!chase) return;
        view.Step(a.e.who.At + Vector3.up * 1.15f, a.e.Tool.at, a.e.Hold, dt);
        page = Mathf.MoveTowards(page, Paged ? 1f : 0f, dt * 2.2f);
        float wide = Screen.width / (float)Mathf.Max(1, Screen.height), share = PumpPage.Wide / (1080f * wide);      // of the picture that the page covers
        float turn = Mathf.Atan(Mathf.SmoothStep(0f, 1f, page) * share * Mathf.Tan(Fov * 0.5f * Mathf.Deg2Rad) * wide) * Mathf.Rad2Deg;
        chase.Watch(view.at, Quaternion.AngleAxis(turn, Vector3.up) * Quaternion.LookRotation(view.look - view.at, Vector3.up), Fov);
    }

    GameObject canvas;
    void Button()
    {
        bool on = seen != null && !Paged && !Game.Paused && !ShortFade.Running;
        if (!canvas)
        {
            if (!on) return;
            var c = Ui.RootCanvas("FillCanvas", 11); canvas = c.gameObject; canvas.transform.SetParent(transform, false);
            Ui.Slant(c.transform, "TEZROQ", Ui.BottomRight, new Vector2(-70f, 100f), new Vector2(340f, 108f), Hurry, false, "next", 48);
        }
        if (canvas.activeSelf != on) canvas.SetActive(on);
    }

    // ======================================================================== cables of cars that charge
    class Cable { public ICar car; public FillShow show; public Hose hose; public Vector3 hangs; public void Gone() { if (show != null) show.Gone(); if (hose) Destroy(hose.gameObject); } }
    readonly List<Cable> cables = new List<Cable>();
    float nextCable;

    /// The cable of this car belongs to somebody's hands now.
    FillShow Cut(ICar c)
    {
        for (int i = 0; i < cables.Count; i++) if (cables[i].car == c && cables[i].show != null) { var s = cables[i].show; cables.RemoveAt(i); return s; }
        return null;
    }

    void Cables(float dt)
    {
        if (Time.time >= nextCable && chargers)
        {
            nextCable = Time.time + 0.3f; Vector3 me = Game.Focus ? Game.Focus.position : Vector3.zero;
            for (int i = cables.Count - 1; i >= 0; i--) if (!cables[i].car.Alive() || !Chargers.Holds(cables[i].car) || (cables[i].car.transform.position - me).sqrMagnitude > 80f * 80f) { cables[i].Gone(); cables.RemoveAt(i); }
            var all = chargers.All;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i].car; if (!c.Alive() || mine != null && mine.car == c || (c.transform.position - me).sqrMagnitude > 60f * 60f) continue;
                bool has = false; foreach (var k in cables) has |= k.car == c; if (has) continue;
                var made = new Cable { car = c }; bool good = Post(c, out var p, out _) && p.ok; if (p != null) made.hangs = p.hangs.at;
                if (good) made.show = new FillShow(p, c, toolMaterial, p.sits); else if (bay.of != null) made.hose = Hose.Plug(bay, c);
                cables.Add(made);
            }
        }
        for (int i = 0; i < cables.Count; i++) { var s = cables[i].show; if (s != null) s.Step(s.plan.sits, 1f, dt); }
    }

    Stations.Bay bay;                          // the one that Post found last

    /// The post before this car, and how one plugs it in there.
    bool Post(ICar c, out FuelPlan plan, out Stations.Station of)
    {
        plan = null; of = null; bay = default; float d = 6f; bool middle = false;
        foreach (var s in Stations.All)
        {
            if (!s.charges || (s.at - c.transform.position).sqrMagnitude > 400f) continue;
            var bays = Stations.Bays(s, Game.Roads); int mid = 0;
            for (int i = 1; i < bays.Count; i++) if ((bays[i].pos - s.at).sqrMagnitude < (bays[mid].pos - s.at).sqrMagnitude) mid = i;      // StationBuilder puts the big sign there
            for (int i = 0; i < bays.Count; i++) { Vector3 off = bays[i].pos - c.transform.position; off.y = 0f; if (off.sqrMagnitude < d) { d = off.sqrMagnitude; bay = bays[i]; of = s; middle = i == mid; } }
        }
        if (of == null) return false;
        plan = FuelPlan.Charge(bay, Shape(c), middle, Near(c)); return true;
    }
}
