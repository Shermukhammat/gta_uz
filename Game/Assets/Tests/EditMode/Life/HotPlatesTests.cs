using NUnit.Framework;
using UnityEngine;

/// Which numbers the police look for, and since when.
public class HotPlatesTests
{
    string hot; float hour; int count;

    [SetUp] public void Clean()
    {
        hot = PlayerPrefs.GetString("hot", ""); hour = PlayerPrefs.GetFloat("day_hour", DayClock.First); count = PlayerPrefs.GetInt("day_count", 1);
        HotPlates.Forget(); MyCars.Forget(); DayClock.Set(10f);
    }

    [TearDown] public void Back()
    {
        HotPlates.Forget(); PlayerPrefs.SetString("hot", hot); PlayerPrefs.SetFloat("day_hour", hour); PlayerPrefs.SetInt("day_count", count); DayClock.Load(); MyCars.Forget();
    }

    [Test] public void WhatTheyAreToldTheyKnowAtOnce()
    {
        int changes = 0; System.Action count = () => changes++; HotPlates.Changed += count;
        HotPlates.Told("01A274KB"); HotPlates.Told("01A274KB"); HotPlates.Changed -= count;
        Assert.IsTrue(HotPlates.Hot("01A274KB")); Assert.IsFalse(HotPlates.Hot("01A275KB")); Assert.AreEqual(1, changes, "the same news twice is no news");
    }

    [Test] public void TheOwnerMissesItAfterSomeHours()
    {
        HotPlates.Missed("01A274KB", 4f);
        Assert.IsFalse(HotPlates.Hot("01A274KB")); Assert.IsTrue(HotPlates.Listed("01A274KB"));
        DayClock.Skip(3.9f); Assert.IsFalse(HotPlates.Hot("01A274KB"), "he still sleeps");
        DayClock.Skip(0.2f); Assert.IsTrue(HotPlates.Hot("01A274KB"), "he has seen the empty place");
    }

    [Test] public void AWitnessIsFasterThanTheOwner()
    {
        HotPlates.Missed("01A274KB", 4f); HotPlates.Told("01A274KB"); Assert.IsTrue(HotPlates.Hot("01A274KB"));
        HotPlates.Missed("01A274KB", 4f); Assert.IsTrue(HotPlates.Hot("01A274KB"), "what they know they do not forget");
    }

    [Test] public void AnotherNumberEndsIt()
    {
        HotPlates.Told("01A274KB"); HotPlates.Drop("01A274KB"); Assert.IsFalse(HotPlates.Listed("01A274KB"));
        HotPlates.Drop("01A274KB"); HotPlates.Told(null); HotPlates.Told(""); HotPlates.Missed(null, 1f); HotPlates.Drop(null);
        Assert.IsFalse(HotPlates.Hot(null)); Assert.IsFalse(HotPlates.Hot("")); Assert.IsFalse(HotPlates.Listed(null));
    }

    [Test] public void AfterThreeDaysNobodyLooksForItAnyMore()
    {
        HotPlates.Told("01A274KB"); DayClock.Skip(71f); Assert.IsTrue(HotPlates.Hot("01A274KB")); DayClock.Skip(2f); Assert.IsFalse(HotPlates.Listed("01A274KB"));
        HotPlates.Told("01A274KB"); Assert.IsTrue(HotPlates.Hot("01A274KB"), "until somebody reports it again");
    }

    [Test] public void WhatHeKeepsIsNeverForgotten()
    {
        Assert.IsNotNull(MyCars.Keep("nexia2", "01A274KB", Color.white, null, -1));
        HotPlates.Told("01A274KB"); HotPlates.Told("01B111BB"); DayClock.Skip(100f);
        Assert.IsTrue(HotPlates.Hot("01A274KB")); Assert.IsFalse(HotPlates.Hot("01B111BB"));
    }

    [Test] public void TheListIsSavedAndStaysShort()
    {
        HotPlates.Missed("01A274KB", 2f); HotPlates.Told("01C222CC"); HotPlates.Load();
        Assert.IsTrue(HotPlates.Hot("01C222CC")); Assert.IsTrue(HotPlates.Listed("01A274KB")); Assert.IsFalse(HotPlates.Hot("01A274KB"));
        DayClock.Skip(2.1f); Assert.IsTrue(HotPlates.Hot("01A274KB"), "the hour is saved with it");
        for (int i = 0; i < HotPlates.Most + 5; i++) HotPlates.Told("01D" + (100 + i) + "DD");
        Assert.IsFalse(HotPlates.Listed("01A274KB")); Assert.IsTrue(HotPlates.Hot("01D" + (100 + HotPlates.Most + 4) + "DD"));
    }

    [Test] public void HowNearTheyAreToReadingItIsTold()
    {
        int told = 0; System.Action count = () => told++; HotPlates.Changed += count;
        HotPlates.Look = 0.5f; HotPlates.Look = 0.5f; HotPlates.Look = 7f; HotPlates.Changed -= count;
        Assert.AreEqual(1f, HotPlates.Look); Assert.AreEqual(2, told); HotPlates.Look = 0f;
    }
}
