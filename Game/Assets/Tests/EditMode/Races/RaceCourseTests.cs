using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The ways of the street races on the real streets of the city.
public class RaceCourseTests
{
    static RoadNetwork net; static LaneRoute routes;

    /// The streets of the city.
    public static RoadNetwork City()
    {
        if (net) return net;
        net = UnityEditor.AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset"); net.Prepare(); routes = new LaneRoute(net);
        return net;
    }

    public static RaceCourse Course(string id) { City(); var p = Races.Of(id); return RaceCourse.Make(net, routes, p.through, p.laps > 0); }

    [TestCase("xiyobon", 900f, 1300f)] [TestCase("chilonzor", 1700f, 2200f)] [TestCase("halqa", 6200f, 7400f)] [TestCase("tungi", 4000f, 5600f)]
    public void TheCourseFollowsTheStreets(string id, float least, float most)
    {
        var c = Course(id); Assert.IsNotNull(c, "no way"); float tight = 0f, off = 0f; int wrong = 0;
        for (int i = 0; i < c.Count; i++)
        {
            tight = Mathf.Max(tight, Mathf.Abs(c.bend[i]));
            int l = City().NearestLane(c.at[i], 30f, out float s, c.way[i]); Assert.GreaterOrEqual(l, 0, $"{id} {i}: no street at {c.at[i]}");
            City().lanes[l].Sample(s, out var p, out var d); Vector3 v = c.at[i] - p; v.y = 0f; off = Mathf.Max(off, v.magnitude);
            if (Vector3.Dot(d, c.way[i]) < 0.3f) wrong++;
            Assert.GreaterOrEqual(c.left[i], -0.01f); Assert.GreaterOrEqual(c.right[i], -0.01f);
            if (i > 0) Assert.Less(Vector3.Distance(c.at[i], c.at[i - 1]), RaceCourse.Gap * 1.35f, $"{id} {i}: a jump at {c.at[i]}");
            if (i > 0) Assert.Less(Vector3.Angle(c.way[i], c.way[i - 1]), 40f, $"{id} {i}: a corner at {c.at[i]}");
        }
        System.Console.WriteLine($"{id}: {c.Length:0} m, {c.Count} points, tightest {1f / tight:0.0} m, {off:0.00} m beside a lane, {wrong} against the traffic");
        if (System.Environment.GetEnvironmentVariable("RACE_OUT") is string folder && folder != "")
        {
            var t = new System.Text.StringBuilder(); var pace = c.Pace(14f, 9f, 60f);
            for (int i = 0; i < c.Count; i++) t.AppendLine($"{c.at[i].x:0.00} {c.at[i].z:0.00} {c.left[i]:0.00} {c.right[i]:0.00} {c.bend[i]:0.00000} {pace[i]:0.0} {c.way[i].x:0.000} {c.way[i].z:0.000} {c.at[i].y:0.00}");
            System.IO.File.WriteAllText($"{folder}/{id}.txt", t.ToString());
        }
        Assert.That(c.Length, Is.InRange(least, most)); Assert.Less(off, 2.4f, "it leaves the street"); Assert.AreEqual(0, wrong); Assert.Less(tight, 1f / 7f, "a bend that no car can drive");
    }

    [Test]
    public void APlaceBesideTheLineIsFoundAgain()
    {
        var c = Course("chilonzor");
        foreach (float s in new[] { 3f, 210f, 777f, 1500f, c.Length - 5f })
            foreach (float side in new[] { -2f, 0f, 1.5f })
            {
                Vector3 p = c.Point(s, side); float got = c.Along(p, s + 15f, out float off);
                Assert.AreEqual(s, got, 1.5f); Assert.AreEqual(side, off, 0.4f); Assert.AreEqual(s, c.Anywhere(p, out _), 1.5f);
            }
        // After the finish line the metres go on in the next lap.
        Assert.AreEqual(c.Length + 20f, c.Along(c.Point(20f), c.Length + 10f, out _), 1.5f);
    }

    [Test]
    public void TheSpeedFitsTheBendsAndTheBrakes()
    {
        var c = Course("xiyobon"); var v = c.Pace(12f, 8f, 50f);
        for (int i = 0; i < c.Count; i++)
        {
            Assert.LessOrEqual(v[i] * v[i] * Mathf.Abs(c.bend[i]), 12.01f);
            float next = v[c.Index(i + 1)]; Assert.LessOrEqual(v[i] * v[i] - next * next, 2f * 8f * RaceCourse.Gap * 1.05f, $"too late on the brake at {i}");
        }
    }
}
