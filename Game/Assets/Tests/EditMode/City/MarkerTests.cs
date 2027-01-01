using NUnit.Framework;

public class MarkerTests
{
    [TestCase(2.6f)] [TestCase(4f)]
    public void ABigRingIsFaintWhenHisCarStandsInIt(float radius)
    {
        Assert.Less(Marker.Seen(radius, 6.5f), 0.2f, "the camera stands 6 m behind the car");
        Assert.Less(Marker.Seen(radius, 1f), 0.2f);
        Assert.AreEqual(1f, Marker.Seen(radius, 30f), 0.01f, "from far away it calls him");
    }

    [Test]
    public void ASmallRingAtADoorCanStillBeSeen()
    {
        Assert.Greater(Marker.Seen(0.6f, 3f), 0.5f); Assert.AreEqual(1f, Marker.Seen(0.6f, 20f), 0.01f);
        for (float d = 0f; d < 30f; d += 0.5f) Assert.GreaterOrEqual(Marker.Seen(1.35f, d + 0.5f), Marker.Seen(1.35f, d));
    }
}
