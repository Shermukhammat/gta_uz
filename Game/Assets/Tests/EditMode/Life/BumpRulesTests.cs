using NUnit.Framework;
using UnityEngine;

/// When does a car of the traffic wake up, and what does its driver do after a bump?
public class BumpRulesTests
{
    // A car of 4.4 x 1.7 m at x, z, turned by yaw.
    static BumpRules.Shape Car(float x, float z, float yaw = 0f)
    {
        float r = yaw * Mathf.Deg2Rad;
        return new BumpRules.Shape { mid = new Vector2(x, z), ahead = new Vector2(Mathf.Sin(r), Mathf.Cos(r)), length = 2.2f, width = 0.85f };
    }

    [Test]
    public void GapIsTheFreeSpaceBetweenTheOutlines()
    {
        Assert.AreEqual(1f, BumpRules.Gap(Car(0f, 0f), Car(0f, 5.4f), Vector2.zero), 0.001f, "bumper to bumper");
        Assert.AreEqual(0.3f, BumpRules.Gap(Car(0f, 0f), Car(2f, 1f), Vector2.zero), 0.001f, "side by side");
        Assert.AreEqual(0f, BumpRules.Gap(Car(0f, 0f), Car(0f, 5.4f), new Vector2(0f, 1.2f)), 0.001f, "after driving on");
        Assert.AreEqual(0.5f, BumpRules.Gap(Car(0f, 0f), Car(0f, 3.55f, 90f), Vector2.zero), 0.001f, "nose to its side");
        Assert.AreEqual(5f, BumpRules.Gap(Car(0f, 0f), Car(1.7f + 3f, 4.4f + 4f), Vector2.zero), 0.001f, "corner to corner");
    }

    [Test]
    public void ACarWakesBeforeAHitAtAnySpeed([Values(0.4f, 2f, 8f, 20f, 50f)] float speed)
    {
        // It must have its physics at least two physics steps before the bumpers meet, and not long before.
        float wake = -1f;
        for (float gap = 12f; gap > 0f; gap -= speed * 0.02f) if (BumpRules.Meets(Car(0f, 0f), Car(0f, 4.4f + gap), new Vector2(0f, speed), Vector2.zero)) { wake = gap; break; }
        Assert.Greater(wake, speed * 0.04f); Assert.Less(wake, speed * 0.17f + 0.08f);
    }

    [Test]
    public void PassingCloseByWakesNobody([Values(1f, 10f, 30f)] float speed)
    {
        for (float z = -30f; z < 30f; z += speed * 0.02f) Assert.IsFalse(BumpRules.Meets(Car(0f, z), Car(1.7f + 0.15f, 0f), new Vector2(0f, speed), new Vector2(0f, 1f)), $"at {z:F1} m");
    }

    [Test]
    public void LeaningOnASideWakesIt() => Assert.IsTrue(BumpRules.Meets(Car(0f, 0f), Car(1.7f + 0.05f, 1f), new Vector2(0.3f, 2f), Vector2.zero));

    [Test]
    public void PushingWithTheNoseAgainstItWakesItAlsoWithoutSpeed()
    {
        Assert.IsTrue(BumpRules.Meets(Car(0f, 0f), Car(0f, 4.41f), Vector2.zero, new Vector2(0f, 0.3f)), "gas");
        Assert.IsFalse(BumpRules.Meets(Car(0f, 0f), Car(0f, 4.41f), Vector2.zero, new Vector2(0f, -1f)), "backing away from it");
        Assert.IsFalse(BumpRules.Meets(Car(0f, 0f), Car(0f, 4.41f), new Vector2(0f, 0.01f), Vector2.zero), "both just stand there");
        Assert.IsTrue(BumpRules.Meets(Car(0f, 0f), Car(0f, -4.41f), Vector2.zero, new Vector2(0f, -0.5f)), "backing into it");
    }

    [Test]
    public void ALightTouchIsForgottenSoonAHardHitIsNot()
    {
        Assert.AreEqual(0f, BumpRules.StandsFor(0.4f, 0.5f), "hardly felt");
        Assert.Less(BumpRules.StandsFor(1.5f, 0.5f), 2f); Assert.Greater(BumpRules.StandsFor(1.5f, 0.5f), 0.5f);
        Assert.Greater(BumpRules.StandsFor(5f, 0.5f), 2.5f);
        Assert.Greater(BumpRules.StandsFor(11f, 0.5f), 8f);
        Assert.Greater(BumpRules.StandsFor(5f, 0f), BumpRules.StandsFor(5f, 1f), "nerves");
        for (float v = 0f; v < 30f; v += 0.1f) Assert.GreaterOrEqual(BumpRules.StandsFor(v + 0.1f, 0.5f), BumpRules.StandsFor(v, 0.5f), "a harder hit never counts less");
        Assert.IsFalse(BumpRules.Warns(2f)); Assert.IsTrue(BumpRules.Warns(6f));
        Assert.IsFalse(BumpRules.Honks(0.3f, 1f)); Assert.IsTrue(BumpRules.Honks(2f, 1f)); Assert.IsFalse(BumpRules.Honks(2f, 0.1f));
    }
}
