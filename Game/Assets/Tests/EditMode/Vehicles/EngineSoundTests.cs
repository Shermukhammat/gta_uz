using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using UnityEngine;

/// The engines of the cars as they are heard: the files, the voice that plays them, starter and switch-off, motors, and the
/// limiter of the whole mix.
public class EngineSoundTests
{
    const int Rate = 48000, Part = 960;                    // one step of the game
    static string Folder => Application.dataPath + "/Audio/Engine/";
    static readonly Dictionary<string, EngineVoice.Bank> open = new Dictionary<string, EngineVoice.Bank>();

    static CarSpec Of(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }
    static string[] Engines => CarSpecLibrary.Ids.Select(id => Of(id).engineSound).Where(e => e != "ev").Distinct().OrderBy(e => e).ToArray();

    static EngineVoice.Bank Open(string engine)
    {
        lock (open)
        {
            if (open.TryGetValue(engine, out var b)) return b;
            var f = File.ReadAllBytes(Folder + engine + ".bytes"); Assert.IsTrue(EngineFile.Is(f, f.Length), engine);
            return open[engine] = EngineFile.Read(f, f.Length, new short[EngineFile.Samples(f)]);
        }
    }

    static float Loud(float[] x) { double s = 0; foreach (float f in x) s += f * f; return (float)Math.Sqrt(s / x.Length); }
    static float[] Next(EngineVoice v) { var x = new float[Part]; Fill(x); v.Fill(x, 1, Rate); return x; }
    static float[] Next(EnginePlayer p) { var x = new float[Part]; Fill(x); p.Fill(x, 1, Rate); return x; }
    static void Fill(float[] x) { for (int i = 0; i < x.Length; i++) x[i] = 1f; }

    /// How loud the ear, and the small speaker of a phone, take it: deep tones count little.
    static float Heard(IEnumerable<float[]> parts)
    {
        double s = 0, a = 0, b = 0, c = 0, d = 0, k = Math.Exp(-2 * Math.PI * 350 / Rate); int n = 0;
        foreach (var x in parts) foreach (float f in x) { double u = k * (a + f - b); b = f; a = u; double v = k * (c + u - d); d = u; c = v; s += v * v; n++; }
        return (float)Math.Sqrt(s / n);
    }

    /// Loudness of an engine that runs evenly.
    static float Even(string engine, float rpm, float pull, float cabin)
    {
        var v = new EngineVoice(); v.Use(Open(engine)); v.Rpm = rpm; v.Pull = pull; v.Cabin = cabin; v.Gain = 1f; Next(v);
        return Heard(Enumerable.Range(0, 60).Select(i => Next(v)));
    }

    static float Motor(float rpm, float pull, float kmh)
    {
        var m = new ElectricVoice { Rpm = rpm, Pull = pull, Kmh = kmh, Gain = 1f };
        float[] One() { var x = new float[Part]; Fill(x); m.Fill(x, 1, Rate); return x; }
        for (int i = 0; i < 20; i++) One(); return Heard(Enumerable.Range(0, 40).Select(i => One()));
    }

    [Test]
    public void EveryCarHasItsEngine()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var s = Of(id); int loops = Directory.GetFiles(Folder, s.engineSound + "_loop_*.wav").Length;
            Assert.GreaterOrEqual(loops, 3, $"{id}: loops of {s.engineSound} for the traffic");
            Assert.AreEqual(s.electric, s.engineSound == "ev", id);
            if (s.electric) continue;
            var b = Open(s.engineSound); Assert.IsTrue(b.Complete, id); Assert.IsTrue(b.Has(EngineVoice.Start), id); Assert.IsTrue(b.Has(EngineVoice.Stop), id);
            Assert.Greater(b.At(EngineVoice.Inside, EngineVoice.On, 0).count, 0, id + ": the driver's seat");
            Assert.GreaterOrEqual(b.Top, s.redlineRpm / s.enginePitch * 0.97f, id + ": it is recorded up to the red line");
            Assert.LessOrEqual(b.first, s.idleRpm / s.enginePitch * 1.1f, id + ": and down to idling");
        }
    }

    /// From idling to the red line and back with the pedal pressed and let go: never silent, never broken, never a click.
    [Test]
    public void RunsWithoutGaps([ValueSource(nameof(Engines))] string engine)
    {
        var b = Open(engine); var v = new EngineVoice(); v.Use(b); v.Gain = 1f; float last = 0f, step = 0f, top = 0f; int n = 260; v.Rpm = b.first * 1.1f; Next(v);
        for (int i = 0; i < n; i++)
        {
            float a = i / (float)n, up = a < 0.6f ? a / 0.6f : (1f - a) / 0.4f;
            v.Rpm = b.first * 1.1f * Mathf.Pow(b.Top / b.first / 1.1f, up); v.Pull = (i / 20) % 3 == 0 ? 0f : 1f; v.Cabin = i > 200 ? 1f : 0f;
            var x = Next(v); float loud = Loud(x);
            Assert.Greater(loud, 0.006f, $"{engine}: silent at {v.Rpm:F0} rpm"); Assert.Less(loud, 0.75f, $"{engine}: {v.Rpm:F0} rpm");
            foreach (float f in x) { Assert.IsFalse(float.IsNaN(f) || float.IsInfinity(f)); step = Mathf.Max(step, Mathf.Abs(f - last)); top = Mathf.Max(top, Mathf.Abs(f)); last = f; }
        }
        Assert.LessOrEqual(top, 1f, engine); Assert.Less(step, 0.45f, engine + ": a click");
    }

    [Test]
    public void LouderWithGasAndQuieterInside([ValueSource(nameof(Engines))] string engine)
    {
        var b = Open(engine); float half = Mathf.Sqrt(b.first * b.Top), high = b.Top * 0.85f;
        Assert.Greater(Even(engine, high, 1f, 0f), Even(engine, high, 0f, 0f) * 1.5f, "gas at high revs"); Assert.Greater(Even(engine, half, 1f, 0f), Even(engine, half, 0f, 0f) * 1.25f, "gas in the middle");
        Assert.Greater(Even(engine, high, 1f, 0f), Even(engine, b.first * 1.1f, 0f, 0f) * 2f, "idling is quiet");
        Assert.Less(Even(engine, high, 1f, 1f), Even(engine, high, 1f, 0f), "from the seat");
    }

    /// Only a running engine is heard while a car stands. A motor hums softly when it is slow and stays far below an engine.
    [Test]
    public void MotorsAreQuiet()
    {
        Assert.Less(Motor(0f, 0f, 0f), 0.0005f, "a standing electric car is silent"); Assert.Greater(Motor(1200f, 0.1f, 14f), 0.004f, "people hear it coming");
        Assert.Greater(Motor(6000f, 1f, 75f), Motor(6000f, 0.05f, 75f) * 1.4f, "it sings when it pulls");
        float quietest = Engines.Where(e => e != "bus").Min(e => Even(e, 2200f, 0.4f, 0f)); Assert.Less(Motor(3600f, 0.4f, 45f), quietest * 0.7f, "in town");
    }

    [Test]
    public void StartsWithTheStarterAndEndsInSilence([ValueSource(nameof(Engines))] string engine)
    {
        var p = new EnginePlayer(); var b = Open(engine); p.voice.Use(b); p.Jump(false, 0f, false); float idle = b.first * 1.15f, t = 0f;
        // As EngineModel does it: the starter turns it for 0.62 s, then it catches.
        for (int i = 0; i < 130; i++, t += 0.02f)
        {
            p.Step(true, t < 0.62f ? 200f * Mathf.Min(1f, t * 4f) : Mathf.Lerp(200f, idle, (t - 0.62f) * 4f), 0f, 0f, 1f, false, 0.02f); float loud = Loud(Next(p));
            if (t > 0.03f) Assert.Greater(loud, 0.004f, $"{engine}: a gap {t:F2} s after the key was turned");
        }
        for (int i = 0; i < 100; i++) { p.Step(false, Mathf.Max(0f, idle - i * 60f), 0f, 0f, 1f, false, 0.02f); float loud = Loud(Next(p)); if (i == 8) Assert.Greater(loud, 0.0005f, engine + ": it runs out"); if (i > 85) Assert.Less(loud, 1e-5f, engine + ": it is off"); }
        Assert.IsTrue(p.Silent);
    }

    /// He leaves one car for another: the old engine goes without the sound of being switched off.
    [Test]
    public void AnotherCarTakesOverQuietly()
    {
        var p = new EnginePlayer(); p.voice.Use(Open("i4_new")); p.Jump(true, 2000f, false); for (int i = 0; i < 20; i++) { p.Step(true, 2000f, 0.5f, 40f, 1f, false, 0.02f); Next(p); }
        int parts = 0; while (!p.Silent && parts < 50) { p.Hush(0.02f); Next(p); parts++; }
        Assert.Less(parts, 12, "a fifth of a second"); Assert.Greater(parts, 3, "not at once"); Assert.Less(Loud(Next(p)), 1e-5f);
        p.voice.Use(Open("i4_old")); p.Jump(true, 1800f, true); p.Step(true, 1800f, 0.3f, 40f, 1f, true, 0.02f); Next(p); p.Step(true, 1800f, 0.3f, 40f, 1f, true, 0.02f); Assert.Greater(Loud(Next(p)), 0.01f);
        Assert.AreSame(p.voice.Current, p.voice.Heard);
    }

    [Test]
    public void PlayingMakesNoGarbage()
    {
        var p = new EnginePlayer(); p.voice.Use(Open("i4_new")); p.Jump(true, 900f, false); var x = new float[2048]; var m = new EnginePlayer { Electric = true }; m.Jump(true, 900f, false); var g = new Limiter();
        void Play(int n) { for (int i = 0; i < n; i++) { p.Step(true, 900f + i * 9f, 0.7f, 30f, 1f, i % 90 > 60, 0.02f); m.Step(true, 900f + i * 9f, 0.7f, 30f, 1f, false, 0.02f); for (int k = 0; k < x.Length; k++) x[k] = 1f; p.Fill(x, 2, Rate); m.Fill(x, 2, Rate); g.Process(x, 2); } }
        Play(5); long before = GC.GetTotalMemory(true); Play(300); Assert.Less(GC.GetTotalMemory(false) - before, 40000, "bytes for six seconds of sound");
    }

    [Test]
    public void TheShelfReadsTheNextEngineWhileOneIsHeard()
    {
        var shelf = new EngineShelf(); var names = new[] { "i4_new", "i4_old", "i3_small" }; var files = names.Select(n => File.ReadAllBytes(Folder + n + ".bytes")).ToArray(); EngineVoice.Bank heard = null;
        bool Want(int i) => shelf.Want(names[i], files[i].Length, room => Array.Copy(files[i], room, files[i].Length), b => b == heard);
        EngineVoice.Bank Wait(int i) { for (int k = 0; k < 2000; k++) { var b = shelf.Get(names[i]); if (b != null) return b; Thread.Sleep(2); } Assert.Fail(names[i] + " never came"); return null; }
        Assert.IsNull(shelf.Get(names[0])); Assert.IsTrue(Want(0)); var first = Wait(0); Assert.IsTrue(first.Complete); heard = first;
        Assert.IsTrue(Want(1)); var second = Wait(1); Assert.AreSame(first, shelf.Get(names[0]), "the engine that is heard stays");
        Assert.IsTrue(Want(2)); Assert.IsFalse(shelf.Has(names[1]), "the room of the other one is used again"); var third = Wait(2); Assert.IsTrue(third.Complete); Assert.AreSame(first, shelf.Get(names[0]));
        Assert.IsTrue(Want(2), "it is there already"); Assert.IsNull(shelf.Fault());
        // A broken file is reported and does no harm.
        heard = null; var bad = new byte[200]; Assert.IsTrue(shelf.Want("bad", bad.Length, room => Array.Copy(bad, room, bad.Length), b => false)); string fault = null; for (int k = 0; k < 500 && fault == null; k++) { fault = shelf.Fault(); Thread.Sleep(2); }
        StringAssert.Contains("bad", fault); Assert.IsNull(shelf.Get("bad"));
    }

    [Test]
    public void TheLimiterKeepsEverythingBelowFullLoudness()
    {
        var g = new Limiter(0.93f); var x = new float[2048]; float top = 0f; int t = 0; var quietIn = new List<float>(); var quietOut = new List<float>();
        for (int i = 0; i < 60; i++)
        {
            float a = i < 10 ? 0.4f : i < 25 ? 2.6f : 0.4f;
            for (int k = 0; k < 1024; k++, t++) { float s = a * Mathf.Sin(t * 0.05f) + (i == 12 && k == 300 ? 3f : 0f); x[2 * k] = s; x[2 * k + 1] = -s * 0.5f; if (i < 10) quietIn.Add(s); }
            if (i == 14) x[77] = float.NaN;
            g.Process(x, 2); foreach (float f in x) { Assert.IsFalse(float.IsNaN(f)); top = Mathf.Max(top, Mathf.Abs(f)); }
            if (i < 10) for (int k = 0; k < 1024; k++) quietOut.Add(x[2 * k]);
            if (i == 24) Assert.Less(g.Gain, 0.4f); if (i == 59) Assert.Greater(g.Gain, 0.99f, "it comes back");
        }
        Assert.LessOrEqual(top, 0.9301f); Assert.Greater(top, 0.85f);
        for (int k = 0; k < quietOut.Count - Limiter.Delay; k++) Assert.AreEqual(quietIn[k], quietOut[k + Limiter.Delay], 1e-5f, "quiet sound stays as it is");
    }

    [Test]
    public void TrafficTakesTheTwoLoopsBesideItsEngineSpeed()
    {
        var rpm = new[] { 850f, 1350f, 2100f, 3200f };
        Assert.AreEqual(0, EngineLoops.Step(rpm, 600f, 0, out float up)); Assert.AreEqual(0f, up);
        Assert.AreEqual(1, EngineLoops.Step(rpm, 1700f, 0, out up)); Assert.AreEqual(0.52f, up, 0.03f);
        Assert.AreEqual(2, EngineLoops.Step(rpm, 5000f, 0, out up)); Assert.AreEqual(1f, up);
        Assert.AreEqual(0, EngineLoops.Step(rpm, 900f, 2, out up)); Assert.AreEqual(0, EngineLoops.Step(new[] { 900f }, 1200f, 0, out up)); Assert.AreEqual(0f, up);
    }
}
