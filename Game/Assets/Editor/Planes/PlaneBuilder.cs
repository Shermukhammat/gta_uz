using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes prefabs of the planes from Assets/Planes/Models/<id>.kmesh, .json and pictures (written by plane.py), with the wheels of <id>_gear.kmesh
/// (Blender/planes/gear.py). Planes with "jet": true get the component Jet and can be flown, the others just stand there. "heavy" = an airliner.
public static class PlaneBuilder
{
    public const string Dir = "Assets/Planes";

    public static Dictionary<string, GameObject> BuildAll(Material flame)
    {
        var made = new Dictionary<string, GameObject>();
        if (!Directory.Exists(Dir + "/Models")) return made;
        Directory.CreateDirectory(Dir + "/Meshes"); Directory.CreateDirectory(Dir + "/Materials"); Directory.CreateDirectory(Dir + "/Prefabs");
        AssetDatabase.Refresh();
        foreach (var f in Directory.GetFiles(Dir + "/Models", "*.json").OrderBy(x => x))
        {
            var i = PlaneInfo.Read(Path.GetFileNameWithoutExtension(f));
            made[i.id] = Build(i, flame);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[Planes] " + string.Join(", ", made.Keys));
        return made;
    }

    static GameObject Build(PlaneInfo i, Material flame)
    {
        Picture($"{Dir}/Models/{i.id}_albedo.png", true); Picture($"{Dir}/Models/{i.id}_mask.png", false);
        var paint = Mat(i.id);
        var glass = AssetDatabase.LoadAssetAtPath<Material>("Assets/Cars/Materials/CarGlass.mat");
        var root = new GameObject(i.id) { layer = Layers.Prop };
        try
        {
            var levels = KitMeshFile.Read($"{Dir}/Models/{i.id}.kmesh"); var points = levels[0].pos;
            var body = levels.Select((d, l) => (Renderer)View(root.transform, $"{i.id}_{l}", d, paint, glass)).ToList();
            var gear = Gear(root.transform, i, paint, out var near, out var far, out var moving, out var wheels);
            Distances(root, i.heavy, body, near, far, moving);
            body.AddRange(near); body.AddRange(far); body.AddRange(moving);
            var size = Solids(root.transform, i, points, wheels);
            if (i.jet)
            {
                var j = root.AddComponent<Jet>();
                j.id = i.id; j.title = i.title; j.gear = gear; j.flame = flame; j.length = i.Length;
                j.numbers = i.Numbers(); j.wide = i.wide;
                j.views = body.ToArray(); j.solids = size;
                j.eye = Child(root.transform, "Eye").transform; j.eye.localPosition = i.eye;
                j.nozzles = i.nozzles.Select((n, k) => { var t = Child(root.transform, "Nozzle" + k).transform; t.localPosition = n; t.localScale = new Vector3(i.nozzle / 0.5f, i.nozzle / 0.5f, 1f); return t; }).ToArray();
                j.feelers = i.Feelers(points);
            }
            return PrefabUtility.SaveAsPrefabAsset(root, $"{Dir}/Prefabs/{i.id}.prefab");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static GameObject Child(Transform parent, string name) { var g = new GameObject(name) { layer = Layers.Prop }; g.transform.SetParent(parent, false); return g; }

    /// What is drawn how far away. The numbers are parts of the screen height: an airliner has more triangles, and is four times as long.
    static void Distances(GameObject root, bool heavy, List<Renderer> body, List<Renderer> near, List<Renderer> far, List<Renderer> moving)
    {
        float[] at = heavy ? new[] { 0.55f, 0.14f, 0.05f, 0.004f } : new[] { 0.22f, 0.07f, 0.03f, 0.006f };
        Renderer Body(int l) => body[Mathf.Min(l, body.Count - 1)];
        var lods = new[]
        {
            new LOD(at[0], new[] { Body(0) }.Concat(near).Concat(moving).ToArray()), new LOD(at[1], new[] { Body(1) }.Concat(far).Concat(moving).ToArray()),
            new LOD(at[2], new[] { Body(2) }.Concat(far).ToArray()), new LOD(at[3], new[] { Body(2) })
        };
        var g = root.AddComponent<LODGroup>(); g.SetLODs(lods); g.RecalculateBounds();
    }

    /// The wheels: two meshes of everything standing (near and far), and every leg, door and bay at its hinge for the moments in which they move.
    static JetGear Gear(Transform root, PlaneInfo i, Material paint, out List<Renderer> near, out List<Renderer> far, out List<Renderer> moving, out Vector3[] points)
    {
        near = new List<Renderer>(); far = new List<Renderer>(); moving = new List<Renderer>(); points = new Vector3[0];
        string file = $"{Dir}/Models/{i.id}_gear.kmesh"; if (!File.Exists(file)) return null;
        var shapes = KitMeshFile.Read(file); points = shapes[0].pos;
        if (shapes.Length != i.fold.Length + 2) { Debug.LogError($"[Planes] {i.id}: {shapes.Length} shapes of wheels, {i.fold.Length} hinges. Run Blender/planes/gear.py again"); return null; }
        var gear = Child(root, "Gear").AddComponent<JetGear>(); gear.time = i.foldTime;
        gear.standing = Child(gear.transform, "Standing"); gear.moving = Child(gear.transform, "Folding");
        near.Add(View(gear.standing.transform, i.id + "_gear", shapes[0], paint, paint)); far.Add(View(gear.standing.transform, i.id + "_gear_far", shapes[1], paint, paint));
        gear.parts = i.fold;
        for (int k = 0; k < i.fold.Length; k++)
        {
            var p = gear.parts[k]; p.pivot = Child(gear.moving.transform, "Hinge" + k).transform;
            p.At(0f, out var at, out var turn); p.pivot.localPosition = at; p.pivot.localRotation = turn;
            moving.Add(View(p.pivot, $"{i.id}_fold{k}", shapes[k + 2], paint, paint));
        }
        gear.moving.SetActive(false);
        return gear;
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
        r.sharedMaterials = d.mats.Select(x => x == "glass" ? glass : paint).ToArray(); r.shadowCastingMode = ShadowCastingMode.On;
        r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return r;
    }

    /// Boxes for the body, the wings and the three groups of wheels, cut from the shape: people and cars bump into a standing plane, and can walk
    /// under its wings.
    static Collider[] Solids(Transform root, PlaneInfo i, Vector3[] p, Vector3[] wheels)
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
        // Only the lowest part of a leg: the wheels themselves, or an open door would be a wall.
        float tyre = -i.stand + (i.heavy ? 1.3f : 0.75f), side = i.heavy ? 1.5f : 0.9f;
        Box(wheels.Where(q => q.y < tyre && Mathf.Abs(q.x) < side && q.z > 1f));
        foreach (float s in new[] { -1f, 1f }) Box(wheels.Where(q => q.y < tyre && q.x * s > side));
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
