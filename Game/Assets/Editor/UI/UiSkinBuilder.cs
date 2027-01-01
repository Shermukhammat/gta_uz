using UnityEditor;
using UnityEngine;

/// Import settings for the interface pictures and the UiSkin asset (Assets/UI/UiSkin.asset).
public static class UiSkinBuilder
{
    public const string SkinPath = "Assets/UI/UiSkin.asset";

    [MenuItem("Prototype/UI/Rebuild skin")]
    public static UiSkin Build()
    {
        Picture("Assets/UI/ui_atlas.png", Sheet("Assets/UI/ui_atlas.png"));
        Picture("Assets/UI/Brand/logo_stacked.png", 1024); Picture("Assets/UI/jets.png", 1024);
        foreach (var n in new[] { "icon_1024", "icon_bg", "icon_fg" }) Picture($"Assets/UI/Brand/{n}.png", 1024, false);
        Data(EndPath + "end_tamom.png"); Data(EndPath + "end_qolga.png");
        if (AssetImporter.GetAtPath("Assets/World/radar.png")) Picture("Assets/World/radar.png", 2048);

        var s = AssetDatabase.LoadAssetAtPath<UiSkin>(SkinPath);
        if (!s) { s = ScriptableObject.CreateInstance<UiSkin>(); AssetDatabase.CreateAsset(s, SkinPath); }
        s.atlas = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/ui_atlas.png");
        s.rects = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/ui_atlas.txt");
        s.logoStacked = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Brand/logo_stacked.png");
        s.jets = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/jets.png");
        s.endDown = AssetDatabase.LoadAssetAtPath<Texture2D>(EndPath + "end_tamom.png");
        s.endCaught = AssetDatabase.LoadAssetAtPath<Texture2D>(EndPath + "end_qolga.png");
        s.endWord = AssetDatabase.LoadAssetAtPath<Material>(EndPath + "EndWord.mat");
        if (!s.endWord) { s.endWord = new Material(AssetDatabase.LoadAssetAtPath<Shader>(EndPath + "EndWord.shader")); AssetDatabase.CreateAsset(s.endWord, EndPath + "EndWord.mat"); }
        s.text = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/BarlowCondensed-Medium.ttf");
        s.bold = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/BarlowCondensed-SemiBold.ttf");
        s.title = AssetDatabase.LoadAssetAtPath<Font>("Assets/UI/Fonts/BarlowCondensed-ExtraBoldItalic.ttf");
        s.radarMap = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/World/radar.png");
        var credits = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/UI/credits.txt");
        if (credits) s.credits = credits.text;
        EditorUtility.SetDirty(s);
        AssetDatabase.SaveAssets();
        Debug.Log("[UI] skin ready");
        return s;
    }

    const string EndPath = "Assets/UI/End/";

    /// The most pixels Unity may keep of the sheet, and that is always all of them: the places in ui_atlas.txt are counted in its pixels, so a sheet made
    /// smaller leaves the whole interface empty. Every phone the game runs on takes 4096.
    static int Sheet(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) throw new System.InvalidOperationException("[UI] missing " + path);
        t.GetSourceTextureWidthAndHeight(out int w, out int h);
        if (Mathf.Max(w, h) > 4096) throw new System.InvalidOperationException($"[UI] {path} is {w}x{h}: start a second sheet");
        return Mathf.Max(w, h) > 2048 ? 4096 : 2048;
    }

    /// Four masks in one picture (EndWord.shader): the numbers must stay as they are.
    static void Data(string path)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) { Debug.LogError("[UI] missing " + path); return; }
        t.textureType = TextureImporterType.Default; t.textureShape = TextureImporterShape.Texture2D; t.sRGBTexture = false; t.alphaIsTransparency = false; t.mipmapEnabled = false;
        t.npotScale = TextureImporterNPOTScale.None; t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; t.maxTextureSize = 2048;
        t.textureCompression = TextureImporterCompression.Uncompressed;
        t.SaveAndReimport();
    }

    static void Picture(string path, int max, bool alpha = true)
    {
        if (!(AssetImporter.GetAtPath(path) is TextureImporter t)) return;
        t.textureType = TextureImporterType.Default; t.textureShape = TextureImporterShape.Texture2D;
        t.alphaIsTransparency = alpha;
        t.mipmapEnabled = false;
        t.npotScale = TextureImporterNPOTScale.None;
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.maxTextureSize = max;
        t.textureCompression = TextureImporterCompression.CompressedHQ;
        var a = t.GetPlatformTextureSettings("Android");
        a.overridden = true; a.maxTextureSize = max; a.format = TextureImporterFormat.ASTC_4x4; a.compressionQuality = 100;
        t.SetPlatformTextureSettings(a);
        t.SaveAndReimport();
    }
}
