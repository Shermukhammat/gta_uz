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
    void Sound(float loud, float dull, float side);      // dull 1 = heard from outside a closed car; side -1 left, 1 right
    void Settings();                            // the page of Android's settings where a refused permission can be given
}

/// The player's own music in the game: one list for the radio of the cars and the phone of the hero. Only what plays and who hears it;
/// the sound comes from the box, the screens are RadioStrip and the phone's music page.
public static class Songs
{
    public enum Look { Closed, Asking, Refused, Reading, Empty, Ready }        // how far the list is
    /// Who listens just now: in his car, with his phone, or on foot near the car that he has left with its engine on.
    public enum Ear { Nobody, Car, Pocket, Beside }

    public static IMusicBox Box;
    public static Func<float> Clock = () => Time.unscaledTime;
    public static event Action Changed;

    static readonly List<Song> none = new List<Song>();
    static List<Song> all = none;
    static List<int> order;                     // the mixed order, null = as in the list
    static int at = -1, asked = -1, failed;     // the song that is chosen; the one the box has; how many in a row did not work
    static Ear ear, meant = Ear.Pocket;         // meant: where he is, also while nobody listens (menu, engine off)
    static int answer;                          // what he has told Android: 0 nothing yet, 1 yes, 2 no. It may come from another thread
    static float askedAt, lookAgain; static int noes; static DateTime askedWhen;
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

    public static bool On => InCar(ear) ? CarOn : ear == Ear.Pocket && PocketOn;
    static bool InCar(Ear e) => e == Ear.Car || e == Ear.Beside;
    /// It can be heard, or will be in a moment.
    public static bool Sounds => On && Now != null && Box != null && Box.State != MusicState.Broken;
    public static float Position => Box != null && asked == at && at >= 0 ? Box.Position : 0f;

    // ------------------------------------------------------------------ the list

    /// The music page was opened: asks for the files the first time. Never happens by itself.
    public static void Open()
    {
        if (Box == null || State == Look.Reading) return;
        if (State == Look.Asking && Clock() < askedAt + 3f) return;      // some phones never answer when he taps beside the question: then it is asked again
        if (State == Look.Ready) { if (!again && Clock() > lookedAt + 60f) { again = true; Box.Read(); } return; }
        if (Box.Allowed) { Read(); return; }
        if (noes >= 2) { noes = 0; Box.Settings(); Toast.Say("Ruxsatlar, Musiqa va audio: ruxsat bering"); return; }      // Android asks only twice, then it says no by itself
        Set(Look.Asking); askedAt = Clock(); askedWhen = DateTime.UtcNow; System.Threading.Interlocked.Exchange(ref answer, 0);
        Box.Ask(yes => System.Threading.Interlocked.Exchange(ref answer, yes ? 1 : 2));
    }

    /// The permission may have come in any way: by the question, or from Android's settings.
    static void Hear()
    {
        int said = System.Threading.Interlocked.Exchange(ref answer, 0);
        bool look = Clock() >= lookAgain; if (look) lookAgain = Clock() + 0.5f;
        if (said == 1 || look && Box.Allowed) { noes = 0; Read(); return; }
        if (said != 2) return;
        noes = (DateTime.UtcNow - askedWhen).TotalSeconds < 0.6 ? 2 : noes + 1;         // nobody reads a question that fast: Android has not asked him at all
        play = false; Set(Look.Refused);
    }

    static void Read() { Box.Read(); Set(Look.Reading); }

    static void Set(Look s) { State = s; Changed?.Invoke(); }

    static void Take(List<Song> found)
    {
        long last = Now != null ? Now.id : Last; bool same = asked == at && at >= 0;
        all = found; at = -1; order = null; failed = 0; again = false; lookedAt = Clock();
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
        if (InCar(ear != Ear.Nobody ? ear : meant)) CarOn = on; else PocketOn = on;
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
    public static void Tick(Ear who, float loud, float dull, float side = 0f)
    {
        if (Box == null) return;
        if (who != ear)
        {
            if (who == Ear.Car && PocketOn) { PocketOn = false; CarOn = true; }      // he gets in with music in his ears: it goes on over the radio
            ear = who; if (who != Ear.Nobody) meant = who;
            Changed?.Invoke();
        }
        if (State == Look.Asking || State == Look.Refused) Hear();
        if ((State == Look.Reading || again) && Box.Found != null) Take(Box.Found);
        // the radio was on the last time: look for the songs without asking anybody
        if (State == Look.Closed && ear == Ear.Car && CarOn && Clock() >= lookAgain) { lookAgain = Clock() + 1f; if (Box.Allowed) Read(); }

        bool want = On && Now != null && failed < Mathf.Min(all.Count, 6);
        var s = Box.State;
        bool first = want && !wanted; wanted = want;
        if (!want) { if (s == MusicState.Playing || s == MusicState.Loading) Box.Pause(); return; }
        Box.Sound(loud, dull, side);
        if (asked != at) { asked = at; Box.Play(Now); return; }
        if (s == MusicState.Taken) { asked = -1; Switch(false); return; }
        if (s == MusicState.Ended) { failed = 0; Step(1); }
        else if (s == MusicState.Broken) { failed++; if (failed >= Mathf.Min(all.Count, 6)) { Switch(false); Toast.Say("Bu qo‘shiqlarni ochib bo‘lmadi"); } else Step(1); }
        else if (s == MusicState.Paused && (first || Clock() >= resumeTry)) { resumeTry = Clock() + 1f; Box.Resume(); }        // tried again and again: a call has to end first
        else if (s == MusicState.Playing) failed = 0;
    }

    /// The game went to the background: silence at once, it goes on by itself afterwards.
    /// Where he is, also while nobody listens: the switch belongs to that place.
    public static void Place(Ear at) { if (ear == Ear.Nobody) meant = at; }

    public static void Hush() { if (Box != null && (Box.State == MusicState.Playing || Box.State == MusicState.Loading)) Box.Pause(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Reset() { Changed = null; Box = null; all = none; order = null; at = asked = -1; failed = 0; ear = Ear.Nobody; meant = Ear.Pocket; answer = noes = 0; askedAt = lookAgain = 0f; play = wanted = PocketOn = again = false; resumeTry = lookedAt = 0f; State = Look.Closed; }
}
