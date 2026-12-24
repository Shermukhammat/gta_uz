using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Makes the small shooting range that the films of the guns are played on: flat ground, walls, a car, people.
///   Tools/unity.ps1 -Method GunRange.Film -NoQuit -Extra '-gunfilm,C:\...\films.json'      (see GunFilm)
public static class GunRange
{
    const string ScenePath = "Assets/Guns/Test/GunRange.unity", Dir = "Assets/Guns/Test";

    [MenuItem("UZ/Guns/Build shooting range")]
    public static void Build()
    {
        Directory.CreateDirectory(Dir);
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.87f, 0.69f); sun.intensity = 2.1f; sun.shadows = LightShadows.Soft; sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.6f;
        sun.transform.rotation = Quaternion.Euler(36f, 118f, 0f);
        RenderSettings.sun = sun; RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/World/Materials/Sky.mat");
        RenderSettings.ambientMode = AmbientMode.Trilight; RenderSettings.ambientSkyColor = new Color(0.50f, 0.60f, 0.78f); RenderSettings.ambientEquatorColor = new Color(0.47f, 0.47f, 0.48f); RenderSettings.ambientGroundColor = new Color(0.27f, 0.24f, 0.20f);
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>("Assets/World/Light/Street.exr");
        if (cube) { RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = cube; }
        var look = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/World/Light/CityLook.asset");
        if (look) { var v = new GameObject("Look").AddComponent<Volume>(); v.isGlobal = true; v.sharedProfile = look; }

        new GameObject("GameRoot").AddComponent<GameRoot>();
        Box("Asphalt", new Vector3(0f, -0.5f, 20f), new Vector3(60f, 1f, 90f), Layers.Ground, SurfaceType.Asphalt, new Color(0.30f, 0.30f, 0.31f));
        Box("Grass", new Vector3(-9f, -0.44f, 12f), new Vector3(8f, 1f, 24f), Layers.Ground, SurfaceType.Grass, new Color(0.33f, 0.40f, 0.20f));
        Box("Dirt", new Vector3(9f, -0.46f, 12f), new Vector3(6f, 1f, 24f), Layers.Ground, SurfaceType.Dirt, new Color(0.52f, 0.42f, 0.30f));
        Box("Back wall", new Vector3(0f, 2.5f, 30f), new Vector3(40f, 5f, 0.4f), Layers.Building, SurfaceType.Concrete, new Color(0.74f, 0.68f, 0.58f));
        var steel = Box("Steel", new Vector3(6.5f, 1f, 10f), new Vector3(1.2f, 2f, 0.1f), Layers.Prop, SurfaceType.Metal, new Color(0.35f, 0.42f, 0.5f));
        var crate = Box("Crate", new Vector3(4.4f, 0.25f, 7f), Vector3.one * 0.5f, Layers.Prop, SurfaceType.Asphalt, new Color(0.55f, 0.42f, 0.28f)); crate.AddComponent<Rigidbody>().mass = 12f;
        var walls = new GameObject("Walls") { tag = "EditorOnly" };          // switched on by single films
        Box("front", new Vector3(0f, 1.4f, 0.62f), new Vector3(3f, 2.8f, 0.2f), Layers.Building, SurfaceType.Concrete, new Color(0.7f, 0.62f, 0.55f)).transform.SetParent(walls.transform, true);
        Box("right", new Vector3(0.42f, 1.4f, 0f), new Vector3(0.2f, 2.8f, 5f), Layers.Building, SurfaceType.Concrete, new Color(0.7f, 0.62f, 0.55f)).transform.SetParent(walls.transform, true);
        Box("back", new Vector3(0f, 1.4f, -0.55f), new Vector3(3f, 2.8f, 0.2f), Layers.Building, SurfaceType.Concrete, new Color(0.7f, 0.62f, 0.55f)).transform.SetParent(walls.transform, true);
        foreach (Transform w in walls.transform) w.gameObject.SetActive(false);

        var car = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cars/nexia2.prefab");
        if (car) ((GameObject)PrefabUtility.InstantiatePrefab(car)).transform.SetPositionAndRotation(new Vector3(-4.2f, 0.02f, 9f), Quaternion.Euler(0f, 65f, 0f));
        string[] who = { "m_office", "f_atlas", "m_sport", "m_worker", "m_suit" }; Vector3[] at = { new Vector3(1.2f, 0f, 12f), new Vector3(2.8f, 0f, 14f), new Vector3(-0.6f, 0f, 18f), new Vector3(-2f, 0f, 13f), new Vector3(3.6f, 0f, 24f) };
        for (int i = 0; i < who.Length; i++)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/People/Prefabs/{who[i]}.prefab"));
            g.transform.SetPositionAndRotation(at[i], Quaternion.Euler(0f, 180f + i * 25f, 0f));
            g.AddComponent<GunTarget>().person = g.GetComponent<Person>();
        }

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.25f; cam.farClipPlane = 1400f; cam.fieldOfView = 55f;
        camGo.AddComponent<AudioListener>(); cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        var chase = camGo.AddComponent<ChaseCamera>(); chase.remember = false;
        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>("Assets/Audio/SoundBank.asset");
        if (bank) new GameObject("Audio").AddComponent<AudioDirector>().bank = bank;
        var player = ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/Player.prefab"))).GetComponent<PlayerOnFoot>();
        player.chaseCamera = chase; player.gameObject.AddComponent<PlayerGuns>();
        var film = new GameObject("GunFilm").AddComponent<GunFilm>();
        film.player = player; film.types = WeaponBuilder.Order.Select(id => AssetDatabase.LoadAssetAtPath<WeaponSpec>(WeaponBuilder.SpecPath(id))).ToArray();
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[Guns] shooting range ready: " + ScenePath);
    }

    static GameObject Box(string name, Vector3 at, Vector3 size, int layer, SurfaceType surface, Color color)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.layer = layer;
        g.transform.position = at; g.transform.localScale = size; g.AddComponent<Surface>().type = surface;
        string path = $"{Dir}/{name.Replace(" ", "")}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Simple Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color); m.SetFloat("_SpecularHighlights", 0f); EditorUtility.SetDirty(m);
        g.GetComponent<Renderer>().sharedMaterial = m;
        return g;
    }

    public static void Film()
    {
        Build();
        QualitySettings.SetQualityLevel(0, true);              // Mobile, like the phone
        EditorApplication.EnterPlaymode();
    }

    /// New guns from the files, then the films: one start of Unity.
    public static void BuildAndFilm() { WeaponBuilder.BuildAll(); Film(); }
}
