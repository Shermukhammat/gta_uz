using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// Fonts and pictures of the interface. All pictures live in one atlas; ui_atlas.txt holds "name x y w h border" lines.
public class UiSkin : ScriptableObject
{
    public Texture2D atlas;
    public TextAsset rects;
    public Texture2D logoWide, logoStacked;
    public Texture2D endDown, endCaught; public Material endWord;      // the big words at the end of a life or of a chase (EndWord)
    public Font text, bold, title;       // medium, semi-bold, extra-bold italic
    public Texture2D radarMap;           // top view of the city, north up
    public Rect radarWorld = new Rect(-1000, -1000, 2000, 2000);   // metres covered by radarMap (x, z)
    public Material radarMaterial;
    [TextArea(4, 40)] public string credits = "";

    [NonSerialized] Dictionary<string, Sprite> sprites;

    public Sprite Get(string name)
    {
        if (sprites == null) Load();
        return sprites.TryGetValue(name, out var s) ? s : null;
    }

    void Load()
    {
        sprites = new Dictionary<string, Sprite>();
        if (!atlas || !rects) return;
        foreach (var line in rects.text.Split('\n'))
        {
            var p = line.Trim().Split(' ');
            if (p.Length < 6) continue;
            float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
            float b = F(5), cut = p[0] == "white" ? 3f : 0f;      // plain colour: stay away from the soft edge
            sprites[p[0]] = Sprite.Create(atlas, new Rect(F(1) + cut, F(2) + cut, F(3) - 2 * cut, F(4) - 2 * cut), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
            sprites[p[0]].name = p[0];
        }
    }

    public static Sprite Whole(Texture2D t) => t ? Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect) : null;
}
