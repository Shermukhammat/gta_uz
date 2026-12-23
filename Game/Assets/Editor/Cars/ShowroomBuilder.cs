using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Assets/Scenes/Showroom.unity: a plain street corner in late-afternoon light where every car can be judged.
///   Tools/unity.ps1 -Method ShowroomBuilder.Build
/// Cars stand 14 m apart along X in the order of their file names, facing +Z.
public static class ShowroomBuilder
{
    const string Dir = "Assets/Cars/Showroom", Scene = "Assets/Scenes/Showroom.unity";
    public const float Step = 14f;

    static Material Lit(string name, Color c, float smooth, Texture2D tex = null, Vector2? tile = null)
    {
        string p = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(p);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
        if (tex) { m.SetTexture("_BaseMap", tex); m.SetTextureScale("_BaseMap", tile ?? Vector2.one); }
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(Transform parent, Vector3 centre, Vector3 size, Material m, bool cast = true)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.transform.SetParent(parent); g.transform.position = centre; g.transform.localScale = size;
        var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
        g.isStatic = true;
        return g;
    }

    /// Reflection cubes: with the Android target Unity stores them as ASTC, which a PC cannot read, so every reflection
    /// is black in the editor. RGB9E5 works on both and costs 0.5 MB at 128, 2 MB at 256 pixels.
    public static void UseHdrCube(string path)
    {
        AssetDatabase.ImportAsset(path);
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        t.textureShape = TextureImporterShape.TextureCube; t.mipmapEnabled = true;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 2048, format = TextureImporterFormat.RGB9E5 });
        t.SaveAndReimport();
    }

    static VolumeProfile Post()
    {
        string p = $"{Dir}/Post.asset";
        var post = AssetDatabase.LoadAssetAtPath<VolumeProfile>(p);
        if (!post) { post = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(post, p); }
        if (!post.TryGet<Tonemapping>(out var tone)) { tone = post.Add<Tonemapping>(true); AssetDatabase.AddObjectToAsset(tone, post); }
        tone.mode.Override(TonemappingMode.ACES);
        if (!post.TryGet<ColorAdjustments>(out var col)) { col = post.Add<ColorAdjustments>(true); AssetDatabase.AddObjectToAsset(col, post); }
        col.postExposure.Override(0.75f); col.contrast.Override(0f); col.saturation.Override(4f);
        EditorUtility.SetDirty(tone); EditorUtility.SetDirty(col); EditorUtility.SetDirty(post);
        return post;
    }

    [MenuItem("UZ/Cars/Build showroom scene")]
    public static void Build()
    {
        Directory.CreateDirectory(Dir); AssetDatabase.Refresh();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        Texture2D T(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/{n}.png");

        var sunGo = new GameObject("Sun"); var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.90f, 0.76f); sun.intensity = 1.6f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.92f;
        sunGo.transform.rotation = Quaternion.Euler(32f, 142f, 0f);          // low sun from the front left of the cars

        var sky = AssetDatabase.LoadAssetAtPath<Material>($"{Dir}/Sky.mat");
        if (!sky) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, $"{Dir}/Sky.mat"); }
        sky.SetFloat("_SunSize", 0.03f); sky.SetFloat("_AtmosphereThickness", 0.85f); sky.SetFloat("_Exposure", 1.25f);
        sky.SetColor("_SkyTint", new Color(0.46f, 0.52f, 0.62f)); sky.SetColor("_GroundColor", new Color(0.42f, 0.38f, 0.33f));
        RenderSettings.skybox = sky; RenderSettings.sun = sun; RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1.15f;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.80f, 0.80f, 0.78f);
        RenderSettings.fogStartDistance = 90f; RenderSettings.fogEndDistance = 700f;

        var town = new GameObject("Town").transform;
        var asphalt = Lit("Asphalt", new Color(1.0f, 0.98f, 0.95f), 0.12f, T("asphalt"), new Vector2(90, 90));
        var paving = Lit("Paving", new Color(0.66f, 0.62f, 0.56f), 0.15f, T("asphalt"), new Vector2(60, 4));
        var grass = Lit("Grass", new Color(0.24f, 0.31f, 0.13f), 0.05f);
        var leaves = Lit("Leaves", new Color(0.13f, 0.22f, 0.08f), 0.05f);
        var bark = Lit("Bark", new Color(0.23f, 0.18f, 0.14f), 0.05f);
        var white = Lit("Line", new Color(0.80f, 0.80f, 0.77f), 0.15f);
        var walls = new[] { new Color(0.83f, 0.76f, 0.64f), new Color(0.78f, 0.68f, 0.56f), new Color(0.86f, 0.84f, 0.79f), new Color(0.70f, 0.60f, 0.50f) }
            .Select((c, i) => Lit("Wall" + i, c, 0.12f, T("windows"), new Vector2(7, 4))).ToArray();

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Road"; ground.transform.SetParent(town); ground.transform.localScale = new Vector3(36, 1, 36); ground.isStatic = true;
        ground.GetComponent<MeshRenderer>().sharedMaterial = asphalt;
        ground.layer = Layers.Ground;
        foreach (float side in new[] { -1f, 1f })
        {
            Box(town, new Vector3(0, 0.075f, side * 17f), new Vector3(360, 0.15f, 8), paving);
            Box(town, new Vector3(0, 0.06f, side * 25f), new Vector3(360, 0.14f, 8), grass);
        }
        for (int i = -14; i <= 14; i++) Box(town, new Vector3(i * 9f + 2f, 0.004f, 8.5f), new Vector3(4f, 0.008f, 0.12f), white, false);
        var rnd = new System.Random(4);
        for (int i = -8; i <= 8; i++)
            foreach (float side in new[] { -1f, 1f })
            {
                float h = 12f + rnd.Next(0, 3) * 4.5f, w = 15f + (float)rnd.NextDouble() * 5f;
                var b = Box(town, new Vector3(i * 23f + side * 4f, h * 0.5f, side * (42f + (float)rnd.NextDouble() * 7f)), new Vector3(w, h, 13f), walls[rnd.Next(walls.Length)]);
                b.layer = Layers.Building;
            }
        for (int i = -16; i <= 16; i++)
            foreach (float side in new[] { -1f, 1f })
            {
                float s = 0.8f + (float)rnd.NextDouble() * 0.5f; var at = new Vector3(i * 11f + side * 3f + (float)rnd.NextDouble() * 3f, 0f, side * 23.5f);
                var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder); trunk.transform.SetParent(town); trunk.transform.position = at + Vector3.up * 1.6f * s;
                trunk.transform.localScale = new Vector3(0.35f, 1.6f * s, 0.35f); trunk.GetComponent<MeshRenderer>().sharedMaterial = bark; trunk.isStatic = true;
                for (int k = 0; k < 4; k++)
                {
                    var c = GameObject.CreatePrimitive(PrimitiveType.Sphere); c.transform.SetParent(town);
                    c.transform.position = at + new Vector3((float)rnd.NextDouble() * 2f - 1f, 4.4f * s + k * 0.8f, (float)rnd.NextDouble() * 2f - 1f);
                    c.transform.localScale = Vector3.one * (3.6f - k * 0.5f) * s; c.GetComponent<MeshRenderer>().sharedMaterial = leaves; c.isStatic = true;
                }
            }
        foreach (var c in town.GetComponentsInChildren<Collider>()) if (c.gameObject != ground) Object.DestroyImmediate(c);

        // cars
        var ids = Directory.GetFiles("Assets/Prefabs/Cars", "*.prefab").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToArray();
        var cars = new GameObject("Cars").transform;
        for (int i = 0; i < ids.Length; i++)
        {
            var p = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{ids[i]}.prefab"));
            p.transform.SetParent(cars, false); p.transform.position = new Vector3((i - (ids.Length - 1) * 0.5f) * Step, 0f, 0f);
            p.GetComponent<Rigidbody>().isKinematic = true;                   // stands still in the showroom
        }

        var probeGo = new GameObject("Reflection"); probeGo.transform.position = new Vector3(0f, 1.6f, 0f);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Baked; probe.resolution = 256; probe.hdr = true; probe.size = new Vector3(400, 60, 400); probe.boxProjection = false;
        probe.nearClipPlane = 0.3f; probe.farClipPlane = 600f; probe.importance = 10;

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" }; var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 58f; cam.nearClipPlane = 0.2f; cam.farClipPlane = 900f;
        camGo.transform.position = new Vector3(0f, 1.45f, -6.2f); camGo.transform.LookAt(new Vector3(0f, 0.8f, 0f));
        camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        var v = new GameObject("PostFx").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = Post();

        var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>($"{Dir}/Showroom.lighting");
        if (!ls) { ls = new LightingSettings { name = "Showroom" }; AssetDatabase.CreateAsset(ls, $"{Dir}/Showroom.lighting"); }
        ls.bakedGI = false; ls.realtimeGI = false; Lightmapping.lightingSettings = ls;

        EditorSceneManager.SaveScene(scene, Scene);
        cars.gameObject.SetActive(false);                                    // the probe sees the street, not the cars
        Lightmapping.Bake();
        string cube = $"{Dir}/Reflection.exr";
        Lightmapping.BakeReflectionProbe(probe, cube);
        UseHdrCube(cube);
        var tex = AssetDatabase.LoadAssetAtPath<Cubemap>(cube);
        probe.mode = ReflectionProbeMode.Custom; probe.customBakedTexture = tex;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = tex;
        cars.gameObject.SetActive(true);
        AssetDatabase.Refresh();
        EditorSceneManager.SaveScene(scene, Scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Cars] showroom with {ids.Length} cars: {string.Join(" ", ids)}");
    }

    public static void BuildEverything() { CarAssembler.BuildAll(); Build(); }
}
