using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes prefabs of the planes from Assets/Planes/Models/<id>.kmesh, .json and pictures (written by plane.py), with the wheels of <id>_gear.kmesh
/// (Blender/planes/gear.py), of the fighters the glass roof and the ladder of <id>_roof.kmesh (roof.py), and of the F-35 the doors, the fan and the nozzle
/// of <id>_lift.kmesh (lift.py). Planes with "jet": true get the component Jet and can be flown, the others just stand there. "heavy" = an airliner.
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
            var levels = KitMeshFile.Read($"{Dir}/Models/{i.id}.kmesh"); var points = levels[0].pos; var loose = i.moves.Length > 0 ? KitMeshFile.Read($"{Dir}/Models/{i.id}_move.kmesh") : null; if (loose != null) points = points.Concat(loose[0].pos).ToArray();
            var body = levels.Select((d, l) => (Renderer)View(root.transform, $"{i.id}_{l}", d, paint, glass)).ToList();
            var gear = Gear(root.transform, i, paint, out var near, out var far, out var moving, out var wheels);
            var roof = Roof(root.transform, i, paint, glass, near); var lift = Lift(root.transform, i, paint, near); var surfaces = Surfaces(root.transform, i, loose, paint, glass, near); var cockpit = Cockpit(root.transform, i, near);
            Distances(root, i.heavy, body, near, far, moving);
            body.AddRange(near); body.AddRange(far); body.AddRange(moving);
            var size = Solids(root.transform, i, points, wheels);
            if (i.jet)
            {
                var j = root.AddComponent<Jet>();
                j.id = i.id; j.title = i.title; j.gear = gear; j.roof = roof; j.lift = lift; j.surfaces = surfaces; j.cockpit = cockpit; j.belly = i.Belly; j.flame = flame; j.length = i.Length;
                j.numbers = i.Numbers(); j.tank = i.Tank(); j.port = i.port; j.portOut = i.portOut; j.wide = i.wide;
                j.views = body.ToArray(); j.solids = size;
                j.eye = Child(root.transform, "Eye").transform; j.eye.localPosition = cockpit ? i.cockpit.eye : i.eye;
                j.nozzles = i.nozzles.Select((n, k) => { var t = Child(root.transform, "Nozzle" + k).transform; t.localPosition = n; t.localScale = new Vector3(i.nozzle / 0.5f, i.nozzle / 0.5f, 1f); return t; }).ToArray();
                if (lift) lift.Carry(j.nozzles[0]);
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

    /// The glass roof of a fighter at its hinge; for who has one the sections of its ladder, pushed into the hull, and the door before them. Only the nearest shape of the plane has
    /// them.
    static JetRoof Roof(Transform root, PlaneInfo i, Material paint, Material glass, List<Renderer> near)
    {
        string file = $"{Dir}/Models/{i.id}_roof.kmesh"; if (!i.Opens || !File.Exists(file)) return null;
        var shapes = KitMeshFile.Read(file);
        int sections = i.ladder.slides.Length, doors = i.ladder.There ? 1 : 0;
        if (shapes.Length != 1 + sections + doors) { Debug.LogError($"[Planes] {i.id}: {shapes.Length} shapes of roof and ladder. Run Blender/planes/roof.py again"); return null; }
        var r = Child(root, "Roof").AddComponent<JetRoof>(); r.roof = i.roof; r.ladder = i.ladder;
        r.lid = Child(r.transform, "Lid").transform; near.Add(View(r.lid, i.id + "_roof", shapes[0], paint, glass));
        r.steps = new Transform[sections];
        for (int k = 0; k < r.steps.Length; k++) { r.steps[k] = Child(r.transform, "Ladder" + k).transform; near.Add(View(r.steps[k], $"{i.id}_ladder{k}", shapes[k + 1], paint, paint)); }
        if (doors > 0) { r.door = Child(r.transform, "Door").transform; near.Add(View(r.door, i.id + "_door", shapes[sections + 1], paint, paint)); }
        r.Put(false, false); return r;
    }

    /// The inside of a fighter: what stands still, the chair, the stick at its joint and the gas lever on its rail; its screens draw themselves. Only the nearest shape has it.
    static JetCockpit Cockpit(Transform root, PlaneInfo i, List<Renderer> near)
    {
        string file = $"{Dir}/Models/{i.id}_cockpit.kmesh"; if (!i.cockpit.There || !File.Exists(file)) return null;
        var shapes = KitMeshFile.Read(file).Select(NoWindows).ToArray(); if (shapes.Length != 4) { Debug.LogError($"[Planes] {i.id}: {shapes.Length} shapes of the cockpit. Run Blender/planes/cockpit.py again"); return null; }
        var props = AssetDatabase.LoadAssetAtPath<Material>("Assets/Kit/Materials/Kit_props.mat"); if (!props) { Debug.LogError("[Planes] Assets/Kit/Materials/Kit_props.mat is missing"); return null; }
        var c = Child(root, "Cockpit").AddComponent<JetCockpit>(); c.plan = i.cockpit; near.Add(View(c.transform, i.id + "_cockpit", shapes[0], props, props));
        c.chair = Child(c.transform, "Chair").transform; c.chair.localPosition = i.roof.seat; c.stick = Child(c.transform, "Stick").transform; c.lever = Child(c.transform, "Lever").transform; c.Rest();
        near.Add(View(c.chair, i.id + "_chair", shapes[1], props, props)); near.Add(View(c.stick, i.id + "_stick", shapes[2], props, props)); near.Add(View(c.lever, i.id + "_lever", shapes[3], props, props));
        c.screens = c.gameObject.AddComponent<JetScreens>(); c.screens.cockpit = c; c.screens.ink = Ink(); return c;
    }

    /// The material of the town reads the three lowest bits of a colour as "this is a window, it is lit at night" (Blender/kit/windows.py): nothing in a cockpit is one.
    public static KitMeshFile.Lod NoWindows(KitMeshFile.Lod d)
    {
        d.col = d.col.Select(c => new Color32((byte)(c.r & 0xF8), (byte)(c.g & 0xF8), (byte)(c.b & 0xF8), c.a)).ToArray();
        return d;
    }

    /// The light of the screens: a saved asset, so that its shader is in the app.
    static Material Ink()
    {
        const string path = Dir + "/Materials/screen.mat"; var shader = Shader.Find("UZ/Screen"); if (!shader) { Debug.LogError("[Planes] the shader UZ/Screen is missing"); return null; }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path); if (!m) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); } else m.shader = shader; return m;
    }

    /// The doors, the fan and the nozzle with which it stands in the air. Only the nearest shape of the plane has them.
    static JetLift Lift(Transform root, PlaneInfo i, Material paint, List<Renderer> near)
    {
        int leaves = i.lift.leaves.Length; if (leaves == 0) return null;
        string file = $"{Dir}/Models/{i.id}_lift.kmesh"; var shapes = File.Exists(file) ? KitMeshFile.Read(file) : new KitMeshFile.Lod[0];
        if (shapes.Length != leaves + 1) { Debug.LogError($"[Planes] {i.id}: {shapes.Length} shapes of doors and nozzle, {leaves} hinges. Run Blender/planes/lift.py again"); return null; }
        var l = Child(root, "Lift").AddComponent<JetLift>(); l.plan = i.lift; l.Joints((under, name) => Child(under, name).transform);
        for (int k = 0; k < shapes.Length; k++) near.Add(View(k == i.lift.fan ? l.fan : l.joints[k], $"{i.id}_lift{k}", shapes[k], paint, paint));
        return l;
    }

    /// What moves on the wings and the tail: one mesh of all of it for the plane that stands, and every part at its hinge for the one that flies. Only the nearest shape has them.
    static JetSurfaces Surfaces(Transform root, PlaneInfo i, KitMeshFile.Lod[] shapes, Material paint, Material glass, List<Renderer> near)
    {
        if (shapes == null) return null;
        if (shapes.Length != i.moves.Length + 1) { Debug.LogError($"[Planes] {i.id}: {shapes.Length} shapes of moving parts, {i.moves.Length} hinges. Run Blender/planes/surfaces.py again"); return null; }
        var s = Child(root, "Surfaces").AddComponent<JetSurfaces>(); s.parts = i.moves; s.Joints((under, name) => Child(under, name).transform);
        var rest = View(s.transform, i.id + "_rest", shapes[0], paint, glass); s.rest = rest.gameObject; near.Add(rest);
        for (int k = 0; k < s.joints.Length; k++) near.Add(View(s.joints[k], $"{i.id}_move{k}", shapes[k + 1], paint, glass));
        s.moving.SetActive(false); return s;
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

    /// People and cars bump into a standing plane, and can walk under its wings.
    static Collider[] Solids(Transform root, PlaneInfo i, Vector3[] p, Vector3[] wheels)
    {
        var g = Child(root, "Solid");
        return i.Boxes(p, wheels).Select(b => { var c = g.AddComponent<BoxCollider>(); c.center = b.center; c.size = b.size; return (Collider)c; }).ToArray();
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
