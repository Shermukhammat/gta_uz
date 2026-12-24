using System.IO;
using UnityEditor;
using UnityEngine;

/// Draws the textures for tyre marks, smoke and the shadow under cars, and saves them with their materials as assets.
///   Tools/unity.ps1 -Method CarEffectBuilder.BuildAll
public static class CarEffectBuilder
{
    const string Folder = "Assets/Data/Cars/Effects", Asset = "Assets/Data/Cars/Resources/CarEffects.asset";

    [MenuItem("UZ/Cars/Build effect assets")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(Folder);
        Directory.CreateDirectory(Path.GetDirectoryName(Asset));
        var a = AssetDatabase.LoadAssetAtPath<CarEffectAssets>(Asset);
        if (!a) { a = ScriptableObject.CreateInstance<CarEffectAssets>(); AssetDatabase.CreateAsset(a, Asset); }
        a.skid = Mat("Skid", "UZ/CarDecal", Texture("skid", 64, 256, Tread, TextureWrapMode.Repeat));
        a.shadow = Mat("Shadow", "UZ/CarDecal", Texture("shadow", 256, 128, Shadow, TextureWrapMode.Clamp));
        a.smoke = Mat("Smoke", "UZ/CarSmoke", Texture("smoke", 128, 128, Puff, TextureWrapMode.Clamp));
        a.fire = Mat("Fire", "UZ/CarFire", (Texture2D)a.smoke.GetTexture("_BaseMap"));
        EditorUtility.SetDirty(a);
        AssetDatabase.SaveAssets();
        Debug.Log("[Cars] effect assets in " + Folder);
    }

    static Material Mat(string name, string shader, Texture2D tex)
    {
        string path = $"{Folder}/{name}.mat";
        var s = Shader.Find(shader);
        if (!s) throw new System.Exception("Shader missing: " + shader);
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m) { m = new Material(s); AssetDatabase.CreateAsset(m, path); }
        m.shader = s; m.SetTexture("_BaseMap", tex); m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    static Texture2D Texture(string name, int w, int h, System.Func<float, float, float> alpha, TextureWrapMode wrap)
    {
        string path = $"{Folder}/{name}.png";
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(alpha((x + 0.5f) / w, (y + 0.5f) / h))));
        File.WriteAllBytes(path, t.EncodeToPNG());
        Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        var i = (TextureImporter)AssetImporter.GetAtPath(path);
        i.wrapMode = wrap; i.alphaIsTransparency = true; i.mipmapEnabled = true; i.anisoLevel = name == "skid" ? 4 : 1;
        i.sRGBTexture = true; i.textureCompression = TextureImporterCompression.CompressedHQ;
        i.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ---- shapes, x and y from 0 to 1 --------------------------------------------------------
    static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }

    /// Noise that repeats in y, so the mark has no seams.
    static float Tile(float x, float y, float fx, int fy) =>
        Mathf.Lerp(Mathf.PerlinNoise(x * fx + 3.1f, y * fy), Mathf.PerlinNoise(x * fx + 3.1f, y * fy - fy), y);

    static float Tread(float x, float y)
    {
        float edge = Smooth(0.02f, 0.14f, x) * Smooth(0.02f, 0.14f, 1f - x);
        float ribs = 0.72f + 0.28f * Mathf.Cos((x - 0.5f) * Mathf.PI * 2f * 5f);         // grooves of the tyre
        float grain = 0.55f + 0.75f * Tile(x, y, 22f, 40) * (0.6f + 0.8f * Tile(x, y, 5f, 9));
        float shoulders = 0.82f + 0.25f * Mathf.Abs(x - 0.5f) * 2f;                      // the shoulders press harder
        return edge * ribs * grain * shoulders;
    }

    static float Shadow(float x, float y)
    {
        if (x < 0.5f)
        {
            // Body: rounded box with a wide soft edge.
            float u = Mathf.Abs(x * 2f - 0.5f) * 2f, v = Mathf.Abs(y - 0.5f) * 2f;
            float dx = Mathf.Max(0f, u - 0.50f) / 0.46f, dy = Mathf.Max(0f, v - 0.72f) / 0.26f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            return Mathf.Pow(1f - Mathf.Clamp01(d), 1.6f);
        }
        float a = (x - 0.75f) * 4f, b = (y - 0.5f) * 2f;
        return Mathf.Pow(1f - Mathf.Clamp01(Mathf.Sqrt(a * a + b * b)), 1.35f);
    }

    static float Puff(float x, float y)
    {
        float a = x * 2f - 1f, b = y * 2f - 1f, r = Mathf.Sqrt(a * a + b * b);
        float n = 0.5f * Mathf.PerlinNoise(x * 4f + 7f, y * 4f + 2f) + 0.3f * Mathf.PerlinNoise(x * 9f + 1f, y * 9f + 5f) + 0.2f * Mathf.PerlinNoise(x * 19f, y * 19f);
        float body = 1f - Smooth(0.25f, 0.98f, r + (0.5f - n) * 0.75f);
        return body * (0.45f + 0.75f * n) * (1f - Smooth(0.82f, 1f, r));
    }
}
