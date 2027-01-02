using NUnit.Framework;
using UnityEngine;

/// What the thieves' garage pays and asks, and how many cars it takes a day.
public class ThievesTests
{
    string kept; float hour; int count;
    static readonly CarPart[] Parts = { CarPart.BumperF, CarPart.Hood, CarPart.DoorL };
    const long Tico = 15000000, Nexia2 = 62900000, Cobalt = 146100000, Zeekr = 508500000, Gelik = 1451000000;

    [SetUp] public void Clean()
    {
        kept = PlayerPrefs.GetString("thieves", ""); hour = PlayerPrefs.GetFloat("day_hour", DayClock.First); count = PlayerPrefs.GetInt("day_count", 1);
        Thieves.Forget(); DayClock.Set(10f);
    }

    [TearDown] public void Back()
    {
        PlayerPrefs.SetString("thieves", kept); PlayerPrefs.SetFloat("day_hour", hour); PlayerPrefs.SetInt("day_count", count); DayClock.Load(); Thieves.Reset();
    }

    static long Pays(long price, DamageSheet s = null) => CarWorth.Street(price, s ?? new DamageSheet(), Parts);

    [Test] public void DearCarsBringMoreButASmallerShare()
    {
        long before = 0; double share = 1.0;
        foreach (long price in new[] { Tico, Nexia2, Cobalt, Zeekr, Gelik })
        {
            long som = Pays(price); double k = som / (double)price;
            Assert.Greater(som, before); Assert.LessOrEqual(k, share + 0.001); Assert.AreEqual(0, som % 10000);
            Assert.Less(som, CarWorth.Value(price, new DamageSheet(), Parts, false) / 2, "with papers a car is worth much more");
            before = som; share = k;
        }
        Assert.AreEqual(4500000, Pays(Tico)); Assert.That(Pays(Nexia2), Is.InRange(17000000, 19000000)); Assert.That(Pays(Zeekr), Is.InRange(45000000, 60000000));
    }

    [Test] public void AtHomeACarWithoutPapersBringsHalf()
    {
        foreach (long price in new[] { Tico, Nexia2, Cobalt, Zeekr, Gelik })
            Assert.AreEqual(Pays(price) / 2.0, CarWorth.Value(price, new DamageSheet(), Parts, true), 10000.0, "so the way to the thieves is worth it: " + price);
    }

    [Test] public void DamageCostsThemToo()
    {
        var hurt = new DamageSheet { health = 60f, engine = 40f }; var wreck = new DamageSheet { health = 0f, engine = 0f, glass = ~0, wheels = 15, bags = 15, fold = 1f };
        Assert.Less(Pays(Cobalt, hurt), Pays(Cobalt)); Assert.Less(Pays(Cobalt, wreck), Pays(Cobalt, hurt)); Assert.Greater(Pays(Cobalt, wreck), 0);
    }

    [Test] public void ANumberAndAColourCostTwoOrThreeMillionForAnOrdinaryCar()
    {
        long before = 0;
        foreach (long price in new[] { Tico, Nexia2, Cobalt, Zeekr, Gelik }) { long som = Thieves.Asks(price); Assert.Greater(som, before); Assert.AreEqual(0, som % 100000); Assert.Less(som, Pays(price), "never more than the car brings: " + price); before = som; }
        Assert.That(Thieves.Asks(Tico), Is.InRange(1000000, 2000000)); Assert.That(Thieves.Asks(Nexia2), Is.InRange(2000000, 3500000));
    }

    [Test] public void ThreeCarsADayAndTomorrowAgain()
    {
        Assert.AreEqual(Thieves.Most, Thieves.Left);
        for (int i = 1; i <= Thieves.Most; i++) { Thieves.Took(); Assert.AreEqual(Thieves.Most - i, Thieves.Left); }
        Thieves.Took(); Assert.AreEqual(0, Thieves.Left);
        Thieves.Reset(); Assert.AreEqual(0, Thieves.Left, "closing the game does not help");
        DayClock.Skip(23f); Assert.AreEqual(Thieves.Most, Thieves.Left, "the next day");
    }

    /// How near does a flat shape (half width x half length, turned) come to the solid boxes of the building, seen from above? 0 = it touches.
    static float Near(Vector3 middle, float halfWide, float halfLong, float yaw, float from, float to, out string what)
    {
        float best = 99f; what = "";
        foreach (var (name, all) in new[] { ("wall", ThiefYard.Steel), ("thing", ThiefYard.Things) })
            for (int i = 0; i < all.Length; i++)
            {
                var b = all[i]; if (b.middle.y - b.size.y * 0.5f > to || b.middle.y + b.size.y * 0.5f < from) continue;
                float d = Gap(middle, halfWide, halfLong, yaw, b.middle, b.size.x * 0.5f, b.size.z * 0.5f, b.yaw);
                if (d < best) { best = d; what = $"{name} {i} at {b.middle}"; }
            }
        return best;
    }

    /// The gap between two turned rectangles on the floor: the widest one that is free along a side of one of them.
    static float Gap(Vector3 a, float aw, float al, float ayaw, Vector3 b, float bw, float bl, float byaw)
    {
        float most = -99f; Vector3 A(float yaw, bool side) => Quaternion.Euler(0f, yaw, 0f) * (side ? Vector3.right : Vector3.forward);
        foreach (var n in new[] { A(ayaw, true), A(ayaw, false), A(byaw, true), A(byaw, false) })
        {
            float Half(float w, float l, float yaw) => w * Mathf.Abs(Vector3.Dot(A(yaw, true), n)) + l * Mathf.Abs(Vector3.Dot(A(yaw, false), n));
            Vector3 d = b - a; d.y = 0f; most = Mathf.Max(most, Mathf.Abs(Vector3.Dot(d, n)) - Half(aw, al, ayaw) - Half(bw, bl, byaw));
        }
        return most;
    }

    [Test] public void HeCanWalkIntoTheOpenGarage()
    {
        foreach (var p in Thieves.Places)
        {
            var turn = Quaternion.Euler(0f, p.yaw, 0f); Vector3 ring = Quaternion.Inverse(turn) * (p.at - p.house);
            foreach (var way in new[] { (ring, new Vector3(0.1f, 0f, 1.5f)), (new Vector3(0.1f, 0f, 1.5f), new Vector3(0.1f, 0f, -5.2f)) })
                for (float k = 0f; k <= 1f; k += 0.02f)
                {
                    Vector3 at = Vector3.Lerp(way.Item1, way.Item2, k); float gap = Near(at, 0.27f, 0.27f, 0f, 0f, 1.76f, out string what);
                    Assert.Greater(gap, 0.1f, $"{what} stands in his way at {at}");
                }
        }
    }

    [Test] public void ACarInTheRingTouchesNothing()
    {
        foreach (var p in Thieves.Places)
        {
            var turn = Quaternion.Euler(0f, p.yaw, 0f); Vector3 ring = Quaternion.Inverse(turn) * (p.at - p.house);
            Assert.Greater(ring.z, ThiefYard.Front, "the ring lies in front of the floor");
            foreach (float yaw in new[] { 0f, 90f, 180f }) Assert.Greater(Near(ring, 1.0f, 2.6f, yaw, 0.1f, 1.6f, out string what), 0.3f, $"a long car, turned {yaw}: {what}");
            Assert.That(p.at.y - p.house.y, Is.InRange(-0.3f, 0.05f), "the yard lies a little lower than the floor");
        }
    }

    [Test] public void WhatIsSolidStandsOnTheFloorAndInsideTheBuilding()
    {
        foreach (var b in ThiefYard.Things)
        {
            Assert.AreEqual(0f, b.middle.y - b.size.y * 0.5f, 0.001f, "stands on the floor: " + b.middle); Assert.That(b.size.y, Is.InRange(0.5f, 2.1f));
            Assert.IsTrue(b.middle.x - b.size.x * 0.5f > ThiefYard.Left && b.middle.x + b.size.x * 0.5f < ThiefYard.Right && b.middle.z + b.size.z * 0.5f < ThiefYard.Front, "on the floor: " + b.middle);
        }
        Assert.IsTrue(ThiefYard.InWay(new Vector3(0f, 1f, -3f))); Assert.IsFalse(ThiefYard.InWay(new Vector3(0f, 0f, 6f)), "the yard in front of it stays as it is");
    }

    [Test] public void EveryPlaceLooksAtItsOwnYard()
    {
        Assert.GreaterOrEqual(Thieves.Places.Length, 2);
        foreach (var p in Thieves.Places) foreach (var q in Thieves.Places) if (p.at != q.at) Assert.Greater(Vector3.Distance(p.at, q.at), 600f, "one in the west, one in the east");
    }
}
