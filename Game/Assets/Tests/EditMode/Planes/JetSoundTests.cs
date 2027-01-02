using NUnit.Framework;
using UnityEngine;

/// The mixing of the recordings while flying: louder with the gas, no jumps, duller from the seat.
public class JetSoundTests
{
    /// All layers together, in dB. They are made equally loud, so their volumes can be added.
    static float Loud(JetSound.Mix m) => 10f * Mathf.Log10(m.idle * m.idle + m.roar * m.roar + m.burn * m.burn + m.fan * m.fan + m.wind * m.wind + m.inside * m.inside + 1e-6f);

    [Test] public void MoreGasIsLouderWithoutAJump([Values(false, true)] bool heavy, [Values(false, true)] bool seat, [Values(0f, 0.6f)] float speed)
    {
        float last = Loud(JetSound.Of(heavy, 1f, 0f, 0f, speed, seat)), first = last;
        for (int i = 1; i <= 20; i++)
        {
            float now = Loud(JetSound.Of(heavy, 1f, i / 20f, 0f, speed, seat));
            Assert.That(now, Is.GreaterThanOrEqualTo(last - 0.01f)); Assert.That(now - last, Is.LessThan(1f)); last = now;
        }
        Assert.That(last - first, Is.GreaterThan(seat ? 1.5f : 3f));          // in the seat the cabin and the wind are always there
    }

    [Test] public void TheAfterburnerIsTheLoudest()
    {
        var dry = JetSound.Of(false, 1f, 1f, 0f, 0.3f, false); var wet = JetSound.Of(false, 1f, 1f, 1f, 0.3f, false);
        Assert.That(Loud(wet) - Loud(dry), Is.InRange(1.5f, 5f));
    }

    /// The fan of the F-35: only while it stands on its jets, and louder than the engine alone, but not than the afterburner.
    [Test] public void TheFanIsHeardWhileItStandsOnItsJets([Values(false, true)] bool seat)
    {
        var flies = JetSound.Of(false, 1f, 0.82f, 0f, 0f, seat); var stands = JetSound.Of(false, 1f, 0.82f, 0f, 0f, seat, 1f); Assert.That(flies.fan, Is.EqualTo(0f));
        Assert.That(Loud(stands) - Loud(flies), Is.InRange(0.5f, 3f)); Assert.That(Loud(stands), Is.LessThan(Loud(JetSound.Of(false, 1f, 1f, 1f, 0f, seat))));
        float last = 0f; for (int i = 0; i <= 10; i++) { var m = JetSound.Of(false, 1f, 0.5f, 0f, 0f, seat, i / 10f); Assert.That(m.fanPitch, Is.GreaterThan(last)); Assert.That(m.fan, Is.GreaterThanOrEqualTo(0f)); last = m.fanPitch; }
    }

    [Test] public void FromTheSeatTheEngineIsDuller([Values(false, true)] bool heavy, [Values(0f, 0.5f, 1f)] float gas)
    {
        var far = JetSound.Of(heavy, 1f, gas, 0f, 0.5f, false); var near = JetSound.Of(heavy, 1f, gas, 0f, 0.5f, true);
        Assert.That(near.idle, Is.LessThan(far.idle * 0.6f)); Assert.That(near.roar, Is.LessThanOrEqualTo(far.roar * 0.6f));
        Assert.That(far.inside, Is.EqualTo(0f)); Assert.That(near.inside, Is.GreaterThan(0.2f));
    }

    [Test] public void AnEngineStartsLowAndRisesAndIsSilentWhenOff([Values(false, true)] bool heavy)
    {
        Assert.That(Loud(JetSound.Of(heavy, 0f, 1f, 1f, 0f, false)), Is.LessThan(-50f));
        float pitch = 0f;
        for (int i = 0; i <= 10; i++) { var m = JetSound.Of(heavy, i / 10f, 0f, 0f, 0f, false); Assert.That(m.idlePitch, Is.GreaterThan(pitch)); pitch = m.idlePitch; }
        Assert.That(pitch, Is.InRange(0.85f, 1.1f));
    }

    [Test] public void GlidingFastOneHearsTheWind() { var m = JetSound.Of(false, 1f, 0f, 0f, 1f, false); Assert.That(m.wind, Is.GreaterThan(0.25f)); Assert.That(m.roar, Is.EqualTo(0f)); }
}
