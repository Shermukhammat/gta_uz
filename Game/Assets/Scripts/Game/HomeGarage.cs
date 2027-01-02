using System;
using System.Collections.Generic;
using UnityEngine;

/// The player's cars in the world. Everything he owns (MyCars) stands in its place with its colour, number and damage: three cars at home,
/// the others in the car parks and the hangar he bought (Garages). A place is filled when he comes near and emptied when he is far away, so many cars cost
/// the phone nothing. A car that he leaves somewhere waits there; when he is far away it comes home by itself. Walking to the house door saves.
public class HomeGarage : MonoBehaviour
{
    public static HomeGarage Instance { get; private set; }

    public CarCatalog catalog;
    public Transform[] spots = new Transform[3];            // the places at home
    public Transform[] hangar = new Transform[0];           // the places in his hangar outside the city (Garages.Hangar)
    public Transform door, desk;                            // desk = where the garage page opens (ShopDoors)
    public Material markerMaterial;
    public Action Rested;                                   // the player reached the door: GameFlow darkens the screen for a moment

    public const float Near = 150f, Far = 210f;             // m to a place: its car is made, and put away
    const float Reach = 1.7f, Lost = 260f, Wake = 35f;    // m: on the place; a car left so far behind comes home; closer than this it has physics
    const float Tick = 0.2f;

    readonly Dictionary<OwnCar, ICar> living = new Dictionary<OwnCar, ICar>();
    readonly Dictionary<OwnCar, int> seen = new Dictionary<OwnCar, int>();      // CarDamage.Changes when it was saved last
    readonly Dictionary<OwnCar, float> range = new Dictionary<OwnCar, float>(); // minutes of driving in it when it was saved last
    readonly List<OwnCar> all = new List<OwnCar>();
    Vector3[] at; Quaternion[] turn; bool[] real;           // every place: where it is, and whether the city has it
    RoadNetwork from;
    Marker[] marks;
    Marker doorMark;
    ICar last;                                              // the car the player sat in a moment ago
    float still, next, save;
    int done = -1;                                          // the place he has just parked on
    string news;                                            // said when the end scene is over
    bool atDoor = true;                                     // starts true so that a game that begins at the door does not save at once

    static readonly Color Glow = new Color(1f, 0.55f, 0.22f, 0.75f);

    void Awake()
    {
        Instance = this;
        MyCars.Load(catalog);
        marks = new Marker[Garages.Places];
        if (door)
        {
            doorMark = Marker.Make(transform, markerMaterial, 0.6f, 1.1f, Glow);
            doorMark.Put(door.position);
        }
        Prepare();
        MyCars.Changed += Sync;
        MyCars.Mended += Mended;
        Game.PlayerCarChanged += OnPlayerCar;
    }

    void OnDestroy()
    {
        MyCars.Changed -= Sync;
        MyCars.Mended -= Mended;
        Game.PlayerCarChanged -= OnPlayerCar;
        foreach (var c in living.Values) CarRegistry.Kept.Remove(c);
        if (Instance == this) Instance = null;
    }

    // ------------------------------------------------------------------ places
    void Prepare()
    {
        from = Game.Roads;
        at = new Vector3[Garages.Places]; turn = new Quaternion[at.Length]; real = new bool[at.Length];
        foreach (var l in Garages.All)
        {
            var built = l.first == 0 ? spots : l.hangar ? hangar : null;
            if (built != null)
                for (int i = 0; i < l.places && i < built.Length; i++) { if (!built[i]) continue; at[l.first + i] = built[i].position; turn[l.first + i] = built[i].rotation; real[l.first + i] = true; }
            var row = Garages.Row(from, l);
            for (int i = 0; i < row.Length; i++) { var p = from.parking[row[i]]; at[l.first + i] = p.pos; turn[l.first + i] = Quaternion.Euler(0f, p.yaw, 0f); real[l.first + i] = true; }
        }
        Reserve();
    }

    /// The city parks nobody on his places.
    void Reserve()
    {
        if (!TrafficManager.Instance || !from) return;
        foreach (var l in Garages.All) if (MyCars.Owns(l)) foreach (int i in Garages.Row(from, l)) TrafficManager.Instance.Reserve(i);
        reservedFor = TrafficManager.Instance;
    }
    TrafficManager reservedFor;

    bool Usable(int place) => place >= 0 && place < at.Length && real[place] && MyCars.Open(place);

    /// Where this place is. false = he has no such place.
    public bool PlaceOf(int place, out Vector3 pos, out Quaternion q)
    {
        bool ok = Usable(place);
        pos = ok ? at[place] : Vector3.zero; q = ok ? turn[place] : Quaternion.identity;
        return ok;
    }

    // ------------------------------------------------------------------ cars
    /// His car in the world, null = it is not there now.
    public ICar Of(OwnCar o) => o != null && living.TryGetValue(o, out var c) && c.Alive() ? c : null;

    /// The entry of a car in the world, null = it is not his.
    public OwnCar Own(ICar c)
    {
        if (c.Alive()) foreach (var p in living) if (p.Value == c) return p.Key;
        return null;
    }

    /// Puts his car here. Makes it, as it is saved, when it is not in the world.
    public ICar Bring(OwnCar o, Vector3 p, Quaternion q)
    {
        var c = Of(o);
        if (c == null)
        {
            var s = MyCars.Spec(o);
            if (!s || !s.prefab) return null;
            c = Instantiate(s.prefab, p, q).GetComponent<ICar>();
            Take(o, c);
            CarDamage.Of(c)?.Load(o.damage);
            Saved(o, c);
        }
        c.Driver = null;
        c.Simulated = true;
        c.Teleport(p, q);
        return c;
    }

    /// This car in the world is his now: bought in the shop, or parked on one of his places.
    public void Take(OwnCar o, ICar c)
    {
        living[o] = c;
        CarRegistry.Kept.Add(c);
        c.transform.name = "Own " + o.car;
        if (!CarDamage.Of(c) && c is CarController) c.transform.gameObject.AddComponent<CarDamage>();        // it would come with the next frame, too late for Load
        CarPapers.Of(c).mine = true;
        CarFuel.Of(c).Take(o.fuel);
        Dress(o, c);
        Saved(o, c);
    }

    void Dress(OwnCar o, ICar c)
    {
        if (c.Rig && c.Rig.Paint != o.paint) c.Rig.SetPaint(o.paint);
        var look = CarLook.Of(c);
        if (look && look.Number != o.plate) look.Set(o.plate);
    }

    /// To its place, or out of the world when that is far away.
    public void SendHome(OwnCar o)
    {
        var c = Of(o);
        if (c == null) return;
        if (PlaceOf(o.place, out var p, out var q) && (!Game.Focus || Flat(p, Game.Focus.position) < Far) && Empty(o.place, c)) { Note(o); Bring(o, p, q); }
        else PutAway(o);
    }

    void PutAway(OwnCar o)
    {
        Note(o);
        var c = Of(o);
        living.Remove(o); seen.Remove(o);
        if (c == null) return;
        CarRegistry.Kept.Remove(c);
        Destroy(c.transform.gameObject);
    }

    /// Every car stands in its place again: start of the game, back in the menu.
    public void Refresh(Vector3 where)
    {
        if (from != Game.Roads) Prepare();
        Copy();
        foreach (var o in all)
        {
            if (!PlaceOf(o.place, out var p, out var q) || Flat(p, where) > Near) { PutAway(o); continue; }
            if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(p, 2f, true);
            Note(o); Bring(o, p, q);
        }
        done = -1; still = 0f;
    }

    readonly List<(OwnCar own, Vector3 pos, Quaternion rot)> outside = new List<(OwnCar, Vector3, Quaternion)>();
    readonly List<ICar> hidden = new List<ICar>();

    /// A page with cars opens here (garage, showroom): one car after the other will stand on this point, so it has to be free. Cars of his that
    /// stand in the way go home, those of others that he left there are hidden. PutBack makes it as it was.
    public void Stage(Vector3 p, float radius)
    {
        if (from != Game.Roads) Prepare();
        outside.Clear(); hidden.Clear();
        NoteAll();
        foreach (var o in all)
        {
            var c = Of(o);
            if (c == null || PlaceOf(o.place, out var home, out _) && Flat(c.transform.position, home) < 3f) continue;
            outside.Add((o, c.transform.position, c.transform.rotation));
            if (Flat(c.transform.position, p) < radius) SendHome(o);
        }
        if (!TrafficManager.Instance) return;
        TrafficManager.Instance.LeftAround(p, radius, hidden);
        foreach (var c in hidden) c.transform.gameObject.SetActive(false);
        TrafficManager.Instance.ClearAround(p, radius);
    }

    /// The page closes: the cars he left in the streets stand there again. driven = the car he leaves with, whatever stood on its place stays away.
    public void PutBack(ICar driven)
    {
        const float Space = 4.5f;
        bool InTheWay(Vector3 p) => driven.Alive() && Flat(p, driven.transform.position) < Space;
        Copy();
        foreach (var l in outside)
        {
            if (!all.Contains(l.own) || driven.Alive() && Of(l.own) == driven || InTheWay(l.pos)) continue;
            Bring(l.own, l.pos, l.rot);
        }
        foreach (var c in hidden)
        {
            if (!c.Alive()) continue;
            c.transform.gameObject.SetActive(true);
            if (InTheWay(c.transform.position) && TrafficManager.Instance) TrafficManager.Instance.ClearAround(c.transform.position, 1f, true);
        }
        outside.Clear(); hidden.Clear();
        done = -1; still = 0f;
    }

    /// Does this car stand on a place at home? The garage page can open from it then.
    public bool AtHome(ICar c)
    {
        if (!c.Alive()) return false;
        for (int i = 0; i < Garages.All[0].places && i < at.Length; i++) if (Usable(i) && Flat(c.transform.position, at[i]) < Reach) return true;
        return false;
    }

    void Copy() { all.Clear(); foreach (var o in MyCars.All) all.Add(o); }

    // ------------------------------------------------------------------ what happens to them
    /// The damage of the car in the world goes into its entry. true = there was something new.
    public bool Note(OwnCar o)
    {
        var c = Of(o); var harm = c != null ? CarDamage.Of(c) : null;
        if (!harm || harm.Exploded || seen.TryGetValue(o, out int n) && n == harm.Changes) return false;
        o.damage = harm.Save();
        Saved(o, c);
        return true;
    }

    void Saved(OwnCar o, ICar c) { var harm = CarDamage.Of(c); seen[o] = harm ? harm.Changes : 0; }

    /// Has it used (or got) fuel for at least this many minutes since the last time? The sheet itself belongs to the entry already.
    bool Drank(OwnCar o, float least)
    {
        var s = MyCars.Spec(o); if (!s) return false;
        float now = Fuels.Rest(s, o.fuel);
        if (range.TryGetValue(o, out float was) && Mathf.Abs(now - was) < least) return false;
        range[o] = now;
        return true;
    }

    /// away: he may close the game now, everything counts. Else small changes of the fuel wait, so that the phone does not write all the time.
    void NoteAll(bool away = true)
    {
        bool any = false;
        Copy();
        foreach (var o in all) any |= Note(o) | Drank(o, away ? 0.02f : 1f);
        if (any) MyCars.Store();
    }

    void OnApplicationPause(bool away) { if (away) NoteAll(); }
    void OnApplicationQuit() => NoteAll();

    void OnPlayerCar(ICar c)
    {
        if (last != null && last != c && Own(last) is OwnCar left && (Note(left) | Drank(left, 0.02f))) MyCars.Store();
        last = c;
        if (c != null && Own(c) is OwnCar o) MyCars.Now = o;
    }

    void Mended(OwnCar o) { var c = Of(o); if (c == null) return; CarDamage.Of(c)?.Repair(); Saved(o, c); }

    /// Sold cars leave the world, painted ones get their colour, a new car park belongs to nobody else.
    void Sync()
    {
        gone.Clear();
        foreach (var p in living) { bool his = false; foreach (var o in MyCars.All) his |= o == p.Key; if (!his) gone.Add(p.Key); }
        foreach (var o in gone)
        {
            var c = Of(o);
            living.Remove(o); seen.Remove(o);
            if (c == null) continue;
            CarRegistry.Kept.Remove(c);
            Destroy(c.transform.gameObject);
        }
        foreach (var p in living) if (p.Value.Alive()) Dress(p.Key, p.Value);
        Reserve();
    }
    readonly List<OwnCar> gone = new List<OwnCar>();

    /// Burnt out: the wreck stays on the street and belongs to nobody.
    void Burnt(OwnCar o, ICar c)
    {
        living.Remove(o); seen.Remove(o);
        CarRegistry.Kept.Remove(c);
        CarPapers.Of(c).mine = false;
        if (TrafficManager.Instance) TrafficManager.Instance.Adopt(c);
        news = c.Spec.displayName + (MyCars.Burn(o) ? " yonib ketdi. Uyda yangisi kutyapti" : " yonib ketdi, endi u yo‘q");
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

    void Update()
    {
        if (Game.Mode == PlayerMode.Menu || !Game.Focus) return;
        Door();
        if (Time.time < next) return;
        next = Time.time + Tick;
        if (from != Game.Roads) Prepare();
        if (TrafficManager.Instance && reservedFor != TrafficManager.Instance) Reserve();
        Vector3 me = Game.Focus.position;
        Copy();
        foreach (var o in all) Mind(o, me);
        Rings(me);
        Park(me);
        if (news != null && !EndScene.Playing && !Health.Down) { Toast.Say(news); news = null; }
        if (Time.time >= save) { save = Time.time + 10f; NoteAll(false); }
    }

    /// One of his cars: does it have to be somewhere else?
    void Mind(OwnCar o, Vector3 me)
    {
        var c = Of(o);
        if (c != null)
        {
            var harm = CarDamage.Of(c);
            if (harm && harm.Exploded) { Burnt(o, c); return; }
            if (c == Game.PlayerCar || c.Driver != null) return;
        }
        bool has = PlaceOf(o.place, out var p, out var q);
        float home = has ? Flat(me, p) : float.MaxValue;
        if (c == null)
        {
            if (home < Near && !Hidden(o) && Empty(o.place, null) && (home > 0.8f * Near || !Seen(p))) Bring(o, p, q);
            return;
        }
        float off = Flat(c.transform.position, me);
        if (has && Flat(c.transform.position, p) < 3f)
        {
            if (home > Far) PutAway(o); else c.Simulated = home < Wake;
        }
        else if (off > Lost && home > 60f && !Chargers.Holds(c) && !Seen(c.transform.position)) SendHome(o);
        else c.Simulated = off < Wake || c.Simulated && c.SpeedKmh > 0.5f;
    }

    static bool Seen(Vector3 p) => TrafficManager.Instance && TrafficManager.Instance.Seen(p);

    /// A car of which the wreck still burns in front of him does not wait at home at the same time.
    static bool Hidden(OwnCar o) => EndScene.Playing || Health.Down;

    /// No car stands on this place, except this one.
    bool Empty(int place, ICar but)
    {
        Vector3 p = at[place];
        for (int i = 0; i < CarRegistry.All.Count; i++) { var c = CarRegistry.All[i]; if (c != but && c.Alive() && Flat(c.transform.position, p) < 2.2f) return false; }
        foreach (var c in CarRegistry.Kept) if (c != but && c.Alive() && Flat(c.transform.position, p) < 2.2f) return false;
        return true;
    }

    /// Places where the car he drives can stay get a ring of light.
    void Rings(Vector3 me)
    {
        var c = Autopilot.On ? null : Game.PlayerCar;
        bool may = c != null && (!MyCars.Full || Own(c) != null);
        for (int i = 0; i < marks.Length; i++)
        {
            bool on = may && Usable(i) && Flat(me, at[i]) < 45f && Flat(c.transform.position, at[i]) > Reach && Empty(i, c);
            if (!on) { if (marks[i]) marks[i].Show(false); continue; }
            if (!marks[i]) marks[i] = Marker.Make(transform, markerMaterial, 1.35f, 0.7f, Glow);
            Vector3 p = at[i];
            if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 4f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) p = hit.point;
            marks[i].Put(p);
        }
    }

    void Park(Vector3 me)
    {
        var c = Autopilot.On ? null : Game.PlayerCar;
        int here = -1;
        if (c != null) for (int i = 0; i < at.Length && here < 0; i++) if (Usable(i) && Flat(c.transform.position, at[i]) < Reach) here = i;
        if (here < 0) { done = -1; still = 0f; return; }
        if (here == done) return;
        still = c.SpeedKmh < 1.5f ? still + Tick : 0f;
        if (still < 0.7f) return;
        still = 0f; done = here;
        Arrive(c, here);
    }

    /// He stopped on one of his places.
    void Arrive(ICar c, int place)
    {
        var harm = CarDamage.Of(c);
        if (harm && (harm.Burning || harm.Exploded)) return;
        var o = Own(c);
        if (o != null)
        {
            MyCars.Park(o, place);
            Note(o); MyCars.Store();
            Toast.Say(c.Spec.displayName + " o‘z joyida, hammasi saqlandi");
        }
        else
        {
            var look = CarLook.Of(c);
            o = MyCars.Keep(c.Spec.id, look ? look.Number : "", c.Rig ? c.Rig.Paint : Color.white, harm ? harm.Save() : null, place, CarFuel.Of(c).sheet);
            if (o == null) { Sfx.Play2D("ui_back"); Toast.Say($"Garaj to‘la ({MyCars.All.Count}/{MyCars.Places}). Avval mashina soting yoki yangi garaj oling"); return; }
            Take(o, c);
            MyCars.Now = o;
            Toast.Say($"{c.Spec.displayName} garajga saqlandi ({MyCars.All.Count}/{MyCars.Places})");
        }
        Sfx.Play2D("ui_ok", 0.8f);
    }

    void Door()
    {
        if (!door) return;
        float d = Vector3.Distance(Game.Focus.position, door.position);
        if (Game.Mode != PlayerMode.OnFoot || d > 2.6f) { atDoor = false; return; }
        if (atDoor || d > 1.1f) return;
        atDoor = true;
        NoteAll();
        Sfx.Play("door_close", door.position, 0.8f, 0.85f);
        Rested?.Invoke();
        DayClock.Save(); PlayerPrefs.Save();
    }
}
