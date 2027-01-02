using System;
using System.Collections.Generic;
using UnityEngine;

/// Numbers of stolen cars. The police know a number as soon as somebody has told them, or some hours later when the owner has missed his car. From then on
/// every patrol that reads it in the street comes after him, until the car gets another number or nobody looks for it any more. Saved with the game.
public static class HotPlates
{
    const string Key = "hot";
    public const int Most = 60;
    /// Hours of the game after which they stop looking for a car that he does not keep.
    public const double Hours = 72;

    [Serializable] class Entry { public string plate; public double from; }
    [Serializable] class Book { public List<Entry> all = new List<Entry>(); }
    static Book book; static float look; static string here;

    /// The list is another one, or a patrol reads a number.
    public static event Action Changed;

    /// Somebody in a police car is looking at the number of the car he drives: 1 = they know it.
    public static float Look { get => look; set { value = Mathf.Clamp01(value); if (value == look) return; look = value; Changed?.Invoke(); } }

    /// The number of the car he sits in, when the police look for it. Otherwise null. PoliceForce writes it, the screen shows it.
    public static string Here { get => here; set { if (value == here) return; here = value; Changed?.Invoke(); } }

    /// Hours since the game began.
    public static double Now => DayClock.Day * 24.0 + DayClock.Hour;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { book = null; look = 0f; here = null; Changed = null; }

    static List<Entry> All { get { if (book == null) Load(); return book.all; } }
    static Entry Find(string plate) { if (plate != null) foreach (var e in All) if (e.plate == plate) return e; return null; }

    /// The police know it now.
    public static void Told(string plate) => Put(plate, Now);

    /// Nobody saw him take the car. Its owner finds the empty place after some hours.
    public static void Missed(string plate, float hours) => Put(plate, Now + Mathf.Max(0f, hours));

    static void Put(string plate, double from)
    {
        if (string.IsNullOrEmpty(plate)) return;
        Tidy();
        var e = Find(plate);
        if (e != null) { if (from >= e.from) return; e.from = from; }
        else { All.Add(new Entry { plate = plate, from = from }); if (All.Count > Most) All.RemoveAt(0); }
        Save(); Changed?.Invoke();
    }

    /// The police look for it.
    public static bool Hot(string plate) { var e = Find(plate); return e != null && Now >= e.from && !Old(e); }

    /// They look for it, or they will when its owner has missed it.
    public static bool Listed(string plate) { var e = Find(plate); return e != null && !Old(e); }

    /// This number means nothing any more: nobody drives with it.
    public static void Drop(string plate) { var e = Find(plate); if (e == null) return; All.Remove(e); Save(); Changed?.Invoke(); }

    static bool Old(Entry e)
    {
        if (Now < e.from + Hours) return false;
        for (int i = 0; i < MyCars.All.Count; i++) if (MyCars.All[i].plate == e.plate) return false;               // it stands in his garage: they never forget that one
        return true;
    }

    static void Tidy() { for (int i = All.Count - 1; i >= 0; i--) if (Old(All[i])) All.RemoveAt(i); }

    public static void Save() => PlayerPrefs.SetString(Key, JsonUtility.ToJson(book ?? new Book()));
    public static void Load() { book = new Book(); string s = PlayerPrefs.GetString(Key, ""); if (s.Length > 0) JsonUtility.FromJsonOverwrite(s, book); Changed?.Invoke(); }
    public static void Forget() { book = new Book(); look = 0f; here = null; PlayerPrefs.DeleteKey(Key); Changed?.Invoke(); }
}
