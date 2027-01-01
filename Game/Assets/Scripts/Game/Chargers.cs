using System.Collections.Generic;
using UnityEngine;

/// Cars at a charging place. One press and it goes on by itself, also when he walks away: what goes in is paid bit by bit. It ends when the
/// battery is full, when the money is gone, when he says so and when the car leaves its place. A full car of his waits there for a while.
public class Chargers : MonoBehaviour
{
    public class Charge
    {
        public ICar car; public OwnCar own; public CarFuel fuel; public Pouring pour;
        public Vector3 place;
        public long paid;
        public bool over; public float since;            // full, and for how long it waits already
    }

    public static Chargers Instance { get; private set; }

    const float Leash = 1.2f, Waits = 600f;              // m a car may move at the cable; s a full one stays there before it comes home
    const long Bit = 5000, Least = 2500;                 // so'm that are paid at once; less than this is not enough to begin
    readonly List<Charge> all = new List<Charge>();
    public IReadOnlyList<Charge> All => all;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    public static Charge Of(ICar c)
    {
        if (Instance && c != null) foreach (var k in Instance.all) if (k.car == c) return k;
        return null;
    }
    /// Power goes into it now.
    public static bool Fills(ICar c) { var k = Of(c); return k != null && !k.over; }
    /// It stands at a charging place and must not come home by itself.
    public static bool Holds(ICar c) => Of(c) != null;

    /// 0..100
    public static int Percent(ICar c) => FuelWatch.Amount(c.Spec, CarFuel.Of(c).sheet, Fuel.Power);

    /// What a full battery costs from here, or what he can pay, and how many minutes that takes.
    public static long Price(ICar c, out int minutes)
    {
        var p = Plug(c, CarFuel.Of(c));
        minutes = Mathf.Max(1, Mathf.CeilToInt(p.Seconds / 60f - 0.1f));
        return Fuels.Cost(c.Spec, Fuel.Power, p.want);
    }

    static Pouring Plug(ICar c, CarFuel f) => Pouring.Plug(c.Spec, f.sheet, Wallet.Money);

    /// false = it is full, or he cannot pay for it.
    public static bool Can(ICar c) => Fills(c) || Wallet.Money >= Least && !Plug(c, CarFuel.Of(c)).Over;

    public bool Begin(ICar c)
    {
        if (Fills(c)) return true;
        if (!Can(c)) return false;
        var f = CarFuel.Of(c); var p = Plug(c, f);
        all.Remove(Of(c));
        var home = HomeGarage.Instance;
        all.Add(new Charge { car = c, own = home ? home.Own(c) : null, fuel = f, pour = p, place = c.transform.position });
        Sfx.Play("plug", c.transform.position);
        return true;
    }

    /// What he hears about it.
    public static void Say(bool begun)
    {
        if (!begun) Sfx.Play2D("ui_back");
        Toast.Say(begun ? "Zaryadlash boshlandi. Kutib turish shart emas, to‘lganda xabar keladi" : "Zaryadlash uchun pul yetmaydi");
    }

    /// He pulls the plug.
    public void Stop(ICar c) { var k = Of(c); if (k != null) End(k, "Zaryadlash to‘xtadi"); }

    void Update() { if (Game.Mode != PlayerMode.Menu) Step(Time.deltaTime); }       // the pages move cars about: nothing counts until they are back

    public void Step(float dt)
    {
        for (int i = all.Count - 1; i >= 0; i--)
        {
            var k = all[i];
            if (!k.car.Alive() && k.own != null && HomeGarage.Instance) { k.car = HomeGarage.Instance.Of(k.own); if (k.car.Alive()) k.fuel = CarFuel.Of(k.car); }      // made anew after a page
            if (!k.car.Alive()) { all.RemoveAt(i); continue; }
            Vector3 off = k.car.transform.position - k.place; off.y = 0f;
            bool left = off.sqrMagnitude > Leash * Leash;
            if (k.over)
            {
                k.since += dt;
                if (left) Sfx.Play("unplug", k.place);
                if (left || k.since > Waits && k.car != Game.PlayerCar) all.RemoveAt(i);                 // the cable stays in it until somebody pulls it
                continue;
            }
            if (left) { End(k, "Zaryadlash to‘xtadi"); continue; }
            bool full = k.pour.Step(dt); k.fuel.Look();
            if (full || k.pour.Cost - k.paid >= Bit) Pay(k);
            if (!full) continue;
            if (Fuels.Room(k.car.Spec, k.fuel.sheet, Fuel.Power) > 0.05f) End(k, "Pul tugadi, zaryadlash to‘xtadi");
            else
            {
                k.over = true;
                Sfx.Play2D("ui_ok", 0.9f);
                Toast.Say($"{k.car.Spec.displayName} zaryadlandi: {Mathf.RoundToInt(k.pour.Done)} kVt·s, {Wallet.Som(k.paid)}");
            }
        }
    }

    static void Pay(Charge k)
    {
        long due = System.Math.Min(k.pour.Cost - k.paid, Wallet.Money);
        if (due > 0 && Wallet.Pay(due, "Zaryadlash")) k.paid += due;
    }

    void End(Charge k, string why)
    {
        Pay(k); k.pour.Stop(); all.Remove(k);
        Sfx.Play("unplug", k.car.transform.position);
        if (Game.Mode != PlayerMode.Menu && !k.over) Toast.Say($"{why}: {Percent(k.car)}%");
    }
}
