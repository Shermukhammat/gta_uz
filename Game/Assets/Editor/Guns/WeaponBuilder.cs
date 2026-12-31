using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Makes the guns again from Blender/guns/export (written by Blender/guns/build.py): textures, material, meshes, prefabs,
/// icons and the WeaponSpec assets with their numbers. Keeps the GUIDs, so links stay.
///   Tools/unity.ps1 -Method WeaponBuilder.BuildAll
public static class WeaponBuilder
{
    const string Source = "../Blender/guns/export/", Root = "Assets/Guns", Specs = "Assets/Data/Weapons";

    /// The order of the shop.
    public static readonly string[] Order = { "pistol", "smg", "shotgun", "rifle" };
    public static string SpecPath(string id) => $"{Specs}/{id}.asset";

    [MenuItem("UZ/Guns/Build all guns")]
    public static void BuildAll()
    {
        foreach (var d in new[] { "Meshes", "Materials", "Prefabs", "Textures", "Icons" }) Directory.CreateDirectory($"{Root}/{d}");
        Directory.CreateDirectory(Specs);
        var mat = Material(Texture("guns_albedo", true), Texture("guns_shape", false));
        using (var r = new BinaryReader(File.OpenRead(Source + "guns.bin")))
        {
            if (new string(r.ReadChars(4)) != "UZG1") throw new IOException("not a gun file");
            int n = r.ReadInt32();
            for (int i = 0; i < n; i++) Gun(r, mat);
        }
        GunEffectBuilder.BuildAll();
        AssetDatabase.SaveAssets();
    }

    // ======================================================================== files
    static string Text(BinaryReader r) => System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadByte()));
    static Vector3 V3(BinaryReader r) => new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());

    class Part { public string name; public Vector3 pivot; public Mesh mesh; }

    static void Gun(BinaryReader r, Material mat)
    {
        string id = Text(r);
        var root = new GameObject(id);
        try
        {
            var m = root.AddComponent<GunModel>();
            m.kind = (GunKind)r.ReadInt32();
            m.muzzle = Point(root, "Muzzle", V3(r), Quaternion.identity);
            Vector3 at = V3(r), right = V3(r), up = V3(r);
            m.eject = Point(root, "Eject", at, Quaternion.LookRotation(Vector3.Cross(right, up), up));
            at = V3(r); Vector3 along = V3(r), palm = V3(r);
            m.leftHand = Point(root, "LeftHand", at, Quaternion.LookRotation(along, palm));
            m.sight = V3(r); m.butt = V3(r); m.slideBack = V3(r); m.magazineOut = V3(r); m.magazineHold = V3(r); m.chargeHold = V3(r);

            int n = r.ReadInt32(); string tris = "";
            var near = new List<Renderer>(); Renderer far = null;
            for (int i = 0; i < n; i++)
            {
                var p = ReadPart(r, id);
                var t = Point(root, p.name, p.pivot, Quaternion.identity);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                var mr = t.gameObject.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat; mr.lightProbeUsage = LightProbeUsage.BlendProbes; mr.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
                mr.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                mr.shadowCastingMode = p.name == "Body" || p.name == "Far" ? ShadowCastingMode.On : ShadowCastingMode.Off;
                if (p.name == "Far") far = mr; else near.Add(mr);
                if (p.name == "Slide") m.slide = t;
                if (p.name == "Magazine") m.magazine = t;
                tris += $" {p.name} {p.mesh.GetIndexCount(0) / 3}";
            }
            var b = far.GetComponent<MeshFilter>().sharedMesh.bounds;
            var lod = root.AddComponent<LODGroup>();
            float size = Mathf.Max(b.size.x, b.size.y, b.size.z);
            float At(float metres) => size / (2f * metres * Mathf.Tan(29f * Mathf.Deg2Rad));                   // at the game's 58 degree camera
            lod.SetLODs(new[] { new LOD(Mathf.Min(0.9f, At(7f)), near.ToArray()), new LOD(At(90f), new[] { far }) });
            lod.localReferencePoint = b.center; lod.size = size;
            near.Add(far); m.renderers = near.ToArray();
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Root}/Prefabs/{id}.prefab");
            Spec(id, prefab, Icon(id));
            Debug.Log($"[Guns] {id}: triangles{tris}, length {b.size.z:F2} m");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static Transform Point(GameObject root, string name, Vector3 at, Quaternion turn)
    {
        var t = new GameObject(name).transform;
        t.SetParent(root.transform, false); t.localPosition = at; t.localRotation = turn;
        return t;
    }

    static Part ReadPart(BinaryReader r, string id)
    {
        var p = new Part { name = Text(r), pivot = V3(r) };
        int n = r.ReadInt32(), ni = r.ReadInt32();
        var v = new Vector3[n]; var nm = new Vector3[n]; var t = new Vector4[n]; var uv = new Vector2[n]; var tri = new int[ni];
        for (int i = 0; i < n; i++) v[i] = V3(r);
        for (int i = 0; i < n; i++) nm[i] = V3(r);
        for (int i = 0; i < n; i++) t[i] = new Vector4(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < n; i++) uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
        for (int i = 0; i < ni; i++) tri[i] = r.ReadUInt16();
        var m = new Mesh { name = $"{id}_{p.name.ToLowerInvariant()}" };
        m.SetVertices(v); m.SetNormals(nm); m.SetTangents(t); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
        m.RecalculateBounds(); m.Optimize(); m.UploadMeshData(false);
        p.mesh = Keep(m, $"{Root}/Meshes/{m.name}.asset");
        return p;
    }

    static T Keep<T>(T o, string path) where T : Object
    {
        var old = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!old) { AssetDatabase.CreateAsset(o, path); return o; }
        string name = o.name; EditorUtility.CopySerialized(o, old); old.name = name; EditorUtility.SetDirty(old);
        return old;
    }

    // ======================================================================== looks
    static Texture2D Texture(string name, bool colour)
    {
        string path = $"{Root}/Textures/{name}.png", from = Source + name + ".png";
        if (File.Exists(from)) { File.Copy(from, path, true); AssetDatabase.ImportAsset(path); }
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        t.sRGBTexture = colour; t.alphaIsTransparency = false; t.alphaSource = TextureImporterAlphaSource.FromInput; t.mipmapEnabled = true; t.anisoLevel = 4; t.maxTextureSize = 1024;
        t.wrapMode = TextureWrapMode.Clamp; t.isReadable = false;
        t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = 1024, format = colour ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_4x4, compressionQuality = 100 });
        t.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material Material(Texture2D colour, Texture2D shape)
    {
        string path = $"{Root}/Materials/Guns.mat";
        var s = Shader.Find("UZ/Gun");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
        m.shader = s; m.SetTexture("_BaseMap", colour); m.SetTexture("_ShapeMap", shape); m.SetFloat("_Reflect", 1f);
        EditorUtility.SetDirty(m);
        return m;
    }

    static Sprite Icon(string id)
    {
        string path = $"{Root}/Icons/{id}.png", from = $"{Source}icon_{id}.png";
        if (File.Exists(from)) { File.Copy(from, path, true); AssetDatabase.ImportAsset(path); }
        if (!File.Exists(path)) return null;
        var t = (TextureImporter)AssetImporter.GetAtPath(path);
        t.textureType = TextureImporterType.Sprite; t.spriteImportMode = SpriteImportMode.Single; t.alphaIsTransparency = true; t.mipmapEnabled = true; t.maxTextureSize = 512;
        t.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // ======================================================================== numbers
    static void Spec(string id, GameObject prefab, Sprite icon)
    {
        string path = SpecPath(id);
        var w = AssetDatabase.LoadAssetAtPath<WeaponSpec>(path);
        if (!w) { w = ScriptableObject.CreateInstance<WeaponSpec>(); AssetDatabase.CreateAsset(w, path); }
        w.id = id; w.prefab = prefab; w.icon = icon; w.pellets = 1; w.automatic = false; w.twoHands = true;
        switch (id)
        {
            case "pistol":
                w.displayName = "To‘pponcha"; w.blurb = "Yengil va aniq. Bir qo‘lda ham yuradi"; w.twoHands = false;
                w.price = 3600000; w.ammoPrice = 150000; w.ammoPack = 24; w.magazine = 12; w.maxAmmo = 120;
                w.damage = 34f; w.perSecond = 4.5f; w.reload = 1.3f; w.spread = 0.9f; w.spreadMoving = 2.6f; w.recoil = 1.3f; w.range = 70f; w.push = 6f;
                w.shotSound = "gun_pistol"; w.reloadSound = "gun_reload_pistol"; break;
            case "smg":
                w.displayName = "Kichik avtomat"; w.blurb = "Tez otadi, uzoqqa kuchi yetmaydi"; w.automatic = true;
                w.price = 10400000; w.ammoPrice = 280000; w.ammoPack = 60; w.magazine = 30; w.maxAmmo = 240;
                w.damage = 21f; w.perSecond = 11f; w.reload = 1.8f; w.spread = 1.5f; w.spreadMoving = 3.6f; w.recoil = 0.55f; w.range = 60f; w.push = 4f;
                w.shotSound = "gun_smg"; w.reloadSound = "gun_reload_rifle"; break;
            case "shotgun":
                w.displayName = "Ov miltig‘i"; w.blurb = "Yaqindan juda kuchli, har otishdan keyin tortiladi"; w.pellets = 8;
                w.price = 7600000; w.ammoPrice = 200000; w.ammoPack = 12; w.magazine = 6; w.maxAmmo = 48;
                w.damage = 17f; w.perSecond = 1.4f; w.reload = 2.9f; w.spread = 3.2f; w.spreadMoving = 4.6f; w.recoil = 3.4f; w.range = 34f; w.push = 9f;
                w.shotSound = "gun_shotgun"; w.reloadSound = "gun_shell"; break;
            default:
                w.displayName = "Miltiq"; w.blurb = "Uzoqqa va aniq uradi, shoshilishni yoqtirmaydi";
                w.price = 13600000; w.ammoPrice = 225000; w.ammoPack = 16; w.magazine = 8; w.maxAmmo = 64;
                w.damage = 78f; w.perSecond = 1.8f; w.reload = 1.8f; w.spread = 0.25f; w.spreadMoving = 3.2f; w.recoil = 2.6f; w.range = 170f; w.push = 16f;
                w.shotSound = "gun_rifle"; w.reloadSound = "gun_reload_rifle"; break;
        }
        EditorUtility.SetDirty(w);
    }
}
