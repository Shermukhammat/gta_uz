using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// The test town with box cars, people and the hero, for all tests of street life.
public abstract class StreetBench
{
    protected GameObject world;
    protected TrafficManager traffic; protected PedestrianManager crowd; protected PlayerOnFoot player;
    protected List<CarSpec> catalog;

    /// before = what has to stand there before the first car appears.
    protected IEnumerator Make(int cars, int people, Vector3 start, bool withPlayer = true, System.Action before = null)
    {
        Time.captureDeltaTime = 1f / 30f; Random.InitState(7);      // the same dice for every test, whatever ran before it
        world = new GameObject("World");
        var floor = GameObject.CreatePrimitive(PrimitiveType.Cube); floor.name = "Floor"; floor.layer = Layers.Ground; floor.transform.SetParent(world.transform);
        floor.transform.localScale = new Vector3(600f, 1f, 600f); floor.transform.position = new Vector3(0f, -0.5f, 0f);
        var cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 600f; cam.transform.position = start + new Vector3(0f, 3f, -6f);
        var root = new GameObject("GameRoot"); root.SetActive(false); root.transform.SetParent(world.transform); root.AddComponent<GameRoot>().roads = TestTown.Build(); root.SetActive(true);
        catalog = BoxCar.Catalog(world.transform);
        world.AddComponent<SignalController>();
        traffic = world.AddComponent<TrafficManager>(); traffic.catalog = catalog; traffic.count = cars; traffic.parked = 4; traffic.Seed = 11;
        crowd = world.AddComponent<PedestrianManager>(); crowd.prefabs = new[] { MakePerson("walker") }; crowd.count = people;
        world.AddComponent<DoorLife>().every = 1e6f; DoorLife.Instance.most = 0; world.AddComponent<SeatedDrivers>();
        if (withPlayer)
        {
            var g = new GameObject("Player"); g.transform.SetParent(world.transform);
            var cc = g.AddComponent<CharacterController>(); cc.height = 1.76f; cc.radius = 0.27f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.32f; cc.minMoveDistance = 0f;
            player = g.AddComponent<PlayerOnFoot>(); player.person = real ? real : MakePerson("player"); player.person.transform.SetParent(g.transform, false); player.visual = player.person.transform; player.person.gameObject.SetActive(true);
            player.BeginOnFoot(start, 0f);
        }
        before?.Invoke();
        yield return null;
    }

    /// A hero with a body and bones instead of the empty one. Before Make.
    protected Person real;
#if UNITY_EDITOR
    protected void RealHero(string who = "bolta") { real = Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/People/Prefabs/{who}.prefab")).GetComponent<Person>(); real.gameObject.name = "player"; }
#endif

    protected Person MakePerson(string name)
    {
        var g = new GameObject(name); g.transform.SetParent(world.transform, false);
        var p = g.AddComponent<Person>(); p.renderers = new Renderer[0];
        g.SetActive(name == "player");
        return p;
    }

    [TearDown]
    public void Clean()
    {
        GameInput.Scripted = null; GameInput.Touch.Release();
        Time.captureDeltaTime = 0f;
        if (world) Object.DestroyImmediate(world);
        // Whoever got out of a car stands in the scene by himself, no longer under World, and would open the doors of the next test.
        foreach (var p in Object.FindObjectsByType<PlayerOnFoot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        foreach (var c in Object.FindObjectsByType<BoxCar>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (c) Object.DestroyImmediate(c.gameObject);
        foreach (var p in Object.FindObjectsByType<Person>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        CarRegistry.Kept.Clear();
        Game.ShowMenu(null);
    }

    protected static IEnumerator Wait(float seconds) { float t = 0f; while (t < seconds) { t += Time.deltaTime; yield return null; } }

    protected static IEnumerator Until(System.Func<bool> there, float seconds, string what)
    {
        float t = 0f; while (!there() && t < seconds) { t += Time.deltaTime; yield return null; }
        Assert.IsTrue(there(), what);
    }

    protected static IEnumerator Press(System.Action set) { bool done = false; GameInput.Scripted = () => { if (!done) { set(); done = true; } }; yield return null; yield return null; GameInput.Scripted = null; }
}
