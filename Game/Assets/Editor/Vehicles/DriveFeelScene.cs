using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Test ground for driving pictures: a car on the new physics, a street with kerbs, a grass and a dirt field, a ramp,
/// pillars for speed. Uses the finished model of the car when there is one. Not part of the game.
///   Tools/unity.ps1 -Method DriveFeelScene.Build
///   Tools/unity.ps1 -Method PlayCaptureMenu.Run -NoQuit -Extra '-capture,C:\...\play.json'
public static class DriveFeelScene
{
    public const string ScenePath = "Assets/Data/Cars/Test/DriveFeel.unity";
    const string Model = "Assets/Models/Nexia2.fbx", Proto = "Assets/Prototype/Materials/";

    /// Everything of the driving part that is made by code: specs, effect assets, test scene.
    public static void BuildAll() { CarSpecBuilder.BuildAll(); CarEffectBuilder.BuildAll(); Build(); }

    [MenuItem("UZ/Cars/Build driving test scene")]
    public static void Build()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.93f, 0.82f); sun.intensity = 1.6f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
        sun.transform.rotation = Quaternion.Euler(34f, -40f, 0f);
        RenderSettings.skybox = AssetDatabase.LoadAssetAtPath<Material>("Assets/Prototype/Sky.mat");
        RenderSettings.sun = sun; RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.86f);
        RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 520f;

        new GameObject("GameRoot").AddComponent<GameRoot>();
        Ground();
        // "-car bus" builds the scene with another car.
        var args = System.Environment.GetCommandLineArgs(); int at = System.Array.IndexOf(args, "-car");
        string id = at >= 0 ? args[at + 1] : "nexia2";
        var car = Car(id);
        var cam = new GameObject("Main Camera") { tag = "MainCamera" };
        var c = cam.AddComponent<Camera>(); c.nearClipPlane = 0.15f; c.farClipPlane = 700f;
        cam.AddComponent<AudioListener>();
        cam.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        var chase = cam.AddComponent<ChaseCamera>();
        chase.remember = false;                                 // test pictures must not change the views chosen on this computer
        cam.transform.position = car.transform.position + new Vector3(0f, 1.6f, -5f);

        var start = new GameObject("TestDrive").AddComponent<TestDrive>();
        start.car = car; start.view = chase;
        var npc = Car("nexia2");                                // a "traffic" car straight ahead, moved by TestDrive
        npc.name = "Traffic car"; npc.transform.position = new Vector3(0.35f, 0f, 45f);
        start.traffic = npc;
        var dummy = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        dummy.name = "Walker"; dummy.layer = Layers.Player;
        Object.DestroyImmediate(dummy.GetComponent<Collider>());
        dummy.transform.localScale = new Vector3(0.45f, 0.875f, 0.45f); dummy.GetComponent<MeshRenderer>().sharedMaterial = Mat("PoleStripe");
        var feet = new GameObject("Person").transform; dummy.transform.SetParent(feet, false); dummy.transform.localPosition = new Vector3(0f, 0.875f, 0f);
        feet.position = new Vector3(-6f, 0f, -20f);
        start.walker = feet;

        var volume = new GameObject("Volume").AddComponent<Volume>();
        volume.isGlobal = true; volume.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Prototype/PostFx.asset");
        EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log("[Cars] scene " + ScenePath);
    }

    /// The finished model, else the old prototype for the Nexia 2, else a box.
    static CarController Car(string id)
    {
        var spec = Load(id); var model = CarFactory.Prefab(id);
        if (model)
        {
            var c = ((GameObject)PrefabUtility.InstantiatePrefab(model)).GetComponent<CarController>();
            c.spec = spec;
            return c;
        }
        if (id == "nexia2") return Nexia(spec);
        var box = CarFactory.Build(spec); CarFactory.AddBoxLook(box, Mat("CarPaint"), Mat("BlackPlastic"));
        return box;
    }

    static CarSpec Load(string id)
    {
        var s = CarSpecBuilder.Load(id);
        if (!s) { CarSpecBuilder.BuildAll(); s = CarSpecBuilder.Load(id); }
        return s;
    }

    static Material Mat(string name) => AssetDatabase.LoadAssetAtPath<Material>(Proto + name + ".mat");

    static Material Plain(string name, Color c, float smooth)
    {
        string path = $"{Path.GetDirectoryName(ScenePath)}/{name}.mat".Replace('\\', '/');
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Box(string name, Vector3 centre, Vector3 size, Material m, int layer = Layers.Ground, Quaternion? rot = null, SurfaceType? surface = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name; g.layer = layer; g.isStatic = true;
        g.transform.SetPositionAndRotation(centre, rot ?? Quaternion.identity); g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        if (surface.HasValue) g.AddComponent<Surface>().type = surface.Value;
        return g;
    }

    static void Ground()
    {
        var asphalt = Plain("Asphalt", new Color(0.36f, 0.355f, 0.35f), 0.2f);
        var paint = Plain("Paint", new Color(0.85f, 0.85f, 0.82f), 0.3f);
        var kerb = Plain("Kerb", new Color(0.60f, 0.59f, 0.56f), 0.15f);
        var grass = Plain("Grass", new Color(0.24f, 0.33f, 0.13f), 0.05f);
        var dirt = Plain("Dirt", new Color(0.42f, 0.33f, 0.23f), 0.05f);
        Box("Asphalt", new Vector3(0f, -0.5f, 0f), new Vector3(1000f, 1f, 1000f), asphalt);
        for (int z = -480; z <= 480; z += 9) Box("Line", new Vector3(3.5f, 0.004f, z), new Vector3(0.12f, 0.008f, 3f), paint, Layers.Building);
        // The painted lines must not be felt by the wheels.
        foreach (var l in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Where(t => t.name == "Line")) Object.DestroyImmediate(l.GetComponent<Collider>());
        // Pavement with a 15 cm kerb on the left.
        Box("Pavement", new Vector3(-9f, 0.075f, 100f), new Vector3(6f, 0.15f, 300f), kerb, Layers.Ground, null, SurfaceType.Paving);
        Box("Grass", new Vector3(-27f, 0.01f, 60f), new Vector3(30f, 0.1f, 300f), grass, Layers.Ground, null, SurfaceType.Grass);
        Box("Dirt", new Vector3(60f, 0.01f, 60f), new Vector3(40f, 0.06f, 200f), dirt, Layers.Ground, null, SurfaceType.Dirt);
        Box("Ramp", new Vector3(20f, 0.35f, 90f), new Vector3(6f, 0.6f, 10f), kerb, Layers.Ground, Quaternion.Euler(-9f, 0f, 0f));
        for (int z = -400; z <= 400; z += 25)
        {
            Box("Pillar", new Vector3(-14f, 1.7f, z), new Vector3(0.4f, 3.4f, 0.4f), Mat("PoleStripe"), Layers.Prop);
            Box("Pillar", new Vector3(34f, 1.7f, z), new Vector3(0.4f, 3.4f, 0.4f), Mat("Concrete"), Layers.Prop);
        }
    }

    /// The prototype model with pivots for the wheels, scaled to the real length of the car.
    public static CarController Nexia(CarSpec spec)
    {
        var root = new GameObject("Car nexia2") { layer = Layers.Car };
        root.SetActive(false);
        var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Model));
        model.name = "Body";
        model.transform.SetParent(root.transform, false);
        Transform W(string n) => model.GetComponentsInChildren<Transform>().First(t => t.name == n);
        var wheels = new[] { W("Wheel_FL"), W("Wheel_FR"), W("Wheel_RL"), W("Wheel_RR") };
        if (wheels[0].position.z + wheels[1].position.z < wheels[2].position.z + wheels[3].position.z)
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;

        var body = model.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Body");
        model.transform.localScale *= spec.size.z / body.bounds.size.z;
        Vector3 Centre(Transform t) => t.GetComponent<MeshRenderer>().bounds.center;
        Vector3 mid = wheels.Aggregate(Vector3.zero, (a, w) => a + Centre(w)) / 4f;
        float low = wheels.Min(w => w.GetComponent<MeshRenderer>().bounds.min.y);
        model.transform.position -= new Vector3(mid.x, low, mid.z);

        var rig = root.AddComponent<CarRig>();
        rig.body = model.transform;
        rig.wheelRadius = wheels[0].GetComponent<MeshRenderer>().bounds.extents.y;
        rig.bounds = body.bounds;
        // Order the wheels by where they are, whatever they are called.
        foreach (var w in wheels)
        {
            Vector3 c = Centre(w);
            int i = (c.z > 0f ? 0 : 2) + (c.x < 0f ? 0 : 1);
            var pivot = new GameObject("Wheel_" + (i < 2 ? "F" : "R") + (i % 2 == 0 ? "L" : "R")).transform;
            pivot.SetParent(root.transform, false); pivot.position = c;
            w.SetParent(pivot, true);
            rig.wheels[i] = pivot;
        }
        root.AddComponent<Rigidbody>();
        CarFactory.AddColliders(root.transform, spec);
        var car = root.AddComponent<CarController>();
        car.spec = spec;
        root.SetActive(true);
        return car;
    }
}
