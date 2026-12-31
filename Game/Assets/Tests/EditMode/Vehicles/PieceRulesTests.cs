using NUnit.Framework;
using UnityEngine;

/// What a part of a car takes before it hangs or falls, and how it swings.
public class PieceRulesTests
{
    static float Wall(float kmh, float distance = 0f) => PieceRules.Stress(0f, kmh / 3.6f * 1.05f, distance, true);

    [Test]
    public void ABumpHarmsNothing()
    {
        for (var p = CarPart.BumperF; p <= CarPart.WindDR; p++) Assert.AreEqual(PieceState.Fixed, PieceRules.State(p, Wall(8.5f)), p + "");
    }

    [Test]
    public void AWallAtFortyTakesTheBumper()
    {
        Assert.AreEqual(PieceState.Off, PieceRules.State(CarPart.BumperF, Wall(40f)));
        Assert.AreEqual(PieceState.Loose, PieceRules.State(CarPart.Hood, Wall(40f, 0.17f)));
        Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.DoorL, PieceRules.Stress(0f, 11.7f, 1.4f, false)));
    }

    [Test]
    public void FasterIsNeverGentler()
    {
        for (var p = CarPart.BumperF; p <= CarPart.WindDR; p++)
        {
            var was = PieceState.Fixed;
            for (float v = 0f; v < 200f; v += 5f) { var now = PieceRules.State(p, Wall(v)); Assert.GreaterOrEqual((int)now, (int)was, $"{p} at {v}"); was = now; }
            Assert.AreEqual(PieceState.Off, was, p + " survives a wall at 200");
        }
    }

    /// Physics reports one crash as many contacts: together they must count like one.
    [Test]
    public void OneCrashInManyContactsCountsOnce([Values(1, 3, 10)] int contacts)
    {
        float sum = 0f, before = 0f;
        for (int i = 1; i <= contacts; i++) { float now = 14f * i / contacts; sum += PieceRules.Stress(before, now, 0.2f, true); before = now; }
        Assert.AreEqual(PieceRules.Stress(0f, 14f, 0.2f, true), sum, 1e-3f);
    }

    [Test]
    public void AHitFarAwayDoesNotReachAPart() => Assert.AreEqual(0f, PieceRules.Stress(0f, 30f, 1.0f, true));

    [Test]
    public void TheSideThatWasHitSuffersMost()
    {
        Assert.IsTrue(PieceRules.Faces(CarPart.BumperF, Vector3.back)); Assert.IsFalse(PieceRules.Faces(CarPart.BumperR, Vector3.back));
        Assert.IsTrue(PieceRules.Faces(CarPart.DoorL, Vector3.right), "a push to the right comes from the left"); Assert.IsFalse(PieceRules.Faces(CarPart.DoorR, Vector3.right));
        Assert.IsTrue(PieceRules.Faces(CarPart.Boot, Vector3.forward));
    }

    // ------------------------------------------------------------------ swinging
    static readonly Vector3 Still = new Vector3(0f, -9.81f, 0f);

    static float Swing(CarPart p, bool hangs, float angle, Vector3 felt, float speed, float seconds, float length = 1f, float lay = 0f, float kick = 0f)
    {
        float v = kick;
        for (float t = 0f; t < seconds; t += 0.01f)
        {
            PieceRules.Swing(p, hangs, length, lay, felt, speed, Mathf.Sin(t * 9f), PieceRules.Widest(p), 0.01f, ref angle, ref v);
            Assert.That(angle, Is.InRange(0f, PieceRules.Widest(p) + 0.01f)); Assert.IsFalse(float.IsNaN(angle));
        }
        return angle;
    }

    [Test]
    public void ABonnetFallsShutAndTheWindLiftsIt()
    {
        Assert.Less(Swing(CarPart.Hood, true, 30f, Still, 0f, 3f), 1f, "its weight");
        Assert.Greater(Swing(CarPart.Hood, true, 8f, Still, 25f, 1.5f), 45f, "90 km/h");
    }

    [Test]
    public void ABumperDropsToTheRoad() => Assert.Greater(Swing(CarPart.BumperF, true, 0f, Still, 0f, 1f, 1.5f), 8.5f);

    [Test]
    public void DoorsSwingOutInABend()
    {
        // The car turns left: everything is pushed to the right.
        Vector3 felt = Still + Vector3.right * 6f;
        Assert.Greater(Swing(CarPart.DoorR, true, 1f, felt, 0f, 1.5f), 50f); Assert.Less(Swing(CarPart.DoorL, true, 5f, felt, 0f, 1.5f), 1f);
        Assert.Greater(Swing(CarPart.DoorL, true, 1f, Still - Vector3.right * 6f, 0f, 1.5f), 50f);
    }

    [Test]
    public void BrakingThrowsOpenDoorsForward() => Assert.Greater(Swing(CarPart.DoorL, true, 20f, Still + Vector3.forward * 8f, 0f, 1f), 50f);

    [Test]
    public void ATailgateStandsHalfOpenAndABootFallsShut()
    {
        Assert.That(Swing(CarPart.Boot, true, 5f, Still, 0f, 3f, 0.9f, -80f), Is.InRange(20f, 50f), "its gas springs hold a tailgate half open");
        Assert.Less(Swing(CarPart.Boot, true, 12f, Still, 0f, 3f, 0.6f, -20f), 5f, "without a push the lid lies down");
        Assert.Greater(Swing(CarPart.Boot, true, 5f, Still, 0f, 0.25f, 0.6f, -20f, 420f), 25f, "a crash throws it up");
    }

    [Test]
    public void ALoosePartOnlyRattles([Values(CarPart.Hood, CarPart.Boot, CarPart.DoorL, CarPart.DoorR, CarPart.BumperF, CarPart.BumperR)] CarPart p)
    {
        float a = Swing(p, false, 0f, Still + new Vector3(4f, 0f, -5f), 12f, 2f);
        Assert.That(a, Is.InRange(0.3f, 7f));
    }

    // ------------------------------------------------------------------ dents
    [Test]
    public void APoleGoesInDeeperThanAWall()
    {
        PieceRules.Dent(9f, PieceRules.Edge.Wide, Vector3.back, out float wall, out float wide);
        PieceRules.Dent(9f, PieceRules.Edge.Pole, Vector3.back, out float pole, out float narrow);
        PieceRules.Dent(9f, PieceRules.Edge.Corner, Vector3.back, out float corner, out _);
        Assert.Greater(pole, wall * 1.7f); Assert.Less(narrow, wide); Assert.That(corner, Is.InRange(wall, pole));
        PieceRules.Dent(40f, PieceRules.Edge.Wide, Vector3.right, out float door, out _);
        Assert.LessOrEqual(door, 0.22f, "somebody sits behind it");
    }
}
