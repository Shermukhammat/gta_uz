using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Somebody or something that counts the bullets it gets.
public class GunDummy : MonoBehaviour, IHittable
{
    public int hits; public float damage; public Shot last;
    public bool IsDown => false;
    public void TakeHit(in Shot shot) { hits++; damage += shot.damage; last = shot; }
}

/// A shooting stand without a scene: a person with a gun and things to shoot at. Dispose clears it.
public class GunStand : IDisposable
{
    public const float Dt = 0.02f;
    public readonly Person person;
    public readonly GunHold hold;
    readonly List<GameObject> made = new List<GameObject>();
    readonly AnimationClip clip;
    float t;

    public static WeaponSpec Gun(string id)
    {
        var w = AssetDatabase.LoadAssetAtPath<WeaponSpec>(WeaponBuilder.SpecPath(id));
        if (!w) throw new Exception("no weapon " + id + ", run WeaponBuilder.BuildAll");
        return w;
    }

    public GunStand(string who = "bolta", string clipName = "Idle")
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/People/Prefabs/{who}.prefab"));
        made.Add(g);
        person = g.GetComponent<Person>();
        clip = AssetDatabase.LoadAssetAtPath<AnimationClip>($"Assets/People/Animations/{clipName}.anim");
        hold = GunHold.On(person); hold.Manual = true;
        Step(0f);
    }

    public GameObject Keep(GameObject g) { made.Add(g); return g; }

    /// Animation, then the gun, like one frame of the game.
    public void Step(float dt)
    {
        t += dt;
        clip.SampleAnimation(person.animator.gameObject, Mathf.Repeat(t, clip.length));
        hold.Step(dt);
    }

    public void Run(float seconds) { for (float s = 0f; s < seconds; s += Dt) Step(Dt); }

    /// The gun is up and points there.
    public void Aim(WeaponSpec w, Vector3 at)
    {
        hold.Take(w); Run(0.6f);
        hold.Raised = true; hold.Target = at; Run(0.9f);
    }

    public GunDummy Dummy(Vector3 at, float height = 1.8f, int layer = Layers.Ped)
    {
        var g = Keep(new GameObject("Dummy") { layer = layer });
        g.transform.position = at;
        var c = g.AddComponent<CapsuleCollider>(); c.height = height; c.radius = 0.25f; c.center = new Vector3(0f, height * 0.5f, 0f);
        Physics.SyncTransforms();
        return g.AddComponent<GunDummy>();
    }

    public GameObject Wall(Vector3 centre, Vector3 size, int layer = Layers.Building)
    {
        var g = Keep(new GameObject("Wall") { layer = layer });
        g.transform.position = centre; g.AddComponent<BoxCollider>().size = size;
        Physics.SyncTransforms();
        return g;
    }

    public void Dispose() { foreach (var g in made) if (g) UnityEngine.Object.DestroyImmediate(g); }
}
