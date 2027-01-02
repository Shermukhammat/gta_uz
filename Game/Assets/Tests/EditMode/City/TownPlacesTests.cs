using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// What the maps show of the city: only places where the player can do something.
public class TownPlacesTests
{
    static RoadNetwork city;

    [OneTimeSetUp]
    public void Load()
    {
        city = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset"));
        CityPlaces.Prepare(city);
        if (!city.pois.Any(p => p.type == PoiType.Hangar))
            city.pois = city.pois.Append(new RoadNetwork.Poi { name = "Shaxsiy angar", type = PoiType.Hangar, pos = new Vector3(-1100f, 0f, 450f), yaw = 90f }).ToArray();
    }
    [OneTimeTearDown] public void Away() => Object.DestroyImmediate(city);
    [SetUp, TearDown] public void Well() => Health.Restore();

    [Test]
    public void OnlyPlacesOfUseAreOnTheMap()
    {
        foreach (var p in city.pois)
        {
            var k = TownPlaces.Of(p);
            switch (p.type)
            {
                case PoiType.BusStop: case PoiType.Metro: case PoiType.Landmark: case PoiType.Park: case PoiType.Mosque: case PoiType.Bazaar: case PoiType.Station: case PoiType.Service:
                    Assert.AreEqual(TownPlaces.Kind.None, k, p.name + " is of no use"); break;
                case PoiType.Shop: Assert.AreEqual(TownPlaces.HasDoor(p), k != TownPlaces.Kind.None, p.name); break;
                default: Assert.AreNotEqual(TownPlaces.Kind.None, k, p.name + " is missing"); break;
            }
        }
        int all = TownPlaces.All(city).Count(p => TownPlaces.Now(p.kind, null, false));
        Assert.Less(all, 45, "the map is full again"); Assert.Greater(all, 30);
    }

    [Test]
    public void EveryKindHasAPlaceANameAndAPicture([Values] TownPlaces.Kind k)
    {
        if (k == TownPlaces.Kind.None) return;
        var look = TownPlaces.Of(k); string pictures = "\n" + File.ReadAllText(Application.dataPath + "/UI/ui_atlas.txt").Replace("\r", "");
        Assert.IsNotEmpty(look.name); StringAssert.Contains("\n" + look.icon + " ", pictures);
        var mine = TownPlaces.All(city).Where(p => p.kind == k).ToArray(); Assert.Greater(mine.Length, 0);
        foreach (var p in mine) { Assert.IsNotEmpty(TownPlaces.Title(p)); Assert.IsNotEmpty(TownPlaces.About(p)); Assert.Less(Vector3.Distance(p.at, p.poi.pos), 4f); }
    }

    /// A charger is of no use for a Nexia, a gas station none for a Tesla, and medicine none for somebody who is well.
    [Test]
    public void WhatHelpsHimDependsOnHisCarAndHisHealth()
    {
        CarSpec Car(float tank, float battery) { var c = ScriptableObject.CreateInstance<CarSpec>(); c.tank = tank; c.battery = battery; return c; }
        CarSpec nexia = Car(50f, 0f), tesla = Car(0f, 60f), hybrid = Car(48f, 18f);
        bool On(TownPlaces.Kind k, CarSpec c, bool hurt = false) => TownPlaces.Now(k, c, hurt);
        Assert.IsTrue(On(TownPlaces.Kind.Fuel, nexia)); Assert.IsFalse(On(TownPlaces.Kind.Charge, nexia));
        Assert.IsFalse(On(TownPlaces.Kind.Fuel, tesla)); Assert.IsTrue(On(TownPlaces.Kind.Charge, tesla));
        Assert.IsTrue(On(TownPlaces.Kind.Fuel, hybrid)); Assert.IsTrue(On(TownPlaces.Kind.Charge, hybrid));
        Assert.IsTrue(On(TownPlaces.Kind.Fuel, null)); Assert.IsTrue(On(TownPlaces.Kind.Charge, null), "on his feet he sees both");
        Assert.IsFalse(On(TownPlaces.Kind.Pharmacy, nexia)); Assert.IsFalse(On(TownPlaces.Kind.Food, null));
        Assert.IsTrue(On(TownPlaces.Kind.Pharmacy, nexia, true)); Assert.IsTrue(On(TownPlaces.Kind.Food, null, true));
        foreach (var c in new[] { nexia, tesla, hybrid }) Object.DestroyImmediate(c);
        Assert.IsFalse(On(TownPlaces.Kind.Thieves, nexia), "nobody tells an honest driver where that is"); Assert.IsTrue(TownPlaces.Now(TownPlaces.Kind.Thieves, nexia, false, 14f, true));
        Assert.IsTrue(TownPlaces.Now(TownPlaces.Kind.Race, null, false, 23f)); Assert.IsFalse(TownPlaces.Now(TownPlaces.Kind.Race, null, false, 14f), "nobody races by day");
    }

    [Test]
    public void OnlyHisHomeStaysOnTheEdgeOfTheSmallMapUntilHeFlies()
    {
        for (var k = TownPlaces.Kind.Home; k < TownPlaces.Kind.None; k++)
        {
            Assert.AreEqual(k == TownPlaces.Kind.Home, TownPlaces.Stays(k, false), k.ToString());
            Assert.AreEqual(k == TownPlaces.Kind.Home || k == TownPlaces.Kind.Airport || k == TownPlaces.Kind.Base || k == TownPlaces.Kind.Hangar, TownPlaces.Stays(k, true), k + " in the air");
        }
    }

    [Test]
    public void TheListGoesFromTheNearestToTheFarthest()
    {
        var all = TownPlaces.All(city); Vector3 home = city.pois.First(p => p.type == PoiType.Garage).pos;
        new Gps().Measure(city, home, Vector3.forward, all);
        for (var k = TownPlaces.Kind.Home; k < TownPlaces.Kind.None; k++)
        {
            var line = TownPlaces.Nearest(all, k); Assert.AreEqual(all.Count(p => p.kind == k), line.Count);
            for (int i = 1; i < line.Count; i++) Assert.LessOrEqual(line[i - 1].metres, line[i].metres);
        }
        Assert.Less(TownPlaces.Nearest(all, TownPlaces.Kind.Guns)[0].metres, 400f, "the gun shop near his home comes first");
    }

    [Test]
    public void AStationSaysWhatItSells()
    {
        var all = TownPlaces.All(city);
        string Of(string title) => TownPlaces.About(all.First(p => TownPlaces.Title(p) == title));
        StringAssert.Contains("propan", Of("Sirk AYOQSH")); StringAssert.Contains("metan", Of("Sirk AYOQSH"));
        StringAssert.Contains("metan", Of("Yunusobod AYOQSH")); Assert.IsFalse(Of("Yunusobod AYOQSH").Contains("propan"));
    }
}
