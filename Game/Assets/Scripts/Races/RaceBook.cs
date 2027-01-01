using System.Globalization;
using UnityEngine;

/// The best place and the best time of the player in every race. Saved with the game.
public static class RaceBook
{
    static string Key(string race) => "race." + race;

    /// false = he has never arrived in this race.
    public static bool Best(string race, out int place, out float time)
    {
        place = 0; time = 0f; var t = PlayerPrefs.GetString(Key(race), "").Split(' ');
        return t.Length == 2 && int.TryParse(t[0], out place) && float.TryParse(t[1], NumberStyles.Float, CultureInfo.InvariantCulture, out time) && place > 0 && time > 0f;
    }

    /// He has arrived. true = he was never that fast before.
    public static bool Note(string race, int place, float time)
    {
        bool known = Best(race, out int p, out float t), faster = !known || time < t - 0.005f;
        if (known) { place = Mathf.Min(place, p); time = Mathf.Min(time, t); }
        PlayerPrefs.SetString(Key(race), place + " " + time.ToString("0.00", CultureInfo.InvariantCulture)); return faster;
    }

    /// "2:07,4"
    public static string Say(float seconds)
    {
        int tenths = Mathf.Max(0, Mathf.FloorToInt(seconds * 10f + 0.001f)); int s = tenths / 10 % 60;
        return tenths / 600 + (s < 10 ? ":0" : ":") + s + "," + tenths % 10;
    }
}
