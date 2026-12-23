using Unity.Profiling;
using UnityEngine;

/// Writes how smooth the game runs every few seconds: adb logcat -s Unity | grep PERF
public class PerfLog : MonoBehaviour
{
    public float every = 5f;
    readonly float[] times = new float[1200];
    int n; float t;
    ProfilerRecorder draws, tris, passes, main, memory;

    void OnEnable()
    {
        draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        passes = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 60);
        memory = ProfilerRecorder.StartNew(ProfilerCategory.Memory, "Total Used Memory");
        Debug.Log($"[PERF] {SystemInfo.deviceModel}, {SystemInfo.graphicsDeviceName}, {SystemInfo.systemMemorySize} MB, {Screen.width}x{Screen.height}, quality {Quality.Tier}, scale {Quality.Now.renderScale}");
    }

    void OnDisable() { draws.Dispose(); tris.Dispose(); passes.Dispose(); main.Dispose(); memory.Dispose(); }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (n < times.Length) times[n++] = dt;
        t += dt;
        if (t < every || n == 0) return;
        System.Array.Sort(times, 0, n);
        float slow = times[Mathf.Min(n - 1, n * 99 / 100)], mid = times[n / 2];
        double cpu = 0; int k = main.Valid ? main.Count : 0;
        for (int i = 0; i < k; i++) cpu += main.GetSample(i).Value;
        Debug.Log($"[PERF] {n / t:F1} fps, middle {mid * 1000f:F1} ms, slow 1% {slow * 1000f:F1} ms, main thread {(k > 0 ? cpu / k * 1e-6 : 0):F1} ms, draws {Last(draws)}, setpass {Last(passes)}, tris {Last(tris)}, memory {Last(memory) >> 20} MB, {Game.Mode} {(Game.PlayerCar != null ? Game.PlayerCar.SpeedKmh : 0f):F0} km/h, cars {CarRegistry.All.Count}");
        n = 0; t = 0f;
    }

    static long Last(ProfilerRecorder r) => r.Valid ? r.LastValue : -1;
}
