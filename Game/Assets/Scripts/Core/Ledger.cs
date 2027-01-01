using System;
using System.Collections.Generic;
using UnityEngine;

/// What the player paid and earned lately: the list on the bank page of his phone. Wallet writes it, newest first.
public static class Ledger
{
    [Serializable] public class Line { public string what; public long som; public int day; public float hour; }
    [Serializable] class File { public List<Line> lines = new List<Line>(); }

    public const int Most = 40;
    const string Pref = "ledger";
    const float Together = 1.5f;                // hours: litre after litre at the pump becomes one line
    static File file;
    static File Now => file ??= Read();

    public static IReadOnlyList<Line> All => Now.lines;
    /// Counts up with every payment: has a page to be drawn again?
    public static int Changes { get; private set; }

    public static void Note(string what, long som)
    {
        if (som == 0) return;
        Changes++;
        var l = Now.lines; var top = l.Count > 0 ? l[0] : null;
        if (top != null && top.what == what && top.som < 0 == som < 0 && top.day == DayClock.Day && Mathf.Abs(DayClock.Hour - top.hour) < Together) { top.som += som; top.hour = DayClock.Hour; }
        else { l.Insert(0, new Line { what = what, som = som, day = DayClock.Day, hour = DayClock.Hour }); if (l.Count > Most) l.RemoveRange(Most, l.Count - Most); }
        PlayerPrefs.SetString(Pref, JsonUtility.ToJson(file));
    }

    /// "bugun 18:42", "kecha 09:10", "3 kun oldin"
    public static string When(Line l)
    {
        int ago = DayClock.Day - l.day;
        return ago > 1 ? ago + " kun oldin" : (ago == 1 ? "kecha " : "bugun ") + DayClock.Say(l.hour);
    }

    static File Read()
    {
        try { var f = JsonUtility.FromJson<File>(PlayerPrefs.GetString(Pref, "")); if (f != null && f.lines != null) return f; } catch (ArgumentException) { }
        return new File();
    }

    public static void Forget() { PlayerPrefs.DeleteKey(Pref); file = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => file = null;
}
