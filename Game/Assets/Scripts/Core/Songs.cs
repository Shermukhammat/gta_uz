using System;
using System.Collections.Generic;
using UnityEngine;

/// A music file on the player's own phone.
public class Song
{
    public long id;
    public string title = "", artist = "";
    public float seconds;
    /// "3:42"
    public string Length { get { int s = Mathf.RoundToInt(seconds); return s / 60 + ":" + (s % 60).ToString("00"); } }

    /// One song after the other: number, title, artist, milliseconds, each closed by \\u0001, the song by \\u0002.
    public static List<Song> Parse(string s)
    {
        var all = new List<Song>();
        foreach (var row in s.Split('\u0002'))
        {
            var f = row.Split('\u0001'); if (f.Length < 4 || !long.TryParse(f[0], out long id)) continue;
            long.TryParse(f[3], out long ms);
            all.Add(Named(new Song { id = id, title = f[1].Trim(), artist = f[2].Trim(), seconds = ms * 0.001f }));
        }
        return all;
    }

    /// Files from chats are called "Yulduz_Usmonova_-_Nima_qilding.mp3" and know nothing else: the name becomes artist and title.
    public static Song Named(Song s)
    {
        string t = s.title; int dot = t.LastIndexOf('.'); if (dot > 0 && t.Length - dot <= 5 && t.IndexOf(' ', dot) < 0) t = t.Substring(0, dot);
        if (t.IndexOf(' ') < 0) t = t.Replace('_', ' ');
        if (s.artist == "") { int cut = t.IndexOf(" - ", StringComparison.Ordinal); if (cut > 0) { s.artist = t.Substring(0, cut).Trim(); t = t.Substring(cut + 3); } }
        t = t.Trim(); s.title = t == "" ? "Nomsiz" : t; return s;
    }
}

/// Taken: another app of the phone plays music now.
public enum MusicState { None, Loading, Playing, Paused, Ended, Broken, Taken }

/// Where the music comes from: the player's phone (PhoneMusic). On the computer and in tests something else stands in for it.
public interface IMusicBox
{
    bool Allowed { get; }                       // may the game look at the music files?
    void Ask(Action<bool> answer);              // lets the phone ask the player for it
    void Read();                                // looks for the songs, in the background
    List<Song> Found { get; }                   // null until it has looked
    void Play(Song s);
    void Pause();
    void Resume();
    void Stop();
    MusicState State { get; }
    float Position { get; }                     // seconds
    void Sound(float loud, float dull);         // dull 1 = heard from outside a closed car
}

/// The player's own music in the game: one list for the radio of the cars and the phone of the hero. Only what plays and who hears it;
/// the sound comes from the box, the screens are RadioStrip and the phone's music page.
public static class Songs
{
    public enum Look { Closed, Asking, Refused, Reading, Empty, Ready }        // how far the list is
    public enum Ear { Nobody, Car, Pocket }                                    // who listens just now

    public static IMusicBox Box;
    public static event Action Changed;

    static readonly List<Song> none = new List<Song>();
    static List<Song> all = none;
    static List<int> order;                     // the mixed order, null = as in the list
    static int at = -1, asked = -1, failed;     // the song that is chosen; the one the box has; how many in a row did not work
    static Ear ear;
    static bool play, wanted;                   // start as soon as the list is there; it should sound since the last frame
    static float resumeTry, lookedAt;
    static bool again;                          // looks for new files while the old list still plays

    public static IReadOnlyList<Song> All => all;
    public static Song Now => at >= 0 && at < all.Count ? all[at] : null;
    public static int Chosen => at;
    public static Look State { get; private set; }
    public static Ear Listener => ear;

    /// Switched on by hand. The radio of the cars stays on for the next car, also after a restart.
    public static bool CarOn { get => PlayerPrefs.GetInt("music_car", 0) == 1; private set => PlayerPrefs.SetInt("music_car", value ? 1 : 0); }
    public static bool PocketOn { get; private set; }
    public static bool Mixed { get => PlayerPrefs.GetInt("music_mixed", 0) == 1; private set => PlayerPrefs.SetInt("music_mixed", value ? 1 : 0); }
    static long Last { get => long.TryParse(PlayerPrefs.GetString("music_song", ""), out long v) ? v : 0; set => PlayerPrefs.SetString("music_song", value.ToString(System.Globalization.CultureInfo.InvariantCulture)); }

    public static bool On => ear == Ear.Car ? CarOn : ear == Ear.Pocket && PocketOn;
    /// It can be heard, or will be in a moment.
    public static bool Sounds => On && Now != null && Box != null && Box.State != MusicState.Broken;
    public static float Position => Box != null && asked == at && at >= 0 ? Box.Position : 0f;

    // ------------------------------------------------------------------ the list

    /// The music page was opened: asks for the files the first time. Never happens by itself.
    public static void Open()
    {
        if (Box == null || State == Look.Reading || State == Look.Asking) return;
        if (State == Look.Ready) { if (!again && Time.unscaledTime > lookedAt + 60f) { again = true; Box.Read(); } return; }
        if (Box.Allowed) { Read(); return; }
        Set(Look.Asking);
        Box.Ask(yes => { if (yes) Read(); else { play = false; Set(Look.Refused); } });
    }

    static void Read() { Box.Read(); Set(Look.Reading); }

    static void Set(Look s) { State = s; Changed?.Invoke(); }

    static void Take(List<Song> found)
    {
        long last = Now != null ? Now.id : Last; bool same = asked == at && at >= 0;
        all = found; at = -1; order = null; failed = 0; again = false; lookedAt = Time.unscaledTime;
        for (int i = 0; i < all.Count; i++) if (all[i].id == last) { at = i; break; }
        asked = same && at >= 0 ? at : -1;                                 // the song that plays goes on
        if (at < 0 && all.Count > 0) at = 0;
        if (Mixed) Mix();
        bool go = play; play = false;
        Set(all.Count > 0 ? Look.Ready : Look.Empty);
        if (go && all.Count > 0) Switch(true);
    }

    // ------------------------------------------------------------------ buttons

    /// Play or silence, for the place where he is.
    public static void Toggle()
    {
        if (State != Look.Ready) { play = true; Open(); return; }
        Switch(!On);
    }

    static void Switch(bool on)
    {
        if (ear == Ear.Car) CarOn = on; else PocketOn = on;
        failed = 0; Changed?.Invoke();
    }

    public static void Pick(int i)
    {
        if (i < 0 || i >= all.Count) return;
        at = i; asked = -1; Last = all[i].id;
        if (Mixed && order == null) Mix();
        Switch(true);
    }

    public static void Next() => Step(1);

    /// To the start of the song, or to the one before when it has only just begun.
    public static void Back() { if (Position > 4f) { asked = -1; Changed?.Invoke(); } else Step(-1); }

    static void Step(int by)
    {
        if (State != Look.Ready) { Toggle(); return; }
        int n = all.Count, i = order != null ? order.IndexOf(at) : at;
        i = ((i + by) % n + n) % n;
        at = order != null ? order[i] : i; asked = -1; Last = all[at].id;
        Changed?.Invoke();
    }

    public static void Shuffle() { Mixed = !Mixed; if (Mixed) Mix(); else order = null; Changed?.Invoke(); }

    /// A new order that starts with the song that is playing.
    static void Mix()
    {
        order = new List<int>(all.Count); for (int i = 0; i < all.Count; i++) order.Add(i);
        for (int i = order.Count - 1; i > 0; i--) { int k = UnityEngine.Random.Range(0, i + 1); (order[i], order[k]) = (order[k], order[i]); }
        int first = order.IndexOf(at); if (first > 0) (order[0], order[first]) = (order[first], order[0]);
    }

    // ------------------------------------------------------------------ every frame

    /// Who listens and how loud it is there. The box only hears about changes.
    public static void Tick(Ear who, float loud, float dull)
    {
        if (Box == null) return;
        if (who != ear) { ear = who; Changed?.Invoke(); }
        if ((State == Look.Reading || again) && Box.Found != null) Take(Box.Found);
        // the radio was on the last time: look for the songs without asking anybody
        if (State == Look.Closed && ear == Ear.Car && CarOn && Box.Allowed) Read();

        bool want = On && Now != null && failed < Mathf.Min(all.Count, 6);
        var s = Box.State;
        bool first = want && !wanted; wanted = want;
        if (!want) { if (s == MusicState.Playing || s == MusicState.Loading) Box.Pause(); return; }
        Box.Sound(loud, dull);
        if (asked != at) { asked = at; Box.Play(Now); return; }
        if (s == MusicState.Taken) { asked = -1; Switch(false); return; }
        if (s == MusicState.Ended) { failed = 0; Step(1); }
        else if (s == MusicState.Broken) { failed++; if (failed >= Mathf.Min(all.Count, 6)) { Switch(false); Toast.Say("Bu qo‘shiqlarni ochib bo‘lmadi"); } else Step(1); }
        else if (s == MusicState.Paused && (first || Time.unscaledTime >= resumeTry)) { resumeTry = Time.unscaledTime + 1f; Box.Resume(); }        // tried again and again: a call has to end first
        else if (s == MusicState.Playing) failed = 0;
    }

    /// The game went to the background: silence at once, it goes on by itself afterwards.
    public static void Hush() { if (Box != null && (Box.State == MusicState.Playing || Box.State == MusicState.Loading)) Box.Pause(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() { Changed = null; Box = null; all = none; order = null; at = asked = -1; failed = 0; ear = Ear.Nobody; play = wanted = PocketOn = again = false; resumeTry = lookedAt = 0f; State = Look.Closed; }
}
