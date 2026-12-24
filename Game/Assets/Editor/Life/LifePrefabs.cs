using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// Makes the two prefabs the game scene needs: LifeSystems (lights, traffic, people) and Player (person on foot).
/// Uses the people in Assets/People/Prefabs. Without them it makes simple stand-ins, so that the logic can be tested.
public static class LifePrefabs
{
    public const string SystemsPath = "Assets/People/LifeSystems.prefab";
    public const string PlayerPath = "Assets/People/Player.prefab";
    const string PeopleDir = "Assets/People/Prefabs";

    [MenuItem("UZ/Life/1. Build prefabs")]
    public static void BuildAll()
    {
        Directory.CreateDirectory(PeopleDir);
        var people = AssetDatabase.FindAssets("t:Prefab", new[] { PeopleDir }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p)
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Select(g => g.GetComponent<Person>()).Where(p => p && !p.child && p.name != "standin").ToList();
        if (people.Count == 0) people.Add(StandIn());
        var heroes = PlayerOnFoot.HeroNames.Select(n => people.FirstOrDefault(p => p.name == n.ToLowerInvariant())).Where(p => p).ToArray();
        var crowd = people.Where(p => !heroes.Contains(p)).ToArray();
        if (heroes.Length == 0) heroes = new[] { people[0] };
        if (crowd.Length == 0) crowd = heroes;

        var root = new GameObject("LifeSystems");
        root.AddComponent<SignalController>();
        root.AddComponent<TrafficManager>();
        root.AddComponent<PedestrianManager>().prefabs = crowd;
        root.AddComponent<DoorLife>();
        root.AddComponent<SeatedDrivers>();
        Save(root, SystemsPath);

        root = new GameObject("Player") { layer = Layers.Player };
        var cc = root.AddComponent<CharacterController>();
        cc.height = 1.76f; cc.radius = 0.27f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.32f; cc.slopeLimit = 47f; cc.skinWidth = 0.03f; cc.minMoveDistance = 0f;
        var visual = new GameObject("Visual").transform; visual.SetParent(root.transform, false);
        var player = root.AddComponent<PlayerOnFoot>(); player.visual = visual; root.AddComponent<PlayerGuns>(); root.AddComponent<PlayerHit>(); root.AddComponent<PlayerFists>(); root.AddComponent<Benches>(); player.heroes = new Person[heroes.Length];
        for (int i = 0; i < heroes.Length; i++)
        {
            var model = (GameObject)PrefabUtility.InstantiatePrefab(heroes[i].gameObject);
            model.transform.SetParent(visual, false);
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Player;
            var person = model.GetComponent<Person>();
            if (person.capsule) Object.DestroyImmediate(person.capsule);
            player.heroes[i] = person;
            model.SetActive(i == 0);
        }
        player.person = player.heroes[0];
        Save(root, PlayerPath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Life] prefabs built: {crowd.Length} kinds of people, heroes {string.Join(", ", heroes.Select(h => h.name))}");
    }

    static void Save(GameObject g, string path) { PrefabUtility.SaveAsPrefabAsset(g, path); Object.DestroyImmediate(g); }

    static Person StandIn()
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Capsule); g.name = "standin"; g.layer = Layers.Ped;
        Object.DestroyImmediate(g.GetComponent<Collider>());
        var root = new GameObject("standin") { layer = Layers.Ped };
        g.transform.SetParent(root.transform, false); g.transform.localPosition = new Vector3(0f, 0.88f, 0f); g.transform.localScale = new Vector3(0.45f, 0.88f, 0.3f);
        var p = root.AddComponent<Person>(); p.renderers = new[] { g.GetComponent<Renderer>() };
        p.capsule = root.AddComponent<CapsuleCollider>(); p.capsule.height = 1.75f; p.capsule.radius = 0.25f; p.capsule.center = new Vector3(0f, 0.88f, 0f);
        Save(root, PeopleDir + "/standin.prefab");
        return AssetDatabase.LoadAssetAtPath<GameObject>(PeopleDir + "/standin.prefab").GetComponent<Person>();
    }
}
