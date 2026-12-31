using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// Number plates: every car has its own, written the Uzbek way, and the shader gets the same signs.
public class PlatesTests
{
    [Test]
    public void EveryNewNumberIsAnotherOneAndRight()
    {
        var all = new List<string>(); var seen = new HashSet<string>();
        int here = 0;
        for (int i = 0; i < 3000; i++)
        {
            string n = Plates.New(); all.Add(n);
            Assert.IsTrue(seen.Add(n), n + " twice");
            Assert.IsTrue(Plates.Valid(n), n);
            if (n.StartsWith("01")) here++;
        }
        Assert.Greater(here, 2000, "most cars are from Tashkent");
        Assert.IsTrue(Plates.Taken(all[0])); Assert.IsFalse(Plates.Take(all[0]), "somebody has it");
        foreach (var n in all) Plates.Free(n);
        Assert.IsTrue(Plates.Take(all[0]), "free again"); Plates.Free(all[0]);
    }

    [Test]
    public void OnlyRealFormatsAreAllowed()
    {
        foreach (var n in new[] { "01A274KB", "10Z001AA", "01482RAA", "95777III" }) Assert.IsTrue(Plates.Valid(n), n);
        foreach (var n in new[] { "", null, "01A274K", "01A274KBB", "0AA274KB", "01A27XKB", "00A274KB", "01 274KB", "01a274kb", "012A74KB", "01АA74KB" }) Assert.IsFalse(Plates.Valid(n), n);
        Assert.AreEqual("01A274KB", Plates.Clean(" 01 a-274 kb"));
        Assert.AreEqual("01 A 274 KB", Plates.Pretty("01A274KB"));
        Assert.AreEqual("01 482 RAA", Plates.Pretty("01482RAA"));
    }

    [Test]
    public void TheShaderReadsTheSameSigns()
    {
        const string signs = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        foreach (var n in new[] { "01A274KB", "95Z999ZZ", "01482RAA" })
        {
            Vector4 v = Plates.Code(n);
            string back = "";
            for (int i = 0; i < 4; i++) { int k = Mathf.RoundToInt(Mathf.Abs(v[i])); back += signs[k % 64]; back += signs[k / 64]; }
            Assert.AreEqual(n, back);
            Assert.AreEqual(char.IsDigit(n[2]), v.w < 0f, "company numbers have other gaps");
        }
        Assert.AreEqual(36 + 64 * 36, Plates.Code("").x, "an empty plate");
    }

    [Test]
    public void ANiceNumberCostsMore()
    {
        Assert.AreEqual(1000000, Plates.Price("01A274KB"));
        Assert.AreEqual(3000000, Plates.Price("01A777AA"));
        Assert.AreEqual(3000000, Plates.Price("01777BCD"));
        Assert.Greater(Plates.Price("01A005KB"), Plates.Price("01A272KB"));
        Assert.Greater(Plates.Price("01A272KB"), Plates.Price("01A273KB"));
        for (int i = 0; i < 200; i++) { string n = Plates.New(); Plates.Free(n); Assert.That(Plates.Price(n), Is.InRange(1000000, 3000000)); }
    }
}
