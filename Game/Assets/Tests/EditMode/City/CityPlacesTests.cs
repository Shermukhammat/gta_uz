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
            if (l.price <= 0 || l.hangar) continue;
            var row = Garages.Row(roads, l);
            Assert.AreEqual(l.places, row.Length, l.name);
            foreach (int i in row) Assert.IsTrue(taken.Add(i), $"{l.name}: place {i} belongs to two");
            for (int i = 1; i < row.Length; i++) Assert.Less(Vector3.Distance(roads.parking[row[i]].pos, roads.parking[row[i - 1]].pos), 3.4f, $"{l.name} has a gap");
            var p = roads.pois.Single(x => x.type == PoiType.CarPark && x.name == l.name);
            foreach (int i in row) Assert.Greater(Vector3.Distance(p.pos, roads.parking[i].pos), 3f, $"{l.name}: the point is on a place");
            Assert.Less(row.Min(i => Vector3.Distance(p.pos, roads.parking[i].pos)), 5f, $"{l.name}: the point is far from its places");
        }
    }

    /// The map shows the stations of the table Stations and no others.
    [Test]
    public void EveryStationIsOnTheMap()
    {
        var roads = City(); var marked = roads.pois.Where(p => p.type == PoiType.Fuel || p.type == PoiType.Charge).ToArray();
        Assert.AreEqual(Stations.All.Length, marked.Length);
        foreach (var s in Stations.All)
        {
            var p = marked.Single(x => x.type == (s.charges ? PoiType.Charge : PoiType.Fuel) && Vector3.Distance(x.pos, s.at) < 12f);
            StringAssert.Contains(s.name, p.name);
        }
    }

    [Test]
    public void EveryChargingPlaceHasThreePlacesSideBySide()
    {
        var roads = City();
        var taken = new HashSet<int>(roads.pois.Where(p => p.type == PoiType.Repair).Select(p => RepairShop.Bay(roads, p)));
        foreach (var l in Garages.All) if (l.price > 0) foreach (int i in Garages.Row(roads, l)) taken.Add(i);
        foreach (var s in Stations.All.Where(x => x.charges))
        {
            var row = Stations.Bays(s, roads); Assert.AreEqual(Stations.Plugged, row.Count, s.Title);
            foreach (var b in row)
            {
                Assert.IsTrue(taken.Add(b.spot), $"{s.Title}: a place belongs to two"); Assert.Less(Vector3.Distance(b.pos, s.at), 4f, s.Title);
                // The post stands at the nose of the car, not on a lane.
                Vector3 post = b.pos + Quaternion.Euler(0f, b.yaw, 0f) * new Vector3(Stations.PostX, 0f, Stations.PostZ);
                foreach (var lane in roads.lanes) for (int i = 1; i < lane.points.Length; i++)
                {
                    Vector3 a = lane.points[i - 1], d = lane.points[i] - a; if ((a - post).sqrMagnitude > 1600f) continue;
                    float t = Mathf.Clamp01(Vector3.Dot(post - a, d) / Mathf.Max(d.sqrMagnitude, 1e-4f)); Assert.Greater(Vector3.Distance(post, a + d * t), 1.7f, $"{s.Title}: a post on the road");
                }
            }
            for (int i = 1; i < row.Count; i++) Assert.Less(Vector3.Distance(row[i].pos, row[i - 1].pos), 3.6f, s.Title + " has a gap");
        }
    }

    /// A street race starts at the edge of a street, in the direction of its traffic, and no other door is so close that the button could mean both.
    [Test]
    public void EveryStreetRaceHasItsStart()
    {
        var roads = City(); var starts = roads.pois.Where(p => p.type == PoiType.Race).ToArray(); Assert.AreEqual(Races.All.Length, starts.Length);
        foreach (var r in Races.All)
        {
            var p = starts.Single(x => Races.At(x) == r); Assert.AreEqual(r.name, p.name);
            int l = roads.NearestLane(p.pos, 6f, out float s, Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward); Assert.GreaterOrEqual(l, 0, r.name + " starts beside the street");
            roads.lanes[l].Sample(s, out var at, out var way); Assert.Less(Vector3.Angle(way, Quaternion.Euler(0f, p.yaw, 0f) * Vector3.forward), 12f, r.name); Assert.Less(Mathf.Abs(at.y - p.pos.y), 0.5f, r.name);
            foreach (var o in roads.pois)
                if (o.type != PoiType.Landmark && o.type != PoiType.Park && (o.type != p.type || o.name != p.name)) Assert.Greater(Vector3.Distance(o.pos, p.pos), 9f, $"{r.name} starts at the door of {o.type} {o.name}");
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
