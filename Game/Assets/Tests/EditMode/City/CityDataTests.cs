using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// Rules for the drawing data in Assets/Data/City/City.asset.
public class CityDataTests
{
    CityData city;
    RoadNetwork net;

    [OneTimeSetUp]
    public void Load()
    {
        city = AssetDatabase.LoadAssetAtPath<CityData>("Assets/Data/City/City.asset");
        net = AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset");
        Assert.IsNotNull(city, "City.asset is missing");
    }

    [Test]
    public void EveryChunkIsInOneSectorAndOneRegion()
    {
        var a = new int[city.chunks.Length]; var b = new int[city.chunks.Length]; var s = new int[city.sectors.Length];
        foreach (var x in city.sectors) foreach (int c in x.chunks) a[c]++;
        foreach (var x in city.regions) { foreach (int c in x.chunks) b[c]++; foreach (int c in x.sectors) s[c]++; }
        CollectionAssert.DoesNotContain(a, 0); CollectionAssert.DoesNotContain(b, 0); CollectionAssert.DoesNotContain(s, 0);
        Assert.AreEqual(a.Length, new List<int>(a).FindAll(n => n == 1).Count);
        Assert.AreEqual(b.Length, new List<int>(b).FindAll(n => n == 1).Count);
    }

    [Test]
    public void CopiesBelongToTheirChunk()
    {
        int next = 0;
        foreach (var c in city.chunks)
        {
            Assert.AreEqual(next, c.first); next += c.count; Assert.LessOrEqual(c.tall, c.count);
            for (int i = c.first; i < c.first + c.count; i++)
            {
                var p = city.copies[i].pos;
                Assert.IsTrue(p.x >= c.min.x - 0.01f && p.x <= c.max.x + 0.01f && p.z >= c.min.y - 0.01f && p.z <= c.max.y + 0.01f, $"copy {i} is outside chunk {c.x},{c.z}");
                Assert.Less(city.copies[i].model, city.models.Length);
            }
        }
        Assert.AreEqual(city.copies.Length, next);
    }

    [Test]
    public void EveryModelHasMeshes()
    {
        foreach (var m in city.models)
        {
            Assert.IsNotEmpty(m.levels, m.name);
            foreach (var l in m.levels) { Assert.IsNotEmpty(l.parts, m.name); foreach (var p in l.parts) { Assert.IsNotNull(p.mesh, m.name); Assert.IsNotNull(p.material, m.name); Assert.IsTrue(p.material.enableInstancing, p.material.name + " has no GPU instancing"); } }
        }
    }

    /// No tree, pole or lamp stands where a car (half width 0.95 m) drives.
    [Test]
    public void LanesAreFree()
    {
        const float cell = 6f;
        var map = new Dictionary<(int, int), List<int>>();
        for (int i = 0; i < city.copies.Length; i++)
        {
            var k = (Mathf.FloorToInt(city.copies[i].pos.x / cell), Mathf.FloorToInt(city.copies[i].pos.z / cell));
            if (!map.TryGetValue(k, out var l)) map[k] = l = new List<int>(); l.Add(i);
        }
        var bad = new List<string>();
        foreach (var lane in net.lanes)
            for (int i = 1; i < lane.points.Length; i++)
            {
                Vector3 a = lane.points[i - 1], b = lane.points[i]; int steps = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 2f));
                for (int j = 0; j < steps; j++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (float)j / steps); int x = Mathf.FloorToInt(p.x / cell), z = Mathf.FloorToInt(p.z / cell);
                    for (int dx = -1; dx <= 1; dx++) for (int dz = -1; dz <= 1; dz++)
                        if (map.TryGetValue((x + dx, z + dz), out var l))
                            foreach (int c in l) { Vector3 q = city.copies[c].pos; if (Mathf.Abs(q.y - p.y) < 3f && new Vector2(q.x - p.x, q.z - p.z).magnitude < 1.35f) bad.Add($"{city.models[city.copies[c].model].name} at {q} stands in lane {lane.id} ({lane.street})"); }
                }
            }
        Assert.IsEmpty(bad, string.Join("\n", bad.GetRange(0, Mathf.Min(15, bad.Count))));
    }
}
