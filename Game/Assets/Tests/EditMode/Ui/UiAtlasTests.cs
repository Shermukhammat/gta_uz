using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

/// The sheet with all small pictures of the interface (Assets/UI/ui_atlas.png) and the list of their places (ui_atlas.txt), both made by Tools/ui.
/// On 2027-01-01 the sheet had grown past the size Unity keeps: it was made smaller, no picture was where the list said, and every page stayed empty.
public class UiAtlasTests
{
    static string Sheet => Application.dataPath + "/UI/ui_atlas.png";

    static void Size(out int w, out int h)
    {
        var head = new byte[24]; using (var f = File.OpenRead(Sheet)) f.Read(head, 0, head.Length);
        int Number(int at) => head[at] << 24 | head[at + 1] << 16 | head[at + 2] << 8 | head[at + 3];
        w = Number(16); h = Number(20);
    }

    static List<KeyValuePair<string, Rect>> Places()
    {
        var all = new List<KeyValuePair<string, Rect>>();
        foreach (var line in File.ReadAllLines(Application.dataPath + "/UI/ui_atlas.txt"))
        {
            var p = line.Trim().Split(' '); if (p.Length < 6) continue;
            float F(int i) => float.Parse(p[i], CultureInfo.InvariantCulture);
            all.Add(new KeyValuePair<string, Rect>(p[0], new Rect(F(1), F(2), F(3), F(4))));
        }
        return all;
    }

    [Test]
    public void UnityKeepsEveryPixelOfIt()
    {
        Size(out int w, out int h);
        var most = Regex.Matches(File.ReadAllText(Sheet + ".meta"), @"maxTextureSize: (\d+)");
        Assert.GreaterOrEqual(most.Count, 2, "the sizes for the editor and for the phone");
        foreach (Match m in most) Assert.GreaterOrEqual(int.Parse(m.Groups[1].Value), Mathf.Max(w, h), $"the sheet is {w}x{h}");
        Assert.LessOrEqual(Mathf.Max(w, h), 4096, "older phones take no larger picture: start a second sheet");
    }

    [Test]
    public void EveryPictureHasAPlaceOfItsOwn()
    {
        Size(out int w, out int h); var all = Places(); var names = new HashSet<string>();
        Assert.Greater(all.Count, 100);
        for (int i = 0; i < all.Count; i++)
        {
            var r = all[i].Value; string n = all[i].Key;
            Assert.IsTrue(names.Add(n), n + " is there twice");
            Assert.IsTrue(r.xMin >= 0f && r.yMin >= 0f && r.xMax <= w && r.yMax <= h && r.width > 0f && r.height > 0f, n + " lies outside the sheet");
            for (int k = 0; k < i; k++) Assert.IsFalse(r.Overlaps(all[k].Value), n + " lies over " + all[k].Key);
        }
    }
}
