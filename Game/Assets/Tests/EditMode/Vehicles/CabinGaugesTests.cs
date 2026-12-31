using NUnit.Framework;
using UnityEngine;

/// The speed in figures on the display behind the steering wheel (Sardor).
public class CabinGaugesTests
{
    static int Figure(Vector2[] uv, int place) => Mathf.RoundToInt((uv[place * 4].x * 1024f - 4f) / 26f);     // 10 = empty

    [Test]
    public void SpeedStandsOnTheRight()
    {
        var uv = CabinGauges.Place(7); Assert.AreEqual(10, Figure(uv, 0)); Assert.AreEqual(10, Figure(uv, 1)); Assert.AreEqual(7, Figure(uv, 2));
        uv = CabinGauges.Place(0); Assert.AreEqual(10, Figure(uv, 1)); Assert.AreEqual(0, Figure(uv, 2));
        uv = CabinGauges.Place(60); Assert.AreEqual(10, Figure(uv, 0)); Assert.AreEqual(6, Figure(uv, 1)); Assert.AreEqual(0, Figure(uv, 2));
        uv = CabinGauges.Place(105); Assert.AreEqual(1, Figure(uv, 0)); Assert.AreEqual(0, Figure(uv, 1)); Assert.AreEqual(5, Figure(uv, 2));
    }

    [Test]
    public void FiguresStayInsideTheStrip()
    {
        for (int v = 0; v < 260; v++)
            foreach (var p in CabinGauges.Place(v)) { Assert.That(p.x * 1024f, Is.InRange(3.9f, 290.1f)); Assert.That((1f - p.y) * 1024f, Is.InRange(3.9f, 44.1f)); }
    }
}
