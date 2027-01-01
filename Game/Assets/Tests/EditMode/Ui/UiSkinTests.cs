using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// Fonts and pictures of the interface (Assets/UI/UiSkin.asset, made by UiSkinBuilder): is everything really in there?
/// A picture that Unity took for something else is simply missing in the game, without any error.
public class UiSkinTests
{
    static UiSkin Skin => AssetDatabase.LoadAssetAtPath<UiSkin>("Assets/UI/UiSkin.asset");

    [Test]
    public void EveryPictureAndFontIsThere()
    {
        var s = Skin; Assert.IsTrue(s, "UiSkin.asset");
        foreach (var f in typeof(UiSkin).GetFields())
            if (typeof(Object).IsAssignableFrom(f.FieldType) && f.Name != nameof(UiSkin.radarMaterial)) Assert.IsTrue((Object)f.GetValue(s), f.Name + " is missing");
        StringAssert.Contains("UZ DRIVE", s.credits, "the page Mualliflar");
    }

    /// The places of the small pictures are counted in pixels of the sheet, so Unity must not have made it smaller.
    [Test]
    public void EverySmallPictureCanBeCutOut()
    {
        var s = Object.Instantiate(Skin); ((TextureImporter)AssetImporter.GetAtPath("Assets/UI/ui_atlas.png")).GetSourceTextureWidthAndHeight(out int w, out int h);
        try
        {
            Assert.AreEqual(w, s.atlas.width, "width of the sheet"); Assert.AreEqual(h, s.atlas.height, "height of the sheet");
            foreach (var line in s.rects.text.Split('\n')) { var p = line.Trim().Split(' '); if (p.Length >= 6) Assert.IsTrue(s.Get(p[0]), p[0]); }
        }
        finally { Object.DestroyImmediate(s); }
    }

    /// The words at the end of a life or of a chase are drawn from the four channels of their picture, so its numbers must stay as they are.
    [Test]
    public void BigWordsKeepTheirNumbers()
    {
        foreach (var t in new[] { Skin.endDown, Skin.endCaught })
        {
            var i = (TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t));
            Assert.AreEqual(TextureImporterShape.Texture2D, i.textureShape, t.name); Assert.IsFalse(i.sRGBTexture, t.name); Assert.IsFalse(i.mipmapEnabled, t.name);
            Assert.AreEqual(TextureImporterCompression.Uncompressed, i.textureCompression, t.name);
        }
        Assert.AreEqual("UZ/EndWord", Skin.endWord.shader.name);
    }
}
