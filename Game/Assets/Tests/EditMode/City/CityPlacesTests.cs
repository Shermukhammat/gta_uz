using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// The shops of the real city, as the builder of the game scene marks them.
public class CityPlacesTests
{
    static RoadNetwork City()
    {
        var roads = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset"));
        CityPlaces.Prepare(roads);
        return roads;
    }

    [Test]
    public void EveryRepairShopHasAPlaceForTheCar()
    {
        var roads = City();
        var shops = roads.pois.Where(p => p.type == PoiType.Repair).ToArray();
        Assert.GreaterOrEqual(shops.Length, 6);
        var bays = shops.Select(p => RepairShop.Bay(roads, p)).ToArray();
        for (int i = 0; i < shops.Length; i++)
        {
            Assert.GreaterOrEqual(bays[i], 0, $"no place at {shops[i].pos}");
            Assert.Less(Vector3.Distance(roads.parking[bays[i]].pos, shops[i].pos), 8f, $"the place at {shops[i].pos} is not at its door");
        }
        Assert.AreEqual(bays.Length, bays.Distinct().Count(), "two shops share a place");
        Vector3 home = roads.pois.First(p => p.type == PoiType.Garage).pos;
        Assert.Less(shops.Min(p => Vector3.Distance(p.pos, home)), 250f, "one of them is close to the player's home");
    }

    [Test]
    public void EveryCarParkHasItsRowAndAPointOnTheMap()
    {
        var roads = City();
        var taken = new HashSet<int>(roads.pois.Where(p => p.type == PoiType.Repair).Select(p => RepairShop.Bay(roads, p)));
        foreach (var l in Garages.All)
        {
            if (l.price <= 0) continue;
            var row = Garages.Row(roads, l);
            Assert.AreEqual(l.places, row.Length, l.name);
            foreach (int i in row) Assert.IsTrue(taken.Add(i), $"{l.name}: place {i} belongs to two");
            for (int i = 1; i < row.Length; i++) Assert.Less(Vector3.Distance(roads.parking[row[i]].pos, roads.parking[row[i - 1]].pos), 3.4f, $"{l.name} has a gap");
            var p = roads.pois.Single(x => x.type == PoiType.CarPark && x.name == l.name);
            foreach (int i in row) Assert.Greater(Vector3.Distance(p.pos, roads.parking[i].pos), 3f, $"{l.name}: the point is on a place");
            Assert.Less(row.Min(i => Vector3.Distance(p.pos, roads.parking[i].pos)), 5f, $"{l.name}: the point is far from its places");
        }
    }

    [Test]
    public void MarkingTheCityAgainChangesNothing()
    {
        var roads = City();
        string Text() => string.Join("\n", roads.pois.Select(p => $"{p.type} {p.name} {p.pos} {p.yaw:F1}").OrderBy(x => x));
        string once = Text();
        CityPlaces.Prepare(roads);
        Assert.AreEqual(once, Text());
    }
}
