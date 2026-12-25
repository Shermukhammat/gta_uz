#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Measures the city from many viewpoints in play mode (editor only, never in builds):
///   Tools/unity.ps1 -Method CityMeasure.Run -NoQuit -Extra '-measure','C:\...\views.json'
/// views.json is a ShotTool job. For every view it logs triangles, draw calls and SetPass calls of one picture
/// with the phone's quality profile and the budget of the spec next to it.
public class CityProbe : MonoBehaviour
{
    [Serializable] class Shot { public string name = "shot"; public float[] pos; public float[] look; public float fov = 58f; }
    [Serializable] class Job { public string scene = ""; public string @out = ""; public int width = 1600, height = 720; public string tier = "Medium"; public bool pictures, list; public Shot[] shots; }

    public const int BudgetTriangles = 250000, BudgetCalls = 180;

    public static string JobFile()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-measure");
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }
    public static string SceneOf(string file) => JsonUtility.FromJson<Job>(File.ReadAllText(file)).scene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        string f = JobFile();
        if (f == null || !Application.isBatchMode) return;
        new GameObject("CityProbe").AddComponent<CityProbe>().StartCoroutine("Work", f);
    }

    IEnumerator Work(string file)
    {
        var job = JsonUtility.FromJson<Job>(File.ReadAllText(file));
        Quality.Apply((QualityTier)Enum.Parse(typeof(QualityTier), job.tier));
        var q = Quality.Now;
        if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset rp) rp.shadowDistance = q.shadowDistance;
        var cam = Camera.main;
        foreach (var b in cam.GetComponents<MonoBehaviour>()) if (!(b is UniversalAdditionalCameraData)) b.enabled = false;
        var rt = new RenderTexture(job.width, job.height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
        rt.Create();
        cam.aspect = (float)job.width / job.height;
        var tri = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
        var calls = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
        var pass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
        var cast = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Shadow Casters Count");
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        // in the game every lamp housing has a state, which also lets the graphics card draw them together
        int h0 = 0; foreach (var h in FindObjectsByType<TrafficLightHead>(FindObjectsInactive.Include, FindObjectsSortMode.None)) h.Show((SignalColor)(h0++ % 2 * 2));
        var world = FindFirstObjectByType<CityWorld>();
        yield return null;
        long worstT = 0, worstC = 0;
        foreach (var s in job.shots)
        {
            cam.fieldOfView = s.fov;
            cam.transform.position = new Vector3(s.pos[0], s.pos[1], s.pos[2]);
            cam.transform.LookAt(new Vector3(s.look[0], s.look[1], s.look[2]));
            // traffic lights near this place, as the game does it
            for (int i = 0; world && i < world.lights.Length; i++)
                if (world.lights[i])
                {
                    var c0 = world.data.chunks[i]; Vector3 e = cam.transform.position; float dx = Mathf.Max(0f, Mathf.Max(c0.min.x - e.x, e.x - c0.max.x)), dz = Mathf.Max(0f, Mathf.Max(c0.min.y - e.z, e.z - c0.max.y));
                    world.lights[i].SetActive(dx * dx + dz * dz < 155f * 155f);
                }
            for (int i = 0; i < 4; i++) { RenderPipeline.SubmitRenderRequest(cam, req); yield return null; }
            CityWorld.Listing = job.list ? new System.Text.StringBuilder() : null;
            RenderPipeline.SubmitRenderRequest(cam, req);
            if (job.list) { File.WriteAllText(Path.Combine(Path.GetDirectoryName(file), "list_" + s.name + ".txt"), CityWorld.Listing.ToString()); CityWorld.Listing = null; }
            int inst = CityWorld.Instances, ib = CityWorld.Batches, ig = CityWorld.Grounds, ih = CityWorld.Houses, itri = CityWorld.Triangles, more = CityWorld.PhoneExtra; float ms = CityWorld.Milliseconds;
            yield return null;
            long t = tri.LastValue, c = calls.LastValue + more;
            worstT = Math.Max(worstT, t); worstC = Math.Max(worstC, c);
            Debug.Log($"[Measure] {s.name,-18} triangles {t / 1000f,6:F0}k  draw calls {c,4} (phone, +{more})  setpass {pass.LastValue,3}  casters {cast.LastValue,3}  | city: {ib} batches of {inst} copies, {ig} ground, {ih} far, {itri / 1000f:F0}k triangles, {ms:F2} ms" + (t > BudgetTriangles || c > BudgetCalls ? "   OVER BUDGET" : ""));
            if (job.pictures)
            {
                Directory.CreateDirectory(job.@out);
                RenderTexture.active = rt; var tex = new Texture2D(job.width, job.height, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, job.width, job.height), 0, 0); tex.Apply(); RenderTexture.active = null;
                File.WriteAllBytes(Path.Combine(job.@out, s.name + ".png"), tex.EncodeToPNG()); Destroy(tex);
            }
        }
        Debug.Log($"[Measure] tier {job.tier}: worst {worstT / 1000f:F0}k triangles of {BudgetTriangles / 1000}k, {worstC} draw calls of {BudgetCalls}");
        UnityEditor.EditorApplication.Exit(0);
    }
}
#endif
