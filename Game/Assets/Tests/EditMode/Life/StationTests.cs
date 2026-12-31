using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// Gas stations and charging places: who sells what, where a car stands, how fast it goes in.
public class StationTests
{
    static CarSpec Spec(string id) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); return s; }

    [Test]
    public void EveryCarFindsWhatItNeedsInEveryPartOfTheCity()
    {
        Assert.AreEqual(6, Stations.All.Count(s => !s.charges)); Assert.AreEqual(9, Stations.All.Count(s => s.charges));
        Assert.AreEqual(Stations.All.Length, Stations.All.Select(s => s.Title).Distinct().Count(), "every one has its own name");
        foreach (var f in new[] { Fuel.Propane, Fuel.Methane }) Assert.GreaterOrEqual(Stations.All.Count(s => s.Sells(f)), 3, f + " is sold in several places");
        foreach (string id in CarSpecLibrary.Ids)
        {
            var c = Spec(id); var t = new FuelSheet();
            for (float x = -800f; x <= 800f; x += 400f) for (float z = -700f; z <= 700f; z += 350f)
            {
                var at = new Vector3(x, 0f, z); var s = Stations.Nearest(at, c, t);
                Assert.IsNotNull(s, id); Assert.IsTrue(Stations.Fits(s, c, t)); Assert.Less(Vector3.Distance(at, s.at), 900f, id + " at " + at);
                if (c.tank <= 0f) Assert.IsTrue(s.charges, id + " needs power");
                if (c.battery <= 0f) Assert.IsFalse(s.charges, id + " has no plug");
            }
        }
    }

    [Test]
    public void GasIsOnlyForCarsThatAreFittedForIt()
    {
        var s = Stations.All.First(x => x.Sells(Fuel.Methane) && !x.Sells(Fuel.Propane)); var car = Spec("nexia2");
        Assert.IsTrue(s.Sells(Fuel.Petrol)); Assert.IsFalse(s.Sells(Fuel.Power)); Assert.IsFalse(s.Sells(Fuel.None));
        Assert.IsTrue(Stations.Fits(s, car, new FuelSheet()), "petrol");
        Assert.AreEqual(0f, Fuels.Room(car, new FuelSheet(), Fuel.Methane)); Assert.Greater(Fuels.Full(car, new FuelSheet { kit = (int)Fuel.Methane }, Fuel.Methane), 0f);
        Assert.IsFalse(Stations.Fits(s, Spec("tesla"), new FuelSheet()), "no plug at the pumps");
        Assert.IsTrue(Stations.All.Where(x => x.charges).All(x => !x.Sells(Fuel.Petrol)));
        Assert.IsTrue(Stations.Fits(Stations.All.First(x => x.charges), Spec("chazor"), new FuelSheet()), "a hybrid can do both");
    }

    [Test]
    public void FourCarsStandBesideThePumpsAndThreeAtThePlugs()
    {
        var roads = ScriptableObject.CreateInstance<RoadNetwork>(); var plug = Stations.All.First(s => s.charges); var q = Quaternion.Euler(0f, plug.yaw, 0f);
        roads.parking = Enumerable.Range(-4, 9).Select(i => new RoadNetwork.ParkingSpot { pos = plug.at + q * new Vector3(i * 2.6f, 0f, 0f), yaw = plug.yaw }).ToArray();
        var row = Stations.Bays(plug, roads);
        Assert.AreEqual(3, row.Count); Assert.IsTrue(row.All(b => b.spot >= 0 && b.of == plug)); Assert.AreEqual(5.2f, Vector3.Distance(row[0].pos, row[2].pos), 0.05f, "side by side"); Assert.AreEqual(0f, Vector3.Distance(row[1].pos, plug.at), 0.05f, "the middle one");
        Assert.AreEqual(0, Stations.Bays(plug, null).Count, "no city, no places");
        foreach (var s in Stations.All.Where(x => !x.charges))
        {
            var b = Stations.Bays(s, roads); Assert.AreEqual(4, b.Count);
            foreach (var x in b)
            {
                Vector3 local = Quaternion.Inverse(Quaternion.Euler(0f, s.yaw, 0f)) * (x.pos - s.at);
                float pump = Mathf.Abs(Mathf.Abs(local.x) - 6.8f);                    // the islands with the pumps are 1.5 m wide
                Assert.That(pump, Is.InRange(1.9f, 2.3f), s.name + ": beside a pump, but not on its island"); Assert.AreEqual(3.6f, local.z, 0.01f); Assert.AreEqual(-1, x.spot);
            }
            foreach (var x in b) foreach (var y in b) if (x.pos != y.pos) Assert.Greater(Vector3.Distance(x.pos, y.pos), 4f, "two cars do not touch");
        }
    }

    [Test]
    public void APumpGivesWhatHeWantsAndStopsWhenItIsFull()
    {
        var c = Spec("nexia2"); var t = new FuelSheet { petrol = 40f };
        var p = Pouring.Pump(c, t, Fuel.Petrol, 20f); float s = 0f;
        while (!p.Step(0.02f)) { s += 0.02f; Assert.AreEqual(Fuels.Cost(c, Fuel.Petrol, p.Done), p.Cost); Assert.Less(s, 30f); }
        Assert.AreEqual(20f, p.Done, 0.01f); Assert.AreEqual(20f, t.petrol, 0.01f, "used up"); Assert.That(s, Is.InRange(3f, 10f), "seconds"); Assert.AreEqual(258000, p.Cost, "20 l of AI-92");
        p = Pouring.Pump(c, t, Fuel.Petrol, 1000f); Assert.AreEqual(20f, p.want, 0.01f, "no more than fits"); s = 0f; while (!p.Step(0.02f)) s += 0.02f;
        Assert.AreEqual(0f, t.petrol); Assert.IsTrue(p.Over); Assert.That(s, Is.InRange(1.5f, 10f));
        Assert.IsTrue(Pouring.Pump(c, t, Fuel.Petrol, 10f).Over, "nothing goes into a full tank");
        t.petrol = 50f; p = Pouring.Pump(c, t, Fuel.Petrol, 50f); s = 0f; while (!p.Step(0.02f)) s += 0.02f; Assert.That(s, Is.InRange(5f, 8f), "a full tank"); Assert.AreEqual(645000, p.Cost);
        t.petrol = 50f; p = Pouring.Pump(c, t, Fuel.Petrol, 50f); for (int i = 0; i < 100; i++) p.Step(0.02f); p.Stop(); float got = p.Done; Assert.IsTrue(p.Step(1f)); Assert.AreEqual(got, p.Done, "he took it out"); Assert.AreEqual(50f - got, t.petrol, 0.01f);
    }

    [Test]
    public void AnEmptyBatteryTakesTwoToFourMinutes()
    {
        foreach (string id in CarSpecLibrary.Ids)
        {
            var c = Spec(id); if (c.battery <= 0f) continue;
            var t = new FuelSheet { power = c.battery }; var p = Pouring.Plug(c, t); float left = p.Seconds, s = 0f;
            while (!p.Step(0.5f)) { s += 0.5f; Assert.Less(s, 400f); }
            Assert.That(s / 60f, Is.InRange(c.tank > 0f ? 1.3f : 1.95f, 4.05f), id + ": minutes, one to two hours of the game"); Assert.AreEqual(left, s, 1.1f); Assert.AreEqual(0f, t.power);
            Assert.AreEqual(Fuels.Cost(c, Fuel.Power, c.battery), p.Cost, 100);
            t.power = c.battery * 0.5f; Assert.AreEqual(left * 0.5f, Pouring.Plug(c, t).Seconds, 1f, "half as long for half of it");
        }
    }
}
