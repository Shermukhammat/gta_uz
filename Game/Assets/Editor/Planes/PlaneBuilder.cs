using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes prefabs of the planes from Assets/Planes/Models/<id>.kmesh, .json and pictures (written by plane.py).
/// Planes with "jet": true get the component Jet and can be flown, the others just stand at the airport.
public static class PlaneBuilder
{
    public const string Dir = "Assets/Planes";

    [Serializable] class Info
    {
        public string id = "", title = "", credit = "";
        public bool jet = true;
        public float stand = 2f, nozzle = 0.45f, low, cruise = 125f, top = 205f, turn = 27f, roll = 130f;
        public Vector3 eye, min, max;
        public Vector3[] nozzles = new Vector3[0];
    }

    public static Dictionary<string, GameObject> BuildAll(Material flame)
    {
        var made = new Dictionary<string, GameObject>();
        if (!Directory.Exists(Dir + "/Models")) return made;
        Directory.CreateDirectory(Dir + "/Meshes"); Directory.CreateDirectory(Dir + "/Materials"); Directory.CreateDirectory(Dir + "/Prefabs");
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(Dir + "/Models", "*.json").OrderBy(x => x))
        {
            var i = JsonUtility.FromJson<Info>(File.ReadAllText(f));
            made[i.id] = Build(i, flame);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Planes] " + string.Join(", ", made.Keys));
        return made;
    }

    static GameObject Build(Info i, Material flame)
    {
        Picture($"{Dir}/Models/{i.id}_albedo.png", true); Picture($"{Dir}/Models/{i.id}_mask.png", false);
        var paint = Mat(i.id);
        var glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Cars/Materials/CarGlass.mat");
        var root = new GameObject(i.id) { layer = Layers.Prop };
        try
        {
            var body = Lods(root.transform, i.id, i.id, paint, glass, out var points);
            GameObject gear = null;
            if (File.Exists($"{Dir}/Models/{i.id}_gear.kmesh")) { gear = Child(root.transform, "Gear"); body.AddRange(Single(gear.transform, i.id + "_gear", paint)); }
            var size = Solids(root.transform, i, points);
            if (i.jet)
            {
                var j = root.AddComponent<Jet>();
                j.id = i.id; j.title = i.title; j.gear = gear; j.flame = flame; j.length = i.max.z - i.min.z;
                j.numbers = new JetNumbers { stand = i.stand, cruise = i.cruise, top = i.top, turn = i.turn, rollRate = i.roll };
                j.views = body.ToArray(); j.solids = size;
                j.eye = Child(root.transform, "Eye").transform; j.eye.localPosition = i.eye;
                j.nozzles = i.nozzles.Select((n, k) => { var t = Child(root.transform, "Nozzle" + k).transform; t.localPosition = n; t.localScale = new Vector3(i.nozzle / 0.5f, i.nozzle / 0.5f, 1f); return t; }).ToArray();
                Vector3 tip = points.OrderByDescending(p => p.x).First(), tail = points.OrderByDescending(p => p.y).First();
                j.feelers = new[] { new Vector3(0f, 0f, i.max.z - 0.5f), new Vector3(tip.x - 0.3f, tip.y, tip.z), new Vector3(-tip.x + 0.3f, tip.y, tip.z), new Vector3(tail.x, tail.y - 0.3f, tail.z), Vector3.zero };
            }
            return PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Prefabs/{i.id}.prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static GameObject Child(Transform parent, string name) { var g = new GameObject(name) { layer = Layers.Prop }; g.transform.SetParent(parent, false); return g; }

    static List<Renderer> Lods(Transform root, string id, string file, Material paint, Material glass, out Vector3[] points)
    {
        var all = new List<Renderer>(); var levels = KitMeshFile.Read($"{Dir}/Models/{file}.kmesh"); var lods = new LOD[levels.Length];
        points = levels[0].pos;
        float[] at = { 0.22f, 0.07f, 0.006f };                                     // part of the screen height
        for (int l = 0; l < levels.Length; l++)
        {
            var r = View(root, $"{id}_{l}", levels[l], paint, glass); r.shadowCastingMode = l == 0 ? ShadowCastingMode.Off : ShadowCastingMode.On;
            if (l == 0) r.shadowCastingMode = ShadowCastingMode.On;
            all.Add(r); lods[l] = new LOD(at[Mathf.Min(l, 2)], new Renderer[] { r });
        }
        lods[levels.Length - 1].screenRelativeTransitionHeight = 0.006f;
        var g = root.gameObject.AddComponent<LODGroup>(); g.SetLODs(lods); g.RecalculateBounds();
        return all;
    }

    static IEnumerable<Renderer> Single(Transform root, string file, Material paint)
    {
        var r = View(root, file, KitMeshFile.Read($"{Dir}/Models/{file}.kmesh")[0], paint, paint);
        yield return r;
    }

    static MeshRenderer View(Transform root, string name, KitMeshFile.Lod d, Material paint, Material glass)
    {
        string path = $"{Dir}/Meshes/{name}.asset";
        var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (!m) { m = new Mesh { name = name }; AssetDatabase.CreateAsset(m, path); }
        KitMeshFile.Fill(m, d); EditorUtility.SetDirty(m);
        var g = Child(root, name);
        g.AddComponent<MeshFilter>().sharedMesh = m;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterials = d.mats.Select(x => x == "glass" ? glass : paint).ToArray();
        r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return r;
    }

    /// Boxes for the body and the wings, cut from the shape: people and cars bump into a standing plane, and can walk under its wings.
    static Collider[] Solids(Transform root, Info i, Vector3[] p)
    {
        var g = Child(root, "Solid"); var made = new List<Collider>();
        float wide = Mathf.Max(0.7f, (i.max.z - i.min.z) * 0.045f);
        void Box(IEnumerable<Vector3> of)
        {
            var l = of.ToArray(); if (l.Length < 8) return;
            var b = new Bounds(l[0], Vector3.zero); foreach (var q in l) b.Encapsulate(q);
            var c = g.AddComponent<BoxCollider>(); c.center = b.center; c.size = Vector3.Max(b.size, Vector3.one * 0.2f); made.Add(c);
        }
        const int Slices = 6;
        for (int k = 0; k < Slices; k++)
        {
            float a = Mathf.Lerp(i.min.z, i.max.z, (float)k / Slices), b = Mathf.Lerp(i.min.z, i.max.z, (k + 1f) / Slices);
            Box(p.Where(q => q.z >= a && q.z <= b && Mathf.Abs(q.x) < wide && q.y < i.max.y * 0.45f));
        }
        for (int s = -1; s <= 1; s += 2)
            for (int k = 0; k < 3; k++)
            {
                float a = Mathf.Lerp(wide, i.max.x, k / 3f), b = Mathf.Lerp(wide, i.max.x, (k + 1f) / 3f);
                Box(p.Where(q => q.x * s >= a && q.x * s <= b && q.y < i.max.y * 0.45f));
            }
        return made.ToArray();
    }

    static Material Mat(string id)
    {
        string path = $"{Dir}/Materials/{id}.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); var sh = Shader.Find("UZ/CarPaint");
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Models/{id}_albedo.png"));
        m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Dir}/Models/{id}_mask.png"));
        m.SetFloat("_Dirt", 0f);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static void Picture(string path, bool colour)
    {
        if (!File.Exists(path)) { Debug.LogError("[Planes] missing " + path); return; }
        if (!AssetImporter.GetAtPath(path)) AssetDatabase.ImportAsset(path);
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        string before = EditorJsonUtility.ToJson(t);
        t.textureType = TextureImporterType.Default; t.sRGBTexture = colour; t.mipmapEnabled = true; t.wrapMode = TextureWrapMode.Clamp; t.maxTextureSize = 2048; t.anisoLevel = 2;
        t.npotScale = TextureImporterNPOTScale.None; t.alphaSource = TextureImporterAlphaSource.FromInput; t.textureCompression = TextureImporterCompression.CompressedHQ;
        var a = t.GetPlatformTextureSettings("Android"); a.overridden = true; a.maxTextureSize = 2048; a.format = TextureImporterFormat.ASTC_6x6; a.compressionQuality = 60; t.SetPlatformTextureSettings(a);
        if (EditorJsonUtility.ToJson(t) != before) t.SaveAndReimport();
    }
}
