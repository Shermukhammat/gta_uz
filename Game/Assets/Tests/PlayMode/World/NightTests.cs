using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

/// A day that passes with a real car on an empty place: the light of the scene follows the clock, lamps go on in the evening, the map of the
/// sun's shadows is drawn when it has to be. Needs Unity's lights.
public class NightTests
{
    GameObject world;
    DayLight day;
    CarLights lights;
    SunMap map;
    CarController mine;
    Camera cam;
    Light sun;
    float hour; int count;
    Color sky, side, below, fog; float density; Material box;

    [SetUp]
    public void Make()
    {
        hour = PlayerPrefs.GetFloat("day_hour", -1f); count = PlayerPrefs.GetInt("day_count", 1);
        PlayerPrefs.DeleteKey("day_hour"); PlayerPrefs.DeleteKey("day_count");
        sky = RenderSettings.ambientSkyColor; side = RenderSettings.ambientEquatorColor; below = RenderSettings.ambientGroundColor; fog = RenderSettings.fogColor; density = RenderSettings.fogDensity; box = RenderSettings.skybox;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        Time.captureDeltaTime = 1f / 25f;
        world = new GameObject("World"); world.AddComponent<GameRoot>();
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(400f, 1f, 400f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.transform.SetParent(world.transform);
        cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.transform.SetPositionAndRotation(new Vector3(0f, 3f, 12f), Quaternion.Euler(10f, 180f, 0f));       // in front of the car, looking at its lamps

        // one sector with one house: a submesh for each part of the sector and one for all of it, like the real ones
        var house = new Mesh { name = "Houses", vertices = new[] { new Vector3(20f, 0f, 0f), new Vector3(30f, 0f, 0f), new Vector3(30f, 9f, 0f), new Vector3(20f, 9f, 0f) } }; house.subMeshCount = 5; house.SetTriangles(new[] { 0, 1, 2, 0, 2, 3 }, 4);
        var data = ScriptableObject.CreateInstance<CityData>(); data.sectors = new[] { new CityData.Sector { bounds = new Bounds(new Vector3(25f, 4f, 0f), new Vector3(20f, 12f, 20f)), houses = new[] { new CityData.Part { mesh = house } }, trees = new CityData.Part[0] } };
        var city = new GameObject("City"); city.SetActive(false); city.transform.SetParent(world.transform); var w = city.AddComponent<CityWorld>(); w.data = data;              // nothing else to draw

        var g = new GameObject("Day"); g.SetActive(false); g.transform.SetParent(world.transform);
        day = g.AddComponent<DayLight>(); day.sun = sun; day.cam = cam;
        map = g.AddComponent<SunMap>(); map.world = w; day.map = map;
        lights = g.AddComponent<CarLights>(); lights.cam = cam;
#if UNITY_EDITOR
        T Load<T>(string path) where T : Object => UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
        day.sky = Load<Material>("Assets/World/Materials/Sky.mat"); map.solid = Load<Material>("Assets/World/Materials/SunMap.mat");
        lights.glow = Load<Material>("Assets/World/Materials/LampGlow.mat"); lights.pool = Load<Material>("Assets/World/Materials/LightPool.mat");
        mine = Object.Instantiate(Load<GameObject>("Assets/Prefabs/Cars/cobalt.prefab"), new Vector3(0f, 0.1f, 0f), Quaternion.identity, world.transform).GetComponent<CarController>();
#endif
        mine.Driver = new Still();
        g.SetActive(true);
        Game.Drive(mine);
    }

    /// Sits in the car and does nothing.
    class Still : ICarDriver { public CarInput Read(ICar car, float dt) => default; }

    [TearDown]
    public void Away()
    {
        Game.ShowMenu(null);
        if (world) Object.DestroyImmediate(world);
        RenderSettings.ambientSkyColor = sky; RenderSettings.ambientEquatorColor = side; RenderSettings.ambientGroundColor = below; RenderSettings.fogColor = fog; RenderSettings.fogDensity = density; RenderSettings.skybox = box;
        if (hour >= 0f) { PlayerPrefs.SetFloat("day_hour", hour); PlayerPrefs.SetInt("day_count", count); } else { PlayerPrefs.DeleteKey("day_hour"); PlayerPrefs.DeleteKey("day_count"); }
        DayClock.Load(); Time.captureDeltaTime = 0f;
    }

    static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

    /// Light from the sky on a flat road, as the shaders get it.
    static float Sky() { var c = new Color[1]; RenderSettings.ambientProbe.Evaluate(new[] { Vector3.up }, c); return c[0].r * 0.2f + c[0].g * 0.7f + c[0].b * 0.1f; }

    [UnityTest]
    public IEnumerator TheNightIsDarkAndTheLampsGoOn()
    {
        DayClock.Set(13f); yield return Frames(20);
        float noon = Sky(); Color fogDay = RenderSettings.fogColor;
        Assert.IsTrue(sun.enabled); Assert.Greater(sun.intensity, 1.5f); Assert.AreEqual(LightShadows.Soft, sun.shadows);
        Assert.AreEqual(Lamps.None, mine.Rig.LampState & Lamps.Head, "lamps at noon"); Assert.AreEqual(0, lights.Dots); Assert.AreEqual(0f, lights.Beam);

        DayClock.Set(22f); yield return Frames(20);
        Assert.Less(RenderSettings.fogColor.grayscale, fogDay.grayscale * 0.4f); Assert.Less(sun.intensity, 0.2f);
        Assert.AreNotEqual(Lamps.None, mine.Rig.LampState & Lamps.Head, "no lamps at night"); Assert.Greater(lights.Beam, 0.9f, "the road stays dark"); Assert.Greater(lights.Dots, 1, "his lamps do not glow");
        Assert.Less(Sky(), noon * 0.3f, "the light from the sky does not follow the clock");

        DayClock.Set(8f); yield return Frames(20);
        Assert.AreEqual(Lamps.None, mine.Rig.LampState & Lamps.Head, "lamps in the morning"); Assert.AreEqual(0f, lights.Beam); Assert.Greater(Sky(), noon * 0.3f);
    }

    /// A broken headlight gives no light: half of the beam is left, and with both of them the road is dark.
    [UnityTest]
    public IEnumerator ABrokenLampStaysDark()
    {
        DayClock.Set(22f); yield return Frames(20); float beam = lights.Beam; int dots = lights.Dots; Assert.Greater(beam, 0.9f);
        mine.Rig.Broken = new Vector4(0f, 1f, 0f, 0f); yield return Frames(3); Assert.AreEqual(beam * 0.5f, lights.Beam, 0.05f); Assert.Less(lights.Dots, dots, "the broken lamp still glows");
        mine.Rig.Broken = new Vector4(1f, 1f, 1f, 1f); yield return Frames(3); Assert.AreEqual(0f, lights.Beam, 0.001f); Assert.AreEqual(0, lights.Dots);
    }

    /// The turn light of his car: orange light at its corner in one half of the blinking, and it goes off in the other.
    [UnityTest]
    public IEnumerator TheTurnLightBlinks()
    {
        DayClock.Set(22f); yield return Frames(20); int calm = lights.Dots, bright = 0, dark = 0;
        mine.Signal.Left();
        for (int i = 0; i < 50; i++) { yield return null; if (lights.Dots > calm) bright++; else dark++; Assert.AreEqual(lights.Dots > calm, (mine.Rig.LampState & Lamps.Left) != 0); }
        Assert.Greater(bright, 15); Assert.Greater(dark, 12);
    }

    [UnityTest]
    public IEnumerator TheSunMovesWithTheClock()
    {
        foreach (float h in new[] { 7.5f, 10f, 13f, 17f, 19.2f })
        {
            DayClock.Set(h); yield return Frames(3);
            Assert.Less(Vector3.Angle(-sun.transform.forward, DayLook.Sun(DayClock.Hour)), 0.5f, $"at {h}");
        }
        // nobody sees single steps
        DayClock.Set(16f); yield return Frames(2); var was = sun.transform.forward; float most = 0f;
        for (int i = 0; i < 100; i++) { yield return null; most = Mathf.Max(most, Vector3.Angle(was, sun.transform.forward)); was = sun.transform.forward; }
        Assert.Greater(most, 0f, "the sun stands still"); Assert.Less(most, 0.35f);
    }

    [UnityTest]
    public IEnumerator TimePassesOnlyWhileHePlays()
    {
        DayClock.Set(12f); yield return null; float from = DayClock.Hour; yield return Frames(50);
        Assert.AreEqual(50f / 25f / 120f, DayClock.Hour - from, 0.002f, "two seconds are one minute");
        Game.SetPaused(true); yield return null; from = DayClock.Hour; yield return Frames(20); Assert.AreEqual(from, DayClock.Hour, 0.0001f, "the clock runs on a page"); Game.SetPaused(false);
        Game.ShowMenu(mine.transform); yield return null; from = DayClock.Hour; yield return Frames(20); Assert.AreEqual(from, DayClock.Hour, 0.0001f, "the clock runs in the menu");
    }

    /// The map of the shadows is only drawn again when the sun or he has moved on.
    [UnityTest]
    public IEnumerator TheSunMapIsDrawnWhenItMustBe()
    {
        DayClock.Set(13f); yield return Frames(3); int n = map.Drawn; Assert.Greater(n, 0);
        yield return Frames(10); Assert.LessOrEqual(map.Drawn - n, 1, "it is drawn all the time");
        n = map.Drawn; cam.transform.position += new Vector3(70f, 0f, 0f); yield return Frames(6); Assert.Greater(map.Drawn, n, "he drove away from it");
        n = map.Drawn; DayClock.Set(18f); yield return Frames(2); Assert.Greater(map.Drawn, n, "the sun jumped");
        Assert.IsTrue(map.Houses && map.Houses.IsCreated());
    }
}
