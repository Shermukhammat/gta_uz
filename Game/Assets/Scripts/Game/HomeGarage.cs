using System;
using UnityEngine;

/// The player's home. Any car parked in one of the three garage places is kept with its colour, also after the game
/// is closed. Walking to the house door saves the game.
public class HomeGarage : MonoBehaviour
{
    [Serializable] class Slot { public string car = "", plate = ""; public Color paint = Color.white; public bool manual; }
    [Serializable] class Save { public Slot[] slots; }

    public CarCatalog catalog;
    public Transform[] spots = new Transform[3];
    public Transform door;
    public Material markerMaterial;
    public Action Rested;                     // the player reached the door: GameFlow darkens the screen for a moment

    const string Pref = "garage";
    Slot[] slots;
    ICar[] cars;
    Marker[] marks;
    Marker doorMark;
    float still, nextLook;
    bool atDoor = true;                       // starts true so that a game that begins at the door does not save at once

    void Awake()
    {
        cars = new ICar[spots.Length];
        marks = new Marker[spots.Length];
        var glow = new Color(1f, 0.55f, 0.22f, 0.75f);
        for (int i = 0; i < spots.Length; i++) { marks[i] = Marker.Make(transform, markerMaterial, 1.35f, 0.7f, glow); marks[i].Show(false); }
        doorMark = Marker.Make(transform, markerMaterial, 0.6f, 1.1f, glow);
        doorMark.Put(door.position);
        Load();
    }

    /// Every kept car stands in its place again (start of the game, back in the menu).
    public void Refresh()
    {
        for (int i = 0; i < spots.Length; i++)
            if (!Alive(cars[i]) || Flat(cars[i].transform.position, spots[i].position) > 3f) BringHome(i);
    }

    public int Count { get { int n = 0; foreach (var s in slots) if (s.car != "") n++; return n; } }

    void Load()
    {
        var s = JsonUtility.FromJson<Save>(PlayerPrefs.GetString(Pref, "{}"));
        slots = new Slot[spots.Length];
        for (int i = 0; i < slots.Length; i++) slots[i] = s?.slots != null && i < s.slots.Length && s.slots[i] != null ? s.slots[i] : new Slot();
    }

    void Store()
    {
        PlayerPrefs.SetString(Pref, JsonUtility.ToJson(new Save { slots = slots }));
        PlayerPrefs.Save();
    }

    static bool Alive(ICar c) => CarRegistry.Alive(c);

    /// Puts the kept car of this place back into the garage.
    void BringHome(int i)
    {
        if (slots[i].car == "") return;
        var spec = catalog.Find(slots[i].car);
        if (!spec || spec.id != slots[i].car || !spec.prefab) return;
        if (!Alive(cars[i]))
        {
            cars[i] = Instantiate(spec.prefab, spots[i].position, spots[i].rotation).GetComponent<ICar>();
            cars[i].transform.name = "Garage " + spec.id;
            CarRegistry.Kept.Add(cars[i]);
        }
        cars[i].Driver = null;
        cars[i].Teleport(spots[i].position, spots[i].rotation);
        CarDamage.Of(cars[i])?.Repair();
        if (cars[i].Rig) cars[i].Rig.SetPaint(slots[i].paint);
        if (Plates.Valid(slots[i].plate)) CarLook.Of(cars[i])?.Set(slots[i].plate);
        var papers = CarPapers.Of(cars[i]);
        papers.mine = true; papers.manual = slots[i].manual;
    }

    static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

    void Update()
    {
        if (Game.Mode == PlayerMode.Menu || !Game.Focus) return;
        float home = Flat(Game.Focus.position, spots[1].position);
        Door();
        if (Time.time >= nextLook) { nextLook = Time.time + 1f; Look(home); }
        if (home > 45f) return;

        var c = Game.PlayerCar;
        int at = -1;
        for (int i = 0; i < spots.Length; i++)
            if (c != null && Flat(c.transform.position, spots[i].position) < 1.7f) at = i;
        still = at >= 0 && c.SpeedKmh < 1.5f ? still + Time.deltaTime : 0f;
        if (still <= 0.7f) return;
        still = 0f;
        var harm = CarDamage.Of(c);
        if (harm && harm.Hurt && !harm.Burning) { harm.Repair(); Sfx.Play2D("ui_ok", 0.8f); Toast.Say(c.Spec.displayName + " ta’mirlandi"); }
        if (cars[at] != c) Keep(c, at);
    }

    void Keep(ICar c, int i)
    {
        for (int k = 0; k < cars.Length; k++)
            if (cars[k] == c) { cars[k] = null; slots[k] = new Slot(); }          // moved to another place
        if (Alive(cars[i])) { CarRegistry.Kept.Remove(cars[i]); if (TrafficManager.Instance) TrafficManager.Instance.Adopt(cars[i]); }
        cars[i] = c;
        var papers = CarPapers.Of(c);
        papers.mine = true;
        var look = CarLook.Of(c);
        slots[i] = new Slot { car = c.Spec.id, plate = look ? look.Number : "", paint = c.Rig ? c.Rig.Paint : Color.white, manual = papers.manual };
        CarRegistry.Kept.Add(c);
        Store();
        Sfx.Play2D("ui_ok", 0.8f);
        Toast.Say($"{c.Spec.displayName} garajga saqlandi ({Count}/{slots.Length})");
    }

    /// Once a second: free places get a mark, cars left far away come home while nobody looks, distant ones rest.
    void Look(float home)
    {
        bool driving = Game.PlayerCar != null;
        for (int i = 0; i < spots.Length; i++)
        {
            bool alive = Alive(cars[i]);
            float away = alive ? Flat(cars[i].transform.position, spots[i].position) : float.MaxValue;
            marks[i].Show(driving && home < 45f && away > 3f && cars[i] != Game.PlayerCar);
            if (marks[i].gameObject.activeSelf) marks[i].Put(spots[i].position);
            if (slots[i].car == "" || (alive && cars[i] == Game.PlayerCar)) continue;
            if (home > 90f && away > 40f && (!alive || Flat(cars[i].transform.position, Game.Focus.position) > 120f)) BringHome(i);
            else if (alive && away < 3f && cars[i].Driver == null) cars[i].Simulated = home < 35f;
        }
    }

    void Door()
    {
        float d = Vector3.Distance(Game.Focus.position, door.position);
        if (Game.Mode != PlayerMode.OnFoot || d > 2.6f) { atDoor = false; return; }
        if (atDoor || d > 1.1f) return;
        atDoor = true;
        PlayerPrefs.Save();
        Sfx.Play("door_close", door.position, 0.8f, 0.85f);
        Rested?.Invoke();
    }
}
