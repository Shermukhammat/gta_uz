using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Builds the whole city kit from Assets/Kit/Models, Assets/Kit/Textures and Assets/Kit/kit_table.json:
/// materials, mesh assets, prefabs with LODs and colliders, and kit.json for the city generator.
public static class KitBuilder
{
    const string Root = KitAssets.Root;

    [MenuItem("UZ Drive/Kit/Build all")]
    public static void BuildAll()
    {
        var t0 = DateTime.Now;
        AssetDatabase.Refresh();
        var mats = KitAssets.Build();
        var table = JsonUtility.FromJson<KitList>(File.ReadAllText($"{Root}/kit_table.json"));
        Directory.CreateDirectory($"{Root}/Meshes"); Directory.CreateDirectory($"{Root}/Prefabs");
        AssetDatabase.Refresh();

        var list = new List<KitPublicItem>();
        var lods = new Dictionary<string, (Mesh[] m, KitMeshFile.Lod[] d)>();
        AssetDatabase.StartAssetEditing();
        try { foreach (var p in table.items) lods[p.name] = Meshes(p); }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.SaveAssets();
        foreach (var p in table.items)
        {
            try
            {
                Prefab(p, lods[p.name].m, lods[p.name].d, mats);
                list.Add(new KitPublicItem { name = p.name, category = p.category, size = p.size.Select(v => Math.Round(v, 2)).ToArray(), weight = Math.Round(p.weight, 2), zones = p.zones, pivot = p.pivot, tris = lods[p.name].d.Select(l => l.TriCount).ToArray() });
            }
            catch (Exception e) { Debug.LogError($"[Kit] {p.name}: {e}"); }
        }
        Clean(table);
        File.WriteAllText($"{Root}/kit.json", JsonUtility.ToJson(new KitPublic { items = list.ToArray() }, true));
        AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
        Debug.Log($"[Kit] {list.Count} pieces, {list.Sum(i => i.tris[0])} triangles in LOD0, {(DateTime.Now - t0).TotalSeconds:0} s");
    }

    /// Removes generated meshes, prefabs and models of pieces that are no longer in the table, and the first stand-in atlas.
    static void Clean(KitList table)
    {
        var names = new HashSet<string>(table.items.Select(i => i.name));
        foreach (var f in Directory.GetFiles($"{Root}/Prefabs", "*.prefab")) if (!names.Contains(Path.GetFileNameWithoutExtension(f))) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        foreach (var f in Directory.GetFiles($"{Root}/Models", "*.bytes")) if (!names.Contains(Path.GetFileNameWithoutExtension(f))) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        foreach (var f in Directory.GetFiles($"{Root}/Meshes", "*.asset"))
        {
            string n = Path.GetFileNameWithoutExtension(f); int cut = n.LastIndexOf('_');
            if (cut < 0 || !names.Contains(n.Substring(0, cut))) AssetDatabase.DeleteAsset(f.Replace('\\', '/'));
        }
        foreach (var f in new[] { "Textures/Kit_temp_A.png", "Textures/Kit_temp_N.png", "Textures/Kit_green_N.png", "Materials/Kit_temp.mat", "Materials/Kit_bark.mat", "Materials/Kit_shops.mat" }) if (File.Exists($"{Root}/{f}")) AssetDatabase.DeleteAsset($"{Root}/{f}");
    }

    static (Mesh[], KitMeshFile.Lod[]) Meshes(KitPiece p)
    {
        var data = KitMeshFile.Read($"{Root}/Models/{p.name}.bytes");
        var res = new Mesh[data.Length];
        for (int i = 0; i < data.Length; i++)
        {
            string path = $"{Root}/Meshes/{p.name}_LOD{i}.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool fresh = !m;
            if (fresh) m = new Mesh();
            m.name = $"{p.name}_LOD{i}";
            KitMeshFile.Fill(m, data[i]);
            if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            res[i] = m;
        }
        return (res, data);
    }

    static void Prefab(KitPiece p, Mesh[] meshes, KitMeshFile.Lod[] data, Dictionary<string, Material> mats)
    {
        var root = new GameObject(p.name) { layer = p.layer };
        try
        {
            var lods = new List<LOD>();
            Renderer lamps = null;
            var box = new Bounds();
            for (int i = 0; i < meshes.Length; i++)
            {
                // The signal lamps are a part of their own: they are recoloured at run time and stay in every LOD.
                int lampSub = Array.IndexOf(data[i].mats, "lamp");
                if (lampSub >= 0 && !lamps) lamps = Part(root, "Lamps", SubMesh(p.name, data[i], lampSub), new[] { mats["lamp"] }, false);
                if (lampSub >= 0) KitMeshFile.Fill(meshes[i], Without(data[i], lampSub));
                var r = Part(root, "LOD" + i, meshes[i], data[i].mats.Where(m => m != "lamp").Select(m => mats[m]).ToArray(), p.castShadow);
                if (i == 0) box = meshes[0].bounds; else box.Encapsulate(meshes[i].bounds);
                lods.Add(new LOD(0.01f, lamps ? new[] { r, lamps } : new[] { r }));
            }
            var g = root.AddComponent<LODGroup>();
            // LODGroup.size still answers 1 right after RecalculateBounds in a batch build, so the size is set from the meshes.
            float size = Mathf.Max(box.size.x, box.size.y, box.size.z);
            g.SetLODs(lods.ToArray());
            for (int i = 0; i < lods.Count; i++)
            {
                // Distance to a share of the picture height, for a 60 degree camera.
                float d = p.far != null && i < p.far.Length ? p.far[i] : 200f;
                lods[i] = new LOD(Mathf.Clamp(size / (1.1547f * d), 0.001f * (lods.Count - i), 0.98f - 0.02f * i), lods[i].renderers);
            }
            g.SetLODs(lods.ToArray());
            g.localReferencePoint = box.center; g.size = size;
            Colliders(root, p);
            if (p.points != null)
                foreach (var q in p.points)
                {
                    var t = new GameObject(q.name) { layer = p.layer }.transform;
                    t.SetParent(root.transform, false);
                    t.localPosition = V(q.p); t.localRotation = Quaternion.Euler(0f, q.yaw, 0f);
                }
            if (!string.IsNullOrEmpty(p.signal))
            {
                var h = root.AddComponent<TrafficLightHead>();
                h.lamps = lamps; h.forWalkers = p.signal == "walk";
            }
            PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{p.name}.prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static MeshRenderer Part(GameObject root, string name, Mesh mesh, Material[] mats, bool shadow)
    {
        var go = new GameObject(name) { layer = root.layer };
        go.transform.SetParent(root.transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterials = mats;
        r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
        r.allowOcclusionWhenDynamic = true;
        return r;
    }

    static Mesh SubMesh(string name, KitMeshFile.Lod d, int sub)
    {
        string path = $"{Root}/Meshes/{name}_Lamps.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        bool fresh = !m;
        if (fresh) m = new Mesh();
        m.name = name + "_Lamps";
        KitMeshFile.Fill(m, Only(d, new[] { sub }));
        if (fresh) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
        return m;
    }

    static KitMeshFile.Lod Without(KitMeshFile.Lod d, int sub) => Only(d, Enumerable.Range(0, d.mats.Length).Where(i => i != sub).ToArray());

    static KitMeshFile.Lod Only(KitMeshFile.Lod d, int[] subs)
    {
        var map = new Dictionary<int, int>(); var keep = new List<int>();
        var tris = subs.Select(s => d.tris[s].Select(i => { if (!map.TryGetValue(i, out int j)) { j = keep.Count; map[i] = j; keep.Add(i); } return j; }).ToArray()).ToArray();
        return new KitMeshFile.Lod
        {
            pos = keep.Select(i => d.pos[i]).ToArray(), nrm = keep.Select(i => d.nrm[i]).ToArray(), uv = keep.Select(i => d.uv[i]).ToArray(),
            col = keep.Select(i => d.col[i]).ToArray(), mats = subs.Select(s => d.mats[s]).ToArray(), tris = tris
        };
    }

    static Vector3 V(float[] f) => new Vector3(f[0], f[1], f[2]);

    static void Colliders(GameObject root, KitPiece p)
    {
        if (p.colliders == null) return;
        int n = 0;
        foreach (var c in p.colliders)
        {
            int layer = c.layer < 0 ? p.layer : c.layer;
            var go = root; var mid = V(c.c);
            // Turned boxes, other layers and named surfaces need an object of their own.
            if (c.yaw != 0f || c.pitch != 0f || c.roll != 0f || layer != p.layer || c.surface >= 0)
            {
                go = new GameObject("Col" + n++) { layer = layer };
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = mid;
                go.transform.localRotation = Quaternion.Euler(c.pitch, c.yaw, c.roll);
                mid = Vector3.zero;
                if (c.surface >= 0) go.AddComponent<Surface>().type = (SurfaceType)c.surface;
            }
            if (c.kind == "capsule") { var k = go.AddComponent<CapsuleCollider>(); k.center = mid; k.radius = c.s[0]; k.height = c.s[1]; k.direction = 1; }
            else { var b = go.AddComponent<BoxCollider>(); b.center = mid; b.size = V(c.s); }
        }
    }
}
