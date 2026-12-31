// sim measure sound <car> <bank without .wav/.json> <out without ending> [inside]: a short drive, played by the game's own engine voice.
// Writes <out>.wav (only the engine) and <out>.csv (time, rpm, load, km/h, gear, engine on, inside, grip lost) for the other sounds.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using UnityEngine;

static class Sound
{
    const int Rate = 48000;

    /// <name>.bytes is the file of the game, a name without an ending is the bank before packing.
    public static EngineVoice.Bank Load(string path)
    {
        if (path.EndsWith(".bytes")) { var f = File.ReadAllBytes(path); return EngineFile.Read(f, f.Length, new short[EngineFile.Samples(f)]); }
        var doc = JsonDocument.Parse(File.ReadAllText(path + ".json")).RootElement; var parts = new List<EngineVoice.Part>();
        foreach (var p in doc.GetProperty("parts").EnumerateArray())
            parts.Add(new EngineVoice.Part { layer = p.GetProperty("layer").GetInt32(), side = p.GetProperty("side").GetInt32(), rpm = p.GetProperty("rpm").GetSingle(), length = p.GetProperty("length").GetInt32(), span = p.GetProperty("span").GetInt32(), count = p.GetProperty("count").GetInt32(), start = p.GetProperty("start").GetInt32(), gain = p.GetProperty("gain").GetSingle(), link = p.GetProperty("link").GetInt32() });
        var clips = new List<EngineVoice.Clip>();
        if (doc.TryGetProperty("clips", out var all))
            foreach (var c in all.EnumerateArray()) clips.Add(new EngineVoice.Clip { kind = c.GetProperty("kind").GetInt32(), layer = c.GetProperty("layer").GetInt32(), start = c.GetProperty("start").GetInt32(), length = c.GetProperty("length").GetInt32(), rate = c.GetProperty("rate").GetSingle(), gain = c.GetProperty("gain").GetSingle() });
        return new EngineVoice.Bank(Wav(path + ".wav"), parts.ToArray(), Convert.FromBase64String(doc.GetProperty("links").GetString()), doc.GetProperty("margin").GetSingle(), clips.ToArray());
    }

    static short[] Wav(string path)
    {
        var b = File.ReadAllBytes(path); int i = 12;
        while (i + 8 < b.Length) { string id = System.Text.Encoding.ASCII.GetString(b, i, 4); int n = BitConverter.ToInt32(b, i + 4); if (id == "data") { var s = new short[n / 2]; Buffer.BlockCopy(b, i + 8, s, 0, n); return s; } i += 8 + n + (n & 1); }
        throw new Exception("no sound in " + path);
    }

    static void Save(string path, List<float> x)
    {
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int n = x.Count * 2; w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + n); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(n); foreach (float f in x) w.Write((short)Mathf.Clamp(f * 32767f, -32768f, 32767f));
        }
    }

    // the same for listening: start, idle, full gas, foot off, brake, switched off
    static float[][] Short(float inside) => new[]
    {
        new[] { 2.1f, 0f, 0f, inside }, new[] { 6f, 1f, 0f, inside }, new[] { 1.1f, 0f, 0f, inside }, new[] { 2.2f, 0f, 1f, inside }, new[] { 1.1f, -1f, 0f, inside }
    };

    // seconds, gas, brake, inside: engine on, idle, away gently, coast, cruise, full gas, brake to a stop, idle; then the same from the seat
    static readonly float[][] Drive =
    {
        new[] { 1.2f, 0f, 0f, 0f }, new[] { 1.8f, 0f, 0f, 0f }, new[] { 7f, .45f, 0f, 0f }, new[] { 2.2f, 0f, 0f, 0f }, new[] { 2.5f, .22f, 0f, 0f }, new[] { 8f, 1f, 0f, 0f }, new[] { 2f, 0f, 0f, 0f },
        new[] { 5f, 0f, .7f, 0f }, new[] { 1f, 0f, 0f, 1f }, new[] { 7f, 1f, 0f, 1f }, new[] { 1.5f, 0f, 0f, 1f }, new[] { 2.5f, .3f, 0f, 1f }, new[] { 4.5f, 0f, .7f, 1f }, new[] { 1.2f, 0f, 0f, 1f }
    };

    /// sim measure sound steady <bank or ev> <out> <rpm> <pull> <cabin> <seconds> [rpm at the end]
    static int Steady(string[] a)
    {
        float F(int i) => float.Parse(a[i], System.Globalization.CultureInfo.InvariantCulture);
        bool ev = a[1] == "ev"; var voice = new EngineVoice(); var motor = new ElectricVoice(); if (!ev) voice.Use(Load(a[1]));
        var wave = new List<float>(); int n = (int)(F(6) * Rate / 960f); float r0 = F(3), r1 = a.Length > 7 ? F(7) : r0; var buffer = new float[960];
        voice.Pull = motor.Pull = F(4); voice.Cabin = motor.Cabin = F(5); voice.Gain = motor.Gain = 1f;
        for (int i = -10; i < n; i++)
        {
            voice.Rpm = motor.Rpm = r0 * Mathf.Pow(r1 / r0, Mathf.Max(i, 0) / (float)n); motor.Kmh = motor.Rpm * 0.0125f;
            Array.Fill(buffer, 1f); if (ev) motor.Fill(buffer, 1, Rate); else voice.Fill(buffer, 1, Rate);
            if (i >= 0) wave.AddRange(buffer);
        }
        Save(a[2] + ".wav", wave); return 0;
    }

    public static int Run(string[] a)
    {
        if (a[0] == "steady") return Steady(a);
        if (a[0] == "unpack")                                 // sim measure sound unpack <file.bytes> <out.wav>
        {
            var f = File.ReadAllBytes(a[1]); var room = new short[EngineFile.Samples(f)]; var w = System.Diagnostics.Stopwatch.StartNew(); EngineFile.Read(f, f.Length, room); w.Restart(); EngineFile.Read(f, f.Length, room);
            Console.WriteLine($"{a[1]}: {room.Length} samples in {w.ElapsedMilliseconds} ms"); var l = new List<float>(room.Length); foreach (short s in room) l.Add(s / 32767f); Save(a[2], l); return 0;
        }
        var play = new EnginePlayer { Electric = a[1] == "ev" }; if (a[1] != "ev") play.voice.Use(Load(a[1])); var wave = new List<float>(); var csv = new List<string> { "t,rpm,load,kmh,gear,on,inside,skid" };
        using (var b = new DriveBench(a[0]))
        {
            Game.Drive(b.car); b.car.Driver = new PlayerDriver(); b.Place(Vector3.zero); b.car.Machine.SetIgnition(false, true); b.Run(0.3f); float loud = 1f;
            var drive = a.Length > 3 && a[3] == "short" ? Short(0f) : a.Length > 3 && a[3] == "seat" ? Short(1f) : Drive; float key = drive == Drive ? .4f : .15f; bool off = false;
            if (b.spec.enginePitch > 0f) play.voice.Size = play.motor.Size = 1f / b.spec.enginePitch;
            var buffer = new float[(int)(Rate * DriveBench.Dt)]; float t = 0f; bool first = true;
            foreach (var part in drive)
            {
                for (int i = 0; i < part[0] / DriveBench.Dt; i++)
                {
                    if (first && t > key) { b.car.Machine.SetIgnition(true, false); first = false; }
                    if (part[1] < 0f && !off) { off = true; b.car.Machine.SetIgnition(false, false); }
                    bool stands = part[1] <= 0f && b.Forward < 0.6f;      // at a stop the brake would mean: reverse
                    GameInput.Touch.steer = 0f; GameInput.Touch.throttle = Mathf.Max(0f, part[1]); GameInput.Touch.brake = stands ? 0f : part[2]; GameInput.Touch.handbrake = stands; GameInput.Poll(); b.Step();
                    var e = b.car.Machine.engine; float skid = 0f; for (int k = 0; k < 4; k++) skid = Mathf.Max(skid, b.car.GetWheel(k).skid);
                    play.Step(b.car.EngineOn, b.car.Rpm, b.car.Load, b.Kmh, loud, part[3] > .5f, DriveBench.Dt);
                    Array.Fill(buffer, 1f); play.Fill(buffer, 1, Rate); wave.AddRange(buffer);
                    csv.Add(FormattableString.Invariant($"{t:F2},{b.car.Rpm:F0},{b.car.Load:F3},{b.Kmh:F1},{b.car.Gear},{(b.car.EngineOn ? 1 : 0)},{part[3]:F0},{skid:F2}")); t += DriveBench.Dt;
                }
            }
        }
        Save(a[2] + ".wav", wave); File.WriteAllLines(a[2] + ".csv", csv); float top = 0f; double sum = 0; foreach (float f in wave) { top = Mathf.Max(top, Mathf.Abs(f)); sum += f * f; }
        Console.WriteLine(FormattableString.Invariant($"{a[0]}: {wave.Count / (float)Rate:F1} s, loudest {top:F2}, mean {Math.Sqrt(sum / wave.Count):F3}")); return 0;
    }
}
