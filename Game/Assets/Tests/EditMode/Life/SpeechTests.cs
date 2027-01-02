using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// What people call out: every line has its sound, every voice can say what it has to.
public class SpeechTests
{
    static string Folder => Application.dataPath + "/Audio/Voices/";
    System.Action<string, Vector3, float, float> at;
    readonly List<string> heard = new List<string>();

    [SetUp] public void Begin() { at = Sfx.At; heard.Clear(); Sfx.At = (id, p, v, h) => heard.Add(id); }
    [TearDown] public void End() => Sfx.At = at;

    /// Seconds of a plain wav file.
    static float Length(string path)
    {
        var b = File.ReadAllBytes(path); int rate = System.BitConverter.ToInt32(b, 24), each = System.BitConverter.ToInt16(b, 32);
        for (int i = 12; i < b.Length - 8;)
        {
            int n = System.BitConverter.ToInt32(b, i + 4);
            if (b[i] == 'd' && b[i + 1] == 'a' && b[i + 2] == 't' && b[i + 3] == 'a') return n / (float)(rate * each);
            i += 8 + n;
        }
        return 0f;
    }

    [Test]
    public void EveryLineHasItsSound()
    {
        var ids = new HashSet<string>();
        foreach (var l in Speech.Lines)
        {
            Assert.IsTrue(ids.Add(l.id), l.id + " stands there twice");
            Assert.IsTrue(File.Exists(Folder + l.id + ".wav"), l.id);
            Assert.AreEqual(Length(Folder + l.id + ".wav"), l.seconds, 0.02f, l.id);
        }
        foreach (var f in Directory.GetFiles(Folder, "*.wav")) Assert.IsTrue(ids.Contains(Path.GetFileNameWithoutExtension(f)), f + " belongs to no line");
    }

    [Test]
    public void TheWordsAreShortAndWrittenRight()
    {
        foreach (var l in Speech.Lines)
        {
            Assert.IsTrue(l.words.Length > 2 && l.words.Length <= 52, l.words);
            Assert.IsTrue(l.words.IndexOf('\'') < 0 && l.words.IndexOf('’') < 0 && l.words.IndexOf('`') < 0, "only ‘ in o‘ and g‘: " + l.words);
            Assert.IsTrue(l.seconds > 0.4f && l.seconds < 3.6f, l.id + " takes " + l.seconds);
        }
    }

    [Test]
    public void EverybodyCanSayWhatHeHasTo()
    {
        for (var v = Voice.A; v <= Voice.E; v++)
            for (var s = Say.Owner; s <= Say.Angry; s++) Assert.IsTrue(Speech.Pick(s, v, out _), v + " " + s);
        for (var v = Voice.X; v <= Voice.Y; v++)
            for (var s = Say.Police; s <= Say.March; s++) Assert.IsTrue(Speech.Pick(s, v, out _), v + " " + s);
        Assert.IsTrue(Speech.Pick(Say.Speaker, Voice.X, out _) && Speech.Pick(Say.Radio, Voice.A, out _) && Speech.Pick(Say.Tesla, Voice.D, out _));
        Assert.IsFalse(Speech.Pick(Say.Owner, Voice.X, out _));
    }

    /// The wish of 2 January 2027: what people really say. Nobody is polite to a thief, and nobody is funny.
    [Test]
    public void NobodyIsPoliteToAThief()
    {
        foreach (var l in Speech.Lines)
        {
            if (l.say <= Say.Fight) Assert.IsFalse(l.words.Contains("ngiz") || l.words.Contains("Iltimos"), l.words);
            Assert.IsFalse(l.words.ToLower().Contains("militsiya"), l.words);
            if (l.say <= Say.Fight) Assert.LessOrEqual(l.words.Split(' ').Length, 6, "short: " + l.words);
        }
        Assert.IsTrue(System.Array.Exists(Speech.Lines, l => l.words == "Nima qilyapsan?! Meni mashinam! To‘xta, ahmoq!"));
    }

    [Test]
    public void NobodySaysTheSameTwiceRunning()
    {
        Speech.Pick(Say.Angry, Voice.A, out var before);
        var said = new HashSet<string> { before.id };
        for (int i = 0; i < 7; i++)
        {
            Assert.IsTrue(Speech.Pick(Say.Angry, Voice.A, out var l));
            Assert.AreNotEqual(before.id, l.id);
            before = l; said.Add(l.id);
        }
        Assert.AreEqual(3, said.Count, "all of his lines");
    }

    [Test]
    public void TheSameFaceHasTheSameVoice()
    {
        var men = new HashSet<Voice>(); var women = new HashSet<Voice>();
        for (int look = 0; look < 200; look++)
        {
            var m = Speech.Of(false, false, look, out float a); men.Add(m); Assert.AreEqual(m, Speech.Of(false, false, look, out float b)); Assert.AreEqual(a, b);
            var w = Speech.Of(true, false, look, out a); women.Add(w);
            Assert.IsTrue(m <= Voice.C && w >= Voice.D && w <= Voice.E);
            Assert.IsTrue(a > 0.94f && a < 1.06f);
            Speech.Of(true, true, look, out float old); Assert.Less(old, 0.95f);
        }
        Assert.AreEqual(3, men.Count); Assert.AreEqual(2, women.Count);
    }

    [Test]
    public void TheWordsComeWithTheSound()
    {
        Speech.Line got = default; Vector3 where = default; int n = 0;
        void Said(Speech.Line l, Vector3 p) { got = l; where = p; n++; }
        Speech.Said += Said;
        try
        {
            float s = Speech.Shout(Say.Owner, Voice.B, new Vector3(3f, 0f, 4f));
            Assert.Greater(s, 1f); Assert.AreEqual(1, n); Assert.AreEqual(1, heard.Count); Assert.AreEqual(got.id, heard[0]); Assert.AreEqual(3f, where.x);
            Assert.AreEqual(0f, Speech.Shout(Say.Stop, Voice.B, Vector3.zero), "he still speaks"); Assert.AreEqual(1, n);
            Assert.Greater(Speech.Shout(Say.Stop, Voice.E, Vector3.zero), 0f, "somebody else can speak at the same time");
            Assert.AreEqual(0f, Speech.Shout(Say.Owner, Voice.X, Vector3.zero)); Assert.AreEqual(2, n);
        }
        finally { Speech.Said -= Said; }
    }
}
