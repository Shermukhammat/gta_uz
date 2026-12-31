using System;
using System.Collections.Generic;
using UnityEngine;

/// All clips of the game in one asset, filled by Prototype > Audio > Rebuild sound bank from Assets/Audio.
public class SoundBank : ScriptableObject
{
    [Serializable] public class Entry { public string id; public AudioClip[] clips; }

    /// One kind of engine. An electric motor has only loops: the player's car calculates its sound (ElectricVoice).
    [Serializable]
    public class EngineSet
    {
        public string id;
        public TextAsset turns;          // the whole engine for the player's car (EngineFile)
        public float[] rpm;              // rising
        public AudioClip[] loops;        // for the cars around him, same order as rpm
    }

    public Entry[] sounds = Array.Empty<Entry>();
    public EngineSet[] engines = Array.Empty<EngineSet>();
    public AudioClip menuMusic;

    [NonSerialized] Dictionary<string, AudioClip[]> map;

    public AudioClip Pick(string id)
    {
        if (map == null)
        {
            map = new Dictionary<string, AudioClip[]>();
            foreach (var e in sounds) map[e.id] = e.clips;
        }
        if (!map.TryGetValue(id, out var c) || c.Length == 0) return null;
        return c[c.Length == 1 ? 0 : UnityEngine.Random.Range(0, c.Length)];
    }

    public EngineSet Engine(string id)
    {
        foreach (var e in engines) if (e.id == id) return e;
        return engines.Length > 0 ? engines[0] : null;
    }
}
