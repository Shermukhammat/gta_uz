using NUnit.Framework;

/// How strong somebody is, and how long it takes to tear oneself free.
public class TussleTests
{
    /// Plays it with so many taps a second. > 0 = the player won after so many seconds, < 0 = he lost.
    static float Play(Tussle t, float taps, float more = 0f)
    {
        const float dt = 1f / 60f; float next = 0f;
        for (float s = 0f; s < 30f; s += dt) { bool tap = taps > 0f && s >= next; if (tap) next += 1f / taps; int end = t.Step(dt, tap, more); if (end != 0) return end * s; }
        return 0f;
    }

    static Tussle Make(System.Action<Tussle> how) { var t = new Tussle(); how(t); return t; }

    [Test]
    public void WhoDoesNothingIsTaken()
    {
        float s = Play(Make(t => t.Held(1.12f)), 0f); Assert.That(-s, Is.InRange(1.2f, 2.5f), "but not at once");
        Assert.That(-Play(Make(t => t.Lying(1.12f)), 0f), Is.InRange(1.4f, 2.7f), "the handcuffs click first or soon after");
    }

    [Test]
    public void QuickFingersSetHimFree()
    {
        Assert.That(Play(Make(t => t.Held(1.12f)), 6f), Is.InRange(0.8f, 4f)); Assert.Less(Play(Make(t => t.Held(1.12f)), 2f), 0f, "slow ones do not");
        Assert.Greater(Play(Make(t => t.Held(0.92f)), 7f), 0f, "she can do it too"); Assert.Less(Play(Make(t => t.Held(1.12f)), 5f, 0.26f), 0f, "three against one is too much for that");
        Assert.Greater(Play(Make(t => t.Clings(1.12f, 1.12f)), 6f), 0f, "at the wheel");
    }

    [Test]
    public void LyingItIsHarder()
    {
        float slow = Play(Make(t => t.Lying(1.12f)), 2f); Assert.IsTrue(slow < 0f || slow > 2.7f, "too slow"); float s = Play(Make(t => t.Lying(1.12f)), 7f); Assert.That(s, Is.InRange(1.2f, 2.7f), "before they click");
    }

    [Test]
    public void MachinesDoNotCount() => Assert.Greater(Play(Make(t => t.Held(1.12f)), 60f), 0.3f);

    [Test]
    public void MenAndWomenDiffer()
    {
        float men = 0f, women = 0f, weak = 9f, strong = 0f; int beats = 0;
        for (int i = 0; i < 400; i++) { float m = Might.Of(i, false, 1.4f), w = Might.Of(i, true, 1.4f); men += m / 400f; women += w / 400f; weak = UnityEngine.Mathf.Min(weak, m); strong = UnityEngine.Mathf.Max(strong, w); if (w > Might.Of(i * 7 + 3, false, 1.4f)) beats++; }
        Assert.That(men, Is.InRange(0.95f, 1.05f)); Assert.That(women, Is.InRange(0.67f, 0.77f)); Assert.Greater(strong, weak, "a strong woman beats a weak man"); Assert.That(beats, Is.InRange(4, 120));
        Assert.AreEqual(Might.Of(77, true, 1.4f), Might.Of(77, true, 1.4f)); Assert.Less(Might.Of(5, false, 0.9f), Might.Of(5, false, 1.4f), "old people");
    }

    [Test]
    public void DriversArePulledOutByTheStronger()
    {
        Assert.Greater(Play(Make(t => t.Tears(1.12f, 0.7f, 0.5f)), 0f), 0f, "a weak one without a tap"); Assert.Less(Play(Make(t => t.Tears(0.92f, 1.28f, 0f)), 0f), 0f, "a strong one holds on");
        Assert.Less(Play(Make(t => t.Tears(1.04f, 1.25f, 0f)), 0f), 0f, "and nobody stands there for ever");
        Assert.That(Play(Make(t => t.Tears(1.12f, 1.28f, 0f)), 6f), Is.InRange(0.8f, 3f), "with taps he comes out too");
    }
}
