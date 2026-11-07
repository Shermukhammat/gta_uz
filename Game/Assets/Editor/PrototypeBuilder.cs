using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// Builds the whole driving prototype from code so it can be rebuilt any time:
///   Unity.exe -batchmode -quit -projectPath Game -buildTarget Android -executeMethod PrototypeBuilder.SetupAll
///   Unity.exe -batchmode -quit -projectPath Game -buildTarget Android -executeMethod PrototypeBuilder.BuildApk
/// Also available from the menu: Prototype > ...
public static class PrototypeBuilder
{
    const string ModelPath = "Assets/Models/Nexia2.fbx";
    const string MatDir = "Assets/Prototype/Materials";
    const string ProtoDir = "Assets/Prototype";
    const string ScenePath = "Assets/Scenes/DriveTest.unity";
    const string ApkPath = "Builds/UZDrive.apk";

    [MenuItem("Prototype/1. Setup All (materials, scene, settings)")]
    public static void SetupAll()
    {
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory("Assets/Scenes");
        ConfigureProject();
        var mats = CreateCarMaterials();
        SetupModelImport(mats);
        BuildScene();
        Debug.Log("[Builder] SetupAll done");
    }

    // ------------------------------------------------------------------ project
    static void ConfigureProject()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.companyName = "BIRGroup";
        PlayerSettings.productName = "UZ Drive";
        PlayerSettings.SetApplicationIdentifier(android, "com.birgroup.gtauz");
        PlayerSettings.bundleVersion = "0.1.0";
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.stripEngineCode = true;
        EditorUserBuildSettings.buildAppBundle = false;

        Time.fixedDeltaTime = 0.02f;

        // Tune every mobile URP asset for a mid-range Mali GPU.
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            var rp = QualitySettings.GetRenderPipelineAssetAt(i) as UniversalRenderPipelineAsset;
            if (!rp || !rp.name.ToLower().Contains("mobile")) continue;
            var so = new SerializedObject(rp);
            SetInt(so, "m_MSAA", 2);
            SetFloat(so, "m_RenderScale", 0.8f);
            SetFloat(so, "m_ShadowDistance", 25f);
            SetInt(so, "m_ShadowCascadeCount", 1);
            SetInt(so, "m_MainLightShadowmapResolution", 2048);
            SetBool(so, "m_SoftShadowsSupported", true);
            SetInt(so, "m_SoftShadowQuality", 1);
            SetBool(so, "m_RequireDepthTexture", false);
            SetBool(so, "m_RequireOpaqueTexture", false);
            SetInt(so, "m_AdditionalLightsRenderingMode", 0);
            SetBool(so, "m_SupportsHDR", true);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            Debug.Log($"[Builder] tuned URP asset {rp.name} (quality level {QualitySettings.names[i]})");
        }
        AssetDatabase.SaveAssets();
    }

    static void SetInt(SerializedObject so, string p, int v) { var x = so.FindProperty(p); if (x != null) x.intValue = v; else Debug.LogWarning("[Builder] no URP field " + p); }
    static void SetFloat(SerializedObject so, string p, float v) { var x = so.FindProperty(p); if (x != null) x.floatValue = v; else Debug.LogWarning("[Builder] no URP field " + p); }
    static void SetBool(SerializedObject so, string p, bool v) { var x = so.FindProperty(p); if (x != null) x.boolValue = v; else Debug.LogWarning("[Builder] no URP field " + p); }

    // ------------------------------------------------------------------ materials
    static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

    static Material MakeMat(string name, Color c, float metallic, float smooth, bool transparent = false, Color? emission = null)
    {
        string path = $"{MatDir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Lit); AssetDatabase.CreateAsset(m, path); }
        m.shader = Lit;
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smooth);
        m.enableInstancing = true;
        if (transparent)
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static System.Collections.Generic.Dictionary<string, Material> CreateCarMaterials()
    {
        var d = new System.Collections.Generic.Dictionary<string, Material>
        {
            // Classic Nexia 2 solid white ("oq") with a glossy clear coat.
            ["CarPaint"] = MakeMat("CarPaint", new Color(0.86f, 0.87f, 0.86f), 0.05f, 0.9f),
            ["Black"] = MakeMat("BlackPlastic", new Color(0.025f, 0.025f, 0.025f), 0f, 0.35f),
            ["Tire"] = MakeMat("Tire", new Color(0.03f, 0.03f, 0.03f), 0f, 0.22f),
            ["Chrome"] = MakeMat("Chrome", new Color(0.78f, 0.78f, 0.8f), 1f, 0.9f),
            ["Glass"] = MakeMat("Glass", new Color(0.1f, 0.13f, 0.15f, 0.42f), 0f, 0.95f, transparent: true),
            ["Hubcap"] = MakeMat("Hubcap", new Color(0.76f, 0.77f, 0.79f), 0.1f, 0.55f),   // the model's own wheel, silver
            ["Interior"] = MakeMat("Interior", new Color(0.2f, 0.2f, 0.21f), 0f, 0.12f),
            ["Plate"] = PlateMat(),
            ["LampRed"] = MakeMat("LampRed", new Color(0.55f, 0.02f, 0.02f, 0.85f), 0f, 0.9f, emission: new Color(0.25f, 0f, 0f)),
            ["LampOrange"] = MakeMat("LampOrange", new Color(0.9f, 0.4f, 0.02f, 0.85f), 0f, 0.9f),
        };
        AssetDatabase.SaveAssets();
        return d;
    }

    static Material PlateMat() => TexturedMat("Plate", "Plate.png", 0.45f);   // from Blender/scripts/make_plate.py

    static Material TexturedMat(string name, string texFile, float smooth)
    {
        var m = MakeMat(name, Color.white, 0f, smooth);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ProtoDir}/{texFile}");
        if (tex) m.SetTexture("_BaseMap", tex);
        return m;
    }

    static void SetupModelImport(System.Collections.Generic.Dictionary<string, Material> mats)
    {
        var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
        if (imp == null) throw new System.Exception("Model not found at " + ModelPath);
        imp.importCameras = false;
        imp.importLights = false;
        imp.importAnimation = false;
        imp.animationType = ModelImporterAnimationType.None;
        imp.isReadable = false;
        imp.meshCompression = ModelImporterMeshCompression.Off;   // compression quantises normals -> dented-looking paint
        imp.importNormals = ModelImporterNormals.Import;
        imp.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        foreach (var kv in mats)
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
        imp.SaveAndReimport();
    }

    // ------------------------------------------------------------------ scene
    static void BuildScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Sun + sky
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.95f, 0.86f);
        sun.intensity = 1.5f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        sunGo.transform.rotation = Quaternion.Euler(38f, -35f, 0f);

        var sky = new Material(Shader.Find("Skybox/Procedural"));
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_AtmosphereThickness", 0.9f);
        sky.SetColor("_SkyTint", new Color(0.45f, 0.55f, 0.75f));
        sky.SetColor("_GroundColor", new Color(0.36f, 0.33f, 0.3f));
        sky.SetFloat("_Exposure", 1.2f);
        AssetDatabase.CreateAsset(sky, $"{ProtoDir}/Sky.mat");
        RenderSettings.skybox = sky;
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        RenderSettings.defaultReflectionResolution = 128;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.72f, 0.78f, 0.86f);
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 520f;

        BuildGround();
        var car = BuildCar();
        var cam = BuildCamera(car);
        BuildPostFx();
        BuildUi(car, cam.GetComponent<ChaseCamera>());

        // Environment lighting only (no lightmaps): fast to bake, cheap at runtime.
        var ls = new LightingSettings { name = "ProtoLighting", bakedGI = false, realtimeGI = false };
        AssetDatabase.CreateAsset(ls, $"{ProtoDir}/ProtoLighting.lighting");
        Lightmapping.lightingSettings = ls;

        EditorSceneManager.SaveScene(scene, ScenePath);
        Lightmapping.Bake();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
    }

    static Texture2D GroundTexture()
    {
        string path = $"{ProtoDir}/Ground.png";
        if (!File.Exists(path))
        {
            const int n = 512;
            var t = new Texture2D(n, n, TextureFormat.RGB24, false);
            var rnd = new System.Random(7);
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float v = 0.30f + (float)rnd.NextDouble() * 0.06f;           // asphalt grain
                bool checker = ((x / (n / 2)) + (y / (n / 2))) % 2 == 0;
                if (checker) v -= 0.03f;
                if (x < 4 || y < 4) v = 0.62f;                                // painted grid line
                t.SetPixel(x, y, new Color(v, v, v * 1.02f));
            }
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 4;
            ti.mipmapEnabled = true;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void BuildGround()
    {
        var groundMat = MakeMat("Ground", Color.white, 0f, 0.25f);
        groundMat.SetTexture("_BaseMap", GroundTexture());
        groundMat.SetTextureScale("_BaseMap", new Vector2(125f, 125f));   // one tile = 8 m

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(100f, 1f, 100f);       // 1 km x 1 km
        ground.GetComponent<MeshRenderer>().sharedMaterial = groundMat;
        ground.isStatic = true;

        var concrete = MakeMat("Concrete", new Color(0.62f, 0.6f, 0.56f), 0f, 0.15f);
        var stripe = MakeMat("PoleStripe", new Color(0.9f, 0.55f, 0.05f), 0f, 0.3f);
        var root = new GameObject("SpeedMarkers").transform;

        // Pillars every 40 m give a sense of speed; static batching merges them.
        for (int x = -440; x <= 440; x += 40)
        for (int z = -440; z <= 440; z += 40)
        {
            if (Mathf.Abs(x) < 30 && Mathf.Abs(z) < 30) continue;
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.transform.SetParent(root);
            p.transform.position = new Vector3(x, 1.5f, z);
            p.transform.localScale = new Vector3(0.8f, 3f, 0.8f);
            p.GetComponent<MeshRenderer>().sharedMaterial = ((x + z) / 40) % 3 == 0 ? stripe : concrete;
            p.isStatic = true;
        }

        // Two ramps to feel the suspension.
        for (int i = 0; i < 2; i++)
        {
            var r = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.name = "Ramp";
            r.transform.position = new Vector3(i == 0 ? 0f : 60f, 0.6f, i == 0 ? 70f : -60f);
            r.transform.rotation = Quaternion.Euler(-10f, i * 90f, 0f);
            r.transform.localScale = new Vector3(6f, 0.6f, 9f);
            r.GetComponent<MeshRenderer>().sharedMaterial = concrete;
            r.isStatic = true;
        }

        // Walls at the edge.
        for (int i = 0; i < 4; i++)
        {
            var w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = "Wall";
            bool alongX = i < 2;
            float s = i % 2 == 0 ? 1f : -1f;
            w.transform.position = alongX ? new Vector3(0, 1.5f, 495f * s) : new Vector3(495f * s, 1.5f, 0);
            w.transform.localScale = alongX ? new Vector3(1000f, 3f, 2f) : new Vector3(2f, 3f, 1000f);
            w.GetComponent<MeshRenderer>().sharedMaterial = concrete;
            w.isStatic = true;
        }
    }

    static CarController BuildCar()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        // Stay linked to the FBX (no unpack): re-exporting the model from Blender then updates
        // meshes AND materials in the scene automatically, without rebuilding the scene.
        var model = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        model.name = "Model";

        var carGo = new GameObject("Nexia2");
        model.transform.SetParent(carGo.transform, false);

        Transform W(string n) => model.GetComponentsInChildren<Transform>().First(t => t.name == n);
        var wheels = new[] { W("Wheel_FL"), W("Wheel_FR"), W("Wheel_RL"), W("Wheel_RR") };
        var body = model.GetComponentsInChildren<MeshRenderer>().First(r => r.name == "Body");

        // Make sure the car faces +Z: front wheels must have larger Z than rear wheels.
        float frontZ = (wheels[0].position.z + wheels[1].position.z) * 0.5f;
        float rearZ = (wheels[2].position.z + wheels[3].position.z) * 0.5f;
        if (frontZ < rearZ) model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f) * model.transform.localRotation;

        // Centre the car between its wheels, tyres touching y = 0.
        Vector3 mid = wheels.Aggregate(Vector3.zero, (a, w) => a + w.position) / 4f;
        float bottom = wheels.Min(w => w.GetComponent<MeshRenderer>().bounds.min.y);
        model.transform.position -= new Vector3(mid.x, bottom, mid.z);

        // Assign wheels by position (robust to any mirror in the import).
        var byZ = wheels.OrderByDescending(w => w.position.z).ToArray();
        Transform fl = byZ.Take(2).OrderBy(w => w.position.x).First(), fr = byZ.Take(2).OrderBy(w => w.position.x).Last();
        Transform rl = byZ.Skip(2).OrderBy(w => w.position.x).First(), rr = byZ.Skip(2).OrderBy(w => w.position.x).Last();
        float radius = fl.GetComponent<MeshRenderer>().bounds.extents.y;

        var bb = body.bounds;
        Debug.Log($"[Builder] car body size {bb.size}, wheel radius {radius:F3}, wheelbase {fl.position.z - rl.position.z:F2}, track {fr.position.x - fl.position.x:F2}");

        // Physics body
        var rb = carGo.AddComponent<Rigidbody>();
        rb.mass = 1050f;
        rb.linearDamping = 0.02f;
        rb.angularDamping = 0.3f;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;

        var colGo = new GameObject("BodyCollider");
        colGo.transform.SetParent(carGo.transform, false);
        var box = colGo.AddComponent<BoxCollider>();
        float lowY = radius + 0.06f;
        box.center = new Vector3(bb.center.x, (lowY + bb.max.y) * 0.5f, bb.center.z);
        box.size = new Vector3(bb.size.x * 0.92f, bb.max.y - lowY, bb.size.z * 0.97f);

        var wcRoot = new GameObject("WheelColliders").transform;
        wcRoot.SetParent(carGo.transform, false);
        WheelCollider MakeWc(Transform vis, string n, bool isFront)
        {
            var g = new GameObject(n);
            g.transform.SetParent(wcRoot, false);
            const float susp = 0.16f;
            g.transform.position = vis.position + Vector3.up * (susp * 0.5f);
            var wc = g.AddComponent<WheelCollider>();
            wc.radius = radius;
            wc.mass = 20f;
            wc.wheelDampingRate = 0.4f;
            wc.suspensionDistance = susp;
            wc.forceAppPointDistance = 0.12f;
            wc.suspensionSpring = new JointSpring { spring = 36000f, damper = 4200f, targetPosition = 0.5f };
            wc.forwardFriction = new WheelFrictionCurve { extremumSlip = 0.4f, extremumValue = 1f, asymptoteSlip = 0.8f, asymptoteValue = 0.6f, stiffness = 1.6f };
            wc.sidewaysFriction = new WheelFrictionCurve { extremumSlip = 0.22f, extremumValue = 1f, asymptoteSlip = 0.5f, asymptoteValue = 0.75f, stiffness = isFront ? 1.7f : 1.85f };
            return wc;
        }

        var ctl = carGo.AddComponent<CarController>();
        ctl.front.left = MakeWc(fl, "FL", true); ctl.front.leftVisual = fl;
        ctl.front.right = MakeWc(fr, "FR", true); ctl.front.rightVisual = fr;
        ctl.rear.left = MakeWc(rl, "RL", false); ctl.rear.leftVisual = rl;
        ctl.rear.right = MakeWc(rr, "RR", false); ctl.rear.rightVisual = rr;
        ctl.centerOfMass = new Vector3(0f, 0.38f, 0.15f);

        foreach (var r in model.GetComponentsInChildren<MeshRenderer>())
        {
            r.shadowCastingMode = r.name.StartsWith("Wheel") ? ShadowCastingMode.Off : ShadowCastingMode.On;
            r.receiveShadows = true;
            r.reflectionProbeUsage = ReflectionProbeUsage.BlendProbesAndSkybox;
        }

        // The camera's collision check ignores this layer, so it never bumps into the car itself.
        foreach (var tr in carGo.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 2; // Ignore Raycast

        carGo.transform.position = new Vector3(0f, 0.05f, 0f);
        return ctl;
    }

    static Camera BuildCamera(CarController car)
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.2f;
        cam.farClipPlane = 600f;
        cam.fieldOfView = 58f;
        go.AddComponent<AudioListener>();
        var data = go.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.None;   // MSAA from the URP asset
        var chase = go.AddComponent<ChaseCamera>();
        chase.car = car;
        go.transform.position = car.transform.position + new Vector3(0, chase.height, -chase.distance);
        go.transform.LookAt(car.transform.position + Vector3.up);
        return cam;
    }

    static void BuildPostFx()
    {
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, $"{ProtoDir}/PostFx.asset");
        var tone = profile.Add<Tonemapping>(true);
        tone.mode.Override(TonemappingMode.ACES);
        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(0.25f);
        color.contrast.Override(8f);
        color.saturation.Override(6f);
        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        AssetDatabase.SaveAssets();

        var go = new GameObject("Global Volume");
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = profile;
    }

    // ------------------------------------------------------------------ UI
    static Font UiFont => Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    static Text Label(Transform parent, string text, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var rt = Rect("Text", parent, anchor, pos, box);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = UiFont;
        t.text = text;
        t.fontSize = size;
        t.fontStyle = FontStyle.Bold;
        t.alignment = align;
        t.color = Color.white;
        t.raycastTarget = false;
        var sh = rt.gameObject.AddComponent<Shadow>();
        sh.effectColor = new Color(0, 0, 0, 0.6f);
        return t;
    }

    static TouchButton PadButton(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
    {
        var rt = Rect(name, parent, anchor, pos, size);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        img.type = Image.Type.Sliced;
        img.color = col;
        Label(rt, text, 44, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        return rt.gameObject.AddComponent<TouchButton>();
    }

    static void BuildUi(CarController car, ChaseCamera chase)
    {
        var es = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
        es.AddComponent<StandaloneInputModule>();
#endif

        var canvasGo = new GameObject("TouchUI", typeof(RectTransform));
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;
        canvasGo.AddComponent<GraphicRaycaster>();
        var root = canvasGo.transform;

        // Invisible full-screen swipe area for orbiting the camera. It is the FIRST child,
        // so every button drawn after it sits on top and gets its own touches first.
        var orbitRt = Rect("CameraOrbitPad", root, Vector2.zero, Vector2.zero, Vector2.zero);
        orbitRt.anchorMin = Vector2.zero;
        orbitRt.anchorMax = Vector2.one;
        orbitRt.pivot = new Vector2(0.5f, 0.5f);
        orbitRt.offsetMin = orbitRt.offsetMax = Vector2.zero;
        var orbitImg = orbitRt.gameObject.AddComponent<Image>();
        orbitImg.color = new Color(0f, 0f, 0f, 0f);
        orbitImg.raycastTarget = true;
        orbitRt.gameObject.AddComponent<CameraOrbitPad>().chaseCamera = chase;

        var pad = new Color(1f, 1f, 1f, 0.22f);
        car.leftButton = PadButton(root, "Left", "<", new Vector2(0, 0), new Vector2(70, 60), new Vector2(230, 230), pad);
        car.rightButton = PadButton(root, "Right", ">", new Vector2(0, 0), new Vector2(330, 60), new Vector2(230, 230), pad);
        car.brakeButton = PadButton(root, "Brake", "TORMOZ", new Vector2(1, 0), new Vector2(-330, 60), new Vector2(230, 200), new Color(1f, 0.3f, 0.3f, 0.28f));
        car.gasButton = PadButton(root, "Gas", "GAZ", new Vector2(1, 0), new Vector2(-70, 60), new Vector2(230, 300), new Color(0.3f, 1f, 0.4f, 0.28f));

        var resetRt = Rect("Reset", root, new Vector2(1, 1), new Vector2(-40, -40), new Vector2(200, 90));
        var resetImg = resetRt.gameObject.AddComponent<Image>();
        resetImg.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        resetImg.type = Image.Type.Sliced;
        resetImg.color = new Color(1, 1, 1, 0.2f);
        var resetBtn = resetRt.gameObject.AddComponent<Button>();
        UnityEventTools.AddPersistentListener(resetBtn.onClick, car.ResetCar);
        Label(resetRt, "QAYTA", 34, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(200, 90));

        var hud = canvasGo.AddComponent<DriveHud>();
        hud.car = car;
        hud.speedText = Label(root, "0 km/soat", 64, TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0, 50), new Vector2(600, 100));
        hud.fpsText = Label(root, "", 30, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(300, 50));
        var credit = Label(root, "Nexia 2 model: uzb_rx7 (Sketchfab, CC BY 4.0)", 22, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -20), new Vector2(900, 40));
        credit.fontStyle = FontStyle.Normal;
        credit.color = new Color(1, 1, 1, 0.6f);
    }

    // ------------------------------------------------------------------ build
    [MenuItem("Prototype/2. Build Android APK")]
    public static void BuildApk()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(ApkPath));
        EditorUserBuildSettings.buildAppBundle = false;
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = ApkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        });
        var s = report.summary;
        Debug.Log($"[Builder] build {s.result}: {s.totalSize / (1024f * 1024f):F1} MB, {s.totalErrors} errors, {s.totalTime}");
        if (Application.isBatchMode && s.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
