using System;
using System.Collections.Generic;
using UnityEngine;

/// One car of the player as it is saved.
[Serializable]
public class OwnCar
{
    public int key;                           // never used twice
    public string car = "", plate = "";
    public Color paint = Color.white;
    public bool gift;                         // the first car: costs nothing and always comes back
    public bool stolen;                       // from the street, no papers
    public int place = -1;                    // in the garages (Garages.cs), -1 = none is left for it: only the menu brings it
    public DamageSheet damage = new DamageSheet();
    public FuelSheet fuel = new FuelSheet();
}

/// The cars of the player: given at the start, bought, or taken from the street and parked in a garage. All of it is saved, also the damage.
/// Only lists and rules; HomeGarage puts the cars into the world and tells what happens to them.
public static class MyCars
{
    public enum Deal { Done, Full, Poor }

    [Serializable] class File { public int version, next, now; public OwnCar[] cars; public string[] lots; }

    const string Pref = "cars";
    static readonly List<OwnCar> cars = new List<OwnCar>();
    static readonly HashSet<string> lots = new HashSet<string>();
    static CarCatalog catalog;
    static int next = 1;
    static OwnCar now;

    /// Something was bought, sold, lost, painted or moved.
    public static event Action Changed;
    /// A repair was paid: the car in the world must be made whole too.
    public static event Action<OwnCar> Mended;
    public static IReadOnlyList<OwnCar> All => cars;
    /// Films and pictures want to begin with a car of this kind: it is given to the player when the list is read. null in the game.
    public static string Wish;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Changed = null; Mended = null; Wish = null; Forget(); }

    /// Drops what is in memory, not what is saved.
    public static void Forget() { foreach (var o in cars) Plates.LetGo(o.plate); cars.Clear(); lots.Clear(); catalog = null; now = null; next = 1; }

    public static CarSpec Spec(OwnCar o) => o != null && catalog ? catalog.Find(o.car) : null;

    /// The car that waits in front of the house: chosen in the menu, or the one he drove last.
    public static OwnCar Now
    {
        get => now ?? (cars.Count > 0 ? cars[0] : null);
        set { if (value == null || value == now || !cars.Contains(value)) return; now = value; Store(); }
    }

    // ------------------------------------------------------------------ places
    public static bool Owns(Garages.Lot l) => l != null && (l.price <= 0 || lots.Contains(l.id));
    public static bool Open(int place) => Owns(Garages.Of(place));
    public static int Places { get { int n = 0; foreach (var l in Garages.All) if (Owns(l)) n += l.places; return n; } }
    public static bool Full => cars.Count >= Places;
    public static OwnCar At(int place) { if (place >= 0) foreach (var o in cars) if (o.place == place) return o; return null; }
    /// The first place of his that belongs to no car, -1 = none.
    public static int FreePlace() { for (int p = 0; p < Garages.Places; p++) if (Open(p) && At(p) == null) return p; return -1; }

    /// false = not enough money.
    public static bool BuyLot(Garages.Lot l)
    {
        if (l == null) return false;
        if (Owns(l)) return true;
        if (!Wallet.Pay(l.price, l.name)) return false;
        lots.Add(l.id); Settle(); Say();
        return true;
    }

    /// The car stands here now. Whoever had this place gets the old one of this car.
    public static void Park(OwnCar o, int place)
    {
        if (o == null || o.place == place || !Open(place) || !cars.Contains(o)) return;
        var other = At(place);
        if (other != null) other.place = o.place;
        o.place = place;
        Say();
    }

    /// Cars without a place take the free ones.
    static void Settle() { foreach (var o in cars) if (o.place < 0) o.place = FreePlace(); }

    // ------------------------------------------------------------------ buying and losing
    /// Has he a car of this kind, bought or given?
    public static bool Has(CarSpec s) { if (s) foreach (var o in cars) if (o.car == s.id && !o.stolen) return true; return false; }

    public static Deal Buy(CarSpec s, Color paint, string plate, out OwnCar got)
    {
        got = null;
        if (Full) return Deal.Full;
        if (!Wallet.Pay(s.price, "Mashina: " + s.displayName)) return Deal.Poor;
        got = Add(s.id, plate, paint);
        Say();
        return Deal.Done;
    }

    /// A car from the street that he parked in his garage. place -1 = any. null = all places belong to other cars.
    public static OwnCar Keep(string car, string plate, Color paint, DamageSheet damage, int place, FuelSheet fuel = null)
    {
        if (Full) return null;
        if (place < 0 || !Open(place)) place = FreePlace();
        var other = At(place);
        if (other != null) other.place = FreePlace();
        var o = Add(car, plate, paint); o.stolen = true; o.place = place;
        if (damage != null) o.damage = damage;
        if (fuel != null) o.fuel = fuel;
        Say();
        return o;
    }

    static OwnCar Add(string car, string plate, Color paint)
    {
        var o = new OwnCar { key = next++, car = car, paint = paint, place = FreePlace() };
        o.plate = Plates.Valid(plate) && !Plates.Owned(plate) ? plate : Plates.New();
        Plates.Hold(o.plate);
        cars.Add(o);
        return o;
    }

    static void Remove(OwnCar o)
    {
        Plates.LetGo(o.plate); cars.Remove(o);
        if (now == o) now = null;
        if (cars.Count == 0) Give();
        Settle();
    }

    /// Nobody is left without a car.
    static OwnCar Give()
    {
        var s = catalog && catalog.cars.Length > 0 ? catalog.Find(CarCatalog.First) : null;
        if (!s) return null;
        var o = Add(s.id, null, s.paints.Length > 0 ? s.paints[0] : Color.white);
        o.gift = true;
        return o;
    }

    public static bool CanSell(OwnCar o) => o != null && cars.Contains(o) && !(o.gift && cars.Count == 1);

    /// What a buyer pays for it as it is now. A gift is only given away.
    public static long Worth(OwnCar o) { var s = Spec(o); return !s || o.gift ? 0 : CarWorth.Value(s.price, o.damage, CarWorth.PartsOf(s), o.stolen); }

    /// What the repair shop asks for it as it is now.
    public static long Bill(OwnCar o) { var s = Spec(o); return s ? CarWorth.Repair(s.price, o.damage, CarWorth.PartsOf(s)) : 0; }

    /// Gives the money and returns how much it was. som, why: another buyer than the dealer who comes home.
    public static long Sell(OwnCar o, long som = -1, string why = "Sotildi: ")
    {
        if (!CanSell(o)) return 0;
        if (som < 0) som = Worth(o);
        string name = Spec(o) ? Spec(o).displayName : o.car;
        Remove(o);
        if (som > 0) Wallet.Add(som, why + name);
        Say();
        return som;
    }

    /// It burnt out. true = it was the gift: a new one like it waits at home.
    public static bool Burn(OwnCar o)
    {
        if (o == null || !cars.Contains(o)) return false;
        if (o.gift) { o.damage = new DamageSheet(); o.fuel = new FuelSheet(); } else Remove(o);
        Say();
        return o.gift;
    }

    // ------------------------------------------------------------------ changes
    /// Whole again for this much money. false = not enough, nothing happened.
    public static bool Mend(OwnCar o, long som)
    {
        if (o == null || !cars.Contains(o) || !Wallet.Pay(som, "Ta’mirlash")) return false;
        o.damage = new DamageSheet();
        Mended?.Invoke(o); Say();
        return true;
    }

    public static void SetPaint(OwnCar o, Color c) { if (o == null || o.paint == c) return; o.paint = c; Say(); }

    /// false = not a number, or somebody else has it.
    public static bool SetPlate(OwnCar o, string number)
    {
        if (o == null || !Plates.Valid(number)) return false;
        if (o.plate == number) return true;
        if (Plates.Taken(number)) return false;
        Plates.LetGo(o.plate); o.plate = number; Plates.Hold(number); HotPlates.Drop(number);
        Say();
        return true;
    }

    /// Is this the number of one of his cars that has no papers?
    public static bool Stolen(string number) { foreach (var o in cars) if (o.stolen && o.plate == number) return true; return false; }

    // ------------------------------------------------------------------ saved
    static void Say() { Store(); Changed?.Invoke(); }

    public static void Store()
    {
        if (!catalog) return;
        var all = new string[lots.Count]; lots.CopyTo(all);
        PlayerPrefs.SetString(Pref, JsonUtility.ToJson(new File { version = 1, next = next, now = Now != null ? Now.key : 0, cars = cars.ToArray(), lots = all }));
        PlayerPrefs.Save();
    }

    /// Reads what is saved. Call it before anything else here; it reads only once.
    public static void Load(CarCatalog from)
    {
        if (!from || catalog == from) return;
        Forget(); catalog = from;
        File f = null;
        if (PlayerPrefs.HasKey(Pref)) try { f = JsonUtility.FromJson<File>(PlayerPrefs.GetString(Pref)); } catch (Exception e) { Debug.LogWarning("[Cars] the save cannot be read: " + e.Message); }
        else { Older(); }
        if (f != null)
        {
            next = Mathf.Max(1, f.next);
            foreach (string l in f.lots ?? Array.Empty<string>()) if (Array.Exists(Garages.All, x => x.id == l)) lots.Add(l);
            foreach (var o in f.cars ?? Array.Empty<OwnCar>())
            {
                if (o == null || catalog.Find(o.car) is var s && (!s || s.id != o.car)) continue;                  // a car that the game does not have any more
                if (o.damage == null || o.damage.health <= 0f) o.damage = new DamageSheet();
                o.fuel ??= new FuelSheet();
                if (!Open(o.place) || At(o.place) != null) o.place = -1;
                if (!Plates.Valid(o.plate) || Plates.Owned(o.plate)) o.plate = Plates.New();
                Plates.Hold(o.plate); next = Mathf.Max(next, o.key + 1);
                cars.Add(o);
            }
            now = cars.Find(o => o.key == f.now);
        }
        if (cars.Count == 0) Give();
        if (!string.IsNullOrEmpty(Wish) && catalog.Find(Wish) is var w && w && w.id == Wish)
            now = cars.Find(o => o.car == Wish) ?? Add(Wish, null, w.paints.Length > 0 ? w.paints[Mathf.Clamp(PlayerPrefs.GetInt("paint_" + Wish, 0), 0, w.paints.Length - 1)] : Color.white);
        Settle();
        Store();
    }

    [Serializable] class OldSlot { public string car, plate; public Color paint; }
    [Serializable] class OldGarage { public OldSlot[] slots; }

    /// How the versions before 0.3.7 kept it: one mark for every kind that was bought, and three places with whatever stood there.
    static void Older()
    {
        foreach (var s in catalog.cars)
        {
            bool first = s && s.id == CarCatalog.First;
            if (!s || !first && PlayerPrefs.GetInt("own." + s.id, 0) != 1) continue;
            int p = Mathf.Clamp(PlayerPrefs.GetInt("paint_" + s.id, 0), 0, Mathf.Max(0, s.paints.Length - 1));
            var o = new OwnCar { key = next++, car = s.id, gift = first, paint = s.paints.Length > 0 ? s.paints[p] : Color.white, plate = PlayerPrefs.GetString("plate." + s.id, "") };
            if (!Plates.Valid(o.plate) || Plates.Owned(o.plate)) o.plate = Plates.New();
            Plates.Hold(o.plate); cars.Add(o);
        }
        OldGarage g = null;
        try { g = JsonUtility.FromJson<OldGarage>(PlayerPrefs.GetString("garage", "{}")); } catch (Exception) { }
        for (int i = 0; g?.slots != null && i < g.slots.Length && i < Garages.All[0].places; i++)
        {
            var t = g.slots[i]; if (t == null || string.IsNullOrEmpty(t.car) || catalog.Find(t.car) is var s && (!s || s.id != t.car)) continue;
            var o = cars.Find(x => x.car == t.car && x.plate == t.plate);
            if (o != null) { o.place = i; o.paint = t.paint; }
            else { o = Add(t.car, t.plate, t.paint); o.stolen = true; o.place = i; }
        }
        now = cars.Find(o => o.car == PlayerPrefs.GetString("car", "") && !o.stolen);
        // The first car keeps a place, the others follow in the order of the list.
        Settle();
    }
}
