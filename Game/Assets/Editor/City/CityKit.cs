using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Turns kit prefabs into data for the city renderer: detail levels, merged far meshes and colliders per chunk.
public static partial class CityBuilder
{
    const string KitDir = "Assets/Kit";

    class KitPrefab
    {
        public string name;
        public KitItem item;
        public GameObject prefab;
        public CityData.Level[] levels;
        public Bounds bounds;
        public readonly List<KeyValuePair<Mesh, Material>> far = new List<KeyValuePair<Mesh, Material>>();     // last level
        public readonly List<Vector3> solidV = new List<Vector3>(); public readonly List<int> solidT = new List<int>();
        public int solidLayer = Layers.Building;
        public int index = -1;
    }

    /// Switch distances in metres from the surface: full, middle; end 0 = drawn as far as its chunk draws copies.
    static void Distances(string category, string name, out float d0, out float d1, out float end, out bool shadow)
    {
        shadow = true; end = 0f;
        switch (category)
        {
            case "tree": d0 = 13f; d1 = 52f; return;
            case "bush": d0 = 7f; d1 = 22f; end = 85f; shadow = false; return;
            case "hedge": d0 = 9f; d1 = 30f; end = 150f; shadow = false; return;
            case "green": d0 = 9f; d1 = 28f; end = 90f; shadow = false; return;
            case "bench": case "bin": case "bollard": d0 = 9f; d1 = 26f; end = name == "container_bins" ? 120f : 62f; return;
            case "sign": d0 = 12f; d1 = 30f; end = 95f; return;
            case "signal": d0 = 16f; d1 = 45f; end = 150f; return;
            case "lamp": d0 = 20f; d1 = 60f; end = 320f; return;
            case "pole": d0 = 16f; d1 = 50f; end = 180f; return;
            case "fence": d0 = 12f; d1 = 36f; end = 120f; shadow = name != "guardrail_4m"; return;
            case "wall": case "mahalla": d0 = 24f; d1 = 70f; return;
            case "bus_stop": case "kiosk": case "stall": case "fountain": d0 = 20f; d1 = 60f; end = 240f; return;
            case "billboard": case "metro": d0 = 20f; d1 = 60f; end = 320f; return;
            default: d0 = 42f; d1 = 105f; return;
        }
    }

    static KitPrefab ReadPrefab(string name)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{KitDir}/Prefabs/{name}.prefab");
        if (!go) { Debug.LogError("[City] kit prefab missing: " + name); return null; }
        var k = new KitPrefab { name = name, prefab = go, item = kit[name] };
        Distances(k.item.category, name, out float d0, out float d1, out _, out _);
        var lg = go.GetComponent<LODGroup>();
        var lods = lg ? lg.GetLODs() : new[] { new LOD(0.01f, go.GetComponentsInChildren<Renderer>()) };
        var levels = new List<CityData.Level>();
        bool first = true;
        for (int i = 0; i < lods.Length; i++)
        {
            var parts = new List<CityData.Part>();
            foreach (var r in lods[i].renderers)
            {
                var f = r ? r.GetComponent<MeshFilter>() : null;
                if (!f || !f.sharedMesh || r.GetComponentInParent<TrafficLightHead>() is TrafficLightHead h && h.lamps == r) continue;
                var mats = r.sharedMaterials;
                for (int s = 0; s < f.sharedMesh.subMeshCount; s++) parts.Add(new CityData.Part { mesh = f.sharedMesh, subMesh = s, material = mats[Mathf.Min(s, mats.Length - 1)] });
                var b = f.sharedMesh.bounds; if (first) { k.bounds = b; first = false; } else k.bounds.Encapsulate(b);
                if (r.transform.localPosition != Vector3.zero && r.transform != go.transform) Debug.LogWarning($"[City] {name}: {r.name} is not at the origin");
            }
            levels.Add(new CityData.Level { parts = parts.ToArray(), until = i == 0 ? d0 : i == 1 ? d1 : 1e6f });
        }
        levels[levels.Count - 1].until = 1e6f;
        foreach (var p in levels[levels.Count - 1].parts) k.far.Add(new KeyValuePair<Mesh, Material>(p.mesh, p.material));
        // A level that saves little is only one more draw call: walls, hedges, stalls and signs get by with one or two.
        long Tris(CityData.Level l) { long n = 0; foreach (var p in l.parts) n += p.mesh.GetIndexCount(p.subMesh) / 3; return n; }
        for (int i = 1; i < levels.Count;)
            if (Tris(levels[i - 1]) < 40 || Tris(levels[i]) > Tris(levels[i - 1]) * 0.66f) { levels[i - 1].until = levels[i].until; levels.RemoveAt(i); } else i++;
        k.levels = levels.ToArray();
        ReadColliders(k);
        return k;
    }

    static readonly int[] BoxTris = { 0, 1, 2, 0, 2, 3, 4, 6, 5, 4, 7, 6, 0, 4, 5, 0, 5, 1, 1, 5, 6, 1, 6, 2, 2, 6, 7, 2, 7, 3, 3, 7, 4, 3, 4, 0 };

    static void ReadColliders(KitPrefab k)
    {
        // Soft green things never stop a car.
        if (k.item.category == "bush" || k.item.category == "hedge" || k.item.category == "green") return;
        foreach (var c in k.prefab.GetComponentsInChildren<Collider>(true))
        {
            k.solidLayer = c.gameObject.layer == Layers.Prop ? Layers.Prop : Layers.Building;
            var m = k.prefab.transform.worldToLocalMatrix * c.transform.localToWorldMatrix;
            int n = k.solidV.Count;
            if (c is BoxCollider b)
            {
                Vector3 e = b.size * 0.5f;
                foreach (var s in new[] { new Vector3(-1, -1, -1), new Vector3(1, -1, -1), new Vector3(1, 1, -1), new Vector3(-1, 1, -1), new Vector3(-1, -1, 1), new Vector3(1, -1, 1), new Vector3(1, 1, 1), new Vector3(-1, 1, 1) })
                    k.solidV.Add(m.MultiplyPoint3x4(b.center + Vector3.Scale(s, e)));
                // corners 0..3 back, 4..7 front; triangles look outwards
                foreach (int t in new[] { 0, 3, 2, 0, 2, 1, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 3, 7, 6, 3, 6, 2, 0, 4, 7, 0, 7, 3, 1, 2, 6, 1, 6, 5 }) k.solidT.Add(n + t);
            }
            else if (c is CapsuleCollider cap)
            {
                float r = cap.radius, h = Mathf.Min(cap.height, 3.2f), y0 = cap.center.y - cap.height * 0.5f - 0.2f;
                const int S = 6;
                for (int i = 0; i < S; i++) { float a = i * Mathf.PI * 2f / S; foreach (float y in new[] { y0, y0 + h }) k.solidV.Add(m.MultiplyPoint3x4(new Vector3(cap.center.x + Mathf.Cos(a) * r, y, cap.center.z + Mathf.Sin(a) * r))); }
                for (int i = 0; i < S; i++) { int a = n + i * 2, b2 = n + (i + 1) % S * 2; k.solidT.AddRange(new[] { a, a + 1, b2 + 1, a, b2 + 1, b2 }); }
                for (int i = 1; i + 1 < S; i++) k.solidT.AddRange(new[] { n + 1, n + (i + 1) * 2 + 1, n + i * 2 + 1 });
            }
            else if (c is MeshCollider mc && mc.sharedMesh)
            {
                foreach (var v in mc.sharedMesh.vertices) k.solidV.Add(m.MultiplyPoint3x4(v));
                foreach (int t in mc.sharedMesh.triangles) k.solidT.Add(n + t);
            }
        }
    }

    // ---------------------------------------------------------------- data for the renderer
    static readonly Dictionary<string, KitPrefab> prefabs = new Dictionary<string, KitPrefab>();

    static KitPrefab Prefab(string name)
    {
        if (!prefabs.TryGetValue(name, out var k)) prefabs[name] = k = ReadPrefab(name);
        return k;
    }

    static readonly List<Piece> mirrored = new List<Piece>();

    static CityData MakeData()
    {
        prefabs.Clear();
        string path = DataDir + "/City.asset";
        var data = AssetDatabase.LoadAssetAtPath<CityData>(path);
        if (!data) { data = ScriptableObject.CreateInstance<CityData>(); AssetDatabase.CreateAsset(data, path); }
        var models = new List<CityData.Model>(); mirrored.Clear();
        var per = new Dictionary<int, List<CityData.Copy>>();
        foreach (var q in layout.pieces)
        {
            if (q.own) continue;
            var k = Prefab(q.kit);
            if (k == null) continue;
            if (k.index < 0)
            {
                k.index = models.Count;
                Distances(k.item.category, k.name, out _, out _, out float end, out bool shadow);
                models.Add(new CityData.Model { name = k.name, levels = k.levels, centre = k.bounds.center, radius = k.bounds.extents.magnitude, end = end, shadow = shadow, leaves = k.item.category == "tree" || k.item.category == "bush" });
            }
            int cx = GroundBuilder.Cell(q.p.x), cz = GroundBuilder.Cell(q.p.y), id = cz * GroundBuilder.Cells + cx;
            if (!per.TryGetValue(id, out var l)) per[id] = l = new List<CityData.Copy>();
            if (q.flip) { mirrored.Add(q); continue; }          // instances cannot be mirrored
            l.Add(new CityData.Copy { pos = new Vector3(q.p.x, q.y, q.p.y), yaw = q.yaw, scale = q.scale, model = (short)k.index });
        }
        // one entry per square that has ground or things on it
        var copies = new List<CityData.Copy>(); var chunks = new List<CityData.Chunk>();
        for (int z = 0; z < GroundBuilder.Cells; z++)
            for (int x = 0; x < GroundBuilder.Cells; x++)
            {
                per.TryGetValue(z * GroundBuilder.Cells + x, out var l);
                if (l == null && ground.chunks[x, z] == null) continue;
                Vector2 min = new Vector2(GroundBuilder.Origin + x * GroundBuilder.Size, GroundBuilder.Origin + z * GroundBuilder.Size);
                var ch = new CityData.Chunk { x = x, z = z, min = min, max = min + Vector2.one * GroundBuilder.Size, first = copies.Count, count = l != null ? l.Count : 0 };
                if (l != null)
                {
                    // things that are also drawn further away come first
                    bool Tall(CityData.Copy c) => DrawsOf(kit[models[c.model].name]) == Draws.Middle;
                    l.Sort((a, b) => Tall(a) != Tall(b) ? (Tall(a) ? -1 : 1) : a.model != b.model ? a.model.CompareTo(b.model) : a.pos.x != b.pos.x ? a.pos.x.CompareTo(b.pos.x) : a.pos.z.CompareTo(b.pos.z));
                    ch.tall = l.FindAll(Tall).Count; copies.AddRange(l);
                }
                chunks.Add(ch);
            }
        data.size = GroundBuilder.Size; data.models = models.ToArray(); data.copies = copies.ToArray(); data.chunks = chunks.ToArray();
        data.seen = new byte[0];
        EditorUtility.SetDirty(data);
        Debug.Log($"[City] {data.copies.Length} copies of {data.models.Length} kit pieces in {data.chunks.Length} chunks");
        return data;
    }

    // ---------------------------------------------------------------- merged meshes per chunk
    static Matrix4x4 Place(Piece q) => Matrix4x4.TRS(new Vector3(q.p.x, q.y, q.p.y), Quaternion.Euler(0f, q.yaw, 0f), new Vector3(q.flip ? -q.scale : q.scale, q.scale, q.scale));

    static List<Piece>[,] ByChunk()
    {
        var r = new List<Piece>[GroundBuilder.Cells, GroundBuilder.Cells];
        foreach (var q in layout.pieces)
        {
            int x = GroundBuilder.Cell(q.p.x), z = GroundBuilder.Cell(q.p.y);
            (r[x, z] ?? (r[x, z] = new List<Piece>())).Add(q);
        }
        return r;
    }

    class Raw { public Vector3[] v, n; public Color32[] c; public Vector2[] uv; public int[] t; }
    static readonly Dictionary<Mesh, Raw> raws = new Dictionary<Mesh, Raw>();
    static Raw Read(Mesh m)
    {
        if (raws.TryGetValue(m, out var r)) return r;
        using (var d = MeshUtility.AcquireReadOnlyMeshData(m))
        {
            var a = d[0]; int n = a.vertexCount;
            using (var v = new Unity.Collections.NativeArray<Vector3>(n, Unity.Collections.Allocator.Temp))
            {
                r = new Raw();
                a.GetVertices(v); r.v = v.ToArray();
                if (a.HasVertexAttribute(VertexAttribute.Normal)) { a.GetNormals(v); r.n = v.ToArray(); } else { r.n = new Vector3[n]; for (int i = 0; i < n; i++) r.n[i] = Vector3.up; }
            }
            r.c = new Color32[n]; r.uv = new Vector2[n];
            if (a.HasVertexAttribute(VertexAttribute.Color)) using (var c = new Unity.Collections.NativeArray<Color32>(n, Unity.Collections.Allocator.Temp)) { a.GetColors(c); r.c = c.ToArray(); } else for (int i = 0; i < n; i++) r.c[i] = new Color32(255, 255, 255, 255);
            if (a.HasVertexAttribute(VertexAttribute.TexCoord0)) using (var u = new Unity.Collections.NativeArray<Vector2>(n, Unity.Collections.Allocator.Temp)) { a.GetUVs(0, u); r.uv = u.ToArray(); }
            var t = new List<int>();
            for (int s = 0; s < a.subMeshCount; s++) { var sm = a.GetSubMesh(s); using (var ix = new Unity.Collections.NativeArray<int>(sm.indexCount, Unity.Collections.Allocator.Temp)) { a.GetIndices(ix, s); t.AddRange(ix.ToArray()); } }
            r.t = t.ToArray();
        }
        raws[m] = r;
        return r;
    }

    /// Walls and trunks of a chunk as one collider mesh per layer.
    static void Solids(List<Piece> list, int layer, List<Vector3> v, List<int> t)
    {
        foreach (var q in list)
        {
            if (q.own) continue;
            var k = Prefab(q.kit); if (k == null || k.solidLayer != layer || k.solidV.Count == 0) continue;
            var m = Place(q); int n = v.Count;
            foreach (var p in k.solidV) v.Add(m.MultiplyPoint3x4(p));
            foreach (int i in k.solidT) t.Add(n + i);
        }
    }
}
