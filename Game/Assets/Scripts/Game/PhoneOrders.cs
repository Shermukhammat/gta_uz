using System;
using System.Collections.Generic;
using UnityEngine;

/// What he can order with his phone: his own car brought to him, a taxi, and the fine paid without going to the police. Prices, reasons why not,
/// and where things stop; the screens are HeroPhone. The tow truck has its own rules: Evacuator.
public static class PhoneOrders
{
    public const long Fetch = 100000;                         // somebody brings his car
    const long RideStart = 20000, RidePerKm = 6000;
    const float Detour = 1.35f, RideSpeed = 12f;              // streets are not straight; m/s with the lights
    const float Closest = 10f, Farthest = 95f;                // m from him to the place where his car stops
    const float HourSeconds = DayClock.DayMinutes * 60f / 24f;

    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    // ------------------------------------------------------------------ the fine
    /// All of it. At the police station it is half, and who has less pays what he has: TownHelp.
    public static long Fine => Wanted.Stars > 0 ? TownHelp.Bill(true, Wanted.Stars, long.MaxValue) : 0;

    /// null = he can pay it now.
    public static string NoFine() =>
        Wanted.Stars == 0 ? "Jarimangiz yo‘q" : Wanted.Seen ? "Posbon sizni ko‘rib turibdi, avval yashirining" : Wallet.Money < Fine ? "Hisobingizda pul yetmaydi" : null;

    public static bool PayFine()
    {
        if (NoFine() != null || !Wallet.Pay(Fine, "Jarima")) return false;
        Wanted.Set(0);
        return true;
    }

    // ------------------------------------------------------------------ his car comes
    /// The car that is on its way to him.
    public static OwnCar Coming { get; private set; }
    /// It stands there now.
    public static Action<OwnCar, Vector3> Arrived;
    static float wait, patience;

    /// Why nobody can bring this car now. null = it can come. there = the car in the world, null = it stands in its garage.
    public static string NoFetch(OwnCar o, ICar there)
    {
        if (o == null) return "Mashina tanlanmagan";
        if (Coming == o) return "Mashina yo‘lda";
        if (Coming != null) return "Boshqa mashinangiz yo‘lda";
        if (Wanted.Stars > 0) return "Sizni qidirishyapti, haydovchi kelmaydi";
        if (Autopilot.On) return "Avval mashinadan chiqing";
        if (there.Alive() && there == Game.PlayerCar) return "Siz shu mashinadasiz";
        if (there.Alive() && Chargers.Holds(there)) return "Mashina zaryadlanmoqda";
        return Wallet.Money < Fetch ? "Hisobingizda pul yetmaydi" : null;
    }

    public static bool Order(OwnCar o, ICar there)
    {
        if (NoFetch(o, there) != null || !Wallet.Pay(Fetch, "Mashina keltirish")) return false;
        Coming = o; wait = UnityEngine.Random.Range(6f, 9f); patience = 7f;
        return true;
    }

    /// Every frame. Brings it when the time is over, best while he looks somewhere else.
    public static void Tick(float dt)
    {
        if (Coming == null || (wait -= dt) > 0f) return;
        var o = Coming; var home = HomeGarage.Instance; bool his = false;
        foreach (var c in MyCars.All) his |= c == o;
        if (!his || !home || !Game.Focus || Game.Mode == PlayerMode.Menu || Wanted.Stars > 0) { Back(his && Wanted.Stars > 0 ? "Haydovchi politsiyani ko‘rib qaytib ketdi" : null); return; }
        var city = TrafficManager.Instance;
        if (!Place(Game.Roads, Game.Focus.position, p => city && city.Seen(p), Taken, out var at, out float yaw, out bool seen)) { Back("Bu yerga mashina kela olmaydi"); return; }
        if (seen && patience > 0f) { patience -= 0.4f; wait = 0.4f; return; }
        if (city) city.ClearAround(at, 2.6f, true);
        home.Bring(o, at, Quaternion.Euler(0f, yaw, 0f));
        Coming = null;
        Sfx.Play("horn_small", at, 0.7f);
        Arrived?.Invoke(o, at);
    }

    static void Back(string why) { Coming = null; Wallet.Add(Fetch, "Qaytarilgan pul"); if (why != null) Toast.Say(why); }

    static bool Taken(Vector3 p)
    {
        for (int i = 0; i < CarRegistry.All.Count; i++) { var c = CarRegistry.All[i]; if (c.Alive() && Flat(c.transform.position, p) < 3f) return true; }
        foreach (var c in CarRegistry.Kept) if (c.Alive() && Flat(c.transform.position, p) < 3f) return true;
        return false;
    }

    static readonly List<int> lanes = new List<int>();

    /// A free place for a car near him: a parking place, else the kerb of a normal street. One that he does not see just now is better.
    public static bool Place(RoadNetwork net, Vector3 me, Func<Vector3, bool> seen, Func<Vector3, bool> taken, out Vector3 at, out float yaw, out bool looked)
    {
        Vector3 best = me; float turn = 0f, d = float.MaxValue; bool open = false;
        void Try(Vector3 p, float y, float more)
        {
            float k = Flat(p, me);
            if (k < Closest || k > Farthest || Mathf.Abs(p.y - me.y) > 7f || (k += more) >= d) return;
            bool s = seen(p); if (s) k += 70f;
            if (k >= d || taken(p)) return;
            d = k; best = p; turn = y; open = s;
        }
        if (net)
        {
            foreach (var s in net.parking) Try(s.pos, s.yaw, 0f);
            lanes.Clear(); net.LanesNear(me, Farthest, lanes);
            foreach (int i in lanes)
            {
                var l = net.lanes[i];
                if (l.IsConnector || l.right >= 0 || l.length < 34f || l.speedKmh > 65f) continue;
                for (float s = 15f; s <= l.length - 15f; s += 9f)
                {
                    l.Sample(s, out var on, out var dir);
                    Try(on + Vector3.Cross(Vector3.up, dir).normalized * (l.width * 0.5f - 1.15f), Quaternion.LookRotation(dir).eulerAngles.y, 25f);
                }
            }
        }
        at = best; yaw = turn; looked = open;
        return d < float.MaxValue;
    }

    // ------------------------------------------------------------------ a taxi
    public class Stop
    {
        public string name, place;                            // "Shifoxona", and what it is called on the map
        public TownPlaces.Kind kind; public bool mark;        // what he can do there; the place he marked on the map
        public Vector3 at; public float yaw;                  // where he stands when he gets out
        public float metres; public long som;
    }

    static readonly TownPlaces.Kind[] Towns =
    {
        TownPlaces.Kind.Dealer, TownPlaces.Kind.Repair, TownPlaces.Kind.Guns, TownPlaces.Kind.Hospital, TownPlaces.Kind.Police, TownPlaces.Kind.Race, TownPlaces.Kind.Airport, TownPlaces.Kind.Hangar,
    };

    /// Where a taxi takes him from here: home, the place he marked, and the nearest one of every kind. Where he is already is not in the list.
    public static List<Stop> Stops(RoadNetwork net, Vector3 me, Vector3? home, Vector3? mark)
    {
        var all = new List<Stop>();
        if (!net) return all;
        void Add(Stop s, Vector3 to)
        {
            if (Flat(to, me) < 70f || !Kerb(net, to, out s.at, out s.yaw) && !Gate(net, to, out s.at, out s.yaw)) return;
            s.metres = Flat(s.at, me) * Detour; s.som = Ride(s.metres); all.Add(s);
        }
        if (mark.HasValue) Add(new Stop { name = "Xaritadagi belgi", place = "", mark = true }, mark.Value);
        if (home.HasValue) Add(new Stop { name = "Uy", place = "", kind = TownPlaces.Kind.Home }, home.Value);
        foreach (var t in Towns)
        {
            if (!TownPlaces.Now(t)) continue;
            RoadNetwork.Poi near = null; float d = float.MaxValue;
            foreach (var p in net.pois) { if (TownPlaces.Of(p) != t) continue; float k = Flat(p.pos, me); if (k < d) { d = k; near = p; } }
            string name = TownPlaces.Of(t).name; if (near != null) Add(new Stop { name = name, place = near.name == name ? "" : near.name, kind = t }, near.pos);
        }
        return all;
    }

    public static long Ride(float metres) => (RideStart + (long)(RidePerKm * metres / 1000f) + 500) / 1000 * 1000;

    /// The pavement at the street in front of this place, looking at it.
    public static bool Kerb(RoadNetwork net, Vector3 to, out Vector3 at, out float yaw)
    {
        at = to; yaw = 0f;
        int i = net.NearestLane(to, 170f, out float s);
        if (i < 0) return false;
        var l = net.lanes[i];
        for (int guard = 0; l.right >= 0 && guard < 6; guard++) l = net.lanes[l.right];
        l.Project(to, out s);
        l.Sample(Mathf.Clamp(s, Mathf.Min(8f, l.length * 0.5f), Mathf.Max(l.length - 8f, l.length * 0.5f)), out var on, out var dir);
        at = on + Vector3.Cross(Vector3.up, dir).normalized * (l.width * 0.5f + 1.6f);
        if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 8f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) at = hit.point;
        Vector3 look = to - at; look.y = 0f;
        yaw = Quaternion.LookRotation(look.sqrMagnitude > 4f ? look : Vector3.Cross(Vector3.up, dir)).eulerAngles.y;
        return true;
    }

    /// The gate of an airfield is far from the street: the taxi drives the road up to it, and he gets out there and looks at the field.
    static bool Gate(RoadNetwork net, Vector3 to, out Vector3 at, out float yaw)
    {
        at = to; yaw = 0f; RoadNetwork.Poi gate = null;
        foreach (var p in net.pois) if ((p.type == PoiType.Airport || p.type == PoiType.AirBase || p.type == PoiType.Hangar) && Flat(p.pos, to) < 30f) gate = p;
        if (gate == null) return false;
        at = gate.pos; yaw = gate.yaw + 180f;                // the place looks towards the city
        if (Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out var hit, 8f, Layers.GroundMask, QueryTriggerInteraction.Ignore)) at = hit.point;
        return true;
    }

    /// Why no taxi comes. null = it does.
    public static string NoRide(long som) =>
        Game.Mode != PlayerMode.OnFoot ? "Avval mashinadan tushing" : Wanted.Stars > 0 ? "Sizni qidirishyapti, taksi kelmaydi" : Wallet.Money < som ? "Hisobingizda pul yetmaydi" : null;

    /// Paid, and the clock goes on by the time of the ride. Somebody else puts him there.
    public static bool Go(Stop s)
    {
        if (NoRide(s.som) != null || Health.Down || !Wallet.Pay(s.som, "Taksi")) return false;
        DayClock.Skip(s.metres / RideSpeed / HourSeconds);
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() { Coming = null; Arrived = null; wait = patience = 0f; }
}
