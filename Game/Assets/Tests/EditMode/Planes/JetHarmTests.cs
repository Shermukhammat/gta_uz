using NUnit.Framework;
using UnityEngine;

/// What a hit does to a plane, and how its moving parts stand.
public class JetHarmTests
{
    static JetHarm.Blow Judge(JetHarm.Where w, float hard, bool heavy = false) => JetHarm.Judge(w, hard, heavy);

    [Test] public void LightHitsOnlyScrape() { foreach (JetHarm.Where w in System.Enum.GetValues(typeof(JetHarm.Where))) Assert.AreEqual(JetHarm.Blow.Scrape, Judge(w, 5f)); }

    [Test] public void NothingBelowAVeryHardBlowIsTheEndAtOnce()
    {
        foreach (JetHarm.Where w in System.Enum.GetValues(typeof(JetHarm.Where))) for (float v = 0.5f; v < JetHarm.Ends; v += 1f) Assert.AreNotEqual(JetHarm.Blow.End, Judge(w, v), $"{w} {v}");
        Assert.AreEqual(JetHarm.Blow.End, Judge(JetHarm.Where.Nose, 60f)); Assert.AreEqual(JetHarm.Blow.Tear, Judge(JetHarm.Where.Wing, 120f)); Assert.AreEqual(JetHarm.Blow.End, Judge(JetHarm.Where.Inner, 120f, true));
    }

    [Test] public void HarderNeverHurtsLess()
    {
        foreach (JetHarm.Where w in System.Enum.GetValues(typeof(JetHarm.Where))) { var last = JetHarm.Blow.None; for (float v = 0f; v < 120f; v += 0.5f) { var b = Judge(w, v); Assert.GreaterOrEqual((int)b, (int)last); last = b; } }
        float h = 0f; for (float v = 0f; v < 60f; v += 1f) { Assert.GreaterOrEqual(JetHarm.Hurts(v), h); h = JetHarm.Hurts(v); } Assert.AreEqual(0f, JetHarm.Hurts(8f)); Assert.Less(JetHarm.Hurts(20f), 40f);
    }

    [Test] public void ManyScrapesSmokeBeforeItBurns()
    {
        var h = new JetHarm(); int n = 0; while (!h.Smokes) { h.Take(JetHarm.Where.Wing, JetHarm.Blow.Scrape, 5f); n++; } Assert.Greater(n, 15); Assert.IsFalse(h.Burning);
        while (!h.Burning) h.Take(JetHarm.Where.Wing, JetHarm.Blow.Scrape, 5f); float t = 0f; while (!h.Step(0.1f)) t += 0.1f; Assert.AreEqual(JetHarm.Burns, t, 0.5f); h.Mend(); Assert.IsTrue(h.Whole);
    }

    [Test] public void TheStickMovesTheRightParts()
    {
        float W(JetSurfaces.Kind k, int side, float roll = 0f, float pull = 0f, float yaw = 0f, float slow = 0f, float brake = 0f, bool ground = false) => JetSurfaces.Want(k, side, roll, pull, yaw, slow, brake, ground);
        Assert.Less(W(JetSurfaces.Kind.Aileron, 1, roll: 1f), 0f, "to the right: the right one goes up"); Assert.Greater(W(JetSurfaces.Kind.Aileron, -1, roll: 1f), 0f);
        Assert.Less(W(JetSurfaces.Kind.Stab, 1, pull: 1f), 0f, "nose up: the tail is pushed down"); Assert.Greater(W(JetSurfaces.Kind.Canard, 1, pull: 1f), 0f);
        Assert.Greater(W(JetSurfaces.Kind.Flap, 1, slow: 1f), 10f); Assert.AreEqual(W(JetSurfaces.Kind.Flap, 1, slow: 1f), W(JetSurfaces.Kind.Flap, -1, slow: 1f));
        Assert.Less(W(JetSurfaces.Kind.Rudder, 1, brake: 1f) * W(JetSurfaces.Kind.Rudder, -1, brake: 1f), 0f, "braking: one to each side");
        foreach (JetSurfaces.Kind k in System.Enum.GetValues(typeof(JetSurfaces.Kind))) Assert.AreEqual(0f, W(k, 1), 1e-4f, "straight on everything lies flat");
    }
}
