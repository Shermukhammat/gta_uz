using NUnit.Framework;

public class LidTests
{
    static float Run(Lid l, float most, out bool clapped)
    {
        float t = 0f; clapped = false;
        while (l.Moves && t < most) { t += 0.02f; clapped |= l.Step(0.02f); }
        return t;
    }

    [Test]
    public void ItOpensStaysAndFallsShutWithAClap()
    {
        var l = new Lid(); Assert.IsFalse(l.Moves); l.Move(true, 0.9f);
        float time = Run(l, 5f, out bool clap); Assert.AreEqual(0.9f, time, 0.05f); Assert.AreEqual(1f, l.Open); Assert.IsFalse(clap);
        for (int i = 0; i < 100; i++) l.Step(0.02f); Assert.AreEqual(1f, l.Open, "it stays open");
        l.Move(false, 0.5f); time = Run(l, 5f, out clap); Assert.AreEqual(0.5f, time, 0.05f); Assert.AreEqual(0f, l.Open); Assert.IsTrue(clap);
    }

    [Test]
    public void ItNeverJumpsAndNeverGoesTheWrongWay()
    {
        var l = new Lid(); l.Move(true, 0.9f); float last = 0f;
        while (l.Moves) { l.Step(0.02f); Assert.GreaterOrEqual(l.Open, last); Assert.Less(l.Open - last, 0.09f); last = l.Open; }
        l.Move(false, 0.5f);
        while (l.Moves) { l.Step(0.02f); Assert.LessOrEqual(l.Open, last); Assert.Less(last - l.Open, 0.16f); last = l.Open; }
    }

    [Test]
    public void ASecondTapTurnsItBackWhereItIs()
    {
        var l = new Lid(); l.Move(true, 1f); for (int i = 0; i < 20; i++) l.Step(0.02f);
        float at = l.Open; Assert.That(at, Is.InRange(0.3f, 0.95f)); l.Move(false, 1f); Assert.AreEqual(at, l.Open);
        Assert.Less(Run(l, 5f, out bool clap), 1f); Assert.IsTrue(clap);
        l.Move(true, 1f); l.Step(0.1f); l.Drop(); Assert.AreEqual(0f, l.Open); Assert.IsFalse(l.Moves);
    }
}
