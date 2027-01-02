using System;
using System.Collections.Generic;
using UnityEngine;

/// One jet of the player as it is saved.
[Serializable]
public class OwnJet
{
    public int key;                           // never used twice
    public string jet = "";                   // j10, su57, f22, f35
    public int place;                         // in the hangar, 0..2
    public bool stolen;                       // from the harbiy baza, no papers
    public float used;                        // of its fuel, 0 = the tank is full
}

/// The jets of the player. They stand in his own hangar outside the city (Garages.Hangar), which has places for three jets and six cars and comes
/// with the first jet. More are bought there, or flown over from the harbiy baza. A jet that crashes is lost. Only lists and rules, all of it saved;
/// Hangar puts the jets into the world.
public static class MyJets
{
    public class Kind
    {
        public string id, name;
        public long price;                    // so'm, invented: real ones cost hundreds of times as much
        public Kind(string id, string name, long price) { this.id = id; this.name = name; this.price = price; }
    }

    public static readonly Kind[] Kinds =
    {
        new Kind("j10", "J-10", 4000000000), new Kind("f35", "F-35", 6000000000), new Kind("su57", "Su-57", 7000000000), new Kind("f22", "F-22", 8000000000)
    };

    public enum Deal { Done, Full, Poor }

    public const int Places = 3;
    const float Used = 0.6f, NoPapers = 0.1f;  // share of the price that a buyer pays
    public const string First = "j10";         // comes with the hangar
    const string Pref = "jets";

    [Serializable] class File { public int version, next; public bool given; public OwnJet[] jets; }

    static readonly List<OwnJet> jets = new List<OwnJet>();
    static int next = 1;
    static bool given, read;

    /// Something was bought, sold, lost or moved.
    public static event Action Changed;
    public static IReadOnlyList<OwnJet> All => jets;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Changed = null; Forget(); }

    /// Drops what is in memory, not what is saved.
    public static void Forget() { jets.Clear(); next = 1; given = read = false; }

    public static Kind Of(string id) => Array.Find(Kinds, k => k.id == id);

    /// Is the hangar his?
    public static bool Open => MyCars.Owns(Garages.Hangar);
    public static bool Full => FreePlace() < 0;
    public static OwnJet At(int place) { foreach (var o in jets) if (o.place == place) return o; return null; }
    public static int FreePlace() { for (int p = 0; p < Places; p++) if (At(p) == null) return p; return -1; }

    /// The hangar comes with one jet. null = it is not his yet, or he has had it already.
    public static OwnJet Welcome()
    {
        if (given || !Open) return null;
        given = true;
        var o = Full ? null : Add(First, false);
        Say();
        return o;
    }

    public static Deal Buy(string id, out OwnJet got)
    {
        got = null;
        var k = Of(id);
        if (k == null || !Open || Full) return Deal.Full;
        if (!Wallet.Pay(k.price, "Samolyot: " + k.name)) return Deal.Poor;
        got = Add(id, false);
        Say();
        return Deal.Done;
    }

    /// A jet from the harbiy baza that he brought into his hangar, with what is left of its fuel. null = it is full, or not his.
    public static OwnJet Keep(string id, float used = 0f)
    {
        if (Of(id) == null || !Open || Full) return null;
        var o = Add(id, true); o.used = Mathf.Clamp01(used);
        Say();
        return o;
    }

    static OwnJet Add(string id, bool stolen)
    {
        var o = new OwnJet { key = next++, jet = id, place = FreePlace(), stolen = stolen };
        jets.Add(o);
        return o;
    }

    /// It stands here now. Whoever had this place gets the old one of this jet.
    public static void Park(OwnJet o, int place)
    {
        if (o == null || o.place == place || place < 0 || place >= Places || !jets.Contains(o)) return;
        var other = At(place);
        if (other != null) other.place = o.place;
        o.place = place;
        Say();
    }

    /// So much of its fuel is gone. In flight it is written down now and then only, standing at once.
    public static void Burnt(OwnJet o, float used, bool flies)
    {
        if (o == null || Mathf.Abs(o.used - used) < (flies ? 0.05f : 0.001f)) return;
        o.used = Mathf.Clamp01(used); Store();
    }

    /// It crashed.
    public static void Lose(OwnJet o) { if (jets.Remove(o)) Say(); }

    /// What a buyer pays for it.
    public static long Worth(OwnJet o) { var k = o == null ? null : Of(o.jet); return k == null ? 0 : (long)(k.price / 1000000 * (double)(o.stolen ? NoPapers : Used)) * 1000000; }

    /// Gives the money and returns how much it was.
    public static long Sell(OwnJet o)
    {
        if (o == null || !jets.Contains(o)) return 0;
        long som = Worth(o);
        jets.Remove(o); Wallet.Add(som, "Sotildi: " + Of(o.jet)?.name); Say();
        return som;
    }

    // ------------------------------------------------------------------ saved
    static void Say() { Store(); Changed?.Invoke(); }

    static void Store()
    {
        if (!read) return;
        PlayerPrefs.SetString(Pref, JsonUtility.ToJson(new File { version = 1, next = next, given = given, jets = jets.ToArray() }));
        PlayerPrefs.Save();
    }

    /// Reads what is saved. Call it before anything else here; it reads only once.
    public static void Load()
    {
        if (read) return;
        Forget(); read = true;
        File f = null;
        if (PlayerPrefs.HasKey(Pref)) try { f = JsonUtility.FromJson<File>(PlayerPrefs.GetString(Pref)); } catch (Exception e) { Debug.LogWarning("[Jets] the save cannot be read: " + e.Message); }
        if (f == null) return;
        next = Mathf.Max(1, f.next); given = f.given;
        var late = new List<OwnJet>();
        foreach (var o in f.jets ?? Array.Empty<OwnJet>())
        {
            if (o == null || Of(o.jet) == null) continue;                    // a kind that the game does not have any more
            next = Mathf.Max(next, o.key + 1);
            if (o.place < 0 || o.place >= Places || At(o.place) != null) late.Add(o); else jets.Add(o);
        }
        foreach (var o in late) if (FreePlace() is int p && p >= 0) { o.place = p; jets.Add(o); }
    }
}
