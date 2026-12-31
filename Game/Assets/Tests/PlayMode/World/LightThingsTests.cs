using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// Bins, signs, bollards and benches never hold a car: a fast one knocks them over, and they also fall when it only leans on
/// them. Lamps and trees hold a slow car. A small piece of street with the real breaking code. Runs without Unity too (Tools/sim).
public class LightThingsTests
{
    GameObject world;
    CityWorld city;
    CarController mine;
    float gas, brake;

    /// Each thing is a box with its foot at this place.
    IEnumerator Make(params (string name, Vector3 at, Vector3 size)[] things)
    {
        Time.captureDeltaTime = 1f / 50f;
        world = new GameObject("World"); world.AddComponent<GameRoot>();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(400f, 1f, 400f); floor.transform.position = new Vector3(0f, -0.5f, 0f);

        var data = ScriptableObject.CreateInstance<CityData>(); int n = things.Length;
        data.models = new CityData.Model[n]; data.copies = new CityData.Copy[n];
        var all = new List<Vector3>(); var tris = new List<int>();
        for (int i = 0; i < n; i++)
        {
            var (name, at, size) = things[i]; var own = new List<Vector3>(); var ownTris = new List<int>();
            Box(own, ownTris, Vector3.zero, size); Box(all, tris, at, size);
            var mesh = new Mesh { name = name, vertices = own.ToArray(), triangles = ownTris.ToArray() };
            data.models[i] = new CityData.Model { name = name, centre = Vector3.up * (size.y * 0.5f), radius = size.magnitude * 0.5f, levels = new[] { new CityData.Level { until = 100f, parts = new[] { new CityData.Part { mesh = mesh } } } } };
            data.copies[i] = new CityData.Copy { pos = at, scale = 1f, model = (short)i };
        }
        data.chunks = new[] { new CityData.Chunk { min = new Vector2(-64f, -64f), max = new Vector2(64f, 64f), count = n } };
        var g = new GameObject("City"); g.transform.SetParent(world.transform); city = g.AddComponent<CityWorld>(); city.enabled = false; city.data = data;     // nothing to draw
        var props = new GameObject("Props") { layer = Layers.Prop }; props.transform.SetParent(world.transform);
        props.AddComponent<MeshCollider>().sharedMesh = new Mesh { name = "Props", vertices = all.ToArray(), triangles = tris.ToArray() };

#if UNITY_EDITOR
        var spec = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<CarSpec>("Assets/Data/Cars/nexia2.asset"));
        if (!spec.prefab) spec.prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cars/nexia2.prefab");
        mine = Object.Instantiate(spec.prefab).GetComponent<CarController>();
#endif
        mine.Driver = new PlayerDriver(); Game.Drive(mine);
        GameInput.Scripted = () => { GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Touch.steer = 0f; };
        yield return null;
    }

    static void Box(List<Vector3> v, List<int> t, Vector3 foot, Vector3 size)
    {
        int o = v.Count;
        for (int i = 0; i < 8; i++) v.Add(foot + Vector3.Scale(size, new Vector3((i & 1) == 0 ? -0.5f : 0.5f, (i & 2) == 0 ? 0f : 1f, (i & 4) == 0 ? -0.5f : 0.5f)));
        foreach (int i in new[] { 0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6, 0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7, 0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5 }) t.Add(o + i);
    }

    [TearDown]
    public void Clean()
    {
        GameInput.Scripted = null; GameInput.Touch.Release(); gas = brake = 0f;
        Time.captureDeltaTime = 0f;
        if (world) Object.DestroyImmediate(world);
        if (mine) Object.DestroyImmediate(mine.gameObject);
        Game.ShowMenu(null);
    }

    IEnumerator Wait(float seconds, System.Action each = null) { for (float t = 0f; t < seconds; t += Time.deltaTime) { each?.Invoke(); yield return null; } }

    /// My nose (or tail) stands this far from the origin, and I look along +z.
    void Stand(float gap, bool tail = false)
    {
        var b = mine.Rig.bounds;
        mine.Teleport(new Vector3(0f, 0.03f, tail ? gap - b.min.z : -gap - b.max.z), Quaternion.identity);
    }

    static readonly Vector3 Bin = new Vector3(0.5f, 0.9f, 0.5f), Post = new Vector3(0.12f, 2.6f, 0.12f), Bench = new Vector3(1.8f, 0.8f, 0.55f);

    [UnityTest, Timeout(120000)]
    public IEnumerator ABinFallsWhenILeanOnIt()
    {
        yield return Make(("bin", new Vector3(0.2f, 0f, 0.25f), Bin)); Stand(0.03f); yield return Wait(0.4f);
        Vector3 from = mine.transform.position; gas = 0.5f; yield return Wait(2.5f);
        Debug.Log($"[LEAN] bin: fell {city.Hidden(0)}, my car got {mine.transform.position.z - from.z:F1} m on");
        Assert.IsTrue(city.Hidden(0), "it still stands"); Assert.Greater(mine.transform.position.z - from.z, 1f, "metres my car got on");
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator SignsBollardsAndBenchesFallToo()
    {
        yield return Make(("sign_ab", new Vector3(0.3f, 0f, 0.06f), Post), ("bollard", new Vector3(-0.4f, 0f, 2.6f), new Vector3(0.2f, 0.9f, 0.2f)), ("bench", new Vector3(0f, 0f, 5.5f), Bench));
        Stand(0.03f); yield return Wait(0.4f);
        gas = 0.5f; yield return Wait(5.5f);
        Debug.Log($"[LEAN] sign {city.Hidden(0)}, bollard {city.Hidden(1)}, bench {city.Hidden(2)}, now at {mine.transform.position.z:F1} m");
        for (int i = 0; i < 3; i++) Assert.IsTrue(city.Hidden(i), "thing " + i + " still stands");
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator ASignFallsWhenIBackIntoIt()
    {
        yield return Make(("sign_ab", new Vector3(0.3f, 0f, -0.06f), Post)); Stand(0.03f, true); yield return Wait(1.1f);         // the engine has started
        Vector3 from = mine.transform.position; brake = 0.5f; yield return Wait(2.5f);
        Debug.Log($"[LEAN] backed into a sign: fell {city.Hidden(0)}, my car got {from.z - mine.transform.position.z:F1} m back");
        Assert.IsTrue(city.Hidden(0), "it still stands"); Assert.Greater(from.z - mine.transform.position.z, 1f, "metres my car got back");
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator ALampHoldsASlowCarAndLetsItGoBack()
    {
        yield return Make(("lamp_single", new Vector3(0f, 0f, 0.12f), new Vector3(0.2f, 8f, 0.2f))); Stand(0.03f); yield return Wait(0.4f);
        Vector3 from = mine.transform.position; gas = 1f; yield return Wait(2f); gas = 0f;
        Assert.IsFalse(city.Hidden(0), "a lamp is no bin"); Assert.Less(mine.transform.position.z - from.z, 0.3f);
        from = mine.transform.position; brake = 1f; yield return Wait(2.5f);
        Debug.Log($"[LEAN] away from the lamp: {from.z - mine.transform.position.z:F1} m in 2.5 s");
        Assert.Greater(from.z - mine.transform.position.z, 1f, "metres back");
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator NothingFallsWithoutMyFoot()
    {
        yield return Make(("bin", new Vector3(0f, 0f, 0.25f), Bin)); Stand(0.01f); yield return Wait(3f);
        Assert.IsFalse(city.Hidden(0));
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator ASlowCarKnocksABinOverAndDrivesOn()
    {
        yield return Make(("bin", new Vector3(0.1f, 0f, 0.25f), Bin)); Stand(2f); yield return Wait(0.2f); mine.Roll(Vector3.forward * 2.5f);
        yield return Wait(2f);
        Assert.IsTrue(city.Hidden(0)); Assert.Greater(mine.transform.position.z + mine.Rig.bounds.max.z, 0.8f, "metres its nose got past the bin");
    }
}
