using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// What he orders with his phone: where a car or a taxi stops, what it costs and when nobody comes. And the list of his payments in the bank.
public class PhoneOrdersTests
{
    string som, ledger; float hour; int day;
    readonly List<UnityEngine.Object> made = new List<UnityEngine.Object>();

    [SetUp]
    public void Keep()
    {
        som = PlayerPrefs.GetString("som", null); ledger = PlayerPrefs.GetString("ledger", null); hour = DayClock.Hour; day = DayClock.Day;
        Wallet.Pay(Wallet.Money, "sinov"); Ledger.Forget(); Wanted.Set(0); PhoneOrders.Reset(); Health.Restore(); DayClock.Set(12f);
    }

    [TearDown]
    public void Clean()
    {
        Ledger.Forget(); Wallet.Pay(Wallet.Money, "sinov"); if (long.TryParse(som, out long m)) Wallet.Add(m, "sinov");
        Ledger.Forget(); if (!string.IsNullOrEmpty(ledger)) PlayerPrefs.SetString("ledger", ledger);
        Wanted.Set(0); DayClock.Set(hour); Game.ShowMenu(null);
        foreach (var o in made) if (o) UnityEngine.Object.DestroyImmediate(o);
        made.Clear();
    }

    /// One street from south to north with two lanes on each side; parking places and shops as wanted.
    RoadNetwork Street(RoadNetwork.ParkingSpot[] parking = null, params RoadNetwork.Poi[] pois)
    {
        var net = ScriptableObject.CreateInstance<RoadNetwork>(); made.Add(net);
        RoadNetwork.Lane Lane(int id, float x, bool north, int left, int right)
        {
            var p = new Vector3[41]; for (int i = 0; i < p.Length; i++) p[i] = new Vector3(x, 0f, (north ? 1f : -1f) * (i * 10f - 200f));
            return new RoadNetwork.Lane { id = id, points = p, left = left, right = right };
        }
        net.lanes = new[] { Lane(0, 1.75f, true, -1, 1), Lane(1, 5.25f, true, 0, -1), Lane(2, -1.75f, false, -1, 3), Lane(3, -5.25f, false, 2, -1) };
        net.parking = parking ?? new RoadNetwork.ParkingSpot[0]; net.pois = pois; net.Prepare();
        return net;
    }

    static RoadNetwork.Poi Poi(PoiType type, string name, float x, float z) => new RoadNetwork.Poi { type = type, name = name, pos = new Vector3(x, 0f, z) };
    static RoadNetwork.ParkingSpot Spot(float x, float z) => new RoadNetwork.ParkingSpot { pos = new Vector3(x, 0f, z), yaw = 90f };
    static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

    Transform Hero(float x, float z) { var t = new GameObject("Hero").transform; made.Add(t.gameObject); t.position = new Vector3(x, 0f, z); return t; }

    // ------------------------------------------------------------------ where the car stops
    [Test]
    public void TheCarComesToTheNearestFreeParkingPlaceThatHeDoesNotSee()
    {
        var net = Street(new[] { Spot(12f, 4f), Spot(12f, 22f), Spot(12f, 30f), Spot(12f, 60f) }); var me = new Vector3(10f, 0f, 0f);
        Assert.IsTrue(PhoneOrders.Place(net, me, p => false, p => false, out var at, out float yaw, out bool seen));
        Assert.AreEqual(22f, at.z, 0.01f, "the first one is too close: a car would appear beside him"); Assert.AreEqual(90f, yaw); Assert.IsFalse(seen);
        PhoneOrders.Place(net, me, p => false, p => p.z < 25f, out at, out _, out _);
        Assert.AreEqual(30f, at.z, 0.01f, "the others are taken");
        PhoneOrders.Place(net, me, p => p.z < 40f, p => false, out at, out _, out seen);
        Assert.AreEqual(60f, at.z, 0.01f, "he looks at the others"); Assert.IsFalse(seen);
    }

    [Test]
    public void WithoutAParkingPlaceItStopsAtTheKerb()
    {
        var net = Street(); var me = new Vector3(11f, 0f, 3f);
        Assert.IsTrue(PhoneOrders.Place(net, me, p => true, p => false, out var at, out float yaw, out bool seen));
        Assert.AreEqual(5.25f + 1.75f - 1.15f, at.x, 0.05f, "at the right edge of the outer lane"); Assert.AreEqual(0f, Mathf.DeltaAngle(0f, yaw), 0.5f, "in the direction of the lane"); Assert.IsTrue(seen, "he sees it, so it waits a little");
        Assert.That(Flat(at, me), Is.InRange(10f, 95f));
    }

    [Test]
    public void FarFromEveryStreetNoCarCanCome()
    {
        Assert.IsFalse(PhoneOrders.Place(Street(), new Vector3(400f, 0f, 0f), p => false, p => false, out _, out _, out _));
        Assert.IsFalse(PhoneOrders.Place(null, Vector3.zero, p => false, p => false, out _, out _, out _), "before the city is there");
    }

    [Test]
    public void SomebodyBringsHisCarForMoney()
    {
        var o = new OwnCar { car = "nexia2" };
        Assert.IsNotNull(PhoneOrders.NoFetch(null, null)); Assert.IsNotNull(PhoneOrders.NoFetch(o, null), "he has no money");
        Wallet.Add(PhoneOrders.Fetch * 3, "sinov");
        Wanted.Set(1); Assert.IsFalse(PhoneOrders.Order(o, null), "nobody comes while the police look for him"); Wanted.Set(0);
        Assert.IsNull(PhoneOrders.NoFetch(o, null));
        Assert.IsTrue(PhoneOrders.Order(o, null)); Assert.AreEqual(PhoneOrders.Fetch * 2, Wallet.Money); Assert.AreSame(o, PhoneOrders.Coming);
        Assert.IsFalse(PhoneOrders.Order(o, null), "it is on its way"); Assert.IsFalse(PhoneOrders.Order(new OwnCar { car = "spark" }, null), "one after the other"); Assert.AreEqual(PhoneOrders.Fetch * 2, Wallet.Money);
        for (int i = 0; i < 200; i++) PhoneOrders.Tick(0.1f);                 // there is no garage and no street here
        Assert.IsNull(PhoneOrders.Coming); Assert.AreEqual(PhoneOrders.Fetch * 3, Wallet.Money, "he gets his money back");
    }

    // ------------------------------------------------------------------ the fine
    [Test]
    public void TheWholeFineIsPaidByPhoneWhenNobodySeesHim()
    {
        Assert.AreEqual(0, PhoneOrders.Fine); Assert.IsNotNull(PhoneOrders.NoFine()); Assert.IsFalse(PhoneOrders.PayFine(), "nothing to pay");
        Wanted.Set(2); long fine = PhoneOrders.Fine; Assert.AreEqual(TownHelp.Fine + 2 * TownHelp.PerStar, fine);
        Wallet.Add(fine - 1, "sinov"); Assert.IsFalse(PhoneOrders.PayFine(), "not enough"); Assert.AreEqual(2, Wanted.Stars);
        Wallet.Add(1001, "sinov");
        Assert.IsTrue(PhoneOrders.PayFine()); Assert.AreEqual(1000, Wallet.Money); Assert.AreEqual(0, Wanted.Stars);
        Assert.AreEqual("Jarima", Ledger.All[0].what); Assert.AreEqual(-fine, Ledger.All[0].som);
    }

    // ------------------------------------------------------------------ the taxi
    [Test]
    public void ATaxiCostsMoreForALongerWay()
    {
        Assert.AreEqual(20000, PhoneOrders.Ride(0f)); Assert.AreEqual(50000, PhoneOrders.Ride(5000f));
        long last = 0; for (float m = 100f; m < 9000f; m += 400f) { long som = PhoneOrders.Ride(m); Assert.GreaterOrEqual(som, last); Assert.AreEqual(0, som % 1000, "no small change"); last = som; }
    }

    [Test]
    public void ATaxiStopsOnThePavementInFrontOfEveryPlace()
    {
        var net = Street(null, Poi(PoiType.Hospital, "Shifoxona", 30f, 120f), Poi(PoiType.Hospital, "Uzoq shifoxona", 30f, 190f), Poi(PoiType.Police, "Posbonlar", -28f, 90f), Poi(PoiType.Repair, "Yaqin usta", 25f, -150f), Poi(PoiType.Food, "Choyxona", 20f, 50f));
        var all = PhoneOrders.Stops(net, new Vector3(9f, 0f, -150f), new Vector3(20f, 0f, 20f), new Vector3(-30f, 0f, -20f));
        Assert.AreEqual("Xaritadagi belgi,Uy,Shifoxona,Politsiya", string.Join(",", all.ConvertAll(s => s.name)), "what he marked and his home first, the nearest of every kind, no shop where he already stands, no tea house");
        foreach (var s in all)
        {
            float side = Mathf.Abs(s.at.x); Assert.That(side, Is.InRange(8f, 10f), s.name + ": on the pavement beside the outer lane");
            Assert.Greater(s.metres, 70f); Assert.AreEqual(PhoneOrders.Ride(s.metres), s.som);
        }
        var police = all[3]; Assert.AreEqual("Posbonlar", police.place); Assert.Less(police.at.x, 0f, "on the side of the street where the police is"); Assert.AreEqual(-90f, Mathf.DeltaAngle(0f, police.yaw), 1f, "he looks at the door");
        Assert.AreEqual("", all[2].place, "the same name is not said twice");
        Assert.AreEqual(0, PhoneOrders.Stops(null, Vector3.zero, null, null).Count);
    }

    /// Airfields lie outside: no street near the gate, but there is a road up to it.
    [Test]
    public void ATaxiDrivesUpToTheGateOfTheAirport()
    {
        var gate = Poi(PoiType.Airport, "Toshkent aeroporti", 300f, 40f); gate.yaw = 270f;
        var net = Street(null, gate, Poi(PoiType.Food, "Non", 300f, -60f)); var me = new Vector3(9f, 0f, -150f);
        var all = PhoneOrders.Stops(net, me, null, null); Assert.AreEqual(1, all.Count);
        Assert.AreEqual("Aeroport", all[0].name); Assert.AreEqual("Toshkent aeroporti", all[0].place); Assert.Less(Flat(all[0].at, gate.pos), 0.5f); Assert.AreEqual(90f, Mathf.Repeat(all[0].yaw, 360f), 0.5f, "he looks at the field");
        all = PhoneOrders.Stops(net, me, null, gate.pos); Assert.AreEqual(2, all.Count, "marked on the map"); Assert.IsTrue(all[0].mark);
        Assert.AreEqual(1, PhoneOrders.Stops(net, me, null, new Vector3(300f, 0f, -60f)).Count, "no road goes to this one");
    }

    [Test]
    public void ATaxiGoesToTheStreetRaceOnlyAtNight()
    {
        var net = Street(null, Poi(PoiType.Race, "Xiyobon aylanasi", 20f, 120f)); var me = new Vector3(9f, 0f, -150f);
        DayClock.Set(14f); Assert.AreEqual(0, PhoneOrders.Stops(net, me, null, null).Count);
        DayClock.Set(22f); Assert.AreEqual("Poyga", PhoneOrders.Stops(net, me, null, null)[0].name);
    }

    [Test]
    public void TheClockGoesOnWhileHeRides()
    {
        var stop = new PhoneOrders.Stop { name = "Uy", metres = 1440f, som = PhoneOrders.Ride(1440f) };
        Game.Walk(Hero(0f, 0f));
        Assert.IsFalse(PhoneOrders.Go(stop), "without money"); Assert.AreEqual(12f, DayClock.Hour, 0.01f);
        Wallet.Add(100000, "sinov"); Wanted.Set(1); Assert.IsFalse(PhoneOrders.Go(stop), "wanted"); Wanted.Set(0);
        Assert.IsTrue(PhoneOrders.Go(stop)); Assert.AreEqual(100000 - stop.som, Wallet.Money);
        Assert.AreEqual(13f, DayClock.Hour, 0.02f, "two minutes of driving are one hour in the game");
    }

    // ------------------------------------------------------------------ the bank
    [Test]
    public void TheBankKnowsTheLastFortyPayments()
    {
        for (int i = 1; i <= 45; i++) Wallet.Add(i * 1000, "ish " + i);
        Assert.AreEqual(Ledger.Most, Ledger.All.Count); Assert.AreEqual("ish 45", Ledger.All[0].what); Assert.AreEqual(45000, Ledger.All[0].som); Assert.AreEqual("ish 6", Ledger.All[Ledger.Most - 1].what);
        Assert.IsFalse(Wallet.Pay(Wallet.Money + 1, "qimmat")); Assert.AreEqual("ish 45", Ledger.All[0].what, "what he could not pay is not in the list");
        StringAssert.Contains("ish 45", PlayerPrefs.GetString("ledger", ""), "it is still there after a restart");
    }

    [Test]
    public void LitreAfterLitreIsOneLine()
    {
        Wallet.Add(1000000, "sinov"); int before = Ledger.Changes;
        for (int i = 0; i < 12; i++) { Wallet.Pay(12900, "Yoqilg‘i"); DayClock.Skip(0.01f); }
        Assert.AreEqual(2, Ledger.All.Count); Assert.AreEqual(-12 * 12900, Ledger.All[0].som); Assert.AreEqual(before + 12, Ledger.Changes, "the page is drawn again every time");
        DayClock.Skip(4f); Wallet.Pay(12900, "Yoqilg‘i"); Assert.AreEqual(3, Ledger.All.Count, "hours later it is another one");
        Wallet.Add(12900, "Yoqilg‘i"); Assert.AreEqual(4, Ledger.All.Count, "money that comes is not mixed with money that goes");
    }

    [Test]
    public void TheDayIsSaidInWords()
    {
        DayClock.Set(9.1f); int today = DayClock.Day;
        string When(int d, float h) => Ledger.When(new Ledger.Line { day = d, hour = h });
        Assert.AreEqual("bugun 09:05", When(today, 9.09f)); Assert.AreEqual("kecha 23:30", When(today - 1, 23.5f)); Assert.AreEqual("3 kun oldin", When(today - 3, 12f));
    }
}
