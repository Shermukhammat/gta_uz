using NUnit.Framework;
using UnityEngine;

/// The way down with the catapult seat.
public class ChuteTests
{
    const float Dt = 1f / 50f;
    static float Down(Chute c, Vector3 way, out float top, out float hard) { float t = 0f; top = c.position.y; hard = 0f; while (c.Now != Chute.Phase.Down && t < 400f) { hard = -c.velocity.y; c.Step(Dt, way, 0f); top = Mathf.Max(top, c.position.y); t += Dt; } return t; }

    [Test] public void FromTheGroundItThrowsHimHighEnoughForTheParachute()
    {
        var c = new Chute(new Vector3(0f, 2f, 0f), Vector3.zero, Vector3.up, 0f); float t = Down(c, Vector3.zero, out float top, out float hard); Assert.That(top, Is.InRange(25f, 110f)); Assert.Less(hard, 6.5f); Assert.Greater(t, 5f); Assert.AreEqual(1f, c.Open);
    }

    [Test] public void AlwaysASoftLanding([Values(60f, 400f)] float from, [Values(70f, 200f)] float speed, [Values(0f, 90f, 180f)] float bank)
    {
        var c = new Chute(new Vector3(0f, from, 0f), Vector3.forward * speed, Quaternion.Euler(0f, 0f, bank) * Vector3.up, 0f); Down(c, Vector3.zero, out _, out float hard); Assert.Less(hard, 7f, "too hard for his legs");
    }

    /// From the highest place he is down within a minute, and still softly.
    [Test] public void FromHighUpItDoesNotTakeMinutes()
    {
        var c = new Chute(new Vector3(0f, 900f, 0f), Vector3.forward * 120f, Vector3.up, 0f); float t = Down(c, Vector3.zero, out _, out float hard); Assert.Less(t, 90f); Assert.AreEqual(Chute.Sinks, hard, 0.5f);
    }

    [Test] public void HeGoesWhereTheStickPoints([Values(0f, 90f, 180f, 250f)] float to)
    {
        var c = new Chute(new Vector3(0f, 300f, 0f), Vector3.zero, Vector3.up, 0f); Vector3 d = Quaternion.Euler(0f, to, 0f) * Vector3.forward; Down(c, d, out _, out _); Vector3 p = c.position; p.y = 0f; Assert.Greater(Vector3.Dot(p.normalized, d), 0.9f); Assert.Greater(p.magnitude, 150f);
    }

    [Test] public void HeSwingsButCalmsDown()
    {
        var c = new Chute(new Vector3(0f, 900f, 0f), Vector3.forward * 180f, Vector3.up, 0f); float most = 0f; for (float t = 0f; t < 25f; t += Dt) { c.Step(Dt, Vector3.zero, 0f); most = Mathf.Max(most, c.Swing.magnitude); } Assert.Greater(most, 10f); Assert.Less(c.Swing.magnitude, 2f);
    }
}
