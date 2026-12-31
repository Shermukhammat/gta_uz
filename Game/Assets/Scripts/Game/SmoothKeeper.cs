using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Keeps the game smooth on any phone. When frames take too long it first lowers the resolution of the 3D picture (the
/// buttons stay sharp), then, on automatic quality, goes one quality step down. Raises the resolution again when there is room.
public class SmoothKeeper : MonoBehaviour
{
    public float window = 2.5f;               // seconds of driving that are judged together
    public float slowMs = 19f, fastMs = 17.6f;
    float time, busy, gpu; int frames, gpuFrames, slow, fast, raises;
    float scale;
    readonly FrameTiming[] timing = new FrameTiming[1];
    /// Resolution of the 3D picture now, 1 = the whole screen.
    public static float Scale => GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset p ? p.renderScale : 1f;
    UniversalRenderPipelineAsset Rp => GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;

    void OnEnable() { Quality.Changed += Restart; Restart(); }
    void OnDisable() => Quality.Changed -= Restart;

    static string Key => "smooth_scale_" + (int)Quality.Tier;

    /// Starts with the resolution that was right for this phone last time.
    void Restart()
    {
        scale = Quality.Now.renderScale;
        if (!Application.isEditor && PlayerPrefs.HasKey(Key))
        {
            scale = Mathf.Clamp(PlayerPrefs.GetFloat(Key), Quality.Now.lowestScale, scale);
            if (Rp) Rp.renderScale = scale;
        }
         time = busy = gpu = 0f; frames = gpuFrames = slow = fast = raises = 0;
    }

    void Update()
    {
        if (Application.isEditor) return;                         // would change the asset on disk
        float dt = Time.unscaledDeltaTime;
        if (Game.Paused || Game.Mode == PlayerMode.Menu || dt > 0.25f) { time = busy = gpu = 0f; frames = gpuFrames = 0; return; }
        FrameTimingManager.CaptureFrameTimings();
        if (FrameTimingManager.GetLatestTimings(1, timing) > 0 && timing[0].gpuFrameTime > 0.1) { gpu += (float)timing[0].gpuFrameTime; gpuFrames++; }
        time += dt; busy += dt; frames++;
        if (time < window) return;

        float ms = busy / frames * 1000f, gpuMs = gpuFrames > 10 ? gpu / gpuFrames : -1f;
        time = busy = gpu = 0f; frames = gpuFrames = 0;
        slow = ms > slowMs ? slow + 1 : 0;
        fast = ms < fastMs && (gpuMs < 0f || gpuMs < 12f) ? fast + 1 : 0;
        if (slow >= 2)
        {
            slow = 0;
            bool pictureIsTheProblem = gpuMs < 0f || gpuMs > 14f;
            if (pictureIsTheProblem && scale > Quality.Now.lowestScale + 0.01f) Set(Mathf.Max(Quality.Now.lowestScale, Mathf.Min(scale - 0.05f, gpuMs > 14f ? scale * Mathf.Sqrt(14f / gpuMs) : scale - 0.08f)), ms, gpuMs);      // in one go, not in many small steps
            else if (Quality.IsAutomatic && Quality.Tier > QualityTier.Low)
            {
                Debug.Log($"[PERF] {ms:F1} ms, picture {gpuMs:F1} ms: quality one step down");
                Quality.Apply(Quality.Tier - 1);
            }
        }
        else if (fast >= 6 && raises < 3 && scale < Quality.Now.renderScale - 0.01f)
        {
            fast = 0; raises++;
            Set(Mathf.Min(Quality.Now.renderScale, scale + 0.05f), ms, gpuMs);
        }
    }

    void Set(float s, float ms, float gpuMs)
    {
        scale = s; PlayerPrefs.SetFloat(Key, s);
        if (Rp) Rp.renderScale = s;
        Debug.Log($"[PERF] {ms:F1} ms, picture {gpuMs:F1} ms: scale {s:F2}");
    }
}
