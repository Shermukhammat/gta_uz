using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public enum QualityTier { Low, Medium, High }

/// Numbers every system scales with. Read Quality.Now, listen to Quality.Changed.
[Serializable]
public struct QualityProfile
{
    public float renderScale;
    public float lowestScale;        // SmoothKeeper does not go below this: the picture gets jagged
    public int msaa;
    public float shadowDistance;
    public int shadowSize;
    public float lodBias;
    public float detailDistance;     // small props, people, full buildings
    public float drawDistance;       // simplified city
    public int trafficCars;
    public int people;
    public int fps;
    public bool postFx;
}

public static class Quality
{
    public static QualityTier Tier { get; private set; } = QualityTier.Medium;
    public static QualityProfile Now { get; private set; } = Profile(QualityTier.Medium);
    public static event Action Changed;
    const string Pref = "quality";   // -1 or missing = automatic

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Changed = null; Tier = QualityTier.Medium; Now = Profile(Tier); }

    public static QualityProfile Profile(QualityTier t)
    {
        switch (t)
        {
            case QualityTier.Low:
                return new QualityProfile { renderScale = 0.68f, lowestScale = 0.50f, msaa = 2, shadowDistance = 22f, shadowSize = 1024, lodBias = 0.7f, detailDistance = 80f, drawDistance = 420f, trafficCars = 8, people = 8, fps = 60, postFx = false };
            case QualityTier.High:
                return new QualityProfile { renderScale = 1f, lowestScale = 0.70f, msaa = 4, shadowDistance = 55f, shadowSize = 2048, lodBias = 1.4f, detailDistance = 170f, drawDistance = 900f, trafficCars = 22, people = 24, fps = 60, postFx = true };
            default:
                return new QualityProfile { renderScale = 0.82f, lowestScale = 0.60f, msaa = 4, shadowDistance = 38f, shadowSize = 2048, lodBias = 1f, detailDistance = 120f, drawDistance = 650f, trafficCars = 14, people = 14, fps = 60, postFx = true };
        }
    }

    public static bool IsAutomatic => PlayerPrefs.GetInt(Pref, -1) < 0;

    public static void Init()
    {
        int saved = PlayerPrefs.GetInt(Pref, -1);
        Apply(saved < 0 ? Detect() : (QualityTier)Mathf.Clamp(saved, 0, 2));
    }

    /// Player's choice in the settings menu. null = automatic.
    public static void Choose(QualityTier? t)
    {
        PlayerPrefs.SetInt(Pref, t.HasValue ? (int)t.Value : -1);
        Apply(t ?? Detect());
    }

    public static QualityTier Detect()
    {
        if (!Application.isMobilePlatform) return QualityTier.High;
        int ram = SystemInfo.systemMemorySize, cores = SystemInfo.processorCount, vram = SystemInfo.graphicsMemorySize;
        string gpu = SystemInfo.graphicsDeviceName.ToLowerInvariant();
        bool weak = gpu.Contains("mali-g52") || gpu.Contains("mali-g51") || gpu.Contains("mali-g3") || gpu.Contains("mali-t")
                    || gpu.Contains("adreno (tm) 5") || gpu.Contains("adreno (tm) 610") || gpu.Contains("powervr");
        bool strong = gpu.Contains("adreno (tm) 7") || gpu.Contains("adreno (tm) 8") || gpu.Contains("mali-g7") || gpu.Contains("immortalis") || gpu.Contains("apple");
        if (ram < 3500 || cores < 6 || weak) return QualityTier.Low;
        if (strong && ram > 5500 && vram > 1500) return QualityTier.High;
        return QualityTier.Medium;
    }

    public static void Apply(QualityTier t)
    {
        Tier = t;
        Now = Profile(t);
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = Now.fps;
        QualitySettings.lodBias = Now.lodBias;
        // In the editor these would change the asset on disk, so only do it on the device.
        if (!Application.isEditor && GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp)
        {
            rp.renderScale = Now.renderScale;
            rp.msaaSampleCount = Now.msaa;
            rp.shadowDistance = Now.shadowDistance;
            rp.mainLightShadowmapResolution = Now.shadowSize;
        }
        Changed?.Invoke();
    }
}
