using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Texture import settings and the few shared materials of the city kit.
public static class KitAssets
{
    public const string Root = "Assets/Kit";
    /// Atlas name, shader, texture size on the phone.
    static readonly (string name, string shader, int size)[] Mats =
    {
        ("homes", "UZ/KitBuilding", 2048), ("civic", "UZ/KitBuilding", 2048), ("modern", "UZ/KitBuilding", 2048), ("props", "UZ/KitBuilding", 2048),
        ("far", "UZ/KitBuilding", 4096), ("green", "UZ/KitFoliage", 2048),
        ("lamp", "UZ/SignalLamp", 0),
    };

    public static Dictionary<string, Material> Build()
    {
        Directory.CreateDirectory($"{Root}/Materials");
        AssetDatabase.StartAssetEditing();
        try
        {
            foreach (var png in Directory.GetFiles($"{Root}/Textures", "*.png")) Import(png.Replace('\\', '/'));
        }
        finally { AssetDatabase.StopAssetEditing(); }
        AssetDatabase.Refresh();

        var map = new Dictionary<string, Material>();
        foreach (var (name, shader, size) in Mats)
        {
            if (size > 0 && !File.Exists($"{Root}/Textures/Kit_{name}_A.png")) continue;      // not made yet
            var sh = Shader.Find(shader);
            if (!sh) { Debug.LogError($"[Kit] shader {shader} missing"); continue; }
            string path = $"{Root}/Materials/Kit_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else { var clean = new Material(sh) { name = m.name }; EditorUtility.CopySerialized(clean, m); Object.DestroyImmediate(clean); }   // values from an older shader version go away
            m.shader = sh; m.enableInstancing = true;
            var a = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/Kit_{name}_A.png");
            var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/Kit_{name}_N.png");
            if (a && m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", a);
            if (n && m.HasProperty("_DetailMap")) m.SetTexture("_DetailMap", n);
            // numbers of windows and signs, see Blender/kit/windows.py
            if (m.HasProperty("_Windows")) m.SetFloat("_Windows", 1f);
            if (name == "far") { m.SetFloat("_Far", 1f); m.EnableKeyword("_KIT_FAR"); m.SetTexture("_KitIds", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Root}/Textures/Kit_far_I.png")); }
            if (a && m.HasProperty("_ReliefTexels")) m.SetVector("_ReliefTexels", new Vector4(64f / SourceSize(a).x, 64f / SourceSize(a).y, 0f, 0f));
            EditorUtility.SetDirty(m);
            map[name] = m;
        }
        AssetDatabase.SaveAssets();
        return map;
    }

    /// Size of the file on disk: relief heights are written in pixels of the full atlas.
    static Vector2Int SourceSize(Texture2D t)
    {
        ((TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t))).GetSourceTextureWidthAndHeight(out int w, out int h);
        return new Vector2Int(w, h);
    }

    /// Kit_x_A.png = colour + mask (sRGB), Kit_x_N.png = packed normal, smoothness, height (linear), Kit_far_I.png = numbers of windows (never averaged).
    static void Import(string path)
    {
        if (AssetImporter.GetAtPath(path) is not TextureImporter ti) { AssetDatabase.ImportAsset(path); ti = (TextureImporter)AssetImporter.GetAtPath(path); }
        bool data = path.EndsWith("_N.png"), leaves = path.Contains("_green_"), numbers = path.EndsWith("_I.png");
        ti.GetSourceTextureWidthAndHeight(out int w, out int h);
        int max = Mathf.Max(w, h);
        ti.textureType = TextureImporterType.Default;
        ti.sRGBTexture = !data && !numbers;
        ti.alphaSource = TextureImporterAlphaSource.FromInput;
        ti.alphaIsTransparency = false;
        ti.mipmapEnabled = !numbers;
        ti.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
        ti.mipMapsPreserveCoverage = leaves && !data;
        ti.alphaTestReferenceValue = 0.42f;
        ti.isReadable = false;
        ti.wrapMode = TextureWrapMode.Clamp;
        ti.filterMode = numbers ? FilterMode.Point : FilterMode.Trilinear;
        ti.anisoLevel = leaves || numbers ? 1 : 3;
        ti.npotScale = TextureImporterNPOTScale.None;
        ti.maxTextureSize = max;
        ti.textureCompression = numbers ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
        var s = ti.GetPlatformTextureSettings("Android");
        s.overridden = true; s.maxTextureSize = max; s.compressionQuality = 50;
        s.format = numbers ? TextureImporterFormat.RGBA32 : data && !path.Contains("_far_") ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
        ti.SetPlatformTextureSettings(s);
        ti.SaveAndReimport();
    }
}
