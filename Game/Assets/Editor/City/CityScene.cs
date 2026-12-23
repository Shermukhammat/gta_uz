using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Puts the whole city into the scene Assets/Scenes/City.unity.
public static partial class CityBuilder
{
    static BlockFinder land;
    static KitTable kit;
    static CityLayout layout;
    static BlockPlan blocks;
    static StreetFurniture street;
    static GroundBuilder ground, outside;
    static BlockMesher blockMesher;
    static readonly List<Vector3> edgeV = new List<Vector3>(); static readonly List<int> edgeT = new List<int>(); static readonly List<Vector2> bank = new List<Vector2>();

    [MenuItem("City/Build all")]
    public static void BuildAll()
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        void Step(string s) { Debug.Log($"[City] {watch.Elapsed.TotalSeconds:F0} s  {s}"); }
        raws.Clear();
        MakeNetwork(); Step("streets");
        Plan(); Step($"plan: {layout.pieces.Count} pieces");
        GroundMeshes(); Step("ground");
        ImportTextures();
        var data = MakeData();
        BakeWorldMap(); Step("light on the ground");
        DrawRadar();
        MakeMaterials(); Step("textures");
        BuildScene(data); Step("scene");
        BakeReflection(); Step("reflection");
        BakeSight(data); Step("visibility");
        SaveNetwork(); Share();
        AssetDatabase.SaveAssets();
        Step("done");
    }

    /// Everything that is decided before meshes are made.
    static void Plan()
    {
        land = BlockFinder.Find(graph);
        kit = KitTable.Load(File.ReadAllText(KitDir + "/kit.json"));
        layout = new CityLayout(graph, land, kit);
        blocks = new BlockPlan(layout); blocks.Build();
        street = new StreetFurniture(layout, netBuilder); street.Build();
        foreach (var p in layout.paths) netBuilder.AddPath(p.Key, p.Value);
        netBuilder.StoreWalk();
        var spots = new List<RoadNetwork.ParkingSpot>(layout.parking);
        NetworkExtras.KerbParking(graph, net, spots, (e, s, right) => !layout.Opened(e, right, s, 5f) && !(layout.midZebras.TryGetValue(e, out var z) && z.Exists(m => Mathf.Abs(m - s) < 8f)));
        NetworkExtras.Places(net, HomeSite.Find(graph), layout.pois);
    }

    static void GroundMeshes()
    {
        ground = new GroundBuilder();
        var roads = new RoadMesher(graph, ground);
        roads.openings.AddRange(layout.openings); roads.paved.AddRange(layout.paved);
        foreach (var kv in layout.midZebras) roads.midZebras[kv.Key] = kv.Value;
        roads.Build();
        new Markings(graph, netBuilder, net, ground, roads).Build();
        blockMesher = new BlockMesher(layout, ground, roads, street, blocks);
        blockMesher.Build();
        edgeV.Clear(); edgeT.Clear(); bank.Clear();
        outside = new GroundBuilder();
        BlockMesher.Outside(land, outside, edgeV, edgeT, bank);
        ground.Stats(out int tris, out int verts, out int solid, out int used);
        Debug.Log($"[City] ground {tris} triangles, {verts} vertices, colliders {solid} triangles, {used} chunks");
    }

    const StaticEditorFlags Seen = StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic;
    const StaticEditorFlags Blocks = Seen | StaticEditorFlags.OccluderStatic;

    static GameObject Child(Transform parent, string name, int layer = 0)
    {
        var g = new GameObject(name) { layer = layer };
        g.transform.SetParent(parent, false);
        return g;
    }

    static MeshRenderer View(Transform parent, string name, Mesh mesh, Material mat, int layer, StaticEditorFlags flags, bool shadows)
    {
        var g = Child(parent, name, layer);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        r.lightProbeUsage = LightProbeUsage.Off;
        r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        GameObjectUtility.SetStaticEditorFlags(g, flags);
        return r;
    }

    static void Solid(Transform parent, string name, Mesh mesh, int layer, SurfaceType type)
    {
        var g = Child(parent, name, layer);
        var c = g.AddComponent<MeshCollider>();
        c.cookingOptions = MeshColliderCookingOptions.CookForFasterSimulation | MeshColliderCookingOptions.EnableMeshCleaning | MeshColliderCookingOptions.WeldColocatedVertices | MeshColliderCookingOptions.UseFastMidphase;
        c.sharedMesh = mesh;
        if (type != SurfaceType.Asphalt) g.AddComponent<Surface>().type = type;
    }

    static void BuildScene(CityData data)
    {
        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var root = new GameObject("GameRoot").AddComponent<GameRoot>();
        root.roads = net;
        var spawn = new GameObject("Spawn");
        spawn.transform.SetPositionAndRotation(net.playerSpawn, Quaternion.Euler(0f, net.playerSpawnYaw, 0f));

        var city = new GameObject("City");
        var world = city.AddComponent<CityWorld>();
        CityMeshes fGround = MeshFile("Ground"), fFar = MeshFile("Far"), fSolid = MeshFile("Solids");
        var per = ByChunk();
        var solidRoot = Child(city.transform, "Colliders").transform; var lightRoot = Child(city.transform, "TrafficLights").transform;
        long solidTris = 0;
        var heads = new GameObject[data.chunks.Length];
        for (int i = 0; i < data.chunks.Length; i++)
        {
            var ch = data.chunks[i]; int x = ch.x, z = ch.z; var g = ground.chunks[x, z]; var list = per[x, z];
            string id = $"{x:00}_{z:00}";
            var st = Child(solidRoot, "Solid_" + id).transform;
            if (g != null && g.tri.Count > 0)
            {
                ch.groundShadow = Mathf.Abs(ch.min.y + 64f - 800f) < 96f && Mathf.Abs(ch.min.x + 64f) < 300f;
                foreach (var kv in g.solid)
                {
                    if (kv.Value.tri.Count == 0) continue;
                    Solid(st, kv.Key.ToString(), Keep(fSolid, SimpleMesh($"{kv.Key}_{id}", kv.Value.v, kv.Value.tri)), Layers.Ground, (SurfaceType)(byte)kv.Key);
                    solidTris += kv.Value.tri.Count / 3;
                }
            }
            if (list == null) continue;
            foreach (int layer in new[] { Layers.Building, Layers.Prop })
            {
                var sv = new List<Vector3>(); var stt = new List<int>();
                Solids(list, layer, sv, stt);
                if (stt.Count == 0) continue;
                Solid(st, layer == Layers.Building ? "Walls" : "Props", Keep(fSolid, SimpleMesh($"{(layer == Layers.Building ? "Walls" : "Props")}_{id}", sv, stt)), layer, layer == Layers.Building ? SurfaceType.Concrete : SurfaceType.Metal);
                solidTris += stt.Count / 3;
            }
            heads[i] = LightHeads(lightRoot, list);
            if (heads[i]) heads[i].name = "Lights_" + id;
        }
        FarMeshes(data, per, fGround, fFar);
        data.groundMaterial = groundMat;
        EditorUtility.SetDirty(data);
        // mirrored poles are ordinary objects
        foreach (var q in mirrored)
        {
            var k = Prefab(q.kit); if (k == null) continue;
            foreach (var p in k.levels[Mathf.Min(1, k.levels.Length - 1)].parts)
            {
                var r = View(lightRoot, q.kit + "_mirrored", p.mesh, p.material, Layers.Prop, 0, false);
                r.transform.SetPositionAndRotation(new Vector3(q.p.x, q.y, q.p.y), Quaternion.Euler(0f, q.yaw, 0f)); r.transform.localScale = new Vector3(-1f, 1f, 1f);
                int c = System.Array.FindIndex(data.chunks, h => h.x == GroundBuilder.Cell(q.p.x) && h.z == GroundBuilder.Cell(q.p.y)); if (c >= 0 && heads[c]) r.transform.SetParent(heads[c].transform, true);
            }
        }
        // land outside, water, edge of the world
        View(city.transform, "Fields", Keep(fGround, GroundMesh(outside.single, "Fields")), groundMat, Layers.Ground, Seen, false);
        foreach (var kv in outside.single.solid) if (kv.Value.tri.Count > 0) Solid(solidRoot, "Fields_" + kv.Key, Keep(fSolid, SimpleMesh("Fields_" + kv.Key, kv.Value.v, kv.Value.tri)), Layers.Ground, (SurfaceType)(byte)kv.Key);
        Solid(solidRoot, "EdgeOfWorld", Keep(fSolid, SimpleMesh("EdgeOfWorld", edgeV, edgeT)), Layers.Building, SurfaceType.Dirt);
        var wm = SimpleMesh("Water", blockMesher.waterV, blockMesher.waterT, blockMesher.waterUV); wm.RecalculateNormals();
        View(city.transform, "Water", Keep(fGround, wm), waterMat, Layers.Ground, Seen, false);
        world.data = data; world.lights = heads;
        Debug.Log($"[City] colliders {solidTris} triangles");

        world.landmarks = Landmarks(city.transform);
        Light();
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(scene, ScenePath);
        world.Prepare();
    }

    /// One object per lamp housing; the poles are drawn as instances.
    static GameObject LightHeads(Transform parent, List<Piece> list)
    {
        GameObject root = null;
        foreach (var q in list)
        {
            if (q.junction < 0) continue;
            var k = Prefab(q.kit); if (k == null) continue;
            var src = k.prefab.GetComponentInChildren<TrafficLightHead>(true);
            if (!src || !src.lamps) { Debug.LogError("[City] no lamps in " + q.kit); continue; }
            if (!root) root = Child(parent, "Lights");
            var g = Child(root.transform, (q.walker ? "Walk_" : "Light_") + q.junction + "_" + q.group, Layers.Prop);
            g.transform.SetPositionAndRotation(new Vector3(q.p.x, q.y, q.p.y), Quaternion.Euler(0f, q.yaw, 0f));
            g.transform.localScale = new Vector3(q.flip ? -1f : 1f, 1f, 1f);
            g.AddComponent<MeshFilter>().sharedMesh = src.lamps.GetComponent<MeshFilter>().sharedMesh;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = src.lamps.sharedMaterials; r.shadowCastingMode = ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var h = g.AddComponent<TrafficLightHead>(); h.junction = q.junction; h.group = q.group; h.forWalkers = q.walker; h.lamps = r;
        }
        return root;
    }

    /// Famous buildings and the player's home stay as named objects.
    static GameObject[] Landmarks(Transform city)
    {
        var all = new List<GameObject>();
        var root = Child(city, "Landmarks").transform;
        foreach (var q in layout.pieces)
        {
            if (!q.own) continue;
            var k = Prefab(q.kit); if (k == null) { all.Add(null); continue; }
            var g = (GameObject)PrefabUtility.InstantiatePrefab(k.prefab); all.Add(g);
            g.name = q.kit;
            g.transform.SetParent(q.kit == "home_garage" ? null : root, false);
            g.transform.SetPositionAndRotation(new Vector3(q.p.x, q.y, q.p.y), Quaternion.Euler(0f, q.yaw, 0f));
            foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.lightProbeUsage = LightProbeUsage.Off; if (q.kit != "home_garage") GameObjectUtility.SetStaticEditorFlags(r.gameObject, Blocks); }
            // tall ones stay visible from everywhere
            var lg = g.GetComponent<LODGroup>();
            if (lg) { var l = lg.GetLODs(); if (l.Length > 0) { l[l.Length - 1].screenRelativeTransitionHeight = Mathf.Min(l[l.Length - 1].screenRelativeTransitionHeight, q.kit == "tv_tower" || q.kit == "nest_one" || q.kit == "hotel_uzbekistan" ? 0.004f : 0.012f); lg.SetLODs(l); } }
        }
        return all.ToArray();
    }

    /// What glass and car paint mirror: a typical crossing with sky, houses, trees and asphalt.
    static void BakeReflection()
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) { Debug.LogWarning("[City] no graphics card: reflection not baked"); return; }
        string path = WorldDir + "/Light/Street.exr";
        var go = new GameObject("Reflection"); go.transform.position = CityHeight.On(new Vector2(3f, 352f), 1.9f);
        var p = go.AddComponent<ReflectionProbe>();
        p.mode = ReflectionProbeMode.Baked; p.resolution = 128; p.hdr = true; p.nearClipPlane = 0.3f; p.farClipPlane = 2500f; p.size = Vector3.one * 5000f; p.clearFlags = ReflectionProbeClearFlags.Skybox;
        skyMat.SetFloat("_Disc", 0f);                    // the sun itself comes from the light, not from the picture
        bool ok = Lightmapping.BakeReflectionProbe(p, path);
        skyMat.SetFloat("_Disc", 1f);
        Object.DestroyImmediate(go);
        AssetDatabase.ImportAsset(path);
        var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(path);
        if (!ok || !cube) { Debug.LogError($"[City] reflection failed: {ok} {cube}"); return; }
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.customReflectionTexture = cube; RenderSettings.reflectionIntensity = 1f;
        var scene = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene, ScenePath);
        Debug.Log($"[City] reflection {cube.width} px, {cube.format}, {cube.mipmapCount} mips");
    }

    // ---------------------------------------------------------------- light
    public const float SunHeight = 30f, SunYaw = 66f;          // light travels to this compass direction: sun in the west-south-west

    static void Light()
    {
        var go = new GameObject("Sun");
        var sun = go.AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.87f, 0.69f); sun.intensity = 2.1f;
        sun.shadows = LightShadows.Soft; sun.shadowStrength = 1f; sun.shadowBias = 0.6f; sun.shadowNormalBias = 0.6f;
        go.transform.rotation = Quaternion.Euler(SunHeight, SunYaw, 0f);
        RenderSettings.sun = sun;
        RenderSettings.skybox = skyMat;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.60f, 0.78f);
        RenderSettings.ambientEquatorColor = new Color(0.47f, 0.47f, 0.48f);
        RenderSettings.ambientGroundColor = new Color(0.27f, 0.24f, 0.20f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.00125f;
        RenderSettings.fogColor = new Color(0.72f, 0.77f, 0.83f);

        // camera for pictures until the game adds its own
        var cg = new GameObject("Main Camera") { tag = "MainCamera" };
        var cam = cg.AddComponent<Camera>(); cam.nearClipPlane = 0.25f; cam.farClipPlane = 3000f; cam.fieldOfView = 58f;
        cg.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        cg.AddComponent<AudioListener>();
        Vector3 back = Quaternion.Euler(0f, net.playerSpawnYaw, 0f) * new Vector3(0f, 0f, -6f);
        cg.transform.position = net.playerSpawn + back + Vector3.up * 2f; cg.transform.LookAt(net.playerSpawn + Vector3.up);

        Directory.CreateDirectory(WorldDir + "/Light");
        string path = WorldDir + "/Light/CityLook.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path);
        var tone = profile.Add<Tonemapping>(true); tone.mode.Override(TonemappingMode.ACES);
        var col = profile.Add<ColorAdjustments>(true); col.postExposure.Override(0.35f); col.contrast.Override(4f); col.saturation.Override(4f);
        foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        var vol = new GameObject("Look").AddComponent<Volume>(); vol.isGlobal = true; vol.sharedProfile = profile;
    }
}
