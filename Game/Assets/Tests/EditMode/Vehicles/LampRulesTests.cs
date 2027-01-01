using NUnit.Framework;
using UnityEngine;

/// The user hit lamps and they went on shining. A lamp that is hit breaks, and only that one.
public class LampRulesTests
{
    static readonly Vector3 FL = new Vector3(-0.68f, 0.67f, 1.91f), FR = new Vector3(0.68f, 0.67f, 1.91f), RL = new Vector3(-0.69f, 0.83f, -2.11f), RR = new Vector3(0.69f, 0.83f, -2.11f);
    static float Kmh(float v) => v / 3.6f;

    [Test]
    public void EveryCornerIsItsOwnLamp()
    {
        Assert.AreEqual(0, LampRules.Corner(FL)); Assert.AreEqual(1, LampRules.Corner(FR)); Assert.AreEqual(2, LampRules.Corner(RL)); Assert.AreEqual(3, LampRules.Corner(RR));
    }

    /// Straight into a wall: at walking speed nothing, from about 20 km/h both front lamps, never the rear ones.
    [Test]
    public void AWallBreaksBothFrontLamps()
    {
        Vector3 nose = new Vector3(0f, 0.6f, 2.2f);
        foreach (var l in new[] { FL, FR })
        {
            Assert.IsFalse(LampRules.Breaks(l, nose, Kmh(10f), PieceRules.Edge.Wide), "parking");
            Assert.IsTrue(LampRules.Breaks(l, nose, Kmh(25f), PieceRules.Edge.Wide), "25 km/h into a wall");
        }
        foreach (var l in new[] { RL, RR }) Assert.IsFalse(LampRules.Breaks(l, nose, Kmh(120f), PieceRules.Edge.Wide), "the rear lamps are far away");
    }

    [Test]
    public void ACornerBreaksOnlyTheLampBesideIt([Values(PieceRules.Edge.Corner, PieceRules.Edge.Pole)] PieceRules.Edge edge)
    {
        Vector3 right = new Vector3(0.6f, 0.6f, 2.15f);
        Assert.IsFalse(LampRules.Breaks(FR, right, Kmh(7f), edge), "a touch");
        Assert.IsTrue(LampRules.Breaks(FR, right, Kmh(15f), edge), "the lamp that was hit still shines");
        Assert.IsFalse(LampRules.Breaks(FL, right, Kmh(70f), edge), "the other one was not hit");
    }

    [Test]
    public void APoleInTheMiddleLeavesTheLamps()
    {
        foreach (var l in new[] { FL, FR }) Assert.IsFalse(LampRules.Breaks(l, new Vector3(0f, 0.6f, 2.2f), Kmh(25f), PieceRules.Edge.Pole));
    }

    [Test]
    public void ABulletBreaksTheLampItHits()
    {
        Assert.IsTrue(LampRules.Struck(FR, new Vector3(0.60f, 0.72f, 2.2f)), "right into it");
        Assert.IsFalse(LampRules.Struck(FR, new Vector3(0.1f, 0.67f, 2.2f)), "the grille");
        Assert.IsFalse(LampRules.Struck(FR, new Vector3(0.68f, 0.95f, 2.0f)), "the bonnet");
        Assert.IsFalse(LampRules.Struck(FL, new Vector3(0.60f, 0.72f, 2.2f)), "the other lamp");
        Assert.IsFalse(LampRules.Struck(FR, new Vector3(0.68f, 0.86f, 2.1f)), "a little over it");
        Assert.IsTrue(LampRules.Struck(FR, new Vector3(0.68f, 0.86f, 2.1f), 0.12f), "a shoe is wider than a bullet");
    }
}
