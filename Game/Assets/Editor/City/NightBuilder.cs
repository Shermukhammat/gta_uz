using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// Makes the finished city ready for a day that passes. Finds every lamp, writes their light into a picture from above (LampMap.cs), makes one mesh of
/// their glowing heads and one of the big things that CityWorld does not draw itself (for the shadows of the sun map), and puts the object "Day" into the
/// game. Called by GameBuilder.BuildScene when everything else stands, so new stations and fields bring their lamps along. Its files are not in git.
public static partial class CityBuilder
{
    const string LightPicture = TexDir + "/LampMap.png", NearPicture = TexDir + "/LampNear.png";
    static readonly List<Field> fields = new List<Field>();                          // airport, base and hangar, filled by AddAirfields

    public static DayLight AddDay(Transform game, Scene scene, RoadNetwork roads, Camera cam)
    {
        Physics.SyncTransforms();
        var world = Object.FindAnyObjectByType<CityWorld>(FindObjectsInactive.Include);
        var file = MeshFile("Night");

        // ---- lamps
        var map = new LampMap();
        if (world && world.data)
        {
            var gone = new HashSet<int>(game.GetComponentsInChildren<RoadGap>(true).SelectMany(g => g.copies));
            for (int i = 0; i < world.data.copies.Length; i++) if (!gone.Contains(i)) { var c = world.data.copies[i]; map.Add(world.data.models[c.model].name, c.pos, c.yaw); }
            foreach (var l in world.landmarks) if (l) map.Add(l.name, l.transform.position, l.transform.eulerAngles.y);
        }
        foreach (var t in game.GetComponentsInChildren<Transform>(true)) if (t.name == ThiefHouse || PrefabUtility.IsAnyPrefabInstanceRoot(t.gameObject)) map.Add(t.name, t.position, t.eulerAngles.y);
        int streets = map.heads.Count;
        foreach (var f in fields) FieldLamps(map, f);
        HallLamps(map, game.GetComponentInChildren<Hangar>(true));
        foreach (var t in game.GetComponentsInChildren<BoxCollider>(true)) if (t.name == "Post") PostLamp(map, t);
        foreach (var p in roads.pois)
            if (p.type == PoiType.Repair || p.type == PoiType.CarDealer || p.type == PoiType.GunShop || p.type == PoiType.Police || p.type == PoiType.Hospital) { var d = Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward; map.Spot(Plan2.XZ(p.pos + d * 2f), 7.5f, LampMap.Shop * 0.55f); }

        SavePng(map.Picture(Heights()), LampMap.Size, LightPicture);
        // The height of the ground stands in it too, so it gets the finest blocks.
        Texture(LightPicture, ti => { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.anisoLevel = 0; }, LampMap.Size, TextureImporterFormat.ASTC_4x4, true);
        SavePng(map.Nearest(), LampMap.NearSize, NearPicture);
        Texture(NearPicture, ti => { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.anisoLevel = 0; ti.filterMode = FilterMode.Point; ti.textureCompression = TextureImporterCompression.Uncompressed; }, LampMap.NearSize, TextureImporterFormat.RGBA32, true);

        // ---- the object that lets the day pass
        var day = new GameObject("Day").AddComponent<DayLight>(); day.transform.SetParent(game, false);
        var glow = Mat("LampGlow", "UZ/LampGlow");
        day.lamps = View(day.transform, "Street lamps", Keep(file, Heads(map.heads)), glow, Layers.Prop, 0, false); day.lamps.enabled = false;       // in the scene view it is afternoon
        day.lampMap = AssetDatabase.LoadAssetAtPath<Texture2D>(LightPicture); day.lampNear = AssetDatabase.LoadAssetAtPath<Texture2D>(NearPicture);
        day.lampRect = new Vector4(LampMap.From, LampMap.From, 1f / LampMap.Width, 1f / LampMap.Width);
        day.sun = Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional && l.name == "Sun");
        day.look = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(v => v.isGlobal && v.name == "Look");
        day.sky = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/Sky.mat"); day.cam = cam;
        if (!day.sun || !day.look || !day.sky || !day.lampMap || !day.lampNear) Debug.LogError("[Night] sun, look, sky or lamp map missing");

        var sun = day.gameObject.AddComponent<SunMap>(); day.map = sun;
        sun.world = world; sun.solid = Mat("SunMap", "UZ/SunMap"); sun.others = Keep(file, BigThings(world, game));
        var cars = day.gameObject.AddComponent<CarLights>(); cars.glow = glow; cars.pool = Mat("LightPool", "UZ/LightPool"); cars.cam = cam;
        foreach (var m in new[] { glow, sun.solid, cars.pool }) EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Night] {streets} street lamps and {map.heads.Count - streets} others, brightest {map.light.Max():F2}, {sun.others.GetIndexCount(0) / 3} triangles of big things");
        return day;
    }

    /// Height of the ground seen from above, every 6.6 metres, smooth in between.
    static Func<float, float, float> Heights()
    {
        const int N = 512; float step = LampMap.Width / N; var h = new float[(N + 1) * (N + 1)];
        for (int z = 0; z <= N; z++) for (int x = 0; x <= N; x++)
        {
            var q = new Vector2(LampMap.From + x * step, LampMap.From + z * step);
            h[z * (N + 1) + x] = Physics.Raycast(new Vector3(q.x, 120f, q.y), Vector3.down, out var hit, 200f, 1 << Layers.Ground, QueryTriggerInteraction.Ignore) ? hit.point.y : CityHeight.At(q);
        }
        return (x, z) =>
        {
            float u = Mathf.Clamp((x - LampMap.From) / step, 0f, N - 0.001f), v = Mathf.Clamp((z - LampMap.From) / step, 0f, N - 0.001f); int i = (int)u, k = (int)v, o = k * (N + 1) + i;
            return Mathf.Lerp(Mathf.Lerp(h[o], h[o + 1], u - i), Mathf.Lerp(h[o + N + 1], h[o + N + 2], u - i), v - k);
        };
    }

    // ------------------------------------------------------------------ lamps that are not in the kit
    static readonly Color Green = new Color(0.03f, 1f, 0.25f), Blue = new Color(0.05f, 0.16f, 1f);

    /// Runway with white edges and green ends, blue taxiways, lit stands and gate.
    static void FieldLamps(LampMap m, Field f)
    {
        bool own = f.halfU < 500f, port = f.sign == "sign_airport"; float half = own ? 15f : 22.5f, far = own ? 450f : 550f, R = f.runway;
        void Low(float u, float w, Color c, float size) => m.heads.Add(new LampMap.Head { at = f.P(u, w, 0.38f), color = c, size = size, apart = true });
        foreach (float s in new[] { -1f, 1f })
        {
            for (float u = -far; u <= far + 1f; u += 50f) { Low(u, R + s * (half + 1.3f), LampMap.White, 0.2f); m.Spot(f.At(u, R + s * half), 4f, LampMap.White * 0.16f); }
            for (float w = -half; w <= half + 0.1f; w += half / 5f) Low(s * (far + 2.5f), R + w, Green, 0.2f);
            if (!own) for (float u = -540f; u <= 541f; u += 45f) Low(u, s * 10.8f, Blue, 0.15f);
        }
        if (own) for (float u = -48f; u <= 48.1f; u += 16f) Low(u, R + 19.2f, Blue, 0.15f);
        else foreach (float c in Stands(port)) m.Spot(f.At(c, port ? 52f : 66f), port ? 34f : 19f, LampMap.White * 0.5f);
        m.Spot(f.At(0f, f.highW - 3f), 12f, LampMap.Warm * 0.7f);
        if (port) m.heads.Add(new LampMap.Head { at = f.P(118f, 150f, 36.4f), color = LampMap.Red, size = 0.45f, apart = true });
        else if (!own) m.heads.Add(new LampMap.Head { at = f.P(158f, 70f, 29.4f), color = LampMap.Red, size = 0.45f, apart = true });
    }

    static void HallLamps(LampMap m, Hangar hangar)
    {
        if (!hangar) return;
        var t = hangar.transform; Vector3 P(float x, float y, float z) => t.TransformPoint(new Vector3(x, y, z));
        foreach (float x in new[] { -24.75f, -8.25f, 8.25f, 24.75f }) foreach (float z in new[] { -8f, 7f }) m.Spot(Plan2.XZ(P(x, 0f, z)), 13f, LampMap.White * 0.5f);
        foreach (float x in new[] { -16.5f, 0f, 16.5f, 32f }) { m.heads.Add(new LampMap.Head { at = P(x, 8.95f, 16.35f), color = LampMap.White, size = 0.28f }); m.Spot(Plan2.XZ(P(x, 0f, 24f)), 15f, LampMap.White * 0.5f); }
        m.heads.Add(new LampMap.Head { at = P(-22.4f, 4.75f, -16.3f), color = LampMap.Warm, size = 0.2f, apart = true }); m.Spot(Plan2.XZ(P(-22.4f, 0f, -20f)), 10f, LampMap.Warm * 0.8f);
        m.heads.Add(new LampMap.Head { at = P(0f, 3.1f, -16.35f), color = LampMap.Warm, size = 0.16f, apart = true }); m.Spot(Plan2.XZ(P(0f, 0f, -19f)), 8f, LampMap.Warm * 0.7f);
    }

    /// A charging post lights its place; its screen glows turquoise.
    static void PostLamp(LampMap m, BoxCollider box)
    {
        var t = box.transform; bool totem = box.size.y > 3f;
        m.heads.Add(new LampMap.Head { at = t.TransformPoint(new Vector3(0f, totem ? 3.1f : 1.62f, box.size.z * 0.5f)), color = new Color(0.10f, 1f, 0.86f), size = totem ? 0.16f : 0.09f, apart = true });
        m.Spot(Plan2.XZ(t.TransformPoint(new Vector3(0f, 0f, 1.6f))), 4.2f, LampMap.White * 0.5f);
    }

    // ------------------------------------------------------------------ meshes
    struct GlowVertex { public Vector3 at; public Color32 color; public Vector2 corner; }

    /// Four corners in the same place for every lamp, the shader draws them apart. Colour = root, a = half width / 4 m.
    static Mesh Heads(List<LampMap.Head> heads)
    {
        var v = new GlowVertex[heads.Count * 4]; var t = new int[heads.Count * 6];
        for (int i = 0; i < heads.Count; i++)
        {
            byte B(float c) => B8(Mathf.Sqrt(Mathf.Clamp01(c)));
            var h = heads[i]; var g = new GlowVertex { at = h.at, color = new Color32(B(h.color.r), B(h.color.g), B(h.color.b), B8(h.size / 4f)) };
            for (int k = 0; k < 4; k++) { g.corner = new Vector2(k == 1 || k == 2 ? 1f : -1f, k > 1 ? 1f : -1f); v[i * 4 + k] = g; }
            foreach (var (n, k) in new[] { (0, 0), (1, 1), (2, 2), (3, 0), (4, 2), (5, 3) }) t[i * 6 + n] = i * 4 + k;
        }
        var m = new Mesh { name = "Lamp heads", indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertexBufferParams(v.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        m.SetVertexBufferData(v, 0, 0, v.Length); m.SetIndices(t, MeshTopology.Triangles, 0, false);
        m.RecalculateBounds(); var b = m.bounds; b.Expand(20f); m.bounds = b;
        return m;
    }

    /// Famous buildings, home, hangar, airport, gas stations and the overpass, as simple as they are far away.
    static Mesh BigThings(CityWorld world, Transform game)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        void Put(Raw r, Matrix4x4 at, int indices, Func<Vector3, bool> high)
        {
            var map = new Dictionary<int, int>(); var p = new Vector3[3];
            for (int i = 0; i + 2 < indices; i += 3)
            {
                for (int k = 0; k < 3; k++) p[k] = at.MultiplyPoint3x4(r.v[r.t[i + k]]);
                if (high != null && !(high(p[0]) || high(p[1]) || high(p[2]))) continue;
                for (int k = 0; k < 3; k++) { int o = r.t[i + k]; if (!map.TryGetValue(o, out int n)) { map[o] = n = v.Count; v.Add(p[k]); } t.Add(n); }
            }
        }
        void Last(GameObject g)                                                       // the simplest of its levels
        {
            var group = g ? g.GetComponentInChildren<LODGroup>(true) : null; if (!group) return;
            foreach (var r in group.GetLODs().Last(l => l.renderers.Any(x => x)).renderers) { var f = r ? r.GetComponent<MeshFilter>() : null; if (f && f.sharedMesh) { var m = Read(f.sharedMesh); Put(m, f.transform.localToWorldMatrix, m.t.Length, null); } }
        }
        var big = new[] { "mall", "office_", "school_", "fuel_station" };
        if (world) foreach (var l in world.landmarks) Last(l);
        foreach (var x in game.GetComponentsInChildren<Transform>(true)) if (x.name == "Shell" || big.Any(b => x.name.StartsWith(b)) && PrefabUtility.IsAnyPrefabInstanceRoot(x.gameObject)) Last(x.gameObject);
        // towers, shelters and walls of the fields stand in the same mesh as their ground
        foreach (var f in fields) foreach (var g in f.root.GetComponentsInChildren<MeshFilter>(true)) if (g.name == f.name + " ground") { var r = Read(g.sharedMesh); Put(r, Matrix4x4.identity, r.t.Length, p => p.y > f.level + 1.2f); }
        // the overpass: ground that is high above the ground. The last part of a sector's mesh is the whole sector once more.
        if (world && world.data) foreach (var s in world.data.sectors)
        {
            if (!s.ground || !world.data.chunks.Any(c => c.groundShadow && c.min.x >= s.min.x - 1f && c.min.y >= s.min.y - 1f && c.max.x <= s.max.x + 1f && c.max.y <= s.max.y + 1f)) continue;
            var r = Read(s.ground); Put(r, Matrix4x4.identity, s.ground.subMeshCount > 4 ? r.t.Length / 2 : r.t.Length, p => p.y > CityHeight.At(new Vector2(p.x, p.z)) + 2f);
        }
        raws.Clear();
        var mesh = SimpleMesh("Big things", v, t); mesh.Optimize();
        return mesh;
    }
}
