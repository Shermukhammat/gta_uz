using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The player's own music: who hears it, which song comes next, and that nothing is asked or read before he wants music.
public class SongsTests
{
    class Box : IMusicBox
    {
        public bool may = true, says = true, silent; public int asked, reads, plays, pauses, resumes; public Song song; public float at; public MusicState now; public List<Song> files; public readonly HashSet<long> broken = new HashSet<long>();
        public float loud = -1f, dull;
        public bool Allowed => may;
        public void Ask(Action<bool> answer) { asked++; if (silent) return; may = says; answer(says); }
        public void Read() { reads++; Found = null; }
        public void Ready() => Found = files;
        public List<Song> Found { get; private set; }
        public void Play(Song s) { song = s; plays++; at = 0f; now = broken.Contains(s.id) ? MusicState.Broken : MusicState.Playing; }
        public void Pause() { pauses++; now = MusicState.Paused; }
        public void Resume() { resumes++; now = MusicState.Playing; }
        public void Stop() => now = MusicState.None;
        public MusicState State => now;
        public float Position => at;
        public void Sound(float l, float d, float s) { loud = l; dull = d; }
        public int settings; public void Settings() => settings++;
    }

    Box box; float now;
    static List<Song> Files(int n) { var l = new List<Song>(); for (int i = 0; i < n; i++) l.Add(new Song { id = 10 + i, title = "Song " + i, seconds = 200 }); return l; }

    [SetUp]
    public void SetUp() { now = 100f; Songs.Reset(); Songs.Clock = () => now; foreach (string k in new[] { "music_car", "music_mixed", "music_song" }) PlayerPrefs.DeleteKey(k); Songs.Box = box = new Box { files = Files(5) }; }
    [TearDown]
    public void TearDown() { Songs.Reset(); Songs.Clock = () => Time.unscaledTime; foreach (string k in new[] { "music_car", "music_mixed", "music_song" }) PlayerPrefs.DeleteKey(k); }

    static void Car(int frames = 1) { for (int i = 0; i < frames; i++) Songs.Tick(Songs.Ear.Car, 1f, 0f); }
    static void Walk(int frames = 1) { for (int i = 0; i < frames; i++) Songs.Tick(Songs.Ear.Pocket, 1f, 0f); }
    static void Away(int frames = 1) { for (int i = 0; i < frames; i++) Songs.Tick(Songs.Ear.Nobody, 0f, 0f); }

    void Playing() { Car(); Songs.Toggle(); box.Ready(); Car(2); Assert.AreEqual(MusicState.Playing, box.now); }

    [Test]
    public void NothingIsAskedBeforeHeWantsMusic()
    {
        box.may = false; Car(10); Walk(10); Away(10);
        Assert.AreEqual(0, box.asked); Assert.AreEqual(0, box.reads); Assert.AreEqual(0, box.plays); Assert.AreEqual(Songs.Look.Closed, Songs.State);
    }

    [Test]
    public void TheFirstPressAsksReadsAndPlays()
    {
        box.may = false; Car(); Songs.Toggle();
        Assert.AreEqual(1, box.asked); Car(); Assert.AreEqual(Songs.Look.Reading, Songs.State); Car(3); Assert.AreEqual(0, box.plays, "the list is not there yet");
        box.Ready(); Car(2);
        Assert.AreEqual(Songs.Look.Ready, Songs.State); Assert.AreEqual(1, box.plays); Assert.AreEqual(10, box.song.id); Assert.IsTrue(Songs.Sounds);
        Car(50); Assert.AreEqual(1, box.plays, "started once");
    }

    [Test]
    public void HeMaySayNoAndTheGameGoesOn()
    {
        box.may = box.says = false; Car(); Songs.Toggle(); Car(5);
        Assert.AreEqual(Songs.Look.Refused, Songs.State); Assert.AreEqual(0, box.plays); Assert.IsFalse(Songs.Sounds);
        Songs.Pick(2); Songs.Shuffle(); Car(5); Assert.AreEqual(0, box.plays);
        Assert.AreEqual(0, box.settings); Songs.Toggle(); Assert.AreEqual(1, box.settings, "Android has answered by itself: the question never comes again, only its settings help"); Assert.AreEqual(1, box.asked);
        now += 20f; Car(5); Assert.AreEqual(Songs.Look.Refused, Songs.State); box.may = true; now += 1f; Car(); Assert.AreEqual(Songs.Look.Reading, Songs.State, "he has allowed it there");
        box.Ready(); Car(2); Assert.AreEqual(1, box.plays);
    }

    [Test]
    public void AQuestionWithoutAnAnswerDoesNotHangForEver()
    {
        box.may = false; box.silent = true; Car(); Songs.Toggle(); Car(5); Assert.AreEqual(Songs.Look.Asking, Songs.State); Songs.Toggle(); Assert.AreEqual(1, box.asked, "the question is still there");
        now += 4f; Songs.Toggle(); Assert.AreEqual(2, box.asked, "he presses again: it is asked again");
        box.may = true; now += 1f; Car(); Assert.AreEqual(Songs.Look.Reading, Songs.State, "the permission is there, whoever said so"); box.Ready(); Car(2); Assert.AreEqual(1, box.plays);
    }

    [Test]
    public void PressedInTheCarItIsTheRadioAlsoWhileTheGameWaits()
    {
        box.may = false; Car(); Songs.Toggle(); Away(3);                                 // the question has stopped the game
        Songs.Place(Songs.Ear.Car); Away(); box.Ready(); Away(3); Assert.IsTrue(Songs.CarOn); Assert.IsFalse(Songs.PocketOn); Assert.AreEqual(0, box.plays); Car(2); Assert.AreEqual(1, box.plays);
    }

    [Test]
    public void TheLeftCarPlaysOn()
    {
        Playing(); int plays = box.plays, pauses = box.pauses;
        for (int i = 0; i < 5; i++) Songs.Tick(Songs.Ear.Beside, 0.4f, 0.8f);
        Assert.AreEqual(MusicState.Playing, box.now); Assert.AreEqual((plays, pauses), (box.plays, box.pauses), "without a gap"); Assert.AreEqual(0.4f, box.loud, 0.001f); Assert.AreEqual(0.8f, box.dull, 0.001f);
        Walk(3); Assert.AreEqual(MusicState.Paused, box.now, "the engine is off or the car is gone"); Songs.Tick(Songs.Ear.Beside, 0.4f, 0.8f); Songs.Toggle(); Assert.IsFalse(Songs.CarOn, "his phone switches the radio he hears"); Assert.IsFalse(Songs.PocketOn);
    }

    [Test]
    public void OutOfAClosedCarItIsQuietAndDull()
    {
        var shut = LeftCar.Radio(2f, 0f); var open = LeftCar.Radio(2f, 1f); var ajar = LeftCar.Radio(2f, 0.3f); var away = LeftCar.Radio(20f, 0f);
        Assert.Less(shut.loud, 0.5f); Assert.Greater(shut.dull, 0.7f); Assert.Greater(open.loud, shut.loud * 2f); Assert.Less(open.dull, 0.1f); Assert.Greater(ajar.loud, shut.loud); Assert.Less(ajar.loud, open.loud);
        Assert.Less(away.loud, shut.loud * 0.5f); Assert.Greater(away.loud, 0.02f); Assert.AreEqual(0f, LeftCar.Radio(60f, 1f).loud);
    }

    [Test]
    public void APhoneWithoutMusicSaysSo()
    {
        box.files = Files(0); Car(); Songs.Toggle(); box.Ready(); Car(3);
        Assert.AreEqual(Songs.Look.Empty, Songs.State); Assert.IsNull(Songs.Now); Songs.Next(); Songs.Back(); Car(3); Assert.AreEqual(0, box.plays);
        box.files = Files(2); Songs.Open(); box.Ready(); Car(2); Assert.AreEqual(Songs.Look.Ready, Songs.State, "he has saved a song meanwhile");
    }

    [Test]
    public void TheRadioStopsWithTheKeyAndGoesOnInTheNextCar()
    {
        Playing(); Songs.Pick(3); Car(2); Assert.AreEqual(13, box.song.id);
        Away(3); Assert.AreEqual(MusicState.Paused, box.now, "engine off");
        Walk(3); Assert.AreEqual(MusicState.Paused, box.now, "he walks away, the radio stays in the car"); Assert.AreEqual(1, box.pauses, "said once");
        int plays = box.plays; Car(2); Assert.AreEqual(MusicState.Playing, box.now); Assert.AreEqual(plays, box.plays, "the song goes on where it was");
    }

    [Test]
    public void ThePhoneInHisPocketHasASwitchOfItsOwn()
    {
        Playing(); Songs.Toggle(); Car(2); Assert.AreEqual(MusicState.Paused, box.now); Assert.IsFalse(Songs.CarOn);
        Walk(3); Assert.AreEqual(MusicState.Paused, box.now); Songs.Toggle(); Walk(2); Assert.AreEqual(MusicState.Playing, box.now); Assert.IsTrue(Songs.PocketOn); int pauses = box.pauses;
        Car(2); Assert.AreEqual(MusicState.Playing, box.now, "he gets in: it goes on over the radio"); Assert.AreEqual(pauses, box.pauses); Assert.IsTrue(Songs.CarOn); Assert.IsFalse(Songs.PocketOn); Walk(2); Assert.AreEqual(MusicState.Paused, box.now);
    }

    [Test]
    public void AnotherMusicAppWins()
    {
        Playing(); box.now = MusicState.Taken; int plays = box.plays; Car(5);
        Assert.IsFalse(Songs.On, "he listens to something else now"); Assert.AreEqual(plays, box.plays); Assert.AreEqual(0, box.resumes);
        Songs.Toggle(); Car(2); Assert.AreEqual(plays + 1, box.plays, "until he switches it on again");
    }

    [Test]
    public void TheRadioIsStillOnAfterARestart()
    {
        Playing(); Songs.Pick(2); Car(2);
        Songs.Reset(); Songs.Box = box = new Box { files = Files(5) };
        Walk(5); Assert.AreEqual(0, box.reads, "nobody sits in a car");
        Car(2); box.Ready(); Car(2); Assert.AreEqual(0, box.asked); Assert.AreEqual(12, box.song.id, "the song of the last time");
        Songs.Reset(); Songs.Box = box = new Box { files = Files(5), may = false }; Car(5); Assert.AreEqual(0, box.asked, "he took the permission away: never ask by itself");
    }

    [Test]
    public void SongsFollowEachOtherInACircle()
    {
        Playing(); Songs.Pick(4); Car(2); box.now = MusicState.Ended; Car(2); Assert.AreEqual(10, box.song.id, "after the last comes the first");
        Songs.Back(); Car(2); Assert.AreEqual(14, box.song.id); Songs.Next(); Car(2); Assert.AreEqual(10, box.song.id);
        Songs.Next(); Car(2); box.at = 30f; int plays = box.plays; Songs.Back(); Car(2); Assert.AreEqual(11, box.song.id, "first to the start of the same song"); Assert.AreEqual(plays + 1, box.plays);
        box.at = 1f; Songs.Back(); Car(2); Assert.AreEqual(10, box.song.id);
    }

    [Test]
    public void MixedPlaysEveryOneOnce()
    {
        box.files = Files(40); Playing(); Songs.Pick(7); Songs.Shuffle(); Car(2); Assert.IsTrue(Songs.Mixed);
        var heard = new HashSet<long> { box.song.id }; int inRow = 0; long last = box.song.id;
        for (int i = 0; i < 39; i++) { box.now = MusicState.Ended; Car(2); heard.Add(box.song.id); if (box.song.id == last + 1) inRow++; last = box.song.id; }
        Assert.AreEqual(40, heard.Count); Assert.Less(inRow, 10);
        Songs.Shuffle(); Songs.Pick(3); Car(2); box.now = MusicState.Ended; Car(2); Assert.AreEqual(14, box.song.id, "in order again");
    }

    [Test]
    public void BrokenFilesAreSkippedAndDoNotRunForEver()
    {
        box.broken.Add(11); box.broken.Add(12); Playing(); Songs.Next(); Car(6); Assert.AreEqual(13, box.song.id); Assert.AreEqual(MusicState.Playing, box.now);
        foreach (var f in box.files) box.broken.Add(f.id);
        Songs.Next(); Car(30); int plays = box.plays; Car(50); Assert.AreEqual(plays, box.plays, "it gives up"); Assert.IsFalse(Songs.On);
    }

    [Test]
    public void NewFilesComeInWithoutDisturbingTheSong()
    {
        Playing(); Songs.Pick(1); Car(2); int plays = box.plays;
        box.files = Files(8); box.files.Insert(0, new Song { id = 99, title = "New" });
        Songs.Open(); Assert.AreEqual(1, box.reads, "only looked a moment ago");
    }

    [Test]
    public void TheListOfThePhoneIsUnderstood()
    {
        string Row(params string[] f) => string.Join("\u0001", f) + "\u0002";
        var l = Song.Parse(Row("5", "Dil", "Yulduz", "222000") + Row("x", "no number", "", "1") + Row("7", "Sevara_Nazarxon_-_Bahor.mp3", "", "61000") + Row("8", "", "", "0") + Row("9", "Ona tilim 2.0 remix", "", "90500") + "rest");
        Assert.AreEqual(4, l.Count);
        Assert.AreEqual(("Dil", "Yulduz", "3:42"), (l[0].title, l[0].artist, l[0].Length));
        Assert.AreEqual(("Bahor", "Sevara Nazarxon", "1:01"), (l[1].title, l[1].artist, l[1].Length));
        Assert.AreEqual("Nomsiz", l[2].title); Assert.AreEqual("Ona tilim 2.0 remix", l[3].title);
        Assert.AreEqual(0, Song.Parse("").Count);
    }
}
