using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Textures, materials and meshes of the city as project assets.
public static partial class CityBuilder
{
    const string TexDir = WorldDir + "/Textures", MatDir = WorldDir + "/Materials", MeshDir = WorldDir + "/Meshes";
    static Material groundMat, skyMat, waterMat;

    static void ImportTextures()
    {
        Texture(TexDir + "/Ground.png", ti =>
        {
            ti.textureShape = TextureImporterShape.Texture2DArray;
            var s = new TextureImporterSettings(); ti.ReadTextureSettings(s);
            s.flipbookColumns = 4; s.flipbookRows = 3; ti.SetTextureSettings(s);
            ti.sRGBTexture = true; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 4; ti.filterMode = FilterMode.Bilinear;
        }, 4096, TextureImporterFormat.ASTC_6x6);
        Texture(TexDir + "/Clouds.png", ti => { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 1; }, 1024, TextureImporterFormat.ASTC_6x6);
        Texture(TexDir + "/Range.png", ti => { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = false; ti.npotScale = TextureImporterNPOTScale.None; }, 2048, TextureImporterFormat.ASTC_5x5);
        Texture(TexDir + "/Waves.png", ti => { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 2; }, 512, TextureImporterFormat.ASTC_5x5);
    }

    /// fresh: the picture was written a moment ago.
    static void Texture(string path, Action<TextureImporter> set, int max, TextureImporterFormat android, bool fresh = false)
    {
        if (fresh || !AssetImporter.GetAtPath(path)) AssetDatabase.ImportAsset(path);
        var ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!ti) { Debug.LogError("[City] missing texture " + path); return; }
        string before = EditorJsonUtility.ToJson(ti);
        ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = true; ti.alphaSource = TextureImporterAlphaSource.FromInput; ti.alphaIsTransparency = false;
        ti.maxTextureSize = max; ti.isReadable = false; ti.textureCompression = TextureImporterCompression.CompressedHQ;
        set(ti);
        var p = ti.GetPlatformTextureSettings("Android");
        p.overridden = true; p.maxTextureSize = max; p.format = android; p.compressionQuality = 60;
        ti.SetPlatformTextureSettings(p);
        if (EditorJsonUtility.ToJson(ti) != before) ti.SaveAndReimport();
    }

    static Material Mat(string name, string shader)
    {
        Directory.CreateDirectory(MatDir);
        string path = $"{MatDir}/{name}.mat";
        var sh = Shader.Find(shader);
        if (!sh) Debug.LogError("[City] missing shader " + shader);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        return m;
    }

    static T Tex<T>(string file) where T : UnityEngine.Texture => AssetDatabase.LoadAssetAtPath<T>(TexDir + "/" + file);

    static void MakeMaterials()
    {
        groundMat = Mat("Ground", "UZ/Ground");
        groundMat.SetTexture("_Ground", Tex<Texture2DArray>("Ground.png"));
        var world = Tex<Texture2D>("WorldMap.png");
        if (world) groundMat.SetTexture("_World", world);
        groundMat.SetVector("_WorldRect", new Vector4(-1024f, -1024f, 1f / 2048f, 1f / 2048f));
        skyMat = Mat("Sky", "UZ/Sky");
        skyMat.SetTexture("_Clouds", Tex<Texture2D>("Clouds.png"));
        skyMat.SetTexture("_Range", Tex<Texture2D>("Range.png"));
        foreach (var (name, col) in new[] { ("_Top", new Color(0.15f, 0.33f, 0.64f)), ("_Mid", new Color(0.42f, 0.60f, 0.82f)), ("_SunSide", new Color(1f, 0.90f, 0.76f)), ("_CloudLit", new Color(1.15f, 1.02f, 0.88f)), ("_CloudDark", new Color(0.62f, 0.66f, 0.76f)) }) skyMat.SetColor(name, col);
        skyMat.SetFloat("_CloudCover", 0.45f); skyMat.SetFloat("_RangeHeight", 0.145f); skyMat.SetFloat("_RangeHaze", 0.13f); skyMat.SetVector("_RangeAzimuth", new Vector4(52f, 62f, 0f, 0f));
        waterMat = Mat("Water", "UZ/Water");
        waterMat.SetTexture("_Waves", Tex<Texture2D>("Waves.png"));
        foreach (var m in new[] { groundMat, skyMat, waterMat }) EditorUtility.SetDirty(m);
    }

    // ---------------------------------------------------------------- meshes
    [StructLayout(LayoutKind.Sequential)]
    struct GroundVertex { public Vector3 p; public sbyte nx, ny, nz, nw; public Color32 c; public Vector2 uv; public byte a, b, w, x; public ushort u, v; }

    static readonly VertexAttributeDescriptor[] GroundLayout =
    {
        new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
        new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float16, 2),
    };
    static sbyte N8(float f) => (sbyte)Mathf.Clamp(Mathf.RoundToInt(f * 127f), -127, 127);

    static GroundVertex Pack(in GV g) => new GroundVertex { p = g.p, nx = N8(g.n.x), ny = N8(g.n.y), nz = N8(g.n.z), c = g.c, uv = g.uv, a = g.layer, b = g.mode, w = g.wear, x = g.extra, u = Mathf.FloatToHalf(g.uv2.x), v = Mathf.FloatToHalf(g.uv2.y) };

    static Mesh GroundMesh(GroundChunk c, string name)
    {
        var v = new GroundVertex[c.v.Count];
        for (int i = 0; i < v.Length; i++) v[i] = Pack(c.v[i]);
        var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertexBufferParams(v.Length, GroundLayout);
        m.SetVertexBufferData(v, 0, 0, v.Length);
        m.SetIndices(c.tri, MeshTopology.Triangles, 0, false);
        m.Optimize();
        m.RecalculateBounds();          // raw vertex data does not bring its own bounds
        return m;
    }

    static Mesh SimpleMesh(string name, List<Vector3> v, List<int> t, List<Vector2> uv = null)
    {
        var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(v); if (uv != null) m.SetUVs(0, uv);
        m.SetTriangles(t, 0); m.RecalculateBounds();
        return m;
    }

    /// One binary file that holds many meshes. The old content is replaced, the file keeps its identity.
    static CityMeshes MeshFile(string name)
    {
        Directory.CreateDirectory(MeshDir);
        string path = $"{MeshDir}/{name}.asset";
        var f = AssetDatabase.LoadAssetAtPath<CityMeshes>(path);
        if (!f) { f = ScriptableObject.CreateInstance<CityMeshes>(); AssetDatabase.CreateAsset(f, path); return f; }
        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh) AssetDatabase.RemoveObjectFromAsset(o);
        f.count = 0;
        return f;
    }
    static Mesh Keep(CityMeshes file, Mesh m) { AssetDatabase.AddObjectToAsset(m, file); file.count++; EditorUtility.SetDirty(file); return m; }
}
