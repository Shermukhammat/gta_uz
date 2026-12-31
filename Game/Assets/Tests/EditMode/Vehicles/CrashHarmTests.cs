using NUnit.Framework;
using UnityEngine;

/// What a crash does to the driver, with and without airbags.
public class CrashHarmTests
{
    static readonly Vector3 Front = Vector3.back, Rear = Vector3.forward, Left = Vector3.right, Right = Vector3.left;
    static float Wall(float kmh) => kmh / 3.6f * 1.05f;
    static float Harm(float kmh, int airbags) { float v = Wall(kmh); return CrashHarm.Of(v, Front, CrashHarm.Opens(airbags, Bags.None, Front, v, false)); }

    [Test]
    public void ABumpHurtsNobodyAndOpensNothing([Values(0, 2, 6)] int airbags)
    {
        foreach (var from in new[] { Front, Rear, Left, Right })
        {
            Assert.AreEqual(Bags.None, CrashHarm.Opens(airbags, Bags.None, from, Wall(12f), false), from + "");
            Assert.AreEqual(0f, CrashHarm.Of(Wall(12f), from, Bags.None), from + "");
        }
    }

    [Test]
    public void AirbagsOpenWhereTheCarWasHit()
    {
        float v = Wall(50f);
        Assert.AreEqual(Bags.Driver | Bags.Passenger, CrashHarm.Opens(2, Bags.None, Front, v, false));
        Assert.AreEqual(Bags.Driver | Bags.Passenger, CrashHarm.Opens(6, Bags.None, Front, v, false));
        Assert.AreEqual(Bags.CurtainL, CrashHarm.Opens(6, Bags.None, Left, v, false), "hit from the left");
        Assert.AreEqual(Bags.CurtainR, CrashHarm.Opens(6, Bags.None, Right, v, false), "hit from the right");
        Assert.AreEqual(Bags.None, CrashHarm.Opens(6, Bags.None, Rear, v, false), "hit from behind");
        Assert.AreEqual(Bags.None, CrashHarm.Opens(2, Bags.None, Left, v, false), "no curtains in this car");
        Assert.AreEqual(Bags.CurtainL, CrashHarm.Opens(6, Bags.None, Left, 5f, true), "a pole comes further in");
        Assert.AreEqual(Bags.None, CrashHarm.Opens(6, Bags.None, Left, 5f, false));
    }

    [Test]
    public void OldCarsHaveNone([Values(20f, 60f, 120f)] float kmh) => Assert.AreEqual(Bags.None, CrashHarm.Opens(0, Bags.None, Front, Wall(kmh), false));

    [Test]
    public void AnAirbagOpensOnce() => Assert.AreEqual(Bags.None, CrashHarm.Opens(2, Bags.Driver | Bags.Passenger, Front, Wall(80f), false));

    [Test]
    public void AnAirbagHelps([Values(40f, 50f, 80f, 100f)] float kmh)
    {
        Assert.Less(Harm(kmh, 2), Harm(kmh, 0) * 0.85f);
        Assert.Less(Harm(kmh, 2), 100f, "alive with an airbag");
    }

    [Test]
    public void HowMuchAWallHurts()
    {
        Assert.That(Harm(50f, 0), Is.InRange(10f, 25f)); Assert.That(Harm(50f, 2), Is.InRange(3f, 14f));
        Assert.That(Harm(80f, 0), Is.InRange(40f, 60f)); Assert.That(Harm(130f, 0), Is.GreaterThan(100f));
        for (float v = 0f; v < 140f; v += 5f) Assert.LessOrEqual(Harm(v, 0), Harm(v + 5f, 0));
    }

    [Test]
    public void OnlyAHardFrontCrashWithoutAirbagThrowsHimOut()
    {
        Assert.AreEqual(0f, CrashHarm.Flies(Wall(55f), Front, Bags.None));
        Assert.That(CrashHarm.Flies(Wall(75f), Front, Bags.None), Is.InRange(0.3f, 0.9f));
        Assert.AreEqual(1f, CrashHarm.Flies(Wall(100f), Front, Bags.None));
        Assert.AreEqual(0f, CrashHarm.Flies(Wall(100f), Front, Bags.Driver | Bags.Passenger), "the bag holds him");
        foreach (var from in new[] { Rear, Left, Right }) Assert.AreEqual(0f, CrashHarm.Flies(Wall(100f), from, Bags.None), from + "");
    }

    [Test]
    public void HeLivesWhenTheCrashWasNotDeadly()
    {
        float v = Wall(90f), left = 100f - CrashHarm.Of(v, Front, Bags.None);
        Assert.That(CrashHarm.AfterFlight(left, v), Is.InRange(5f, 25f), "badly hurt");
        Assert.AreEqual(4f, CrashHarm.AfterFlight(4f, v), "who has less keeps what he has");
        Assert.AreEqual(0f, CrashHarm.AfterFlight(100f, Wall(125f)), "deadly");
    }
}
