using System;
using UnityEngine;

/// The time of day in the city. One day passes in 48 minutes of playing, like in GTA; it stands still on pages and in the menu (DayLight moves it on).
/// Saved with the game.
public static class DayClock
{
    public const float DayMinutes = 48f;                // real minutes for 24 hours
    public const float First = 17.2f;                   // a new game begins in the afternoon: the first sunset comes after some minutes
    const string HourKey = "day_hour", DayKey = "day_count";

    /// 0 to 24, and the day since the game began, from 1.
    public static float Hour { get { Need(); return hour; } }
    public static int Day { get { Need(); return day; } }
    /// He slept, or woke up in the hospital: everything that fades slowly takes the new hour at once.
    public static event Action Jumped;

    static float hour = First; static int day = 1, shown = -1; static bool loaded; static string text = "";

    static void Need() { if (!loaded) Load(); }

    public static void Load()
    {
        loaded = true; shown = -1;
        hour = Mathf.Clamp(PlayerPrefs.GetFloat(HourKey, First), 0f, 23.999f); day = Mathf.Max(1, PlayerPrefs.GetInt(DayKey, 1));
        Jumped?.Invoke();
    }

    public static void Save() { Need(); PlayerPrefs.SetFloat(HourKey, hour); PlayerPrefs.SetInt(DayKey, day); }

    /// Real seconds of playing.
    public static void Advance(float seconds) { Need(); Add(seconds * 24f / (DayMinutes * 60f)); }

    /// Hours that he slept or lay in the hospital.
    public static void Skip(float hours) { Need(); Add(Mathf.Max(0f, hours)); Save(); Jumped?.Invoke(); }

    public static void Set(float to) { Need(); hour = Mathf.Repeat(to, 24f); if (hour >= 24f) hour = 0f; Jumped?.Invoke(); }

    // ------------------------------------------------------------------ what the hour means for the city

    /// Cars need their lamps: from a little before sunset until a little after sunrise. early = hours that a careful driver adds.
    public static bool IsDark(float at, float early = 0f) => at >= DayLook.Fall - 0.45f - early || at < DayLook.Rise + 0.45f + early;
    public static bool Dark => IsDark(Hour);

    static readonly float[] cars = { 0f, 0.5f, 2f, 0.35f, 4.5f, 0.3f, 6f, 0.55f, 7.5f, 1f, 21.5f, 1f, 24f, 0.5f }, people = { 0f, 0.22f, 2f, 0.12f, 5f, 0.12f, 6.5f, 0.5f, 8f, 1f, 21f, 1f, 23f, 0.45f, 24f, 0.22f };
    /// How many of the usual cars and people are on the streets, 0..1.
    public static float Cars => Of(cars, Hour);
    public static float People => Of(people, Hour);
    static float Of(float[] t, float h) { for (int i = 2; i < t.Length; i += 2) if (h <= t[i]) return Mathf.Lerp(t[i - 1], t[i + 1], (h - t[i - 2]) / (t[i] - t[i - 2])); return t[t.Length - 1]; }

    /// In the evening and at night he sleeps until the morning, by day he only rests.
    public static float Sleep(float at) => at >= 20f ? 31.5f - at : at < 5.5f ? 7.5f - at : 6f;

    static readonly string[] week = { "Dushanba", "Seshanba", "Chorshanba", "Payshanba", "Juma", "Shanba", "Yakshanba" };
    /// The game begins on a Friday.
    public static string Weekday => week[(Day + 3) % 7];

    static void Add(float hours) { hour += hours; while (hour >= 24f) { hour -= 24f; day++; } }

    /// "18:42". A new text only when the minute changes.
    public static string Text
    {
        get
        {
            Need();
            int minute = Mathf.Min((int)(hour * 60f + 0.001f), 1439);
            if (minute == shown) return text;
            shown = minute; return text = Say(minute);
        }
    }

    static string Say(int minute) { int h = minute / 60, m = minute % 60; return (h < 10 ? "0" : "") + h + (m < 10 ? ":0" : ":") + m; }
    /// "09:05" for 9.09
    public static string Say(float at) => Say(Mathf.Clamp((int)(at * 60f + 0.001f), 0, 1439));
}
