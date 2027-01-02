using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Puts the finished parts together in Assets/Scenes/City.unity and builds the Android app.
///   Tools/unity.ps1 -Method GameBuilder.BuildScene    after a change of cars, people, interface or sounds
///   Tools/unity.ps1 -Method GameBuilder.BuildApk      writes Builds/UZDrive.apk
/// Everything it adds sits under one object called GAME, so it can be thrown away and made again.
public static class GameBuilder
{
    public const string ScenePath = "Assets/Scenes/City.unity";
    const string CatalogPath = "Assets/Data/CarCatalog.asset";
    const string Apk = "Builds/UZDrive.apk";
    static readonly string[] Order = { "nexia2", "nexia3", "nexia1", "spark", "cobalt", "onix", "tracker", "lacetti", "gentra", "malibu1", "malibu2", "equinox", "k5", "tesla", "yuanup", "chazor", "l07h", "l07", "s07h", "s07", "han", "zeekr", "l9", "e34", "x5", "f90", "gklass", "matiz", "tico", "damas", "labo", "vaz2104", "bus" };

    /// Names in the game. All invented: Uzbek words that do not sound like the real cars.
    /// Prices in thousand so'm are the real ones of the car behind it, looked up on 2026-12-31. Sold new: official price lists
    /// (autostrada.uz: cobalt, onix, tracker, damas, labo; kursiv.media: chazor; spot.uz, October 2024: yuanup). Only used: middle of the offers (zamin.uz after OLX, 2026-12-20: nexia2,
    /// nexia3, spark, gentra, malibu1, malibu2, matiz; a-bozor.uz: nexia1, tico, equinox, k5, tesla, han, zeekr, l07 (as SL03) and s07 (both versions of each cost about the same); uzavtonarx.uz: lacetti). vaz2104 and bus are guesses.
    /// Looked up on 2027-01-01: l9 (rg.ru, official price in Uzbekistan), gklass (prom.uz, price "from"), e34 (olx.uz, middle of 18 offers). x5 and f90 are our guesses between
    /// older and younger ones offered on olx.uz.
    static readonly Dictionary<string, (string name, string make, int price)> Names = new()
    {
        ["nexia1"] = ("Legenda 1", "DEV", 32000), ["nexia2"] = ("Legenda 2", "DEV", 62900), ["nexia3"] = ("Legenda 3", "TULPOR", 106100),
        ["spark"] = ("Chaqqon", "TULPOR", 81700), ["cobalt"] = ("Sardor", "TULPOR", 146100), ["onix"] = ("Lochin", "TULPOR", 164750), ["tracker"] = ("Burgut", "TULPOR", 198450),
        ["tico"] = ("Chumoli", "DEV", 15000), ["matiz"] = ("Kapalak", "DEV", 44700), ["damas"] = ("Karvon", "DEV", 78150), ["labo"] = ("Mehnatkash", "DEV", 93770),
        ["lacetti"] = ("Jayron", "DEV", 73000), ["gentra"] = ("Safar", "DEV", 134600),
        ["malibu1"] = ("Sulton 1", "TULPOR", 145200), ["malibu2"] = ("Sulton 2", "TULPOR", 259400), ["equinox"] = ("Qoplon", "TULPOR", 290000),
        ["k5"] = ("Shahzoda", "KIYIK", 277000), ["tesla"] = ("Chaqmoq", "TOK", 269000),
        ["yuanup"] = ("Yulduz", "ORZU", 266700), ["chazor"] = ("Bahor", "ORZU", 255900), ["han"] = ("Xoqon", "ORZU", 388000),
        ["zeekr"] = ("Shunqor", "NUR", 508500), ["l07"] = ("To‘lqin", "MOVIY", 271000), ["l07h"] = ("To‘lqin Gibrid", "MOVIY", 271000),
        ["s07"] = ("Bo‘ron", "MOVIY", 304000), ["s07h"] = ("Bo‘ron Gibrid", "MOVIY", 304000),
        ["l9"] = ("Saroy", "UFQ", 899000), ["gklass"] = ("Pahlavon", "QOYA", 1451000), ["e34"] = ("Akula", "QANOT", 58500), ["x5"] = ("Arslon", "QANOT", 240000), ["f90"] = ("Yo‘lbars", "QANOT", 1100000),
        ["vaz2104"] = ("To‘rtlik", "", 18000), ["bus"] = ("Avtobus", "", 350000)
    };
    /// People of the city who wear national clothes or caps. The user wants modern clothes on the streets.
    static readonly string[] NationalDress = { "m_elder", "m_elder2", "f_atlas", "f_mother", "f_buvi" };

    static readonly string[] Guns = { "pistol", "smg", "shotgun", "rifle" };

    [MenuItem("UZ Drive/1. Rebuild game scene")]
    public static void BuildScene()
    {
        // The loose parts of the cars are not in git: a fresh copy of the project makes them together with the prefabs.
        if (!System.IO.Directory.Exists(CarPieceBuilder.Folder)) CarAssembler.BuildAll();
        var skin = UiSkinBuilder.Build();
        ReadRadar(skin);
        SoundBankBuilder.Build();
        var bank = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankBuilder.BankPath);
        var catalog = Catalog();

        var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var g in scene.GetRootGameObjects())
            if (g.name == "GAME" || g.GetComponentInChildren<Camera>(true) || g.name == "EventSystem") Object.DestroyImmediate(g);
        var game = new GameObject("GAME").transform;
        var roads = AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset");
        var root = Object.FindAnyObjectByType<GameRoot>(FindObjectsInactive.Include);
        if (!root) root = New<GameRoot>(game, "GameRoot");
        root.roads = roads;
        CityPlaces.Prepare(roads); CityPlaces.Signs(roads, game);

        // camera
        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        camGo.transform.SetParent(game, false);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.25f; cam.farClipPlane = 1400f; cam.fieldOfView = 55f;
        camGo.AddComponent<AudioListener>();
        var extra = cam.GetUniversalAdditionalCameraData();
        extra.renderPostProcessing = true; extra.antialiasing = AntialiasingMode.None; extra.renderShadows = true;
        var chase = camGo.AddComponent<ChaseCamera>();
        var menuCam = camGo.AddComponent<MenuCamera>();

        // sounds, people and traffic
        var sound = New<AudioDirector>(game, "Audio"); sound.bank = bank;
        sound.cabin = camGo.AddComponent<AudioLowPassFilter>(); sound.cabin.enabled = false;
        var life = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/LifeSystems.prefab"), game);
        var traffic = life.GetComponentInChildren<TrafficManager>(true);
        traffic.catalog = catalog.cars.Where(c => c.trafficShare > 0f && c.prefab).ToList();
        var crowd = life.GetComponentInChildren<PedestrianManager>(true);
        crowd.prefabs = crowd.prefabs.Where(p => p && !NationalDress.Contains(p.name)).ToArray();
        var person = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/People/Player.prefab"), game);

        // interface: sleeps until UiBoot has handed out the skin
        var ui = new GameObject("UI"); ui.transform.SetParent(game, false); ui.SetActive(false);
        var hud = ui.AddComponent<Hud>(); hud.chaseCamera = chase;
        var menus = ui.AddComponent<Menus>(); menus.catalog = catalog;
        var boot = New<UiBoot>(game, "UiBoot"); boot.skin = skin; boot.wake = ui;

        // the player's home from the city: start place, garage and door
        var glow = MarkerMaterial();
        var house = Resources.FindObjectsOfTypeAll<Transform>().FirstOrDefault(x => x.name == "home_garage" && x.gameObject.scene == scene);
        Transform Part(string n) => house ? house.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n) : null;
        var spot = Part("MenuSpot");
        if (!spot)
        {
            Debug.LogWarning("[Builder] no home_garage in the city: the game starts on the street");
            spot = new GameObject("MenuSpot").transform; spot.SetParent(game, false);
            spot.SetPositionAndRotation(roads.playerSpawn, Quaternion.Euler(0f, roads.playerSpawnYaw, 0f));
        }
        var home = New<HomeGarage>(game, "HomeGarage");                 // the player's cars live here: the game cannot do without it
        home.catalog = catalog; home.markerMaterial = glow; home.door = Part("Door");
        home.spots = new Transform[3];
        for (int i = 0; i < home.spots.Length; i++)
        {
            home.spots[i] = Part("Spot" + (i + 1));
            if (home.spots[i]) continue;
            Debug.LogWarning($"[Builder] the house has no Spot{i + 1}: that car stands beside the start place");
            home.spots[i] = new GameObject("Spot" + (i + 1)).transform; home.spots[i].SetParent(home.transform, false);
            home.spots[i].SetPositionAndRotation(spot.TransformPoint(new Vector3(3.2f * (i + 1), 0f, 0f)), spot.rotation);
        }
        home.desk = new GameObject("Desk").transform; home.desk.SetParent(home.transform, false);
        if (house) home.desk.SetPositionAndRotation(house.TransformPoint(new Vector3(-4.375f, 0f, -1.1f)), house.rotation);          // between the second and the third door of the garage
        else home.desk.SetPositionAndRotation(spot.TransformPoint(new Vector3(-3f, 0f, 0f)), spot.rotation);

        var flow = New<GameFlow>(game, "GameFlow");
        flow.catalog = catalog; flow.hud = hud; flow.menus = menus; flow.cam = cam; flow.chase = chase; flow.menuCamera = menuCam;
        flow.player = person.GetComponent<PlayerOnFoot>(); flow.menuSpot = spot;
        flow.taxi = New<TaxiJob>(game, "TaxiJob"); flow.taxi.markerMaterial = glow; flow.home = home; flow.sound = sound;
        flow.guns = Guns.Select(g => AssetDatabase.LoadAssetAtPath<WeaponSpec>($"Assets/Data/Weapons/{g}.asset")).Where(g => g).ToArray();
        flow.doors = New<ShopDoors>(game, "ShopDoors"); flow.doors.markerMaterial = glow; flow.doors.hud = hud;
        flow.doors.chargers = New<Chargers>(game, "Chargers"); flow.doors.hoseMaterial = HoseMaterial();
        var filling = New<Fuelling>(game, "Fuelling"); filling.toolMaterial = ToolMaterial(); filling.hero = flow.player; filling.chase = chase; filling.chargers = flow.doors.chargers;      // without it no cable is seen at a charging car
        filling.gameObject.AddComponent<PumpTools>().toolMaterial = filling.toolMaterial;
        flow.downfall = New<Downfall>(game, "Downfall"); flow.downfall.player = flow.player; flow.downfall.hud = hud; flow.downfall.chase = chase; flow.downfall.home = spot;
        flow.race = New<StreetRace>(game, "StreetRace"); flow.race.catalog = catalog; flow.race.glow = glow;
        PoliceBuilder.Add(game);
        var pilot = New<JetPilot>(game, "Jets"); pilot.hud = hud; pilot.player = flow.player; pilot.chase = chase; pilot.cam = cam; pilot.glow = glow; pilot.air = AirMaterial(); pilot.cloth = ToolMaterial();
        home.hangar = CityBuilder.AddAirfields(game, scene, roads, glow).cars;                                                          // six more places for his cars
        CityBuilder.AddStations(game, roads);
        CityBuilder.AddThieves(game);
        CityBuilder.AddDay(game, scene, roads, cam);                                                                                    // after everything that has a lamp or throws a shadow
        New<PerfLog>(game, "PerfLog").gameObject.AddComponent<SmoothKeeper>();

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log($"[Builder] game scene ready: {catalog.cars.Length} cars, {roads.lanes.Length} lanes, {roads.pois.Length} places");
    }

    static T New<T>(Transform parent, string name) where T : Component
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.AddComponent<T>();
    }

    /// See-through glow with vertex colours. Saved as an asset so the phone build keeps the shader variant.
    static Material MarkerMaterial()
    {
        const string path = "Assets/UI/Marker.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_Cull", 0f); m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// Mist, trails and wind round the fighters.
    static Material AirMaterial()
    {
        const string path = "Assets/Planes/Materials/Air.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("UZ/Air")); AssetDatabase.CreateAsset(m, path); }
        EditorUtility.SetDirty(m);
        return m;
    }

    /// Black rubber: hoses of the pumps, cables of the chargers. Too thin for light and shade.
    static Material HoseMaterial()
    {
        const string path = "Assets/UI/Hose.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", new Color(0.035f, 0.035f, 0.04f)); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// Nozzles, plugs and gas connectors: the shader of the buildings without a picture, the colours are in their corners (ToolMesh).
    internal static Material ToolMaterial()
    {
        const string path = "Assets/UI/Tool.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("UZ/KitBuilding")); AssetDatabase.CreateAsset(m, path); }
        m.SetFloat("_Relief", 0f); m.SetFloat("_Reflect", 0.5f); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static CarCatalog Catalog()
    {
        CarSpecBuilder.BuildAll();
        var engines = AssetDatabase.LoadAssetAtPath<SoundBank>(SoundBankBuilder.BankPath).engines;
        var list = new List<CarSpec>();
        foreach (var id in Order)
        {
            var s = AssetDatabase.LoadAssetAtPath<CarSpec>($"Assets/Data/Cars/{id}.asset");
            if (!s) { Debug.Log("[Builder] no spec yet for " + id); continue; }
            s.prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");
            if (!s.prefab) Debug.Log("[Builder] no prefab yet for " + id);
            else if (s.prefab.GetComponent<CarController>().spec != s) throw new System.Exception($"[Builder] {id}: its prefab does not have its numbers, it would drive like a Nexia 2. Make the prefabs again (UZ > Cars > Build all car prefabs)");
            if (Names.TryGetValue(id, out var n)) { s.displayName = n.name; s.brand = n.make; s.price = n.price * 1000; }
            s.manualShare = s.electric || id is "k5" or "gklass" or "x5" or "f90" ? 0f : id is "nexia1" or "tico" or "matiz" or "damas" or "labo" or "vaz2104" or "bus" ? 1f : id is "nexia2" or "e34" ? 0.85f : id is "onix" or "tracker" or "malibu1" or "malibu2" or "equinox" ? 0.15f : 0.45f;
            if (engines.All(e => e.id != s.engineSound)) Debug.LogError($"[Builder] {id} wants the engine sound {s.engineSound}, the bank does not have it");
            EditorUtility.SetDirty(s);
            list.Add(s);
        }
        var c = AssetDatabase.LoadAssetAtPath<CarCatalog>(CatalogPath);
        if (!c) { c = ScriptableObject.CreateInstance<CarCatalog>(); AssetDatabase.CreateAsset(c, CatalogPath); }
        c.cars = list.ToArray();
        EditorUtility.SetDirty(c);
        return c;
    }

    [System.Serializable] class RadarFile { public float x0, z0, width, depth; }

    static void ReadRadar(UiSkin skin)
    {
        var t = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Data/City/Radar.json");
        if (!t) { Debug.LogWarning("[Builder] no Radar.json"); return; }
        var r = JsonUtility.FromJson<RadarFile>(t.text);
        skin.radarWorld = new Rect(r.x0, r.z0, r.width, r.depth);
        EditorUtility.SetDirty(skin);
    }

    // ------------------------------------------------------------------ Android app
    [MenuItem("UZ Drive/2. Build Android APK")]
    public static void BuildApk() => Build(BuildOptions.None);

    /// With the profiler and draw call numbers in [PERF] lines.
    [MenuItem("UZ Drive/3. Build test APK (profiler)")]
    public static void BuildTestApk() => Build(BuildOptions.Development);

    static void Build(BuildOptions options)
    {
        // A component whose class sits in a file of another name is saved inside the scene ("!u!115"): fine here, but the phone closes the app.
        if (File.ReadAllText(ScenePath).Contains("--- !u!115 ")) throw new BuildFailedException(ScenePath + ": a component's class is not in a file of its own name, the app would not open on a phone");
        AppSettings();
        Directory.CreateDirectory("Builds");
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { ScenePath }, locationPathName = Apk, target = BuildTarget.Android, targetGroup = BuildTargetGroup.Android, options = options
        });
        var s = r.summary;
        Debug.Log($"[Builder] {s.result}: {Apk} {new FileInfo(Apk).Length / 1048576f:F1} MB, {s.totalErrors} errors, {s.totalTime.TotalMinutes:F1} min");
        foreach (var p in r.packedAssets.SelectMany(p => p.contents).GroupBy(c => c.sourceAssetPath).Select(g => (path: g.Key, size: g.Sum(c => (long)c.packedSize))).OrderByDescending(x => x.size).Take(25))
            Debug.Log($"[Size] {p.size / 1048576f:F1} MB {p.path}");
        if (s.result != BuildResult.Succeeded && Application.isBatchMode) EditorApplication.Exit(2);
    }

    public static void AppSettings()
    {
        var a = NamedBuildTarget.Android;
        PlayerSettings.companyName = "BIRGroup";
        PlayerSettings.productName = "UZ Drive";
        PlayerSettings.SetApplicationIdentifier(a, "com.birgroup.gtauz");
        PlayerSettings.bundleVersion = "0.3.20";
        PlayerSettings.Android.bundleVersionCode = 26;
        PlayerSettings.SetScriptingBackend(a, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetIl2CppCompilerConfiguration(a, Il2CppCompilerConfiguration.Release);
        PlayerSettings.SetIl2CppCodeGeneration(a, Il2CppCodeGeneration.OptimizeSpeed);
        PlayerSettings.SetManagedStrippingLevel(a, ManagedStrippingLevel.Medium);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.optimizedFramePacing = true;
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToLandscapeLeft = PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.gcIncremental = true;
        PlayerSettings.enableFrameTimingStats = true;                 // SmoothKeeper reads how long the picture takes
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.bakeCollisionMeshes = true;                    // the city's colliders are ready made, the phone does not cook them
        PlayerSettings.SetMobileMTRendering(a, true);
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;

        var back = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Brand/icon_bg.png");
        var front = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Brand/icon_fg.png");
        var whole = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Brand/icon_1024.png");
        foreach (var kind in PlayerSettings.GetSupportedIconKinds(a))
        {
            var icons = PlayerSettings.GetPlatformIcons(a, kind);
            foreach (var i in icons)
                if (i.maxLayerCount >= 2) i.SetTextures(back, front); else i.SetTexture(whole);
            PlayerSettings.SetPlatformIcons(a, kind, icons);
        }

        const string splash = "Assets/UI/Brand/splash.png";
        if (!File.Exists(splash)) AssetDatabase.CopyAsset("Assets/UI/Brand/logo_stacked.png", splash);
        if (AssetImporter.GetAtPath(splash) is TextureImporter t && t.textureType != TextureImporterType.Sprite)
        {
            t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.mipmapEnabled = false; t.maxTextureSize = 1024;
            t.SaveAndReimport();
        }
        PlayerSettings.SplashScreen.show = true;
        PlayerSettings.SplashScreen.showUnityLogo = false;
        PlayerSettings.SplashScreen.backgroundColor = new Color32(23, 10, 51, 255);      // the night of the logo
        PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, AssetDatabase.LoadAssetAtPath<Sprite>(splash)) };
        AssetDatabase.SaveAssets();
    }
}
