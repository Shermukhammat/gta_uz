using System;
using UnityEngine;

/// Who speaks. A, B and C are men, D and E women, X and Y are officers. One voice belongs to one person: somebody in the street keeps his.
public enum Voice : byte { A, B, C, D, E, X, Y }

/// When something is said: at the thief who opens his door, running after the car, pulling somebody out, while somebody pulls at him, on the phone,
/// frightened, annoyed; by an officer: stop, out of the car, away with the gun, down on the ground, the handcuffs, up and to the car; by the loudspeaker of
/// his car, by the police radio, by the Tesla.
public enum Say : byte { Owner, Stop, Out, Fight, Call, Fear, Angry, Police, Leave, Drop, Floor, Cuffs, March, Speaker, Radio, Tesla }

/// What people call out, as sound and as words at the lower edge of the screen (Subtitle). Real Uzbek voices: Tools/audio/voices.py makes the
/// sounds and the list in SpeechLines.cs.
public static partial class Speech
{
    public readonly struct Line
    {
        public readonly string id, words; public readonly Voice voice; public readonly Say say; public readonly float seconds;
        public Line(string id, Voice voice, Say say, float seconds, string words) { this.id = id; this.voice = voice; this.say = say; this.seconds = seconds; this.words = words; }
    }

    /// Somebody said something: the line and the place.
    public static event Action<Line, Vector3> Said;

    const int Voices = 7, Kinds = 16;
    static readonly int[] turn = new int[Voices * Kinds];            // which line comes next, so that nobody says the same twice running
    static readonly float[] until = new float[Voices];               // he still speaks

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Said = null; Array.Clear(until, 0, Voices); for (int i = 0; i < turn.Length; i++) turn[i] = UnityEngine.Random.Range(0, 60); }

    /// The voice of somebody in the street. The same look always speaks with the same voice. pitch = how high it is played.
    public static Voice Of(bool female, bool old, int look, out float pitch)
    {
        int n = (int)((uint)(look * 2654435761u) >> 8);
        pitch = (old ? 0.90f : 0.98f) + (n / 7 % 5) * 0.01f;
        if (female) return old ? Voice.D : n % 2 == 0 ? Voice.D : Voice.E;
        return old ? Voice.B : (Voice)(n % 3);
    }

    /// The line this voice says now, or none.
    public static bool Pick(Say say, Voice voice, out Line line)
    {
        int many = 0; line = default;
        foreach (var l in Lines) if (l.say == say && l.voice == voice) many++;
        if (many == 0) return false;
        int k = (int)voice * Kinds + (int)say, want = turn[k]++ % many;
        foreach (var l in Lines) if (l.say == say && l.voice == voice && want-- == 0) { line = l; break; }
        return true;
    }

    /// Somebody calls this out at a place. Returns how long it takes, 0 = nothing was said: no such line, or this voice is still speaking.
    public static float Shout(Say say, Voice voice, Vector3 at, float pitch = 1f, float volume = 1f)
    {
        if (Time.time < until[(int)voice] || !Pick(say, voice, out var line)) return 0f;
        float takes = line.seconds / Mathf.Max(0.5f, pitch);
        until[(int)voice] = Time.time + takes;
        Sfx.Play(line.id, at, volume, pitch);
        Said?.Invoke(line, at);
        return takes;
    }

    /// One certain line, from no place in the street: what a machine says has its order.
    public static float Tell(string id, float volume = 1f)
    {
        foreach (var l in Lines)
        {
            if (l.id != id) continue;
            until[(int)l.voice] = Time.time + l.seconds; Sfx.Play2D(l.id, volume); Said?.Invoke(l, Game.Focus ? Game.Focus.position : Vector3.zero);
            return l.seconds;
        }
        return 0f;
    }

    /// From no place in the street: the radio, a voice inside the car.
    public static float Tell(Say say, Voice voice, float volume = 1f)
    {
        if (!Pick(say, voice, out var line)) return 0f;
        until[(int)voice] = Time.time + line.seconds;
        Sfx.Play2D(line.id, volume);
        Said?.Invoke(line, Game.Focus ? Game.Focus.position : Vector3.zero);
        return line.seconds;
    }
}
