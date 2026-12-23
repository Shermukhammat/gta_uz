using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Builds Assets/Scenes/LifeTest.unity: the small test town with traffic, people and the player.
///   Tools/unity.ps1 -Method LifeTestBuilder.BuildAll
public static class LifeTestBuilder
{
    const string Dir = "Assets/Scenes/LifeTest";
    const string ScenePath = "Assets/Scenes/LifeTest.unity";

    [MenuItem("UZ/Life/2. Build LifeTest scene")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Dir);
        LifePrefabs.BuildAll();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var net = TestTown.Build();
        Save(net, "TestTown.asset");

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional; sun.color = new Color(1f, 0.93f, 0.82f); sun.intensity = 1.6f; sun.shadows = LightShadows.Soft; sun.shadowStrength = 0.85f;
        sun.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
        RenderSettings.sun = sun;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.72f, 0.86f); RenderSettings.ambientEquatorColor = new Color(0.55f, 0.54f, 0.5f); RenderSettings.ambientGroundColor = new Color(0.32f, 0.29f, 0.25f);
        RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.72f, 0.79f, 0.87f); RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 480f;

        var root = new GameObject("Town");
        BuildTown(root.transform);

        var cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.gameObject.AddComponent<AudioListener>();
        cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = false;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = RenderSettings.fogColor; cam.nearClipPlane = 0.2f; cam.farClipPlane = 600f; cam.fieldOfView = 58f;
        cam.transform.position = new Vector3(-61f, 2f, 14f);

        new GameObject("GameRoot").AddComponent<GameRoot>().roads = net;
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LifePrefabs.SystemsPath));
        PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(LifePrefabs.PlayerPath));
        var start = new GameObject("LifeTestStart").AddComponent<LifeTestStart>();
        start.paint = Mat("BoxCar", Color.white, "UZ/Dev/BoxCar"); start.dark = Mat("Dark", new Color(0.05f, 0.055f, 0.06f));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("[Life] scene built: " + ScenePath);
    }

    static T Save<T>(T asset, string file) where T : Object
    {
        string path = $"{Dir}/{file}";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }

    static Material Mat(string name, Color c, string shader = "Universal Render Pipeline/Simple Lit")
    {
        string path = $"{Dir}/{name}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find(shader);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", 0.1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ---- town ------------------------------------------------------------------------------
    class Shape
    {
        public readonly List<Vector3> v = new List<Vector3>(); public readonly List<int> t = new List<int>(); public readonly List<Color> c = new List<Color>();
        public void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e, Color? col = null)
        {
            int i = v.Count; v.AddRange(new[] { a, b, d, e }); t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            for (int k = 0; k < 4; k++) c.Add(col ?? Color.white);
        }
        public Mesh Bake(string name)
        {
            var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            m.SetVertices(v); m.SetTriangles(t, 0); m.SetColors(c); m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }

    static Vector3 Right(Vector3 d) => new Vector3(d.z, 0f, -d.x);
    static Vector3 Up(float y) => new Vector3(0f, y, 0f);

    /// Band along a line, from x0 to x1 metres right of it. Raised bands get a kerb face.
    static void Band(Shape s, List<Vector3> mid, float x0, float x1, float y, bool kerb, float from = 0f, float to = 1f)
    {
        int n = mid.Count;
        for (int i = Mathf.RoundToInt(from * (n - 1)); i < Mathf.RoundToInt(to * (n - 1)); i++)
        {
            Vector3 a = mid[i], b = mid[i + 1];
            Vector3 ra = Right((mid[Mathf.Min(n - 1, i + 1)] - mid[Mathf.Max(0, i - 1)]).normalized), rb = Right((mid[Mathf.Min(n - 1, i + 2)] - mid[i]).normalized);
            float l = Mathf.Min(x0, x1), r = Mathf.Max(x0, x1);
            s.Quad(a + ra * l + Up(y), b + rb * l + Up(y), b + rb * r + Up(y), a + ra * r + Up(y));
            if (!kerb) continue;
            s.Quad(a + ra * l + Up(-0.05f), b + rb * l + Up(-0.05f), b + rb * l + Up(y), a + ra * l + Up(y));
            s.Quad(b + rb * r + Up(-0.05f), a + ra * r + Up(-0.05f), a + ra * r + Up(y), b + rb * r + Up(y));
        }
    }

    static GameObject Put(Transform parent, string name, Shape s, Material m, int layer, SurfaceType? surface)
    {
        var mesh = Save(s.Bake(name), name + ".mesh");
        var g = new GameObject(name) { layer = layer, isStatic = true };
        g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        g.AddComponent<MeshRenderer>().sharedMaterial = m;
        if (surface.HasValue) { g.AddComponent<MeshCollider>().sharedMesh = mesh; g.AddComponent<Surface>().type = surface.Value; }
        return g;
    }

    static void BuildTown(Transform root)
    {
        var asphalt = Mat("Asphalt", new Color(0.2f, 0.2f, 0.21f)); var paving = Mat("Paving", new Color(0.55f, 0.52f, 0.48f));
        var paint = Mat("RoadPaint", new Color(0.86f, 0.86f, 0.84f)); var grass = Mat("Grass", new Color(0.27f, 0.36f, 0.17f)); var wall = Mat("Wall", new Color(0.78f, 0.71f, 0.6f)); var wall2 = Mat("Wall2", new Color(0.62f, 0.64f, 0.66f));
        Shape road = new Shape(), walk = new Shape(), lines = new Shape();
        var streets = TestTown.Streets();
        var half = new float[4, 4];
        foreach (var s in streets)
        {
            half[s.ja, s.armA] = half[s.jb, s.armB] = s.HalfWidth;
            Band(road, s.mid, -s.HalfWidth, s.HalfWidth, 0f, false);
            Band(walk, s.mid, s.HalfWidth, s.HalfWidth + 4.2f, TestTown.Kerb, true);
            Band(walk, s.mid, -s.HalfWidth - 4.2f, -s.HalfWidth, TestTown.Kerb, true);
            Band(lines, s.mid, -0.16f, -0.06f, 0.012f, false); Band(lines, s.mid, 0.06f, 0.16f, 0.012f, false);
            for (int k = 1; k < s.lanes; k++)
                for (int i = 0; i + 1 < s.mid.Count; i += 2)
                    foreach (int side in new[] { -1, 1 })
                    {
                        Vector3 a = s.mid[i], b = Vector3.Lerp(a, s.mid[i + 1], 0.55f), r = Right((s.mid[i + 1] - a).normalized) * (side * k * TestTown.LaneWidth);
                        Vector3 w = Right((b - a).normalized) * 0.06f;
                        lines.Quad(a + r - w + Up(0.012f), b + r - w + Up(0.012f), b + r + w + Up(0.012f), a + r + w + Up(0.012f));
                    }
        }
        var net = Game.Roads ? Game.Roads : TestTown.Build();
        for (int j = 0; j < 4; j++)
        {
            Vector3 c = TestTown.Centres[j]; float R = TestTown.R;
            road.Quad(c + new Vector3(-R, 0, -R), c + new Vector3(-R, 0, R), c + new Vector3(R, 0, R), c + new Vector3(R, 0, -R));
            for (int a = 0; a < 4; a++)
            {
                // Rounded pavement corner between this arm and the next one clockwise
                Vector3 f = TestTown.Arms[a], r = TestTown.Arms[(a + 1) % 4], o = c + f * R + r * R;
                float ex = R - half[j, a], ez = R - half[j, (a + 1) % 4];
                for (int i = 0; i < 8; i++)
                {
                    float t0 = i / 8f * Mathf.PI * 0.5f, t1 = (i + 1) / 8f * Mathf.PI * 0.5f;
                    Vector3 p0 = o - r * (ex * Mathf.Cos(t0)) - f * (ez * Mathf.Sin(t0)), p1 = o - r * (ex * Mathf.Cos(t1)) - f * (ez * Mathf.Sin(t1));
                    int k = walk.v.Count; walk.v.AddRange(new[] { o + Up(TestTown.Kerb), p1 + Up(TestTown.Kerb), p0 + Up(TestTown.Kerb) }); walk.t.AddRange(new[] { k, k + 1, k + 2 }); for (int q = 0; q < 3; q++) walk.c.Add(Color.white);
                    walk.Quad(p0 + Up(-0.05f), p0 + Up(TestTown.Kerb), p1 + Up(TestTown.Kerb), p1 + Up(-0.05f));
                }
                // Stop line on the incoming half
                Vector3 inR = Right(-f), e = c + f * (R + 0.2f);
                lines.Quad(e + inR * 0.2f + Up(0.013f), e + inR * half[j, a] + Up(0.013f), e + inR * half[j, a] + f * 0.4f + Up(0.013f), e + inR * 0.2f + f * 0.4f + Up(0.013f));
            }
        }
        foreach (var cw in net.crosswalks)
        {
            Vector3 a = net.walk[cw.a].pos, b = net.walk[cw.b].pos, d = (b - a).normalized, r = Right(d) * 2f; a.y = b.y = 0.014f;
            float len = (b - a).magnitude - 2.4f;
            for (float x = 0f; x < len; x += 1f) { Vector3 p = a + d * (1.4f + x); lines.Quad(p - r, p + r, p + d * 0.5f + r, p + d * 0.5f - r); }
        }
        Flip(road); Flip(lines); Flip(walk);
        Put(root, "Road", road, asphalt, Layers.Ground, SurfaceType.Asphalt);
        Put(root, "Pavement", walk, paving, Layers.Ground, SurfaceType.Paving);
        Put(root, "Lines", lines, paint, Layers.Ground, null);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.name = "Grass"; ground.layer = Layers.Ground; ground.isStatic = true;
        ground.transform.SetParent(root, false); ground.transform.localScale = new Vector3(60f, 1f, 60f); ground.transform.localPosition = new Vector3(0f, -0.04f, 0f);
        ground.GetComponent<Renderer>().sharedMaterial = grass; ground.AddComponent<Surface>().type = SurfaceType.Grass;

        // Houses
        var rnd = new System.Random(5);
        for (int x = -2; x <= 2; x++) for (int z = -2; z <= 2; z++)
        {
            if (Mathf.Abs(x) == 2 && Mathf.Abs(z) == 2) continue;
            House(root, new Vector3(x * 23f, 0f, z * 23f), 13f, 9f + 3f * rnd.Next(5), 13f, rnd.Next(2) == 0 ? wall : wall2);
        }
        for (int i = 0; i < 4; i++)
            for (int k = -1; k <= 1; k++)
                House(root, TestTown.Arms[i] * 105f + Right(TestTown.Arms[i]) * (k * 27f), 16f, 12f + 6f * rnd.Next(3), 16f, k == 0 ? wall2 : wall);

        BuildLights(root, net, half);
    }

    static void Flip(Shape s) { for (int i = 0; i < s.t.Count; i += 3) { var a = s.v[s.t[i]]; var n = Vector3.Cross(s.v[s.t[i + 1]] - a, s.v[s.t[i + 2]] - a); if (n.y < -1e-4f) (s.t[i + 1], s.t[i + 2]) = (s.t[i + 2], s.t[i + 1]); } }

    static void House(Transform root, Vector3 at, float w, float h, float d, Material m)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = "House"; g.layer = Layers.Building; g.isStatic = true;
        g.transform.SetParent(root, false); g.transform.localPosition = at + Up(h * 0.5f); g.transform.localScale = new Vector3(w, h, d); g.GetComponent<Renderer>().sharedMaterial = m;
    }

    static void BuildLights(Transform root, RoadNetwork net, float[,] half)
    {
        var lampMat = Mat("Lamp", Color.white, "UZ/Dev/SignalLamp"); var dark = Mat("Dark", new Color(0.05f, 0.055f, 0.06f));
        Mesh three = LampMesh(3), two = LampMesh(2);
        for (int j = 0; j < 4; j++)
        {
            if (net.junctions[j].phases.Length == 0) continue;
            for (int a = 0; a < 4; a++)
            {
                Vector3 f = TestTown.Arms[a], inR = Right(-f), c = TestTown.Centres[j];
                Head(root, c + f * (TestTown.R - 0.4f) + inR * (half[j, a] + 0.7f), f, 3.1f, three, lampMat, dark, j, a, false);
                foreach (int side in new[] { -1, 1 })
                    Head(root, c + f * (TestTown.Zebra + 1.6f) + inR * (side * (half[j, a] + 1.5f)), inR * -side, 2.2f, two, lampMat, dark, j, a, true);
            }
        }
    }

    static Mesh LampMesh(int n)
    {
        var s = new Shape();
        for (int i = 0; i < n; i++)
        {
            Color c = n == 3 ? new[] { Color.red, Color.green, Color.blue }[i] : new[] { Color.red, Color.blue }[i]; c.a = 1f;
            float y = 0.3f * ((n - 1) * 0.5f - i), r = 0.1f;
            s.Quad(new Vector3(-r, y - r, 0.11f), new Vector3(-r, y + r, 0.11f), new Vector3(r, y + r, 0.11f), new Vector3(r, y - r, 0.11f), c);
            int k = s.t.Count - 6; for (int q = 0; q < 6; q += 3) (s.t[k + q + 1], s.t[k + q + 2]) = (s.t[k + q + 2], s.t[k + q + 1]);
        }
        return Save(s.Bake("Lamps" + n), "Lamps" + n + ".mesh");
    }

    static void Head(Transform root, Vector3 at, Vector3 facing, float height, Mesh lamps, Material lampMat, Material dark, int junction, int group, bool walkers)
    {
        var g = new GameObject(walkers ? "WalkLight" : "CarLight"); g.transform.SetParent(root, false); g.transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing));
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder); pole.layer = Layers.Prop; pole.transform.SetParent(g.transform, false); pole.transform.localPosition = Up(height * 0.5f); pole.transform.localScale = new Vector3(0.12f, height * 0.5f, 0.12f); pole.GetComponent<Renderer>().sharedMaterial = dark;
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(box.GetComponent<Collider>()); box.transform.SetParent(g.transform, false); box.transform.localPosition = Up(height); box.transform.localScale = new Vector3(0.3f, walkers ? 0.62f : 0.92f, 0.2f); box.GetComponent<Renderer>().sharedMaterial = dark;
        var l = new GameObject("Lamps"); l.transform.SetParent(g.transform, false); l.transform.localPosition = Up(height);
        l.AddComponent<MeshFilter>().sharedMesh = lamps; var r = l.AddComponent<MeshRenderer>(); r.sharedMaterial = lampMat; r.shadowCastingMode = ShadowCastingMode.Off;
        var h = g.AddComponent<TrafficLightHead>(); h.junction = junction; h.group = group; h.forWalkers = walkers; h.lamps = r;
    }
}
