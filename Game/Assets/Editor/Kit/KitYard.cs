using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Test pictures of kit pieces in late afternoon light, no window:
///   Tools/unity.ps1 -Method KitYard.Run -Extra '-kit','C:\...\job.json'
/// job.json: { "build":true, "out":"C:/.../shots", "width":1280, "height":720,
///   "pieces":["panel4"],                                   one picture each from eye height
///   "place":[{"piece":"panel4","pos":[0,0,20],"yaw":180}], "shots":[{"name":"street","pos":[0,1.6,0],"look":[0,3,20],"fov":55}] }
public static class KitYard
{
    [Serializable] class Shot { public string name = "shot"; public float[] pos; public float[] look; public float fov = 55f; }
    [Serializable] class Put { public string piece = ""; public float[] pos; public float yaw; public float scale = 1f; }
    [Serializable] class Box { public float[] pos; public float[] size; public float[] color; }
    [Serializable] class Job
    {
        public bool build = true, ground = true; public string @out = "Shots"; public int width = 1280, height = 720, lod = -1;
        public float sunHeight = 30f, sunYaw = 205f, near = 1f, side = 32f, lodBias = 1f; public string[] pieces; public Put[] place; public Shot[] shots; public Box[] slabs;
    }

    static string Arg(string name) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, name); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
    static Vector3 V(float[] f) => new Vector3(f[0], f[1], f[2]);

    /// -kit takes one job file or several joined with '+'.
    public static void Run() { foreach (var f in Arg("-kit").Split('+')) Shoot(f); }

    static void Shoot(string file)
    {
        var job = JsonUtility.FromJson<Job>(File.ReadAllText(file));
        if (job.build) KitBuilder.BuildAll();
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        QualitySettings.SetQualityLevel(0, true);
        QualitySettings.lodBias = job.lodBias;
        Light(job);
        if (job.ground) Ground();
        if (job.slabs != null) foreach (var b in job.slabs) Slab("Slab", V(b.pos), V(b.size), new Color(b.color[0], b.color[1], b.color[2]), 0.15f);
        Directory.CreateDirectory(job.@out);
        var cam = Cam();
        int n = 0;
        if (job.pieces != null)
            foreach (var name in job.pieces)
            {
                var go = Place(name, Vector3.zero, 0f, 1f, job.lod);
                if (!go) continue;
                Bounds b = default; bool first = true;
                foreach (var r in go.GetComponentsInChildren<Renderer>()) { if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds); }
                float a = job.side * Mathf.Deg2Rad, big = Mathf.Max(b.size.x, b.size.y * 1.25f, 1.2f);
                float dist = (big * 0.62f + b.extents.z + 1.2f) * job.near;
                var eye = new Vector3(b.center.x + Mathf.Sin(a) * dist, 0f, b.center.z + b.extents.z * 0.4f + Mathf.Cos(a) * dist) { y = 1.6f };
                cam.transform.position = eye;
                cam.transform.LookAt(new Vector3(b.center.x, Mathf.Lerp(1.2f, b.center.y, 0.92f), b.center.z));
                cam.fieldOfView = 62f;
                ShotTool.Capture(cam, job.width, job.height, Path.Combine(job.@out, name + ".png")); n++;
                UnityEngine.Object.DestroyImmediate(go);
            }
        if (job.place != null) foreach (var p in job.place) Place(p.piece, V(p.pos), p.yaw, p.scale, job.lod);
        if (job.shots != null)
            foreach (var s in job.shots)
            {
                cam.transform.position = V(s.pos); cam.transform.LookAt(V(s.look)); cam.fieldOfView = s.fov;
                ShotTool.Capture(cam, job.width, job.height, Path.Combine(job.@out, s.name + ".png")); n++;
                Load(cam, s.name);
            }
        Debug.Log($"[KitYard] {n} pictures in {job.@out}");
    }

    /// Counts what this view costs: triangles and mesh parts of the chosen LODs inside the picture (no shadow pass, no batching).
    static void Load(Camera cam, string name)
    {
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        long tris = 0; int parts = 0, groups = 0; var mats = new System.Collections.Generic.HashSet<Material>(); var per = new int[3];
        foreach (var g in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsSortMode.None))
        {
            var lods = g.GetLODs();
            float d = Vector3.Distance(cam.transform.position, g.transform.TransformPoint(g.localReferencePoint));
            float share = g.size * QualitySettings.lodBias / (2f * d * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad));
            int k = Array.FindIndex(lods, l => share >= l.screenRelativeTransitionHeight);
            if (k < 0) continue;
            bool seen = false;
            foreach (var r in lods[k].renderers)
            {
                if (!r || !GeometryUtility.TestPlanesAABB(planes, r.bounds)) continue;
                var m = r.GetComponent<MeshFilter>().sharedMesh; seen = true;
                for (int i = 0; i < m.subMeshCount; i++) { tris += m.GetIndexCount(i) / 3; parts++; }
                foreach (var q in r.sharedMaterials) mats.Add(q);
            }
            if (seen) { groups++; per[Mathf.Min(k, 2)]++; }
        }
        Debug.Log($"[KitYard] {name}: {groups} pieces (LOD0 {per[0]}, LOD1 {per[1]}, LOD2 {per[2]}), {tris} triangles, {parts} mesh parts, {mats.Count} materials");
    }

    static GameObject Place(string piece, Vector3 pos, float yaw, float scale, int lod)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitAssets.Root}/Prefabs/{piece}.prefab");
        if (!prefab) { Debug.LogError($"[KitYard] no prefab {piece}"); return null; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
        go.transform.localScale = Vector3.one * scale;
        if (lod >= 0) go.GetComponent<LODGroup>().ForceLOD(lod);
        foreach (var h in go.GetComponentsInChildren<TrafficLightHead>()) h.Show(h.forWalkers ? SignalColor.Green : SignalColor.Red);
        return go;
    }

    static Camera Cam()
    {
        var go = new GameObject("KitCam");
        var cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.2f; cam.farClipPlane = 1500f;
        go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        return cam;
    }

    static void Light(Job job)
    {
        var s = new GameObject("Sun").AddComponent<Light>();
        s.type = LightType.Directional; s.color = new Color(1f, 0.90f, 0.76f); s.intensity = 2.0f; s.shadows = LightShadows.Soft; s.shadowStrength = 1f;
        s.transform.rotation = Quaternion.Euler(job.sunHeight, job.sunYaw, 0f);
        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.03f); sky.SetFloat("_AtmosphereThickness", 0.85f); sky.SetFloat("_Exposure", 1.25f);
        sky.SetColor("_SkyTint", new Color(0.47f, 0.52f, 0.62f)); sky.SetColor("_GroundColor", new Color(0.40f, 0.37f, 0.33f));
        RenderSettings.skybox = sky; RenderSettings.sun = s;
        RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1f;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.reflectionIntensity = 1f;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.74f, 0.78f, 0.84f);
        RenderSettings.fogStartDistance = 90f; RenderSettings.fogEndDistance = 1100f;
        DynamicGI.UpdateEnvironment();
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Prototype/PostFx.asset");
        if (profile) { var v = new GameObject("PostFx").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = profile; }
    }

    static void Ground()
    {
        Slab("Asphalt", new Vector3(0, -0.05f, 0), new Vector3(1600, 0.1f, 1600), new Color(0.23f, 0.23f, 0.235f), 0.2f);
    }

    public static void Slab(string name, Vector3 mid, Vector3 size, Color c, float smooth)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name; g.transform.position = mid; g.transform.localScale = size;
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = c };
        m.SetFloat("_Smoothness", smooth);
        g.GetComponent<Renderer>().sharedMaterial = m;
    }
}
