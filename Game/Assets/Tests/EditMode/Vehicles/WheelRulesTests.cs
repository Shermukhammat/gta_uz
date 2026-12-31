using NUnit.Framework;
using UnityEngine;

/// When a crash knocks a wheel off: only a very hard one, and mostly the wheel next to it.
public class WheelRulesTests
{
    // A car like the Cobalt: wheels 0.74 m beside the middle, the front axle 0.85 m behind the bumper.
    static readonly Vector3 Wheel = new Vector3(-0.74f, 0.29f, 1.25f);
    const float Radius = 0.29f, Width = 0.185f, Nose = 2.1f;
    static float AtAWall(float kmh) => kmh / 3.6f * 1.08f;                      // speed a wall takes from a car: a little more than it had, it bounces back
    static float Chance(Vector3 at, float kmh, float bent = 0f) => WheelRules.Chance(AtAWall(kmh), WheelRules.Gap(at, Wheel, Radius, Width), bent);
    static readonly Vector3 Corner = new Vector3(-0.72f, 0.5f, Nose), Middle = new Vector3(0f, 0.5f, Nose), Side = new Vector3(-0.85f, 0.4f, 1.3f);

    [Test] public void TheGapIsMeasuredToTheTyre()
    {
        Assert.AreEqual(0f, WheelRules.Gap(Wheel + new Vector3(0f, 0.3f, 0.1f), Wheel, Radius, Width), 1e-4f, "a hit on the tyre");
        Assert.AreEqual(0.56f, WheelRules.Gap(Corner, Wheel, Radius, Width), 0.01f, "from the corner of the bumper");
        Assert.Greater(WheelRules.Gap(Middle, Wheel, Radius, Width), 0.8f, "from the middle of the bumper");
    }

    [Test] public void NeverInTown([Values(20f, 40f, 60f)] float kmh)
    {
        Assert.AreEqual(0f, Chance(Corner, kmh), "corner"); Assert.AreEqual(0f, Chance(Middle, kmh), "middle");
        if (kmh < 30f) Assert.AreEqual(0f, Chance(Side, kmh), "right at the wheel");
    }

    [Test] public void AVeryHardHitAtTheCornerTakesIt()
    {
        Assert.Greater(Chance(Corner, 90f), 0.2f, "90 km/h"); Assert.AreEqual(1f, Chance(Corner, 120f), 1e-4f, "120 km/h");
        Assert.AreEqual(0f, Chance(Middle, 90f), "the middle of the front never does it");
        Assert.Greater(Chance(Side, 50f), 0.2f, "a wall right at the wheel, 50 km/h");
    }

    [Test] public void MoreSpeedNeverMeansLess([Values(0f, 6f)] float bent)
    {
        float last = 0f;
        for (float v = 0f; v < 150f; v += 5f) { float c = Chance(Corner, v, bent); Assert.GreaterOrEqual(c, last, v + " km/h"); last = c; }
        Assert.GreaterOrEqual(Chance(Corner, 80f, 6f), Chance(Corner, 80f), "a bent one sits looser");
    }

    [Test] public void OnlyTheNearestIsAsked()
    {
        var all = new[] { Wheel, new Vector3(0.74f, 0.29f, 1.25f), new Vector3(-0.74f, 0.29f, -1.35f), new Vector3(0.74f, 0.29f, -1.35f) };
        Assert.AreEqual(0, WheelRules.Nearest(Corner, i => all[i], Radius, Width, 0)); Assert.AreEqual(3, WheelRules.Nearest(new Vector3(0.7f, 0.5f, -2.1f), i => all[i], Radius, Width, 0));
        Assert.AreEqual(1, WheelRules.Nearest(Corner, i => all[i], Radius, Width, 1), "that one is gone already");
        Assert.AreEqual(-1, WheelRules.Nearest(Corner, i => all[i], Radius, Width, 15), "none left");
    }
}
