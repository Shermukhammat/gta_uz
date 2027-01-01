using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// The player's own hangar in the finished scene: the way in for a car, the way out for every jet, a runway without steps.
/// Its own axes: x to the right when one looks out of the doors, z towards the runway.
public class HangarSceneTests
{
    const float Runway = 91f, HalfRunway = 450f;
    Hangar hangar;

    [OneTimeSetUp]
    public void Open()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/City.unity", OpenSceneMode.Single);
        hangar = Object.FindFirstObjectByType<Hangar>();
        Assert.IsNotNull(hangar, "no hangar in the scene");
        Physics.SyncTransforms();
    }

    /// The tests after this one want an empty place.
    [OneTimeTearDown]
    public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    Vector3 At(float x, float y, float z) => hangar.transform.TransformPoint(new Vector3(x, y, z));

    /// Height of whatever is on top here, seen from high above, in the hangar's own space. The wall at the end of the world does not count.
    bool Top(float x, float z, out float height, out RaycastHit best)
    {
        best = default; height = -99f; bool any = false;
        foreach (var h in Physics.RaycastAll(At(x, 60f, z), Vector3.down, 90f, ~0, QueryTriggerInteraction.Ignore))
        {
            float y = hangar.transform.InverseTransformPoint(h.point).y;
            if (h.collider.name == Jet.Border || y < height) continue;
            height = y; best = h; any = true;
        }
        return any;
    }

    void Doors(float open) { foreach (var d in hangar.doors) d.localScale = new Vector3(1f, open, 1f); Physics.SyncTransforms(); }

    bool Blocked(Vector3 middle, Vector3 half, float yaw, float far, out string by)
    {
        by = null; var q = hangar.transform.rotation * Quaternion.Euler(0f, yaw, 0f); int mask = Layers.StaticMask & ~(1 << Layers.Ground);
        foreach (var c in Physics.OverlapBox(middle, half, q, mask, QueryTriggerInteraction.Ignore)) if (c.name != Jet.Border) { by = c.name + " at the start"; return true; }
        foreach (var h in Physics.BoxCastAll(middle, half, q * Vector3.forward, q, far, mask, QueryTriggerInteraction.Ignore)) if (h.collider.name != Jet.Border) { by = $"{h.collider.name} after {h.distance:F1} m"; return true; }
        return false;
    }

    [Test]
    public void EverythingIsThere()
    {
        Assert.AreEqual(MyJets.Places, hangar.stands.Length); Assert.AreEqual(Garages.Hangar.places, hangar.cars.Length); Assert.AreEqual(2, hangar.desks.Length); Assert.AreEqual(4, hangar.doors.Length); Assert.Greater(hangar.forSale.Length, 0);
        foreach (var k in MyJets.Kinds) Assert.IsTrue(System.Array.Exists(hangar.models, m => m && m.id == k.id), k.id + " has no model");
        var garage = Object.FindFirstObjectByType<HomeGarage>(); Assert.IsNotNull(garage); CollectionAssert.AreEqual(hangar.cars, garage.hangar, "the garage does not know the places for cars");
        var roads = AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset"); var p = System.Array.Find(roads.pois, x => x.type == PoiType.Hangar);
        Assert.IsNotNull(p, "not on the map"); Assert.Less(Vector3.Distance(p.pos, hangar.transform.position), 90f);
    }

    [Test]
    public void TheRunwayIsLevelAndFree()
    {
        var bad = new List<string>(); float level = float.NaN;
        for (float x = -HalfRunway + 6f; x <= HalfRunway - 6f; x += 6f)
            foreach (float side in new[] { -14f, -8f, -2f, 2f, 8f, 14f })
            {
                if (!Top(x, Runway + side, out float y, out var h)) { bad.Add($"nothing at {x:F0}, {side:F0}"); continue; }
                if (float.IsNaN(level)) level = y;
                if (Mathf.Abs(y - level) > 0.05f || h.collider.gameObject.layer != Layers.Ground) bad.Add($"{h.collider.name} {y - level:F2} m at {x:F0}, {side:F0}");
            }
        Assert.IsEmpty(bad, $"{bad.Count} places\n" + string.Join("\n", bad.GetRange(0, Mathf.Min(12, bad.Count))));
        // both ways out: nothing stands higher than a slope of 3 degrees from the end of the runway
        foreach (float way in new[] { -1f, 1f })
            for (float far = 10f; far < 700f; far += 10f)
                foreach (float side in new[] { -12f, 0f, 12f })
                    if (Top(way * (HalfRunway + far), Runway + side, out float y, out var h)) Assert.Less(y - level, 1.5f + far * 0.052f, $"{h.collider.name} {far:F0} m behind the end, {side:F0} m beside the middle");
    }

    [Test]
    public void EveryJetRollsFromItsPlaceToTheRunway()
    {
        Doors(0.06f);
        try
        {
            for (int i = 0; i < hangar.stands.Length; i++)
                foreach (var m in hangar.models)
                {
                    float half = 0f, back = 0f, front = 0f, tall = 0f;
                    foreach (var f in m.feelers) { half = Mathf.Max(half, Mathf.Abs(f.x)); back = Mathf.Min(back, f.z); front = Mathf.Max(front, f.z); tall = Mathf.Max(tall, f.y); }
                    back = Mathf.Min(back, -m.length * 0.5f);
                    float low = 0.35f, high = m.numbers.stand + tall; var s = hangar.stands[i];
                    Vector3 middle = s.TransformPoint(new Vector3(0f, (low + high) * 0.5f, (front + back) * 0.5f)), size = new Vector3(half + 0.25f, (high - low) * 0.5f, (front - back) * 0.5f);
                    Assert.IsFalse(Blocked(middle, size, 0f, 80f, out string by), $"{m.id} from place {i + 1}: {by}");
                    for (float z = 0f; z < 90f; z += 1f)
                    {
                        Vector3 p = hangar.transform.InverseTransformPoint(s.position);
                        Assert.IsTrue(Physics.Raycast(At(p.x, 1.5f, p.z + z), Vector3.down, out var h, 4f, Layers.StaticMask), $"no floor {z:F0} m in front of place {i + 1}");
                        Assert.AreEqual(0f, hangar.transform.InverseTransformPoint(h.point).y, 0.08f, $"{h.collider.name}: step {z:F0} m in front of place {i + 1}");
                    }
                }
        }
        finally { Doors(1f); }
    }

    /// From the ring road through the gate to the yard behind the hall, and through the small door to the places for cars.
    [Test]
    public void ACarDrivesInWithoutABump()
    {
        var roads = AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset"); var gate = System.Array.Find(roads.pois, x => x.type == PoiType.Hangar).pos;
        int lane = roads.NearestLane(gate + Vector3.right * 170f, 60f, out float along); Assert.GreaterOrEqual(lane, 0, "no road at the gate"); roads.lanes[lane].Sample(along, out var ring, out _);
        Vector3 yard = hangar.desks[0].position; float far = ring.x - yard.x; Assert.Greater(far, 150f);
        foreach (float side in new[] { -3.2f, -1.6f, 1.6f, 3.2f })
        {
            float last = float.NaN, top = ring.y;
            for (float d = 0f; d <= far; d += 0.1f)
            {
                var from = new Vector3(ring.x - d, top + 2f, yard.z + side);
                Assert.IsTrue(Physics.Raycast(from, Vector3.down, out var h, 6f, ~0, QueryTriggerInteraction.Ignore), $"no ground {d:F1} m from the ring road");
                if (!float.IsNaN(last)) Assert.Less(Mathf.Abs(h.point.y - last), 0.06f,      // the ring road ends with a low kerb
                    $"step {d:F1} m from the ring road, {h.collider.name}");
                last = top = h.point.y;
            }
            Assert.IsFalse(Physics.SphereCast(new Vector3(ring.x - 6f, yard.y + 1.1f + Mathf.Max(0f, ring.y - yard.y), yard.z + side), 0.5f, Vector3.left, out var wall, far - 8f, Layers.StaticMask & ~(1 << Layers.Ground), QueryTriggerInteraction.Ignore), wall.collider ? wall.collider.name + " stands in the way" : "");
        }
        Doors(0.06f);
        try
        {
            var car = new Vector3(1.0f, 0.55f, 2.5f);
            Assert.IsFalse(Blocked(At(-22.4f, 0.9f, -24f), car, 0f, 34f, out string by), "through the small door: " + by);
            foreach (var c in hangar.cars) Assert.IsFalse(Blocked(c.position + Vector3.up * 0.9f, new Vector3(1.0f, 0.55f, 2.45f), 90f, 4.5f, out by), c.name + ": " + by);
        }
        finally { Doors(1f); }
    }

    /// Shut doors keep everybody out: before it is his nobody walks or drives in.
    [Test]
    public void ShutDoorsAreShut()
    {
        Doors(1f);
        for (float x = -32f; x <= 32f; x += 0.5f)
            foreach (float y in new[] { 0.4f, 1.2f, 2.2f })
            {
                Assert.IsTrue(Physics.Raycast(At(x, y, 26f), -hangar.transform.forward, 14f, 1 << Layers.Building), $"open in front at {x:F1}, {y:F1}");
                Assert.IsTrue(Physics.Raycast(At(x, y, -26f), hangar.transform.forward, 14f, 1 << Layers.Building), $"open behind at {x:F1}, {y:F1}");
            }
    }
}
