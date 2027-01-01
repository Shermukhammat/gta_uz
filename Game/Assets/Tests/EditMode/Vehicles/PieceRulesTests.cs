using NUnit.Framework;
using UnityEngine;

/// What a part of a car takes before it hangs or falls, and how it swings.
public class PieceRulesTests
{
    static float Wall(float kmh, float distance = 0f) => PieceRules.Stress(0f, kmh / 3.6f * 1.05f, distance, true);

    [Test]
    public void ABumpHarmsNothing()
    {
        for (var p = CarPart.BumperF; p <= CarPart.WindDR; p++) Assert.AreEqual(PieceState.Fixed, PieceRules.State(p, Wall(12f)), p + "");
    }

    /// A wall in town: at 25 km/h only a dent, at 40 the bumper hangs, at 52 it lies on the road. Doors hold.
    [Test]
    public void ABumperHoldsSmallHitsAndFallsInHardOnes()
    {
        Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.BumperF, Wall(25f))); Assert.AreEqual(PieceState.Hanging, PieceRules.State(CarPart.BumperF, Wall(40f)));
        Assert.AreEqual(PieceState.Off, PieceRules.State(CarPart.BumperF, Wall(52f)));
        Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.Hood, Wall(30f, 0.17f))); Assert.AreEqual(PieceState.Loose, PieceRules.State(CarPart.Hood, Wall(45f, 0.17f)));
        Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.DoorL, PieceRules.Stress(0f, 15f, 1.4f, false)));
    }

    [System.Serializable] class Model { public Vector3 boundsMax = default; public Piece[] parts = default; }
    [System.Serializable] class Piece { public int part = 0; public Vector3 center = default, size = default; }

    /// A wall bends the bonnet of every car, also of a tall one whose bonnet lies half a metre above the middle of the hit. In a small crash it holds.
    [Test]
    public void TheBonnetOfATallCarIsNotOutOfReach()
    {
        int seen = 0;
        foreach (string f in System.IO.Directory.GetFiles(Application.dataPath + "/Cars/Models", "*.json"))
        {
            var m = JsonUtility.FromJson<Model>(System.IO.File.ReadAllText(f)); if (m.parts == null) continue;
            foreach (var h in m.parts)
            {
                if (h.part != (int)CarPart.Hood) continue;
                var box = new Bounds(h.center, h.size); Vector3 at = PieceRules.At(CarPart.Hood, box, new Vector3(0f, 0.55f, m.boundsMax.z)); float away = Mathf.Sqrt(box.SqrDistance(at)); seen++;
                string id = System.IO.Path.GetFileNameWithoutExtension(f);
                Assert.That(PieceRules.State(CarPart.Hood, Wall(54f, away)), Is.InRange(PieceState.Loose, PieceState.Hanging), id); Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.Hood, Wall(30f, away)), id);
            }
        }
        Assert.Greater(seen, 20);
        Vector3 low = new Vector3(0f, 0.1f, 2f); Assert.AreEqual(low, PieceRules.At(CarPart.BumperF, new Bounds(Vector3.up, Vector3.one), low), "only the bonnet");
    }

    /// Two cars of the same weight share the push: into a standing car at 40 km/h nothing falls off.
    [Test]
    public void AHitOnAnotherCarIsHalfAsHard()
    {
        Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.BumperF, PieceRules.Stress(0f, 40f / 3.6f * 0.5f * 1.15f, 0f, true)));
        Assert.GreaterOrEqual(PieceRules.State(CarPart.BumperF, PieceRules.Stress(0f, 70f / 3.6f * 0.5f * 1.15f, 0f, true)), PieceState.Hanging);
    }

    static float After(int crashes, float each) { float had = 0f; for (int i = 0; i < crashes; i++) had = PieceRules.Worn(had, each); return had; }

    [Test]
    public void ManySmallKnocksNeverTearAPartOff()
    {
        Assert.AreEqual(PieceState.Fixed, PieceRules.State(CarPart.BumperF, After(40, PieceRules.Stress(0f, 5f, 0f, true))), "40 knocks at 17 km/h");
        Assert.LessOrEqual(PieceRules.State(CarPart.BumperF, After(40, PieceRules.Stress(0f, 6f, 0f, true))), PieceState.Loose, "40 knocks at 21 km/h");
        Assert.AreEqual(PieceState.Off, PieceRules.State(CarPart.BumperF, After(6, PieceRules.Stress(0f, 9.5f, 0f, true))), "but real crashes add up");
        Assert.AreEqual(5f, PieceRules.Worn(0f, 5f), 1e-4f, "the first crash counts whole"); Assert.AreEqual(9f, PieceRules.Worn(9f, 2f), 1e-4f, "a knock on a broken car changes nothing");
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

    /// The Gelandewagen: its back door turns around upright hinges at the left end, and swings like a door does.
    [Test]
    public void ABackDoorOnUprightHingesSwingsToTheSide()
    {
        Assert.IsTrue(PieceRules.Sideways(Vector3.up)); Assert.IsFalse(PieceRules.Sideways(Vector3.right));
        foreach (float side in new[] { 1f, -1f })                                        // hinges at the left end, at the right end
        {
            float turn = PieceRules.SideTurn(new Vector3(-0.57f * side, 1.3f, -2.07f), new Vector3(0f, 1.3f, -2.3f)); Assert.AreEqual(side, turn);
            Vector3 handle = Quaternion.AngleAxis(60f * turn, Vector3.up) * new Vector3(side, 0f, 0f); Assert.Less(handle.z, -0.8f, "it opens away from the car");
            Vector3 As(Vector3 felt) => PieceRules.LikeADoor(felt, turn);
            Assert.Greater(Swing(CarPart.DoorL, true, 1f, As(Still + Vector3.back * 6f), 0f, 1.5f, 1.1f), 50f, "driving off leaves it behind");
            Assert.Less(Swing(CarPart.DoorL, true, 20f, As(Still + Vector3.forward * 6f), 0f, 1.5f, 1.1f), 1f, "braking shuts it");
            Assert.Greater(Swing(CarPart.DoorL, true, 30f, As(Still + Vector3.left * side * 6f), 0f, 2f, 1.1f), 60f, "thrown towards its hinges it goes on opening");
            Assert.AreEqual(25f, Swing(CarPart.DoorL, true, 25f, As(Still), 0f, 2f, 1.1f), 0.5f, "on a level road it stands where it is");
        }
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

    [Test]
    public void ATouchLeavesOnlyASmallDent()
    {
        PieceRules.Dent(2f, PieceRules.Edge.Wide, Vector3.back, out float touch, out float small);
        PieceRules.Dent(12f, PieceRules.Edge.Wide, Vector3.back, out float crash, out float big);
        Assert.Less(touch, 0.02f); Assert.Less(small, 0.45f); Assert.Greater(crash, 0.2f); Assert.Greater(big, 0.8f);
        float deep = 0f; for (int i = 0; i < 40; i++) deep = PieceRules.Deeper(deep, touch);
        Assert.Less(deep, 0.07f, "forty touches on the same corner");
    }
}
