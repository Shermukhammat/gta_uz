using NUnit.Framework;

/// When one sees the air round a fighter.
public class JetAirTests
{
    [Test] public void CalmFlightIsClear() { Assert.AreEqual(0f, JetAir.Mist(1f, 140f)); Assert.AreEqual(0f, JetAir.Trail(1.5f, 140f)); Assert.AreEqual(0f, JetAir.Cone(140f, 205f, 0f)); Assert.AreEqual(0f, JetAir.Wind(120f, 205f)); }

    [Test] public void AHardTurnDrawsTrailsFirstAndMistThen()
    {
        Assert.Greater(JetAir.Trail(4f, 130f), 0.5f); Assert.AreEqual(0f, JetAir.Mist(4f, 130f)); Assert.Greater(JetAir.Mist(7f, 130f), 0.7f); Assert.AreEqual(0f, JetAir.Mist(7f, 50f), "slow air has no mist");
    }

    [Test] public void TheConeStandsOnlyNearItsSpeed([Values(195f, 205f, 215f, 220f)] float top)
    {
        Assert.AreEqual(1f, JetAir.Cone(top * JetAir.Sound, top, 1f)); Assert.AreEqual(0f, JetAir.Cone(top, top, 1f)); Assert.AreEqual(0f, JetAir.Cone(top * 0.84f, top, 1f)); Assert.AreEqual(0f, JetAir.Cone(top * JetAir.Sound, top, 0f));
    }

    [Test] public void TheShapesAreSmall() => Assert.Less(JetAir.Ball().triangles.Length * 2 + JetAir.Skirt().triangles.Length + JetAir.Lines().triangles.Length, 3 * 1100);
}
