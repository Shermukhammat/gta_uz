using System;
using System.Collections.Generic;
using UnityEngine;

/// One bullet (or pellet) that hit something.
public struct Shot
{
    public Vector3 from, point, normal, dir;
    public float damage;              // 100 = a healthy person goes down
    public float push;                // N s, for cars and loose things
    public GameObject shooter;        // null = unknown
    public bool byPlayer;
    public bool byHand;               // a fist or a shoe, not a bullet
}

/// Everybody a bullet can hurt: city people, officers, the player. Sits on the collider's object or on a parent.
public interface IHittable
{
    bool IsDown { get; }
    void TakeHit(in Shot shot);
}

public enum CrimeKind : byte { ShotsFired, HurtPerson, StoleCar, HitPoliceCar, HurtOfficer, StreetRace, BrokeIn }

/// Whoever sees the player do something wrong reports it here. The police listen.
public static class Crime
{
    public static event Action<CrimeKind, Vector3, ICar> Happened;
    /// Whom it was done to, while Happened is told: he saw it himself. PedestrianManager.Seer or null.
    public static object Victim { get; private set; }
    public static void Report(CrimeKind kind, Vector3 where, ICar car = null, object victim = null) { Victim = victim; Happened?.Invoke(kind, where, car); Victim = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Happened = null; Victim = null; }
}

/// Somebody saw it and phones the police. Until he has told everything nobody knows. PoliceForce writes this, the screen and the radar show it.
public static class Witness
{
    public static bool On { get; private set; }               // he stares and takes out his phone, or he phones
    public static bool Phones { get; private set; }
    public static float Progress { get; private set; }        // 0..1 of the call
    public static Vector3 Head { get; private set; }
    public static event Action Changed;                       // he saw it, he phones, it is over

    public static void Show(bool phones, float progress, Vector3 head)
    {
        bool news = !On || phones != Phones;
        On = true; Phones = phones; Progress = progress; Head = head;
        if (news) Changed?.Invoke();
    }
    public static void Hide() { if (!On) return; On = Phones = false; Progress = 0f; Changed?.Invoke(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { On = Phones = false; Progress = 0f; Changed = null; }
}

/// Police cars in the street with somebody inside: on patrol or after him. PoliceForce writes it, the radar shows the near ones.
public static class Squad
{
    public static readonly List<Transform> Cars = new List<Transform>(8);
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Cars.Clear();
}

/// How much the police want the player: 0 to 5 stars.
public static class Wanted
{
    public static int Stars { get; private set; }
    /// An officer sees the player right now. False with stars = they are searching, the stars fade.
    public static bool Seen { get; private set; }
    /// 0..1, how far the search has run out (1 = forgotten).
    public static float Hidden { get; private set; }
    public static event Action Changed;

    public static void Set(int stars) { stars = Mathf.Clamp(stars, 0, 5); if (stars == Stars) return; Stars = stars; Hidden = 0f; Changed?.Invoke(); }
    public static void See(bool seen, float hidden) { Hidden = hidden; if (seen == Seen) return; Seen = seen; Changed?.Invoke(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Stars = 0; Seen = false; Hidden = 0f; Changed = null; }
}

/// Health of the player, 0 to 100. Comes back slowly when nothing hit him for a while (see Heal).
public static class Health
{
    public static float Now { get; private set; } = 100f;
    public static bool Down => Now <= 0f;
    public static float LastHit { get; private set; } = -99f;      // Time.time
    public static event Action Changed;
    public static event Action WentDown;

    public static void Hurt(float amount)
    {
        if (Down || amount <= 0f) return;
        Now = Mathf.Max(0f, Now - amount); LastHit = Time.time;
        Changed?.Invoke();
        if (Down) WentDown?.Invoke();
    }

    public static void Heal(float amount) { if (Now >= 100f) return; Now = Mathf.Min(100f, Now + amount); Changed?.Invoke(); }
    public static void Restore() { Now = 100f; Changed?.Invoke(); }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Now = 100f; LastHit = -99f; Changed = null; WentDown = null; }
}

/// The police caught the player (Custody: from the first grip to the police car).
public static class Arrest
{
    /// 0..1, how far it is. Falls back when he gets away.
    public static float Progress { get; private set; }
    public static event Action Happened;
    /// The police have hold of him: he cannot walk, only pull.
    public static bool Held;
    /// Somebody pulls at him or he at somebody: one big button instead of the others.
    public static bool Struggles;
    /// What the end is about: the car he sits in the back of. null = he himself.
    public static Transform Seen;
    public static void Set(float progress) { Progress = Mathf.Clamp01(progress); if (Progress >= 1f) { Progress = 0f; Happened?.Invoke(); } }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Progress = 0f; Happened = null; Held = Struggles = false; Seen = null; }
}

/// Somebody lies within reach whose gun he can take. PoliceForce writes it, the HUD shows the button.
public static class Loot
{
    public static bool Near;
    public static Action Take;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Near = false; Take = null; }
}

/// What the crosshair shows. The shooting code writes it, the HUD draws it.
public static class Sight
{
    public static bool On;                 // the gun is raised
    public static float Spread;            // degrees from the middle
    public static bool OnTarget;           // somebody under the crosshair
    public static float HitTime = -9f;     // Time.time of the last bullet that hit somebody
    public static float Reloading;         // 0 = no, else 0..1 how far the reload is
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { On = OnTarget = false; Spread = 0f; HitTime = -9f; Reloading = 0f; }
}

/// The player's money in so'm. Kept between games.
public static class Wallet
{
    public const long Most = 999999999999;             // fits on the screen
    public static event Action Changed;
    static long money = -1;                            // -1 = not read yet

    public static long Money
    {
        get => money >= 0 ? money : money = Read();
        private set
        {
            money = Math.Min(Math.Max(0, value), Most);
            PlayerPrefs.SetString("som", money.ToString(System.Globalization.CultureInfo.InvariantCulture));       // PlayerPrefs has no long
            Changed?.Invoke();
        }
    }

    /// "money" is how the versions before 0.3 kept it.
    static long Read() => long.TryParse(PlayerPrefs.GetString("som", ""), out long m) ? Math.Min(Math.Max(0, m), Most) : Math.Max(0, PlayerPrefs.GetInt("money", 0));

    /// why: the words for it on the bank page of his phone (Ledger).
    public static void Add(long som, string why) { Money += som; Ledger.Note(why, som); }
    /// Once per phone: enough for a first gun and a number plate.
    public static void Welcome() { if (PlayerPrefs.GetInt("welcome", 0) == 1) return; PlayerPrefs.SetInt("welcome", 1); Add(5000000, "Boshlang‘ich pul"); }
    public static bool Pay(long som, string why) { if (Money < som) return false; if (som > 0) { Money -= som; Ledger.Note(why, -som); } return true; }
    /// 1500000 as people write it: "1 500 000 so‘m".
    public static string Som(long v) => v.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ') + " so‘m";
    /// For buttons: "90 ming", "12,73 mln", "1,05 mlrd". What does not fit into two figures is left out.
    public static string Short(long v)
    {
        string In(long unit) => (v / (unit / 100) / 100m).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        return v >= 1000000000 ? In(1000000000) + " mlrd" : v >= 1000000 ? In(1000000) + " mln" : v >= 1000 ? In(1000) + " ming" : v.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Changed = null; money = -1; }
}
