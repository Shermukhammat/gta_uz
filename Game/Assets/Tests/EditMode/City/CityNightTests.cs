using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// Day and night in the finished city: everything that the object "Day" needs, the light of the lamps, the big things that throw shadows,
/// and the numbers of the windows. When the last ones fail, Blender/kit/windows.py has to run again.
public class CityNightTests
{
    DayLight day;

    [OneTimeSetUp]
    public void Open()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/City.unity", OpenSceneMode.Single);
        day = Object.FindFirstObjectByType<DayLight>(FindObjectsInactive.Include);
        Assert.IsNotNull(day, "no day in the scene");
        Physics.SyncTransforms();
    }

    [OneTimeTearDown]
    public void Close() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

    [Test]
    public void EverythingIsThere()
    {
        Assert.AreEqual(1, Object.FindObjectsByType<DayLight>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        Assert.IsTrue(day.sun && day.sun.type == LightType.Directional, "sun"); Assert.IsTrue(day.look && day.look.sharedProfile, "look"); Assert.AreEqual("UZ/Sky", day.sky.shader.name); Assert.IsTrue(day.cam, "camera");
        Assert.AreEqual(0, (int)day.sun.lightmapBakeType & (int)LightmapBakeType.Baked, "a baked sun cannot turn");
        Assert.IsTrue(day.map && day.map.world && day.map.world.data, "sun map without a city"); Assert.AreEqual("UZ/SunMap", day.map.solid.shader.name); Assert.AreEqual(2, day.map.solid.passCount);
        var cars = day.GetComponent<CarLights>(); Assert.IsNotNull(cars); Assert.AreEqual("UZ/LampGlow", cars.glow.shader.name); Assert.AreEqual("UZ/LightPool", cars.pool.shader.name); Assert.AreSame(day.cam, cars.cam);
        foreach (var m in new[] { day.map.solid, cars.glow, cars.pool }) { Assert.IsTrue(m.shader.isSupported, m.name); Assert.IsFalse(ShaderUtil.ShaderHasError(m.shader), m.shader.name); Assert.IsTrue(AssetDatabase.Contains(m), m.name); }
        Assert.IsFalse(day.lamps.enabled, "lamps are lit in the afternoon");
    }

    [Test]
    public void TheLampsAreLit()
    {
        var mesh = day.lamps.GetComponent<MeshFilter>().sharedMesh; Assert.Greater(mesh.vertexCount, 1300 * 4); Assert.AreEqual(mesh.vertexCount / 4 * 6, (int)mesh.GetIndexCount(0));
        var map = (Texture2D)day.lampMap; Assert.AreEqual(2048, map.width); Assert.AreEqual(1, map.mipmapCount); Assert.IsFalse(map.isDataSRGB); Assert.AreEqual(TextureWrapMode.Clamp, map.wrapMode);
        var near = (Texture2D)day.lampNear; Assert.AreEqual(512, near.width); Assert.AreEqual(1, near.mipmapCount); Assert.AreEqual(FilterMode.Point, near.filterMode); Assert.AreEqual(TextureFormat.RGBA32, near.format);

        // light in front of the street lamps, and the height of the ground there
        var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true); t.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(map))); var p = t.GetPixels32(); int n = t.width; Object.DestroyImmediate(t);
        var data = day.map.world.data; int seen = 0, dark = 0; float off = 0f; var r = day.lampRect;
        for (int i = 0; i < data.copies.Length; i += 7)
        {
            var c = data.copies[i]; if (data.models[c.model].name != "lamp_single") continue;
            var q = c.pos + Quaternion.Euler(0f, c.yaw, 0f) * new Vector3(0f, 0f, 4f); var k = p[(int)((q.z - r.y) * r.w * n) * n + (int)((q.x - r.x) * r.z * n)];
            seen++; if (k.r < 120) dark++;
            // beside the canal the picture shows a height between its bed and its bank: what counts is the light that UzLamps makes of it
            if (Physics.Raycast(q + Vector3.up * 3f, Vector3.down, out var hit, 6f, 1 << Layers.Ground)) off = Mathf.Max(off, 1f - Mathf.Clamp01(1.18f - Mathf.Abs(k.a / 255f * 16f - 8f - hit.point.y) * 0.095f));
        }
        Assert.Greater(seen, 60); Assert.Less(dark, seen / 20, "street lamps without light"); Assert.Less(off, 0.12f, "light that is lost because of the height of the ground in the picture");
        // far from every street it stays dark
        var f = p[(int)((-1600f - r.y) * r.w * n) * n + (int)((-1600f - r.x) * r.z * n)]; Assert.Less(f.r + f.g + f.b, 6);
    }

    /// The television tower, the hangar and the overpass are not drawn by the city itself.
    [Test]
    public void BigThingsThrowShadows()
    {
        var m = day.map.others; Assert.Greater((int)m.GetIndexCount(0) / 3, 1500); Assert.Less((int)m.GetIndexCount(0) / 3, 20000);
        var v = m.vertices; var hall = Object.FindFirstObjectByType<Hangar>().transform.position; var home = GameObject.Find("home_garage").transform.position;
        Assert.Greater(v.Max(q => q.y), 200f, "tower");
        Assert.Greater(v.Where(q => Near(q, hall, 40f)).Max(q => q.y), 9f, "hangar"); Assert.Greater(v.Where(q => Near(q, home, 14f)).Max(q => q.y), 3f, "home");
        static bool Near(Vector3 a, Vector3 b, float r) => (a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z) < r * r;
    }

    // ------------------------------------------------------------------ windows

    static void Corners(Mesh m, out Color32[] c, out int[] t, System.Func<int, bool> part = null)
    {
        using var d = MeshUtility.AcquireReadOnlyMeshData(m); var a = d[0];
        using (var n = new Unity.Collections.NativeArray<Color32>(a.vertexCount, Unity.Collections.Allocator.Temp)) { a.GetColors(n); c = n.ToArray(); }
        var all = new System.Collections.Generic.List<int>();
        for (int s = 0; s < a.subMeshCount; s++) { if (part != null && !part(s)) continue; using var x = new Unity.Collections.NativeArray<int>(a.GetSubMesh(s).indexCount, Unity.Collections.Allocator.Temp); a.GetIndices(x, s); all.AddRange(x.ToArray()); }
        t = all.ToArray();
    }

    [Test]
    public void EveryWindowHasItsNumber()
    {
        var count = new int[8]; int mixed = 0; var homes = new System.Collections.Generic.HashSet<int>(); var seen = new System.Collections.Generic.HashSet<Mesh>();
        foreach (var g in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Kit/Prefabs" }))
        foreach (var f in AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(g)).GetComponentsInChildren<MeshFilter>(true))
        {
            // only what KitBuilding.shader draws: leaves and traffic lights use the same corner colours for something else
            var m = f.sharedMesh; var with = f.GetComponent<MeshRenderer>() ? f.GetComponent<MeshRenderer>().sharedMaterials : new Material[0];
            if (!m || !seen.Add(m) || !m.HasVertexAttribute(VertexAttribute.Color)) continue;
            Corners(m, out var c, out var t, s => s < with.Length && with[s] && with[s].shader.name == "UZ/KitBuilding");
            for (int i = 0; i + 2 < t.Length; i += 3)
            {
                Color32 a = c[t[i]], b = c[t[i + 1]], d = c[t[i + 2]]; int k = NightCode.Kind(a); count[k]++;
                if (k != NightCode.Kind(b) || k != NightCode.Kind(d) || k > 0 && k < 6 && (NightCode.Number(a) != NightCode.Number(b) || NightCode.Number(a) != NightCode.Number(d))) mixed++;
                if (k == NightCode.Home) homes.Add(NightCode.Number(a));
            }
        }
        Debug.Log("[Night] triangles of each kind: " + string.Join(" ", count));
        Assert.AreEqual(0, mixed, "triangles between two windows"); Assert.Greater(count[NightCode.Home], 9000); Assert.Greater(count[NightCode.Office], 5000); Assert.Greater(count[NightCode.Shop], 500); Assert.Greater(count[NightCode.Sign], 60);
        Assert.AreEqual(0, count[NightCode.Merged], "only the far meshes of the city have merged houses"); Assert.Greater(homes.Count, 55, "all windows would go on together");
    }

    /// What is no house must not have a "lit window" in its colours by chance: the cockpits and the fuel truck shone white at night.
    [Test]
    public void CockpitsAndTrucksAreNoWindows()
    {
        int n = 0;
        foreach (var j in Object.FindObjectsByType<JetCockpit>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(x => x.gameObject).Concat(Object.FindObjectsByType<FuelTruck>(FindObjectsInactive.Include, FindObjectsSortMode.None).Select(x => x.gameObject)))
        foreach (var f in j.GetComponentsInChildren<MeshFilter>(true))
        {
            var r = f.GetComponent<MeshRenderer>(); if (!f.sharedMesh || !r || !r.sharedMaterial || !r.sharedMaterial.HasProperty("_Windows") || r.sharedMaterial.GetFloat("_Windows") < 0.5f) continue;
            n++; Assert.AreEqual(0, f.sharedMesh.colors32.Count(c => (c.b & 7) != 0), j.name + " " + f.name);
        }
        Assert.Greater(n, 5);
    }

    [Test]
    public void FarHousesKnowWhoTheyAre()
    {
        int merged = 0, lost = 0; var numbers = new System.Collections.Generic.HashSet<int>();
        foreach (var s in day.map.world.data.sectors) foreach (var p in s.houses)
        {
            if (!p.mesh) continue; Corners(p.mesh, out var c, out _);
            foreach (var k in c) { if (NightCode.Kind(k) == NightCode.Merged) { merged++; numbers.Add(NightCode.Number(k)); } else if (NightCode.Kind(k) == NightCode.Far) lost++; }
        }
        Assert.Greater(merged, 20000); Assert.AreEqual(0, lost, "houses without a number"); Assert.Greater(numbers.Count, 50);
    }
}
