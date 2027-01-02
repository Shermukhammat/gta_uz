using System;
using System.Collections.Generic;
using UnityEngine;

/// Stands in on the computer: songs that are not there, they only take their time.
public class PretendMusic : IMusicBox
{
    static readonly string[] names = { "Toshkent oqshomi|Anhor", "Bahor yomg‘iri|Nihol", "Yo‘l qo‘shig‘i|Chorsu", "Registon|Navro‘z guruhi", "Uzun yo‘l|Anhor", "Tong otguncha|Zarafshon", "Chimyon shamoli|Nihol", "Samarqandga|Chorsu", "Choyxona|Zarafshon", "Qorako‘z|Navro‘z guruhi" };
    float began, held; MusicState now; Song song;
    public bool Allowed { get; set; } = true;
    public void Ask(Action<bool> answer) => answer(Allowed = true);
    public void Read() { Found = new List<Song>(); for (int i = 0; i < names.Length; i++) { var n = names[i].Split('|'); Found.Add(new Song { id = 100 + i, title = n[0], artist = n[1], seconds = 171 + i * 13 }); } }
    public List<Song> Found { get; private set; }
    public void Play(Song s) { song = s; began = Time.unscaledTime; now = MusicState.Playing; }
    public void Pause() { if (now == MusicState.Playing) { held = Time.unscaledTime - began; now = MusicState.Paused; } }
    public void Resume() { if (now == MusicState.Paused) { began = Time.unscaledTime - held; now = MusicState.Playing; } }
    public void Stop() => now = MusicState.None;
    public MusicState State => now == MusicState.Playing && song != null && Time.unscaledTime - began > song.seconds ? MusicState.Ended : now;
    public float Position => now == MusicState.Playing ? Time.unscaledTime - began : now == MusicState.Paused ? held : 0f;
    public void Sound(float loud, float dull, float side) { }
    public void Settings() { }
}
