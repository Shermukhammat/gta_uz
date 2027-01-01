using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// The airport south of the ring road, the air base ("harbiy baza") east of it and the player's own field west of it (HangarBuilder.cs):
/// level fields with a runway, stands, buildings, planes, and a road over the earth bank. Uses the ground material and the house kit of
/// the city. Called by GameBuilder.BuildScene, so a change here needs no new city.
public static partial class CityBuilder
{
    /// A field: u runs along the runway, w towards the city. The gate is at u = 0, w = highW.
    class Field
    {
        public string name; public Vector2 middle, u, w; public float level; public Transform root;
        public float halfU = 620f, lowW = -150f, highW = 190f;        // its size
        public float runway = -70f, touch = 380f;                      // w of the runway's middle; |u| where the wheels come down
        public string sign = "sign_airport"; public Color32 arch = GroundBuilder.Tint(0.35f, 0.75f, 1f);      // over the gate
        public GroundBuilder mesh; public readonly List<Vector3> wallV = new List<Vector3>(); public readonly List<int> wallT = new List<int>(), edgeT = new List<int>(); public readonly List<Vector3> edgeV = new List<Vector3>();
        public Vector2 At(float a, float b) => middle + u * a + w * b;
        public Vector3 P(float a, float b, float h = 0f) { var q = At(a, b); return new Vector3(q.x, level + h, q.y); }
        public Quaternion Face(float a, float b) { var d = u * a + w * b; return Quaternion.LookRotation(new Vector3(d.x, 0f, d.y)); }
    }
    struct Area { public float u0, w0, u1, w1; public GroundLayer layer; public Color32 tint; public bool tracks, hole; }      // hole: nothing to see there, only the collider

    const float Skirt = 30f, GateHalf = 7.5f, WallHeight = 2.7f;
    const string PlaneMeshes = PlaneBuilder.Dir + "/Meshes/Airfields.asset", CutMeshes = PlaneBuilder.Dir + "/Meshes/Cuts.asset";
    static readonly Color32 Line = GroundBuilder.Tint(1.75f), Yellow = GroundBuilder.Tint(1.75f, 1.25f, 0.25f), Dark = GroundBuilder.Tint(0.16f, 0.2f, 0.24f), Olive = GroundBuilder.Tint(0.62f, 0.68f, 0.5f);

    /// Returns the player's own hangar.
    public static Hangar AddAirfields(Transform game, Scene scene, RoadNetwork roads, Material flame)
    {
        groundMat = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Ground.mat");
        kit = KitTable.Load(File.ReadAllText(KitDir + "/kit.json")); prefabs.Clear();
        var planes = PlaneBuilder.BuildAll(flame);
        var root = Child(game, "Airfields").transform;
        AssetDatabase.DeleteAsset(PlaneMeshes);
        var file = ScriptableObject.CreateInstance<CityMeshes>(); AssetDatabase.CreateAsset(file, PlaneMeshes);
        var world = Object.FindAnyObjectByType<CityWorld>(FindObjectsInactive.Include);
        var gap = Child(root, "RoadGap").AddComponent<RoadGap>(); gap.world = world;
        var hide = new List<int>();
        FarLand(root, scene);

        var port = new Field { name = "Toshkent aeroporti", middle = new Vector2(200f, -1250f), u = Vector2.right, w = Vector2.up };
        var fort = new Field { name = "Harbiy baza", middle = new Vector2(1350f, 160f), u = Vector2.up, w = Vector2.left, sign = "sign_base", arch = Olive };
        var own = OwnField();
        var all = new[] { port, fort, own }; fields.Clear(); fields.AddRange(all);              // their lamps come later (NightBuilder.cs)
        foreach (var f in all)
        {
            f.root = Child(root, f.name).transform; f.mesh = new GroundBuilder { single = new GroundChunk() };
            f.level = Highest(f) + 0.35f;
            Lay(f, f == own ? OwnPavement(f) : Pavement(f, f == port)); Skirts(f); Fence(f);
            Road(f, scene, world, hide);
            var strip = Child(f.root, "Runway").AddComponent<Runway>(); float end = f == own ? 450f : 550f;
            strip.title = f.name; strip.a = f.P(-end, f.runway); strip.b = f.P(end, f.runway); strip.half = f == own ? 15f : 22.5f;
        }
        Airport(port, planes);
        var jets = AirBase(fort, planes);
        var hangar = OwnHangar(own, planes, file);
        foreach (var f in all)
        {
            View(f.root, f.name + " ground", Keep(file, GroundMesh(f.mesh.single, f.name)), groundMat, Layers.Ground, 0, true);
            foreach (var kv in f.mesh.single.solid) if (kv.Value.tri.Count > 0) Solid(f.root, "Solid " + kv.Key, Keep(file, SimpleMesh($"{f.name} {kv.Key}", kv.Value.v, kv.Value.tri)), Layers.Ground, (SurfaceType)(byte)kv.Key);
            Solid(f.root, "Walls", Keep(file, SimpleMesh(f.name + " walls", f.wallV, f.wallT)), Layers.Building, SurfaceType.Concrete);
            Solid(f.root, Jet.Border, Keep(file, SimpleMesh(f.name + " edge", f.edgeV, f.edgeT)), Layers.Building, SurfaceType.Concrete);
        }
        gap.copies = hide.Distinct().ToArray();
        Places(roads, port, fort, own);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Airfields] {jets.Length} jets to fly, {all.Sum(f => f.mesh.single.tri.Count / 3)} triangles, {gap.copies.Length} things out of the way, levels {string.Join(" ", all.Select(f => f.level.ToString("F1")))}");
        return hangar;
    }

    static float Highest(Field f)
    {
        float h = float.MinValue;
        for (float a = -f.halfU - 10f; a <= f.halfU + 10f; a += 20f) for (float b = f.lowW - 10f; b <= f.highW + 10f; b += 20f) h = Mathf.Max(h, CityHeight.At(f.At(a, b)));
        return h;
    }

    /// The land to the horizon was only for the eyes. Jets can come down on it.
    static void FarLand(Transform root, Scene scene)
    {
        var fields = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)).FirstOrDefault(m => m.name == "Fields");
        if (!fields) { Debug.LogError("[Airfields] no Fields in the city"); return; }
        Solid(root, "FarLand", fields.sharedMesh, Layers.Ground, SurfaceType.Grass);
    }

    // ------------------------------------------------------------------ the level field
    /// Later pieces lie on top of earlier ones.
    static void Add(List<Area> l, float u0, float w0, float u1, float w1, GroundLayer layer, Color32 c, bool tracks = false) => l.Add(new Area { u0 = Mathf.Min(u0, u1), u1 = Mathf.Max(u0, u1), w0 = Mathf.Min(w0, w1), w1 = Mathf.Max(w0, w1), layer = layer, tint = c, tracks = tracks });

    static List<Area> Pavement(Field f, bool port)
    {
        var l = new List<Area>();
        void Add(float u0, float w0, float u1, float w1, GroundLayer layer, Color32 c, bool tracks = false) => CityBuilder.Add(l, u0, w0, u1, w1, layer, c, tracks);
        Color32 run = GroundBuilder.Tint(0.82f), taxi = GroundBuilder.Tint(0.95f), slab = GroundBuilder.Tint(0.8f, 0.9f, 1.02f);
        float R = f.runway, HighW = f.highW; float apron = port ? 175f : 135f;
        Add(-560, R - 26, 560, R + 26, GroundLayer.AsphaltOld, GroundBuilder.Tint(0.75f));           // shoulders
        Add(-550, R - 22.5f, 550, R + 22.5f, GroundLayer.Asphalt, run, true);
        Add(-541, -10, 541, 10, GroundLayer.AsphaltOld, taxi);
        foreach (float c in new[] { -530f, 0f, 530f }) Add(c - 11, R + 26, c + 11, -10, GroundLayer.AsphaltOld, taxi);
        Add(-apron, 10, apron, 122, GroundLayer.Concrete, slab);
        Add(-GateHalf + 1.5f, 122, GateHalf - 1.5f, HighW, GroundLayer.Asphalt, taxi);
        Add(-95, 122, -GateHalf + 1.5f, 182, GroundLayer.Paving, GroundBuilder.Tint(1f)); Add(GateHalf - 1.5f, 122, 95, 182, GroundLayer.Paving, GroundBuilder.Tint(1f));
        // paint
        foreach (float s in new[] { -1f, 1f })
        {
            Add(-550, R + s * 21.2f, 550, R + s * 20.3f, GroundLayer.Concrete, Line);
            for (int k = 0; k < 6; k++) Add(s * 543, R + 3.2f + k * 2.9f, s * 513, R + 4.9f + k * 2.9f, GroundLayer.Concrete, Line);
            for (int k = 0; k < 6; k++) Add(s * 543, R - 3.2f - k * 2.9f, s * 513, R - 4.9f - k * 2.9f, GroundLayer.Concrete, Line);
            foreach (float t in new[] { 6f, -9f }) Add(s * 400, R + t, s * 355, R + t + 3f, GroundLayer.Concrete, Line);
        }
        for (float u = -480f; u < 480f; u += 50f) Add(u, R - 0.45f, u + 30f, R + 0.45f, GroundLayer.Concrete, Line);
        Add(-530, -0.15f, 530, 0.15f, GroundLayer.Concrete, Yellow);
        foreach (float c in new[] { -530f, 0f, 530f }) { Add(c - 0.15f, R + 24f, c + 0.15f, 0, GroundLayer.Concrete, Yellow); Add(c - 11, R + 38f, c + 11, R + 38.6f, GroundLayer.Concrete, Yellow); }
        foreach (float c in Stands(port)) Add(c - 0.15f, 0, c + 0.15f, port ? 88 : 96, GroundLayer.Concrete, Yellow);
        for (float w = 126f; w < HighW - 4f; w += 8f) Add(-0.08f, w, 0.08f, w + 4f, GroundLayer.Concrete, Line);
        return l;
    }

    /// One flat sheet, cut along every line, so nothing lies on top of anything and nothing flickers from high above.
    static void Lay(Field f, List<Area> l)
    {
        float[] Cuts(IEnumerable<float> c, float a, float b, float most)
        {
            var s = c.Append(a).Append(b).Where(x => x >= a && x <= b).Select(x => Mathf.Round(x * 100f) / 100f).Distinct().OrderBy(x => x).ToList(); var r = new List<float>();
            for (int i = 0; i + 1 < s.Count; i++) { int n = Mathf.Max(1, Mathf.CeilToInt((s[i + 1] - s[i]) / most)); for (int k = 0; k < n; k++) r.Add(Mathf.Lerp(s[i], s[i + 1], (float)k / n)); }
            r.Add(s[s.Count - 1]); return r.ToArray();
        }
        // Bands across the field with the same pavement would share their cuts with lines far away: each row only gets the cuts it needs.
        var rows = Cuts(l.SelectMany(a => new[] { a.w0, a.w1 }), f.lowW, f.highW, 40f);
        for (int j = 0; j + 1 < rows.Length; j++)
        {
            float w0 = rows[j], w1 = rows[j + 1], mw = (w0 + w1) * 0.5f;
            var here = l.Where(a => a.w0 < mw && a.w1 > mw).ToList();
            var cols = Cuts(here.SelectMany(a => new[] { a.u0, a.u1 }), -f.halfU, f.halfU, 40f);
            for (int i = 0; i + 1 < cols.Length; i++)
            {
                float u0 = cols[i], u1 = cols[i + 1], mu = (u0 + u1) * 0.5f;
                int k = here.FindLastIndex(a => a.u0 < mu && a.u1 > mu);
                var top = k >= 0 ? here[k] : new Area { layer = GroundLayer.Grass, tint = GroundBuilder.Tint(0.92f + 0.16f * RoadMesher.Rnd(Mathf.FloorToInt(mu / 40f), Mathf.FloorToInt(mw / 40f))) };
                if (top.hole) { Bed(f, u0, w0, u1, w1); continue; }
                f.mesh.surface = k < 0 ? SurfaceKind.Grass : top.layer == GroundLayer.Paving ? SurfaceKind.Paving : top.layer == GroundLayer.Asphalt || top.layer == GroundLayer.AsphaltOld ? SurfaceKind.Asphalt : SurfaceKind.Concrete;
                GV V(float u, float w)
                {
                    var g = GroundBuilder.Flat(f.P(u, w), top.layer, top.tint, Vector3.up);
                    if (top.tracks) { g.uv2 = new Vector2((w - f.runway) / 6f + 0.5f, 0f); g.wear = (byte)(Mathf.Abs(Mathf.Abs(u) - f.touch) < 130f && Mathf.Abs(w - f.runway) < 13f ? 230 : 60); }
                    return g;
                }
                f.mesh.Quad(V(u0, w0), V(u1, w0), V(u1, w1), V(u0, w1));
            }
        }
    }

    /// Ground that is only felt: a house brings its own floor there.
    static void Bed(Field f, float u0, float w0, float u1, float w1)
    {
        if (!f.mesh.single.solid.TryGetValue(SurfaceKind.Concrete, out var s)) f.mesh.single.solid[SurfaceKind.Concrete] = s = new SolidMesh();
        int a = s.Add(f.P(u0, w0)), b = s.Add(f.P(u1, w0)), c = s.Add(f.P(u1, w1)), d = s.Add(f.P(u0, w1));
        s.tri.AddRange(new[] { a, c, b, a, d, c });                                                // u, w and up: seen from above this order runs clockwise
    }

    static float[] Stands(bool port) => port ? new[] { -125f, -48f, 55f, 132f } : new[] { -96f, -54f, 54f, 96f };

    static void Skirts(Field f)
    {
        f.mesh.surface = SurfaceKind.Grass; float HalfU = f.halfU, LowW = f.lowW, HighW = f.highW;
        var ring = new List<Vector2>(); var away = new List<Vector2>();
        void Side(Vector2 a, Vector2 b, Vector2 outward) { int n = Mathf.CeilToInt((b - a).magnitude / 40f); for (int i = 0; i <= n; i++) { ring.Add(Vector2.Lerp(a, b, (float)i / n)); away.Add(outward); } }
        Side(new Vector2(-HalfU, LowW), new Vector2(HalfU, LowW), Vector2.down); Side(new Vector2(HalfU, LowW), new Vector2(HalfU, HighW), Vector2.right);
        Side(new Vector2(HalfU, HighW), new Vector2(-HalfU, HighW), Vector2.up); Side(new Vector2(-HalfU, HighW), new Vector2(-HalfU, LowW), Vector2.left);
        for (int i = 0; i < ring.Count; i++)
        {
            int n = (i + 1) % ring.Count;
            GV Top(int k) => GroundBuilder.Flat(f.P(ring[k].x, ring[k].y), GroundLayer.Grass, GroundBuilder.Tint(0.95f), Vector3.up);
            GV Foot(int k)
            {
                var q = ring[k] + away[k] * Skirt; var p = f.At(q.x, q.y); var d = f.u * away[k].x + f.w * away[k].y;
                return GroundBuilder.Flat(CityHeight.On(p, -0.35f), GroundLayer.Grass, GroundBuilder.Tint(0.88f), new Vector3(d.x * 0.15f, 1f, d.y * 0.15f).normalized);
            }
            f.mesh.Quad(Top(i), Top(n), Foot(n), Foot(i));
        }
    }

    // ------------------------------------------------------------------ simple solid shapes in the ground material
    /// Box standing on h0. Directions: a along u, b along w.
    static void Box(Field f, float u, float w, float h0, float a, float b, float h, GroundLayer layer, Color32 tint, bool solid = true)
    {
        Vector3 U = new Vector3(f.u.x, 0f, f.u.y) * (a * 0.5f), W = new Vector3(f.w.x, 0f, f.w.y) * (b * 0.5f), c = f.P(u, w, h0), H = Vector3.up * h;
        Brick(f, c, U, W, H, layer, tint, solid);
    }

    static void Brick(Field f, Vector3 c, Vector3 U, Vector3 W, Vector3 H, GroundLayer layer, Color32 tint, bool solid)
    {
        var p = new[] { c - U - W, c + U - W, c + U + W, c - U + W, c - U - W + H, c + U - W + H, c + U + W + H, c - U + W + H };
        f.mesh.surface = SurfaceKind.None;
        foreach (var q in new[] { new[] { 0, 1, 5, 4 }, new[] { 1, 2, 6, 5 }, new[] { 2, 3, 7, 6 }, new[] { 3, 0, 4, 7 }, new[] { 4, 5, 6, 7 }, new[] { 0, 3, 2, 1 } })
        {
            Vector3 mid = (p[q[0]] + p[q[2]]) * 0.5f, n = Vector3.Cross(p[q[1]] - p[q[0]], p[q[3]] - p[q[0]]).normalized; if (Vector3.Dot(n, mid - (c + H * 0.5f)) < 0f) n = -n;
            f.mesh.Quad(Wall(p[q[0]], n, layer, tint), Wall(p[q[1]], n, layer, tint), Wall(p[q[2]], n, layer, tint), Wall(p[q[3]], n, layer, tint));
            if (solid) Hard(f.wallV, f.wallT, p[q[0]], p[q[1]], p[q[2]], p[q[3]], n);
        }
    }

    /// Vertex of an upright surface: the texture runs along the wall and up.
    static GV Wall(Vector3 p, Vector3 n, GroundLayer layer, Color32 tint)
    {
        var g = GroundBuilder.Flat(p, layer, tint, n); float t = GroundBuilder.Tile[(int)layer];
        if (Mathf.Abs(n.y) < 0.6f) g.uv = new Vector2((Mathf.Abs(n.x) > Mathf.Abs(n.z) ? p.z : p.x) / t, p.y / t);
        g.mode = 2;
        return g;
    }

    static void Hard(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n)
    {
        int i = v.Count; v.Add(a); v.Add(b); v.Add(c); v.Add(d);
        if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) >= 0f) t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 }); else t.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
    }

    static void Fence(Field f)
    {
        const float In = 3f; float a = f.halfU - In, lo = f.lowW + In, hi = f.highW - In; var c = GroundBuilder.Tint(1.02f);
        void Run(Vector2 p, Vector2 q)
        {
            int n = Mathf.Max(1, Mathf.RoundToInt((q - p).magnitude / 60f));
            for (int i = 0; i < n; i++)
            {
                Vector2 m = Vector2.Lerp(p, q, (i + 0.5f) / n); float len = (q - p).magnitude / n; bool along = Mathf.Abs(q.x - p.x) > 1f;
                Box(f, m.x, m.y, -0.1f, along ? len : 0.24f, along ? 0.24f : len, WallHeight, GroundLayer.Concrete, c);
            }
        }
        Run(new Vector2(-a, lo), new Vector2(a, lo)); Run(new Vector2(-a, lo), new Vector2(-a, hi)); Run(new Vector2(a, lo), new Vector2(a, hi));
        Run(new Vector2(-a, hi), new Vector2(-GateHalf, hi)); Run(new Vector2(GateHalf, hi), new Vector2(a, hi));
        foreach (float s in new[] { -1f, 1f }) Box(f, s * (GateHalf + 0.6f), hi, 0f, 1.2f, 1.2f, 6.2f, GroundLayer.Granite, GroundBuilder.Tint(0.9f));
        Box(f, 0f, hi, 6.2f, 2f * GateHalf + 2.4f, 1f, 1.9f, GroundLayer.Concrete, f.arch);
        Sign(f, f.sign, f.P(0f, hi + 0.53f, 7.15f), f.Face(0f, 1f), 11.5f, 1.44f); Sign(f, f.sign, f.P(0f, hi - 0.53f, 7.15f), f.Face(0f, -1f), 11.5f, 1.44f);
    }

    /// Lettering: a picture on a thin quad that looks to its forward side.
    static GameObject Sign(Field f, string pic, Vector3 at, Quaternion look, float wide, float high)
    {
        string png = $"{PlaneBuilder.Dir}/Signs/{pic}.png", path = $"{PlaneBuilder.Dir}/Materials/{pic}.mat";
        PlaneBuilder.Picture(png, true);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, path); }
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(png)); EditorUtility.SetDirty(m);
        const string q = PlaneBuilder.Dir + "/Meshes/Sign.asset";
        var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(q);
        if (!mesh)
        {
            // Seen from in front of it (forward side), left is +x.
            mesh = new Mesh { name = "Sign", vertices = new[] { new Vector3(0.5f, -0.5f), new Vector3(-0.5f, -0.5f), new Vector3(-0.5f, 0.5f), new Vector3(0.5f, 0.5f) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up }, triangles = new[] { 0, 2, 1, 0, 3, 2 } };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); AssetDatabase.CreateAsset(mesh, q);
        }
        var r = View(f.root, pic, mesh, m, Layers.Building, 0, false);
        r.transform.SetPositionAndRotation(at, look); r.transform.localScale = new Vector3(wide, high, 1f);
        return r.gameObject;
    }

    static GameObject House(Field f, string name, float u, float w, float lookU, float lookW)
    {
        var k = Prefab(name); if (k == null) return null;
        var g = (GameObject)PrefabUtility.InstantiatePrefab(k.prefab); g.transform.SetParent(f.root, false);
        g.transform.SetPositionAndRotation(f.P(u, w, -0.02f), f.Face(lookU, lookW));
        return g;
    }

    /// Tower with a glass cabin.
    static void Tower(Field f, float u, float w, float high, Color32 c)
    {
        Box(f, u, w, 0f, 12f, 10f, 4.2f, GroundLayer.Concrete, c); Box(f, u, w, 4.2f, 5.4f, 5.4f, high - 4.2f, GroundLayer.Concrete, c);
        Box(f, u, w, high, 9.5f, 9.5f, 0.7f, GroundLayer.Concrete, c); Box(f, u, w, high + 0.7f, 8f, 8f, 3f, GroundLayer.Granite, Dark);
        foreach (float a in new[] { -4f, 0f, 4f }) foreach (float s in new[] { -1f, 1f }) { Box(f, u + a, w + s * 4f, high + 0.7f, 0.22f, 0.22f, 3f, GroundLayer.Concrete, Line, false); Box(f, u + s * 4f, w + a, high + 0.7f, 0.22f, 0.22f, 3f, GroundLayer.Concrete, Line, false); }
        Box(f, u, w, high + 3.7f, 9.2f, 9.2f, 0.6f, GroundLayer.Concrete, c); Box(f, u, w, high + 4.3f, 0.25f, 0.25f, 6f, GroundLayer.Concrete, GroundBuilder.Tint(1.5f, 0.3f, 0.25f), false);
    }

    /// Round-topped shelter, open towards -w.
    static void Shelter(Field f, float u, float w, float half, float high, float deep)
    {
        const int N = 14; const float Thick = 0.9f;
        Vector3 Arc(int i, float r, float z) { float a = Mathf.PI * i / N; return f.P(u - Mathf.Cos(a) * (half + r), w + z, Mathf.Sin(a) * (high + r)); }
        Vector3 centre = f.P(u, w + deep * 0.5f);
        f.mesh.surface = SurfaceKind.None;
        for (int i = 0; i < N; i++)
        {
            foreach (bool outer in new[] { true, false })
            {
                float r = outer ? Thick : 0f; Vector3 a = Arc(i, r, 0f), b = Arc(i + 1, r, 0f), c = Arc(i + 1, r, deep), d = Arc(i, r, deep);
                Vector3 Side(Vector3 p) { Vector3 q = p - centre; q -= Vector3.Project(q, new Vector3(f.w.x, 0f, f.w.y)); q.y *= half / high; return (outer ? q : -q).normalized; }
                var tint = outer ? Olive : GroundBuilder.Tint(0.6f);
                f.mesh.Quad(Wall(a, Side(a), GroundLayer.Kerb, tint), Wall(b, Side(b), GroundLayer.Kerb, tint), Wall(c, Side(c), GroundLayer.Kerb, tint), Wall(d, Side(d), GroundLayer.Kerb, tint));
                Hard(f.wallV, f.wallT, a, b, c, d, Side((a + c) * 0.5f));
            }
            Vector3 front = -new Vector3(f.w.x, 0f, f.w.y);
            f.mesh.Quad(Wall(Arc(i, 0f, 0f), front, GroundLayer.Concrete, Olive), Wall(Arc(i + 1, 0f, 0f), front, GroundLayer.Concrete, Olive), Wall(Arc(i + 1, Thick, 0f), front, GroundLayer.Concrete, Olive), Wall(Arc(i, Thick, 0f), front, GroundLayer.Concrete, Olive));
            // back wall, seen from both sides
            foreach (float s in new[] { 1f, -1f })
            {
                Vector3 a = Arc(i, 0f, deep), b = Arc(i + 1, 0f, deep), a0 = new Vector3(a.x, f.level, a.z), b0 = new Vector3(b.x, f.level, b.z); var t = GroundBuilder.Tint(s > 0f ? 0.7f : 0.5f);
                f.mesh.Quad(Wall(a0, front * -s, GroundLayer.Concrete, t), Wall(b0, front * -s, GroundLayer.Concrete, t), Wall(b, front * -s, GroundLayer.Concrete, t), Wall(a, front * -s, GroundLayer.Concrete, t));
                Hard(f.wallV, f.wallT, a0, b0, b, a, front * -s);
            }
        }
    }

    // ------------------------------------------------------------------ what stands there
    static GameObject Plane(Field f, GameObject prefab, float u, float w, float lookU, float lookW, float stand)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab); g.transform.SetParent(f.root, false);
        g.transform.SetPositionAndRotation(f.P(u, w, stand), f.Face(lookU, lookW));
        return g;
    }

    [Serializable] class StandInfo { public float stand; }
    static float StandOf(string id) => JsonUtility.FromJson<StandInfo>(File.ReadAllText($"{PlaneBuilder.Dir}/Models/{id}.json")).stand;

    static void Airport(Field f, Dictionary<string, GameObject> planes)
    {
        House(f, "mall", -52f, 152f, 0f, 1f); House(f, "office_c", 48f, 152f, 0f, 1f);
        Sign(f, "sign_airport", f.P(-52f, 127.2f, 20f), f.Face(0f, -1f), 34f, 4.25f); Sign(f, "sign_airport", f.P(-52f, 176.8f, 20f), f.Face(0f, 1f), 34f, 4.25f);
        Box(f, -52f, 152f, 17.6f, 36f, 49.2f, 0.5f, GroundLayer.Concrete, GroundBuilder.Tint(0.9f), false);
        foreach (float s in new[] { 127.5f, 176.5f }) Box(f, -52f, s, 17.8f, 34.6f, 0.4f, 4.6f, GroundLayer.Concrete, GroundBuilder.Tint(0.3f, 0.6f, 0.9f), false);
        Box(f, -52f, 177.6f, 12.4f, 17f, 0.9f, 3f, GroundLayer.Concrete, GroundBuilder.Tint(0.25f, 0.5f, 0.75f), false); Sign(f, "sign_gates", f.P(-52f, 178.1f, 13.9f), f.Face(0f, 1f), 16.4f, 2.05f);     // over the name of the shopping centre
        Tower(f, 118f, 150f, 26f, GroundBuilder.Tint(1.25f));
        for (float u = -150f; u <= 151f; u += 60f) House(f, "lamp_double", u, 119f, 1f, 0f);
        for (float u = 20f; u < 92f; u += 10f) House(f, "pine", u, 180f, 0f, 1f);
        string[] ids = { "uzairways", "b787", "uzairways", "b787" }; var at = Stands(true);
        for (int i = 0; i < at.Length; i++)
        {
            if (!planes.TryGetValue(ids[i], out var p)) continue;
            // Nose to the terminal: whoever gets in is towed to the start of the runway first.
            var j = Plane(f, p, at[i], 62f, 0f, 1f, StandOf(ids[i])).GetComponent<Jet>(); if (!j) continue;
            j.towed = true; j.start = f.P(-512f, f.runway); j.startYaw = f.Face(1f, 0f).eulerAngles.y;
        }
    }

    static Jet[] AirBase(Field f, Dictionary<string, GameObject> planes)
    {
        string[] ids = { "j10", "su57", "f22", "f35" }; var at = Stands(false); var jets = new List<Jet>();
        for (int i = 0; i < at.Length; i++)
        {
            Shelter(f, at[i], 92f, 12.5f, 9f, 26f);
            string id = planes.ContainsKey(ids[i]) ? ids[i] : planes.ContainsKey("j10") ? "j10" : null; if (id == null) continue;      // until every model is there
            var g = Plane(f, planes[id], at[i], 64f, 0f, -1f, StandOf(id)); jets.Add(g.GetComponent<Jet>());
        }
        Tower(f, 158f, 70f, 19f, Olive);
        House(f, "office_c_b", 52f, 153f, 0f, 1f); House(f, "school_b", -58f, 153f, 0f, 1f);
        for (float u = -120f; u <= 121f; u += 60f) House(f, "lamp_double", u, 121f, 1f, 0f);
        for (float u = -170f; u < -100f; u += 9f) House(f, "poplar", u, 176f, 0f, 1f);
        Box(f, 0f, 148f, 0f, 0.3f, 0.3f, 0.01f, GroundLayer.Concrete, Line, false);
        foreach (float s in new[] { -1f, 1f }) Box(f, s * 11f, 183f, 0f, 3f, 3f, 2.8f, GroundLayer.Concrete, Olive);
        return jets.ToArray();
    }

    // ------------------------------------------------------------------ the way there
    /// From the ring road straight to the gate, over the earth bank that ends the city.
    static void Road(Field f, Scene scene, CityWorld world, List<int> hide)
    {
        // The outer edge of the ring road in front of the gate.
        var gate = f.At(0f, f.highW); float ring = float.MaxValue;
        foreach (var lane in net_(scene).lanes) for (int i = 0; i + 1 < lane.points.Length; i++)
        {
            Vector2 a = Plan2.XZ(lane.points[i]), b = Plan2.XZ(lane.points[i + 1]);
            float ua = Vector2.Dot(a - gate, f.u), ub = Vector2.Dot(b - gate, f.u); if (ua * ub > 0f || Mathf.Approximately(ua, ub)) continue;
            float d = Vector2.Dot(Vector2.Lerp(a, b, ua / (ua - ub)) - gate, f.w) - lane.width * 0.5f; if (d > 0f) ring = Mathf.Min(ring, d);
        }
        if (ring > 600f) { Debug.LogError("[Airfields] no ring road before " + f.name); return; }
        // Where the wall at the end of the world crosses.
        var walls = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshCollider>(true)).ToArray();
        var edge = walls.First(c => c.name == Jet.Border && !c.transform.IsChildOf(f.root.parent));
        float bankAt = ring * 0.75f, near = float.MaxValue;
        foreach (var v in edge.sharedMesh.vertices) { var q = Plan2.XZ(v) - gate; float su = Mathf.Abs(Vector2.Dot(q, f.u)), d = Vector2.Dot(q, f.w); if (d > 0f && d < ring && su < near) { near = su; bankAt = d; } }

        float Height(float d)                                                       // d = metres before the gate
        {
            float land = CityHeight.At(gate + f.w * d), s = ring - d;
            float h = land + Mathf.Lerp(0.03f, 0.22f, Mathf.Clamp01((s - 0.2f) / 1.5f));
            h = Mathf.Max(h, land + 2.55f * (1f - Plan2.Smooth(5f, 34f, Mathf.Abs(d - bankAt))));
            return Mathf.Lerp(h, Mathf.Max(h, f.level), 1f - Plan2.Smooth(Skirt + 4f, Skirt + 60f, d));
        }
        float[] col = { -7.4f, -5.35f, -5.2f, -0.07f, 0.07f, 5.2f, 5.35f, 7.4f };
        int rows = Mathf.CeilToInt((ring + 0.5f) / 3f); float step = (ring + 0.5f) / rows;
        Vector3 At(int r, float x) { float d = r * step; var q = gate + f.w * d + f.u * x; return new Vector3(q.x, r == 0 ? f.level : Height(d), q.y); }
        for (int r = 0; r < rows; r++)
        {
            bool verge = r * step < ring - 9f;                                       // at the ring only the driving part: no steps in the pavement
            for (int c = 0; c + 1 < col.Length; c++)
            {
                bool line = c == 1 || c == 5 || c == 3 && r % 3 == 0, side = c == 0 || c == 6;
                var layer = side ? GroundLayer.Gravel : line && verge ? GroundLayer.Concrete : GroundLayer.Asphalt; var tint = line && verge ? Line : GroundBuilder.Tint(0.95f);
                f.mesh.surface = side ? SurfaceKind.Gravel : SurfaceKind.Asphalt;
                GV V(int k, float x) { var g = GroundBuilder.Flat(At(k, x), layer, tint, Vector3.up); g.uv2 = new Vector2(x / 5.2f, 0f); g.wear = (byte)(layer == GroundLayer.Asphalt ? 130 : 0); return g; }
                f.mesh.Quad(V(r, col[c]), V(r, col[c + 1]), V(r + 1, col[c + 1]), V(r + 1, col[c]));
            }
            foreach (float s in new[] { -1f, 1f })
            {
                // grass slope down to the land
                GV Edge(int k) => GroundBuilder.Flat(At(k, s * 7.4f), GroundLayer.Grass, GroundBuilder.Tint(0.92f), Vector3.up);
                GV Foot(int k) { float d = k * step; var q = gate + f.w * d; float up = Mathf.Max(0f, Height(d) - CityHeight.At(q)); q += f.u * (s * (7.6f + 2.4f * up)); return GroundBuilder.Flat(CityHeight.On(q, -0.3f), GroundLayer.Grass, GroundBuilder.Tint(0.88f), Vector3.up); }
                f.mesh.surface = SurfaceKind.Grass; f.mesh.Quad(Edge(r), Edge(r + 1), Foot(r + 1), Foot(r));
                // concrete barrier, and above it an invisible wall: the land outside belongs to the planes
                if (r * step > ring - 7f) continue;
                Vector3 a = At(r, s * 6.7f), b = At(r + 1, s * 6.7f), along = (b - a) * 0.5f, across = new Vector3(f.u.x, 0f, f.u.y) * 0.17f;
                Brick(f, (a + b) * 0.5f - Vector3.up * 0.05f, along, across, Vector3.up * 0.85f, GroundLayer.Concrete, GroundBuilder.Tint(r % 4 == 0 ? 1.25f : 1.05f), true);
                Vector3 inward = new Vector3(f.u.x, 0f, f.u.y) * -s;
                Hard(f.edgeV, f.edgeT, a, b, b + Vector3.up * 14f, a + Vector3.up * 14f, inward); Hard(f.edgeV, f.edgeT, a, b, b + Vector3.up * 14f, a + Vector3.up * 14f, -inward);
            }
        }

        // Make way: rails, lamps and trees on the line of the road, and the wall at the end of the world.
        bool InWay(Vector3 p, float half) { var q = Plan2.XZ(p) - gate; float d = Vector2.Dot(q, f.w); return Mathf.Abs(Vector2.Dot(q, f.u)) < half && d < ring + 0.3f && d > -2f; }
        if (world && world.data) for (int i = 0; i < world.data.copies.Length; i++) if (InWay(world.data.copies[i].pos, 8.4f)) hide.Add(i);
        var cuts = AssetDatabase.LoadAssetAtPath<CityMeshes>(CutMeshes);
        if (!cuts) { cuts = ScriptableObject.CreateInstance<CityMeshes>(); AssetDatabase.CreateAsset(cuts, CutMeshes); }
        foreach (var c in walls)
        {
            if (!c || !c.sharedMesh || c.transform.IsChildOf(f.root.parent) || c != edge && c.name != "Props" && c.name != "Walls") continue;
            var b = c.sharedMesh.bounds; var mid = gate + f.w * (ring * 0.5f);
            if (Mathf.Abs(b.center.x - mid.x) > b.extents.x + ring || Mathf.Abs(b.center.z - mid.y) > b.extents.z + ring) continue;
            Sink(c, p => InWay(p, c == edge ? 14f : 8.4f), cuts);
        }
        AssetDatabase.SaveAssets();
    }

    static RoadNetwork net_(Scene s) => AssetDatabase.LoadAssetAtPath<RoadNetwork>(DataDir + "/Roads.asset");

    /// Moves the pieces of a collider whose middle lies in the way deep under the ground. The mesh keeps its order, Breakables counts on it.
    static void Sink(MeshCollider c, Func<Vector3, bool> away, CityMeshes file)
    {
        var m = c.sharedMesh; var v = m.vertices; var t = m.triangles; var up = Enumerable.Range(0, v.Length).ToArray();
        int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        for (int i = 0; i < t.Length; i += 3) { int a = Top(t[i]); up[Top(t[i + 1])] = a; up[Top(t[i + 2])] = a; }
        var groups = Enumerable.Range(0, v.Length).GroupBy(Top).Where(g => { Vector3 s = Vector3.zero; int n = 0; foreach (int i in g) { s += v[i]; n++; } return away(s / n); }).ToList();
        if (groups.Count == 0) return;
        foreach (var g in groups) foreach (int i in g) v[i].y -= 80f;
        string name = m.name.StartsWith("Cut ") ? m.name : "Cut " + m.name;
        var made = AssetDatabase.LoadAllAssetsAtPath(CutMeshes).OfType<Mesh>().FirstOrDefault(x => x.name == name);
        if (!made) { made = new Mesh { name = name }; AssetDatabase.AddObjectToAsset(made, file); file.count++; EditorUtility.SetDirty(file); }
        made.Clear(); made.indexFormat = m.indexFormat; made.vertices = v; made.triangles = t; made.RecalculateBounds(); EditorUtility.SetDirty(made);
        c.sharedMesh = made; EditorUtility.SetDirty(c);
        Debug.Log($"[Airfields] {c.transform.parent.name}/{c.name}: {groups.Count} pieces out of the way");
    }

    /// Names on the map.
    static void Places(RoadNetwork roads, Field port, Field fort, Field own)
    {
        var l = roads.pois.Where(p => p.type != PoiType.Airport && p.type != PoiType.AirBase && p.type != PoiType.Hangar).ToList();
        l.Add(new RoadNetwork.Poi { name = port.name, type = PoiType.Airport, pos = port.P(0f, 170f), yaw = 0f });
        l.Add(new RoadNetwork.Poi { name = fort.name, type = PoiType.AirBase, pos = fort.P(0f, 170f), yaw = 270f });
        l.Add(new RoadNetwork.Poi { name = own.name, type = PoiType.Hangar, pos = own.P(0f, own.highW - 20f), yaw = 90f });
        roads.pois = l.ToArray(); EditorUtility.SetDirty(roads);
    }
}
