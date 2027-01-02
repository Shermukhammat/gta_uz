using NUnit.Framework;
using UnityEngine;

/// The gun of the fighters: rounds, pace, and that it fires along the nose and nowhere else.
public class JetGunTests
{
    [Test] public void AFullDrumLastsTwentySeconds()
    {
        var d = new JetDrum(); int n = 0; float t = 0f;
        while (d.Rounds > 0 && t < 60f) { n += d.Step(1f / 60f, true, true, false); t += 1f / 60f; }
        Assert.AreEqual(JetDrum.Full, n); Assert.AreEqual(20f, t, 0.5f); Assert.AreEqual(0, d.Step(0.1f, true, true, false));
    }

    [Test] public void SlowPicturesDoNotMakeItFireLess()
    {
        foreach (int fps in new[] { 30, 60, 120 }) { var d = new JetDrum(); int n = 0; for (int k = 0; k < fps * 4; k++) n += d.Step(1f / fps, true, true, false); Assert.AreEqual(60, n, 2, fps + " fps"); }
    }

    [Test] public void NothingLeavesOnTheGroundOrUnpressed()
    {
        var d = new JetDrum(); for (int k = 0; k < 100; k++) { Assert.AreEqual(0, d.Step(0.05f, true, false, true)); Assert.AreEqual(0, d.Step(0.05f, false, true, false)); }
        Assert.AreEqual(JetDrum.Full, d.Rounds);
    }

    [Test] public void StandingStillFillsIt()
    {
        var d = new JetDrum(); for (int k = 0; k < 40; k++) d.Step(0.05f, true, true, false); Assert.Less(d.Rounds, JetDrum.Full);
        bool filled = false; float t = 0f; while (!filled && t < 10f) { d.Step(0.05f, false, false, true); filled = d.Filled; t += 0.05f; }
        Assert.IsTrue(filled); Assert.AreEqual(JetDrum.Full, d.Rounds); Assert.AreEqual(JetDrum.Loading, t, 0.11f);
        d.Step(0.05f, false, false, true); Assert.IsFalse(d.Filled);
    }

    [Test] public void EveryFighterHasItBesideItsNose()
    {
        foreach (string id in new[] { "j10", "su57", "f22", "f35" }) { var p = JetGun.Place(id); Assert.Greater(Mathf.Abs(p.x), 0.3f, id); Assert.Less(Mathf.Abs(p.x), 2f, id); Assert.Greater(p.z, 2f, id); }
    }
}
