using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Checks on the finished scene: the home, the ground under the wheels, the free way out of the yard.
public class CitySceneTests
{
    RoadNetwork net;
    GameObject home;

    [OneTimeSetUp]
    public void Open()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/City.unity", OpenSceneMode.Single);
        net = AssetDatabase.LoadAssetAtPath<RoadNetwork>("Assets/Data/City/Roads.asset");
        home = GameObject.Find("home_garage");
        Physics.SyncTransforms();
    }

    /// The tests after this one want an empty place.
    [OneTimeTearDown]
    public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    static bool Ground(Vector3 p, out RaycastHit hit) => Physics.Raycast(p + Vector3.up * 2.2f, Vector3.down, out hit, 6f, ~0, QueryTriggerInteraction.Ignore);

    [Test]
    public void SceneHasWhatTheGameNeeds()
    {
        var root = Object.FindFirstObjectByType<GameRoot>();
        Assert.IsNotNull(root); Assert.AreEqual(net, root.roads);
        Assert.IsNotNull(GameObject.Find("Spawn"));
        Assert.IsNotNull(RenderSettings.sun); Assert.IsNotNull(RenderSettings.skybox); Assert.IsNotNull(RenderSettings.customReflectionTexture); Assert.IsTrue(RenderSettings.fog);
        var world = Object.FindFirstObjectByType<CityWorld>();
        Assert.IsNotNull(world); Assert.IsNotNull(world.data); Assert.AreEqual(world.data.chunks.Length, world.lights.Length);
        int broken = 0; foreach (var g in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) broken += GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(g);
        Assert.AreEqual(0, broken, "missing scripts");
        var f = Object.FindFirstObjectByType<Fuelling>(); Assert.IsNotNull(f, "without it no cable is seen at a charging car");
        Assert.IsTrue(f.hero && f.hero.person && f.chase && f.chargers && f.toolMaterial); Assert.IsTrue(f.toolMaterial.enableInstancing); Assert.IsTrue(f.GetComponent<PumpTools>().toolMaterial);
        Assert.IsTrue(Object.FindFirstObjectByType<ShopDoors>().hoseMaterial.enableInstancing, "the resting hoses are drawn many at once");
    }

    [Test]
    public void HomeStandsAloneWithItsPlaces()
    {
        Assert.IsNotNull(home);
        Assert.IsNull(home.transform.parent);
        Assert.AreEqual(1, System.Array.FindAll(home.scene.GetRootGameObjects(), g => g.name == "home_garage").Length);
        foreach (string n in new[] { "Spot1", "Spot2", "Spot3", "Door", "MenuSpot" }) Assert.IsNotNull(home.transform.Find(n), n);
    }

    /// From the middle of the road over kerb and pavement to every parking place: no step a wheel would feel, nothing in the way.
    [Test]
    public void CarsDriveIntoTheYardWithoutABump()
    {
        var t = home.transform; Vector3 street = net.playerSpawn;
        foreach (string n in new[] { "Spot1", "Spot2", "Spot3" })
            foreach (float side in new[] { -0.8f, 0f, 0.8f })
            {
                Vector3 spot = t.Find(n).position + t.right * side;
                // straight out of the yard to the line of the spawn
                float far = Vector3.Dot(street - spot, t.forward); float last = float.NaN; Vector3 from = spot;
                for (float d = 0f; d <= far; d += 0.1f)
                {
                    Vector3 p = spot + t.forward * d; Assert.IsTrue(Ground(new Vector3(p.x, street.y, p.z), out var h), $"{n}: no ground {d:F1} m out");
                    Assert.Less(h.point.y, street.y + 0.5f, $"{n}: {h.collider.name} in the way {d:F1} m out");
                    if (!float.IsNaN(last)) Assert.Less(Mathf.Abs(h.point.y - last), 0.045f, $"{n}: step at {d:F1} m, {h.collider.name}");
                    last = h.point.y;
                }
            }
    }

    /// Every lane has road under it, at the height the traffic data says.
    [Test]
    public void RoadsLieUnderTheLanes()
    {
        var bad = new List<string>(); int tests = 0;
        foreach (var l in net.lanes)
            for (int i = 1; i < l.points.Length; i++)
            {
                Vector3 a = l.points[i - 1], b = l.points[i]; int k = Mathf.Max(1, Mathf.CeilToInt((b - a).magnitude / 12f));
                for (int j = 0; j < k; j++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (j + 0.5f) / k); tests++;
                    if (!Ground(p, out var h)) { bad.Add($"nothing under lane {l.id} at {p}"); continue; }
                    if (Mathf.Abs(h.point.y - p.y) > 0.09f) bad.Add($"lane {l.id} ({l.street}) at {p}: ground {h.point.y - p.y:F2} m off, {h.collider.name}");
                    else if (h.collider.TryGetComponent<Surface>(out var s) && s.type != SurfaceType.Asphalt) bad.Add($"lane {l.id} at {p} runs over {s.type}");
                }
            }
        Assert.Greater(tests, 4000);
        Assert.IsEmpty(bad, $"{bad.Count} of {tests}\n" + string.Join("\n", bad.GetRange(0, Mathf.Min(15, bad.Count))));
    }

    /// People do not walk inside the ground or through houses.
    [Test]
    public void PavementsLieUnderTheWalkers()
    {
        var bad = new List<string>();
        foreach (var w in net.walk)
        {
            if (!Ground(w.pos, out var h)) { bad.Add($"nothing under walk node at {w.pos}"); continue; }
            if (Mathf.Abs(h.point.y - w.pos.y) > 0.2f) bad.Add($"walk node at {w.pos}: ground {h.point.y - w.pos.y:F2} m off, {h.collider.name}");
        }
        Assert.Less(bad.Count, net.walk.Length / 100, $"{bad.Count} of {net.walk.Length}\n" + string.Join("\n", bad.GetRange(0, Mathf.Min(15, bad.Count))));
    }
}
