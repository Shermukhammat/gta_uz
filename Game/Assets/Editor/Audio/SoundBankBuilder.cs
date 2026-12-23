using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Sets the import options of everything in Assets/Audio and fills Assets/Audio/SoundBank.asset.
/// File names: Sfx/<id>.wav or Sfx/<id>_1.wav, _2 ... for variants; Engine/<set>_on_<rpm>.wav, _off_, _start, _stop.
public static class SoundBankBuilder
{
    const string Root = "Assets/Audio";
    public const string BankPath = Root + "/SoundBank.asset";

    [MenuItem("Prototype/Audio/Rebuild sound bank")]
    public static void Build()
    {
        foreach (var p in Files("")) Import(p);
        AssetDatabase.Refresh();

        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(BankPath);
        if (!bank) { bank = ScriptableObject.CreateInstance<SoundBank>(); AssetDatabase.CreateAsset(bank, BankPath); }

        var groups = new SortedDictionary<string, List<AudioClip>>();
        void Add(string id, string path)
        {
            if (!groups.TryGetValue(id, out var l)) groups[id] = l = new List<AudioClip>();
            l.Add(AssetDatabase.LoadAssetAtPath<AudioClip>(path));
        }
        foreach (var p in Files("Sfx"))
        {
            string n = Path.GetFileNameWithoutExtension(p);
            int u = n.LastIndexOf('_');
            Add(u > 0 && int.TryParse(n.Substring(u + 1), out _) ? n.Substring(0, u) : n, p);
        }
        foreach (var p in Files("Ambient")) Add("ambient_" + Path.GetFileNameWithoutExtension(p), p);
        bank.sounds = groups.Select(g => new SoundBank.Entry { id = g.Key, clips = g.Value.ToArray() }).ToArray();

        var sets = new List<SoundBank.EngineSet>();
        var engine = Files("Engine").ToDictionary(p => Path.GetFileNameWithoutExtension(p), p => AssetDatabase.LoadAssetAtPath<AudioClip>(p));
        foreach (var id in engine.Keys.Where(k => k.Contains("_on_")).Select(k => k.Substring(0, k.IndexOf("_on_"))).Distinct().OrderBy(s => s))
        {
            var rpm = engine.Keys.Where(k => k.StartsWith(id + "_on_")).Select(k => k.Substring((id + "_on_").Length)).OrderBy(float.Parse).ToArray();
            sets.Add(new SoundBank.EngineSet
            {
                id = id, rpm = rpm.Select(float.Parse).ToArray(),
                on = rpm.Select(r => engine[$"{id}_on_{r}"]).ToArray(), off = rpm.Select(r => engine[$"{id}_off_{r}"]).ToArray(),
                start = engine.TryGetValue(id + "_start", out var a) ? a : null, stop = engine.TryGetValue(id + "_stop", out var b) ? b : null,
            });
        }
        bank.engines = sets.ToArray();
        bank.menuMusic = Files("Music").Select(p => AssetDatabase.LoadAssetAtPath<AudioClip>(p)).FirstOrDefault();
        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Audio] bank: {bank.sounds.Length} sounds, {bank.engines.Length} engines, music {(bank.menuMusic ? bank.menuMusic.name : "none")}");
    }

    static IEnumerable<string> Files(string sub)
    {
        string dir = sub == "" ? Root : Root + "/" + sub;
        return Directory.Exists(dir) ? Directory.GetFiles(dir, "*.wav", SearchOption.AllDirectories).Select(p => p.Replace('\\', '/')).OrderBy(p => p) : Enumerable.Empty<string>();
    }

    static void Import(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is AudioImporter imp)) return;
        bool longClip = path.Contains("/Ambient/") || path.Contains("/Music/");
        var s = imp.defaultSampleSettings;
        s.compressionFormat = longClip ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
        s.loadType = longClip ? AudioClipLoadType.CompressedInMemory : path.Contains("/Engine/") ? AudioClipLoadType.CompressedInMemory : AudioClipLoadType.DecompressOnLoad;
        s.quality = 0.55f;
        s.sampleRateSetting = path.Contains("/Engine/") ? AudioSampleRateSetting.OverrideSampleRate : AudioSampleRateSetting.PreserveSampleRate;
        s.sampleRateOverride = 32000;
        s.preloadAudioData = !path.Contains("/Music/");
        bool mono = !longClip;
        if (imp.forceToMono == mono && Same(imp.defaultSampleSettings, s)) return;
        imp.forceToMono = mono;
        imp.loadInBackground = path.Contains("/Music/");
        imp.defaultSampleSettings = s;
        imp.SaveAndReimport();
    }

    static bool Same(AudioImporterSampleSettings a, AudioImporterSampleSettings b) =>
        a.compressionFormat == b.compressionFormat && a.loadType == b.loadType && a.sampleRateSetting == b.sampleRateSetting
        && a.sampleRateOverride == b.sampleRateOverride && Mathf.Approximately(a.quality, b.quality) && a.preloadAudioData == b.preloadAudioData;
}
