using NUnit.Framework;
using UnityEngine;

/// The way back of a view that the player has turned with his finger.
public class LookBackTests
{
    const float Dt = 1f / 60f;
    LookBack look; Vector2 at; float most, jerk, before;

    [SetUp] public void Fresh() { look = new LookBack(); at = Vector2.zero; most = jerk = before = 0f; }

    /// Lets time pass and measures how fast the view turns and how suddenly.
    void Pass(float seconds, float kmh, bool finger = false, bool free = false)
    {
        for (float t = 0f; t < seconds; t += Dt)
        {
            Vector2 was = at; at = look.Step(at, finger, kmh, free, Dt);
            float v = (at - was).magnitude / Dt; jerk = Mathf.Max(jerk, Mathf.Abs(v - before)); most = Mathf.Max(most, v); before = v;
        }
    }

    void Turn(float right, float down) { look.Touch(); at = new Vector2(right, down); before = 0f; }

    [Test]
    public void ItWaitsAndThenSwingsBackGently([Values(40f, 110f, 178f, -90f)] float side)
    {
        Turn(side, 12f); Pass(3f, 50f, finger: true); Assert.AreEqual(side, at.x, 0.01f, "as long as the finger is on the screen");
        Pass(LookBack.Hold - 0.05f, 50f); Assert.AreEqual(side, at.x, 0.01f, "and a moment longer"); Assert.AreEqual(12f, at.y, 0.01f);
        Pass(0.25f, 50f); Assert.Greater(Mathf.Abs(at.x), Mathf.Abs(side) * 0.75f, "no jump at the start"); Assert.Less(Mathf.Abs(at.x), Mathf.Abs(side) * 0.99f);
        Pass(1.9f, 50f); Assert.Less(Mathf.Abs(at.x), Mathf.Max(3f, Mathf.Abs(side) * 0.03f), "two seconds later it is behind the car"); Assert.Less(Mathf.Abs(at.y), 1f);
        Pass(1.5f, 50f); Assert.AreEqual(0f, at.magnitude, 0.001f);
        Assert.Less(most, 1.4f * Mathf.Abs(side) + 30f, "degrees per second"); Assert.Less(jerk, 0.25f * Mathf.Abs(side) + 8f, "it starts and ends without a jerk");
    }

    [Test]
    public void StandingStillItStaysAndDrivingOffBringsItBack()
    {
        Turn(150f, 20f); Pass(20f, 0f); Assert.AreEqual(150f, at.x, 0.01f, "he looks at his car"); Assert.AreEqual(20f, at.y, 0.01f);
        Pass(0.5f, 20f); Assert.AreEqual(150f, at.x, 0.01f, "not in the moment he drives off"); Pass(2.6f, 20f); Assert.Less(Mathf.Abs(at.x), 5f);
    }

    [Test]
    public void AFingerStopsTheWayBack()
    {
        Turn(120f, 0f); Pass(LookBack.Hold + 0.4f, 60f); float there = at.x; Assert.Less(there, 110f); Assert.Greater(there, 20f);
        look.Touch(); at.x += 10f; Pass(1f, 60f, finger: true); Assert.AreEqual(there + 10f, at.x, 0.01f); Pass(LookBack.Hold - 0.1f, 60f); Assert.AreEqual(there + 10f, at.x, 0.01f, "the wait begins again");
    }

    [Test]
    public void ADoubleTapBringsItBackAtOnce([Values(false, true)] bool free)
    {
        Turn(170f, 30f); Pass(1f, 0f, free: free); look.Home(); Assert.IsTrue(look.Homing); Pass(1.1f, 0f, free: free); Assert.Less(at.magnitude, 6f, "also standing still");
        Pass(1f, 0f, free: free); Assert.AreEqual(0f, at.magnitude, 0.001f); Assert.IsFalse(look.Homing);
    }

    [Test]
    public void TheFreeViewStaysButForgivesASlip()
    {
        Turn(60f, 15f); Pass(20f, 80f, free: true); Assert.AreEqual(60f, at.x, 0.01f); Assert.AreEqual(15f, at.y, 0.01f);
        Turn(5f, 15f); Pass(4f, 80f, free: true); Assert.Less(at.x, 0.3f); Assert.AreEqual(15f, at.y, 0.01f, "the height is his choice");
        Turn(5f, 0f); Pass(4f, 0f, free: true); Assert.AreEqual(5f, at.x, 0.01f, "not while standing still");
    }
}
