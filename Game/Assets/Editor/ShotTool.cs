using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Still pictures of a scene from the command line, no play mode:
///   Tools/unity.ps1 -Method ShotTool.Run -Extra '-shots','C:\...\shots.json'
/// shots.json: { "scene":"Assets/Scenes/City.unity", "out":"C:/.../shots", "width":1600, "height":720, "quality":0,
///               "shots":[ { "name":"a", "pos":[0,2,-8], "look":[0,1,0], "fov":58 } ] }
/// quality 0 = Mobile (what the phone gets), 1 = PC.
public static class ShotTool
{
    [Serializable] class Shot { public string name = "shot"; public float[] pos; public float[] look; public float fov = 58f; }
    [Serializable] class Job { public string scene = ""; public string prefab = ""; public string @out = "Shots"; public int width = 1600, height = 720, quality = 0; public Shot[] shots; }

    static string Arg(string name)
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, name);
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    static Vector3 V(float[] f) => f != null && f.Length >= 3 ? new Vector3(f[0], f[1], f[2]) : Vector3.zero;

    public static void Run()
    {
        var job = JsonUtility.FromJson<Job>(File.ReadAllText(Arg("-shots")));
        if (!string.IsNullOrEmpty(job.scene)) EditorSceneManager.OpenScene(job.scene, OpenSceneMode.Single);
        QualitySettings.SetQualityLevel(job.quality, true);
        DynamicGI.UpdateEnvironment();
        Directory.CreateDirectory(job.@out);

        var go = new GameObject("ShotCam") { hideFlags = HideFlags.HideAndDontSave };
        var cam = go.AddComponent<Camera>();
        var main = Camera.main;
        cam.nearClipPlane = main ? main.nearClipPlane : 0.2f;
        cam.farClipPlane = main ? main.farClipPlane : 1200f;
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        foreach (var s in job.shots)
        {
            cam.fieldOfView = s.fov;
            go.transform.position = V(s.pos);
            go.transform.LookAt(V(s.look));
            Capture(cam, job.width, job.height, Path.Combine(job.@out, s.name + ".png"));
        }
        UnityEngine.Object.DestroyImmediate(go);
        Debug.Log($"[Shot] {job.shots.Length} pictures in {job.@out}");
    }

    public static void Capture(Camera cam, int w, int h, string file)
    {
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
        rt.Create();
        var req = new UniversalRenderPipeline.SingleCameraRequest { destination = rt };
        cam.aspect = (float)w / h;
        // Twice: the first render warms up shadows and probes.
        for (int i = 0; i < 2; i++)
        {
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
            else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }
        }
        var old = RenderTexture.active;
        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = old;
        File.WriteAllBytes(file, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        rt.Release();
        UnityEngine.Object.DestroyImmediate(rt);
    }
}
