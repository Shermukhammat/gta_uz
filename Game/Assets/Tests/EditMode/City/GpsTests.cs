using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// The line on the map, in the real city: there is a way to every place, and it is one that a car can drive.
public class GpsTests
{
    static RoadNetwork city;

    [OneTimeSetUp]
    public void Load()
    {
        city = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset"));
        CityPlaces.Prepare(city);
        if (!city.pois.Any(p => p.type == PoiType.Hangar)) city.pois = city.pois.Append(new RoadNetwork.Poi { name = "Shaxsiy angar", type = PoiType.Hangar, pos = new Vector3(-1100f, 0f, 450f), yaw = 90f }).ToArray();      // AirfieldBuilder adds it
    }
    [OneTimeTearDown] public void Away() => Object.DestroyImmediate(city);

    [SetUp] public void Drive() => Game.ShowMenu(null);
    [TearDown] public void Leave() => Game.ShowMenu(null);

    /// Where a car stands on the lane next to p, and where it looks.
    static Vector3 On(float x, float z, out Vector3 ahead) { int l = city.NearestLane(new Vector3(x, 0f, z), 200f, out float s); city.lanes[l].Sample(s, out var at, out ahead); return at; }

    static Gps Way(Vector3 me, Vector3 ahead, Vector3 to) { var g = new Gps(); g.SetTarget(to); g.Tick(city, me, ahead); return g; }

    /// The sharpest corner of the line. 180 = it turns back on itself.
    static float Sharpest(List<Vector3> p, out Vector3 where)
    {
        float worst = 0f; where = default;
        for (int i = 1; i + 1 < p.Count; i++)
        {
            Vector3 a = p[i] - p[i - 1], b = p[i + 1] - p[i]; a.y = b.y = 0f;
            if (a.magnitude < 1f || b.magnitude < 1f) continue;
            float w = Vector3.Angle(a, b); if (w > worst) { worst = w; where = p[i]; }
        }
        return worst;
    }

    [TestCase(-726f, 352f)] [TestCase(6f, -300f)] [TestCase(700f, 808f)] [TestCase(560f, 170f)] [TestCase(-820f, -20f)]
    public void AWayLeadsToEveryPlace(float x, float z)
    {
        Vector3 me = On(x, z, out var ahead); int n = 0;
        foreach (var p in city.pois)
        {
            if (TownPlaces.Of(p) == TownPlaces.Kind.None || (p.pos - me).magnitude < 40f) continue;
            Vector3 to = TownPlaces.Spot(p); var g = Way(me, ahead, to); n++;
            Assert.Greater(g.path.Count, 1, $"no way to {p.name} at {p.pos}");
            Assert.Less(Vector3.Distance(g.path[g.path.Count - 1], to), 0.1f, $"the way to {p.name} ends somewhere else");
            Assert.Less(Vector3.Distance(g.path[0], me), 30f, $"the way to {p.name} begins somewhere else");
            Assert.GreaterOrEqual(g.Remaining, new Vector2(to.x - me.x, to.z - me.z).magnitude * 0.9f, p.name); Assert.Less(g.Remaining, 7500f, p.name);
            for (int i = 1; i < g.path.Count; i++) Assert.Less(Vector3.Distance(g.path[i - 1], g.path[i]), 60f, $"a gap in the way to {p.name}");
        }
        Assert.Greater(n, 90);
    }

    /// It may begin with a turn on the street, and the last metres to a door lie across the lane. Between them it is a road.
    [TestCase(-726f, 352f)] [TestCase(6f, -300f)] [TestCase(560f, 170f)]
    public void TheWayNeverTurnsBackOnItself(float x, float z)
    {
        Vector3 me = On(x, z, out var ahead);
        foreach (var p in city.pois)
        {
            if (TownPlaces.Of(p) == TownPlaces.Kind.None || (p.pos - me).magnitude < 40f) continue;
            var g = Way(me, ahead, TownPlaces.Spot(p)); var road = g.path.Skip(1).Take(g.path.Count - 3).ToList();
            float worst = Sharpest(road, out var where); Assert.Less(worst, 135f, $"on the way to {p.name} at {p.pos} it turns back at {where}");
        }
    }

    /// A long lane with no lane change, and points on it before and behind him.
    static RoadNetwork.Lane Long(bool alone) => city.lanes.First(l => !l.IsConnector && l.length > 150f && (alone ? l.left < 0 && l.right < 0 : l.right >= 0));

    [Test]
    public void APlaceAheadIsReachedStraightOn()
    {
        var l = Long(true); l.Sample(20f, out var me, out var ahead); l.Sample(110f, out var to, out _);
        var g = Way(me, ahead, to);
        Assert.AreEqual(90f, g.Remaining, 4f); Assert.Less(Sharpest(g.path, out _), 30f);
    }

    [Test]
    public void APlaceAheadOnTheLaneBesideToo()
    {
        var l = Long(false); l.Sample(20f, out var me, out var ahead); var r = city.lanes[l.right]; r.Project(me, out float s); r.Sample(s + 90f, out var to, out _);
        var g = Way(me, ahead, to);
        Assert.AreEqual(90f, g.Remaining, 6f); Assert.Less(Sharpest(g.path, out _), 40f);
    }

    /// A lane of the ring road, where a strip with a fence lies between the two directions.
    static RoadNetwork.Lane Divided() => city.lanes.First(l => !l.IsConnector && l.length > 150f && l.speedKmh > 75f && l.left < 0);

    [Test]
    public void OnASmallStreetHeTurnsRoundToAPlaceBehindHim()
    {
        var l = Long(true); l.Sample(120f, out var me, out var ahead); l.Sample(30f, out var to, out _);
        var g = Way(me, ahead, to);
        Assert.That(g.Remaining, Is.InRange(88f, 105f)); Assert.Less(Vector3.Dot(g.path[2] - me, ahead), 0f, "it begins behind him");
        Assert.Less(Vector3.Distance(g.path[g.path.Count - 1], to), 1f);
    }

    [Test]
    public void AStripBetweenTheLanesMeansAWayAround()
    {
        var l = Divided(); l.Sample(120f, out var me, out var ahead); l.Sample(30f, out var to, out _);
        var g = Way(me, ahead, to);
        Assert.Greater(g.Remaining, 150f, "he cannot drive over the strip"); Assert.Greater(Vector3.Dot(g.path[2] - me, ahead), 0f, "it begins ahead of him");
        Assert.Less(Vector3.Distance(g.path[g.path.Count - 1], to), 1f);
        var hero = new GameObject("Hero").transform; hero.position = me; Game.Walk(hero);
        Assert.Less(Way(me, ahead, to).Remaining, 130f, "on his feet he can"); Object.DestroyImmediate(hero.gameObject);
    }

    [Test]
    public void AShopOnTheOtherSideOfASmallStreetNeedsNoDetour()
    {
        var l = Long(true); l.Sample(20f, out var me, out var ahead); l.Sample(110f, out var on, out var dir); Vector3 shop = on + Vector3.Cross(dir, Vector3.up) * 13f;
        var g = Way(me, ahead, shop);
        Assert.That(g.Remaining, Is.InRange(90f, 125f)); Assert.Less(Sharpest(g.path.Take(g.path.Count - 2).ToList(), out _), 40f);
    }

    /// He stands on the old line when he looks for something else.
    [Test]
    public void ANewPlaceGetsANewLine()
    {
        Vector3 me = On(6f, -300f, out var ahead); var g = new Gps(); Vector3 a = new Vector3(-684.5f, 0f, 76.7f), b = new Vector3(586f, 0f, 537f);
        g.SetTarget(a); g.Tick(city, me, ahead); Assert.Less(Vector3.Distance(g.path[g.path.Count - 1], a), 1f); int before = g.Version;
        g.SetTarget(b); g.Tick(city, me, ahead); Assert.Less(Vector3.Distance(g.path[g.path.Count - 1], b), 1f); Assert.AreNotEqual(before, g.Version);
    }

    /// From the gate of the airport, from the apron and out of a field there is a line to the next street.
    [TestCase(200f, -1080f)] [TestCase(200f, -1160f)] [TestCase(1180f, 160f)] [TestCase(-1100f, 450f)] [TestCase(-400f, 900f)]
    public void OffTheStreetTheLineBeginsAtHim(float x, float z)
    {
        Vector3 me = new Vector3(x, 0f, z), home = TownPlaces.Spot(city.pois.First(p => p.type == PoiType.Garage));
        var g = Way(me, Vector3.forward, home);
        Assert.Greater(g.path.Count, 10); Assert.Less(Vector3.Distance(g.path[0], me), 1f); Assert.Less(Vector3.Distance(g.path[g.path.Count - 1], home), 0.1f);
        for (int i = 1; i < g.path.Count; i++) Assert.Less(Vector3.Distance(g.path[i - 1], g.path[i]), 45f, "he is always near a point of the line");
    }

    [Test]
    public void InTheAirItIsStraight()
    {
        var plane = new GameObject("Plane").transform; plane.position = new Vector3(-400f, 300f, 300f); Game.Fly(plane); Vector3 to = new Vector3(200f, 0f, -1080f);
        var g = Way(plane.position, Vector3.forward, to);
        Assert.AreEqual(2, g.path.Count); Assert.AreEqual(to, g.path[1]); Assert.AreEqual(new Vector2(600f, 1380f).magnitude, g.Remaining, 30f);
        Object.DestroyImmediate(plane.gameObject);
    }

    /// One search gives the way to all places. It says the same as the line.
    [TestCase(-726f, 352f)] [TestCase(560f, 170f)] [TestCase(200f, -1080f)]
    public void OneSearchMeasuresAllOfThem(float x, float z)
    {
        Vector3 me = Mathf.Abs(x - 200f) < 1f ? new Vector3(x, 0f, z) : On(x, z, out _); int lane = city.NearestLane(me, 60f, out float s); Vector3 ahead = Vector3.forward; if (lane >= 0) city.lanes[lane].Sample(s, out _, out ahead);
        var all = TownPlaces.All(city); var g = new Gps(); g.Measure(city, me, ahead, all);
        foreach (var p in all)
        {
            if ((p.at - me).magnitude < 40f) continue;
            var w = Way(me, ahead, p.at);
            Assert.AreEqual(w.Remaining, p.metres, 40f + w.Remaining * 0.12f, $"{p.poi.name} at {p.at}");
        }
    }

    [Test]
    public void ArrivingEndsIt()
    {
        Vector3 me = On(6f, -300f, out var ahead); var g = new Gps(); g.SetTarget(me + ahead * 10f);
        Assert.IsTrue(g.Tick(city, me, ahead)); Assert.IsFalse(g.Active);
        g.arrive = 0f; g.SetTarget(me + ahead * 10f); Assert.IsFalse(g.Tick(city, me, ahead), "the taxi ends its own way");
        g.SetTarget(me + ahead * 10f, 22f); Assert.IsTrue(g.Tick(city, me, ahead), "a place he picked on the map in between ends by itself");
    }
}
