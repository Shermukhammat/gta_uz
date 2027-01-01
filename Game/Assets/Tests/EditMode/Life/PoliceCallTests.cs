using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// Somebody has seen a crime: he is frightened first, then he phones. Only when he has told everything the police know.
public class PoliceCallTests
{
    readonly Dictionary<object, PoliceCall.Mood> town = new Dictionary<object, PoliceCall.Mood>();
    PoliceCall call;
    const string Ali = "Ali", Vali = "Vali", Gani = "Gani";

    [SetUp]
    public void Begin()
    {
        town.Clear(); town[Ali] = town[Vali] = town[Gani] = PoliceCall.Mood.Fine;
        call = new PoliceCall { Ask = who => town.TryGetValue(who, out var m) ? m : PoliceCall.Mood.Gone };
    }

    /// Seconds until the police know, -1 = they never do.
    float Wait(float most = 40f)
    {
        for (float t = 0f; t < most; t += 0.1f) if (call.Step(0.1f)) return t;
        return -1f;
    }

    [Test]
    public void HeIsFrightenedFirstAndThenPhones()
    {
        Assert.AreEqual(PoliceCall.Stage.None, call.Now);
        Assert.IsTrue(call.Saw(Ali, 14f, Vector3.right, 1.5f, 5f));
        Assert.AreEqual(PoliceCall.Stage.Shocked, call.Now); Assert.AreEqual(Ali, call.Caller); Assert.AreEqual(0f, call.Progress);
        for (int i = 0; i < 20; i++) Assert.IsFalse(call.Step(0.1f));
        Assert.AreEqual(PoliceCall.Stage.Phoning, call.Now); Assert.AreEqual(0.1f, call.Progress, 0.05f);
        float rest = Wait();
        Assert.AreEqual(4.5f, rest, 0.3f); Assert.AreEqual(14f, call.Trouble); Assert.AreEqual(1f, call.Where.x);
        Assert.AreEqual(PoliceCall.Stage.None, call.Now);
        Assert.AreEqual(-1f, Wait(5f), "told once");
    }

    [Test]
    public void WhatHappensDuringTheCallIsToldToo()
    {
        call.Saw(Ali, 6f, Vector3.zero, 1f, 4f);
        call.Step(2f);
        Assert.IsFalse(call.Saw(Vali, 14f, Vector3.forward, 1f, 4f), "somebody phones already");
        Assert.AreEqual(Ali, call.Caller);
        Assert.Greater(Wait(), 0f); Assert.AreEqual(20f, call.Trouble); Assert.AreEqual(1f, call.Where.z, "the newest place");
    }

    [Test]
    public void WhoLiesOnTheGroundDoesNotPhone()
    {
        call.Saw(Ali, 6f, Vector3.zero, 1f, 4f);
        call.Step(3f); town[Ali] = PoliceCall.Mood.Down;
        Assert.AreEqual(-1f, Wait(), "he was the only one who knew");
        Assert.AreEqual(PoliceCall.Stage.None, call.Now); Assert.IsNull(call.Caller);
        call.Saw(Vali, 3f, Vector3.zero, 1f, 4f); Assert.Greater(Wait(), 0f);
        Assert.AreEqual(3f, call.Trouble, "nobody knows what Ali saw");
    }

    [Test]
    public void TheNextOneWhoSawItTakesOver()
    {
        call.Saw(Ali, 6f, Vector3.zero, 1f, 4f); call.Also(Vali); call.Also(Gani); call.Also(Ali);
        call.Step(3f); town[Ali] = town[Vali] = PoliceCall.Mood.Down;
        call.Step(0.1f);
        Assert.AreEqual(Gani, call.Caller); Assert.AreEqual(PoliceCall.Stage.Shocked, call.Now);
        Assert.Greater(Wait(), 4f, "he begins from the start"); Assert.AreEqual(6f, call.Trouble);
    }

    [Test]
    public void WhoRunsForHisLifeStartsAgainLater()
    {
        call.Saw(Ali, 6f, Vector3.zero, 1f, 4f);
        call.Step(3f); Assert.AreEqual(PoliceCall.Stage.Phoning, call.Now);
        town[Ali] = PoliceCall.Mood.Runs;
        for (int i = 0; i < 100; i++) Assert.IsFalse(call.Step(0.1f));
        Assert.AreEqual(PoliceCall.Stage.Shocked, call.Now); Assert.AreEqual(0f, call.Progress);
        town[Ali] = PoliceCall.Mood.Fine;
        float t = Wait(); Assert.Greater(t, 4f); Assert.Less(t, 7f);
    }

    [Test]
    public void OutOfSightHeGoesOnPhoning()
    {
        call.Saw(Ali, 6f, Vector3.zero, 1f, 4f); call.Step(2f);
        town.Remove(Ali);                                             // too far away: his model was given back
        float t = Wait(); Assert.Greater(t, 2f); Assert.Less(t, 3.5f);
    }

    [Test]
    public void NobodyIsAskedWhoIsDownAlready()
    {
        town[Ali] = PoliceCall.Mood.Down;
        Assert.IsFalse(call.Saw(Ali, 6f, Vector3.zero, 1f, 4f)); Assert.AreEqual(PoliceCall.Stage.None, call.Now);
        call.Saw(Vali, 6f, Vector3.zero, 1f, 4f); call.Stop();
        Assert.AreEqual(-1f, Wait(10f)); Assert.IsNull(call.Caller);
    }
}
