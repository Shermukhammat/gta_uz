using System;
using UnityEngine;

/// The guns the player owns, the rounds in the magazine and in the pocket. Kept between games.
/// The shooting code uses Fire and Refill, the shop Give and AddAmmo, the screen reads Now, Mag and Spare.
public static class Arsenal
{
    class Slot { public bool own, held; public int mag, spare; }        // held: the police have it

    static Slot[] slots = new Slot[0];
    static int now = -1;

    /// All types in the order of the shop.
    public static WeaponSpec[] All { get; private set; } = new WeaponSpec[0];
    /// In the hand. null = empty hands.
    public static WeaponSpec Now => now < 0 ? null : All[now];
    public static int Mag => now < 0 ? 0 : slots[now].mag;
    public static int Spare => now < 0 ? 0 : slots[now].spare;
    public static bool CanReload => now >= 0 && slots[now].mag < All[now].magazine && slots[now].spare > 0;
    public static bool Any { get { foreach (var s in slots) if (s.own) return true; return false; } }
    public static event Action Changed;

    public static void Load(WeaponSpec[] types)
    {
        All = types ?? new WeaponSpec[0]; now = -1;
        slots = new Slot[All.Length];
        for (int i = 0; i < All.Length; i++)
        {
            string k = "gun." + All[i].id;
            slots[i] = new Slot { own = PlayerPrefs.GetInt(k, 0) == 1, held = PlayerPrefs.GetInt(k + ".held", 0) == 1, mag = PlayerPrefs.GetInt(k + ".mag", 0), spare = PlayerPrefs.GetInt(k + ".spare", 0) };
        }
        Changed?.Invoke();
    }

    public static bool Owns(WeaponSpec w) { int i = Index(w); return i >= 0 && slots[i].own; }
    public static int AmmoOf(WeaponSpec w) { int i = Index(w); return i < 0 ? 0 : slots[i].mag + slots[i].spare; }

    /// A new gun comes with a full magazine and one more in the pocket, and is in the hand at once.
    public static void Give(WeaponSpec w)
    {
        int i = Index(w);
        if (i < 0) return;
        slots[i].own = true; slots[i].held = false; slots[i].mag = w.magazine; slots[i].spare = Mathf.Min(w.maxAmmo, slots[i].spare + w.magazine);
        now = i; Save(i);
    }

    /// false = the pocket is full.
    public static bool AddAmmo(WeaponSpec w, int rounds)
    {
        int i = Index(w);
        if (i < 0 || slots[i].spare >= w.maxAmmo) return false;
        slots[i].spare = Mathf.Min(w.maxAmmo, slots[i].spare + rounds); Save(i);
        return true;
    }

    /// Next gun, empty hands come after the last one.
    public static void Next()
    {
        for (int i = now + 1; i < slots.Length; i++) if (slots[i].own) { Select(i); return; }
        Select(-1);
    }

    public static void Select(int i) { if (i == now) return; now = i; Changed?.Invoke(); }
    public static void Away() => Select(-1);

    /// Takes one round out of the magazine. false = it is empty.
    public static bool Fire()
    {
        if (now < 0 || slots[now].mag <= 0) return false;
        slots[now].mag--; Save(now);
        return true;
    }

    /// The end of a reload: the magazine is full again as far as the pocket allows.
    public static void Refill()
    {
        if (now < 0) return;
        int n = Mathf.Min(All[now].magazine - slots[now].mag, slots[now].spare);
        slots[now].mag += n; slots[now].spare -= n; Save(now);
    }

    /// The police take everything. They keep the guns; the rounds are gone.
    public static void Confiscate()
    {
        for (int i = 0; i < slots.Length; i++) { slots[i].held |= slots[i].own; slots[i].own = false; slots[i].mag = slots[i].spare = 0; Write(i); }
        now = -1; Changed?.Invoke();
    }

    /// Guns that lie at the police station.
    public static int Held { get { int n = 0; foreach (var s in slots) if (s.held) n++; return n; } }

    /// So'm to get all of them back: a third of what they cost in the shop.
    public static long Ransom { get { long c = 0; for (int i = 0; i < slots.Length; i++) if (slots[i].held) c += All[i].price / 3; return c; } }

    /// They are the player's again, with one magazine each.
    public static void Return()
    {
        for (int i = 0; i < slots.Length; i++)
        {
            var s = slots[i];
            if (!s.held) continue;
            s.held = false;
            if (!s.own) { s.own = true; s.mag = All[i].magazine; }
            Write(i);
        }
        Changed?.Invoke();
    }

    static int Index(WeaponSpec w) => w ? Array.IndexOf(All, w) : -1;
    static void Save(int i) { Write(i); Changed?.Invoke(); }

    static void Write(int i)
    {
        string k = "gun." + All[i].id;
        PlayerPrefs.SetInt(k, slots[i].own ? 1 : 0); PlayerPrefs.SetInt(k + ".held", slots[i].held ? 1 : 0);
        PlayerPrefs.SetInt(k + ".mag", slots[i].mag); PlayerPrefs.SetInt(k + ".spare", slots[i].spare);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { All = new WeaponSpec[0]; slots = new Slot[0]; now = -1; Changed = null; }
}
