using NUnit.Framework;
using UnityEngine;

/// The place of the speed and the fuel on screens of every width. That nothing really lies on them is looked at on the finished screens by
/// Tools/sim/ScreenTests.cs.
public class SpeedPlaceTests
{
    static void Edges(float wide, bool inside, float phone, out float from, out float to, out float size)
    {
        SpeedPlace.Find(wide, inside, phone, out float x, out size);
        from = wide * 0.5f + x - SpeedPlace.Left * size; to = wide * 0.5f + x + SpeedPlace.Right * size;
    }

    [Test]
    public void TheFuelEndsBeforeTheBrakePedal([Values(1822f, 1920f, 2062f, 2160f, 2242f, 2338f, 2436f, 2560f)] float wide, [Values] bool inside)
    {
        Edges(wide, inside, 0f, out float from, out float to, out float size);
        Assert.LessOrEqual(to, wide - SpeedPlace.Brake - 30f, "the fuel");
        Assert.GreaterOrEqual(from, SpeedPlace.Steering + 14f, "the speed");
        Assert.AreEqual(inside ? 1f : 1.22f, size, 0.001f);
    }

    [Test]
    public void TheHerosPhonePushesThemAside([Values(1920f, 2062f, 2160f, 2242f, 2338f, 2436f)] float wide, [Values] bool inside)
    {
        float phone = HeroPhone.Left(wide);
        Edges(wide, inside, phone, out float from, out float to, out float size);
        Assert.LessOrEqual(to, phone - 14f); Assert.GreaterOrEqual(from, SpeedPlace.Steering + 14f);
        Assert.GreaterOrEqual(size, 0.8f, "still easy to read");
    }

    /// The user's phone, 2436 wide, keeps 98 points free beside its camera. There the pedal lay 32 points on the fuel (2027-01-01).
    [Test]
    public void OnTheUsersPhoneTheyStandBesideTheCar()
    {
        Edges(2338f, false, 0f, out float from, out float to, out _);
        Assert.AreEqual(1767f, to, 1f); Assert.GreaterOrEqual(from - (2436f * 0.5f - 98f), 130f, "the car in the middle of the picture is free");
    }
}
