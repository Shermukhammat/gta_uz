using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The camera that walks around the car in the menu: no post, tree or wall may stand between the two.
public class MenuCameraTests
{
    const float Dt = 0.1f;
    readonly List<GameObject> made = new List<GameObject>();
    MenuCamera cam; Transform car;

    [SetUp]
    public void Stand()
    {
        car = New("car", Layers.Car, new Vector3(20f, 0f, 30f)).transform;
        car.rotation = Quaternion.Euler(0f, 40f, 0f);
        cam = New("camera", 0, Vector3.zero).AddComponent<MenuCamera>();
        cam.target = car;
    }

    [TearDown]
    public void Clear() { foreach (var g in made) Object.DestroyImmediate(g); made.Clear(); }

    GameObject New(string name, int layer, Vector3 at) { var g = new GameObject(name) { layer = layer }; g.transform.position = at; made.Add(g); return g; }

    /// A post beside the car, angle as the camera counts it.
    void Post(float angle, float far, float thick = 0.35f, int layer = Layers.Prop)
    {
        var g = New("post", layer, car.position + Quaternion.Euler(0f, car.eulerAngles.y + angle, 0f) * new Vector3(0f, 1.5f, -far));
        g.AddComponent<BoxCollider>().size = new Vector3(thick, 3f, thick);
        Physics.SyncTransforms();
    }

    void Run(float seconds, System.Action each = null) { for (float t = 0f; t < seconds; t += Dt) { cam.Step(Dt); each?.Invoke(); } }
    float Away => Vector3.Distance(new Vector3(cam.transform.position.x, 0f, cam.transform.position.z), new Vector3(car.position.x, 0f, car.position.z));

    bool Covered()
    {
        for (float z = -2f; z <= 2f; z += 1f)
            if (Physics.Linecast(cam.transform.position, car.TransformPoint(new Vector3(0f, 0.8f, z)), 1 << Layers.Prop | 1 << Layers.Building)) return true;
        return false;
    }

    [Test]
    public void InTheOpenItGoesAllTheWayRound()
    {
        float from = cam.angle;
        Run(130f);
        Assert.Greater(cam.angle - from, 360f);
        Assert.AreEqual(cam.distance, Away, 0.05f);
    }

    [Test]
    public void PostsNeverStandBeforeTheCar()
    {
        Post(270f, 4f); Post(130f, 4.5f);
        float low = 999f, high = -999f;
        Run(1f);
        Run(240f, () => { Assert.IsFalse(Covered(), $"at {cam.angle:0}"); Assert.AreEqual(cam.distance, Away, 0.05f, "it does not come nearer for a post"); low = Mathf.Min(low, cam.angle); high = Mathf.Max(high, cam.angle); });
        Assert.Greater(low, 130f); Assert.Less(high, 270f);
        Assert.Greater(high - low, 45f, "it uses the room it has");
    }

    [Test]
    public void ItStartsWhereTheCarIsFree()
    {
        Post(215f, 4f);
        cam.Step(Dt);
        Assert.IsFalse(Covered()); Assert.AreEqual(cam.distance, Away, 0.05f);
        Assert.Less(Mathf.Abs(Mathf.DeltaAngle(cam.angle, 215f)), 60f, "as near as possible to the best view");
    }

    [Test]
    public void AnotherPlaceIsLookedAtAnew()
    {
        Run(5f);
        car.position += new Vector3(60f, 0f, 0f);
        Post(cam.angle, 4f);
        cam.Step(Dt);
        Assert.IsFalse(Covered()); Assert.AreEqual(cam.distance, Away, 0.05f);
    }

    [Test]
    public void AFingerBringsItInFrontOfAPost()
    {
        Post(270f, 4f);
        Run(1f);
        cam.Turn(270f - cam.angle);
        cam.speed = 0f;
        Run(2f);
        Assert.AreEqual(270f, cam.angle, 2f, "the finger decides");
        Assert.IsFalse(Covered()); Assert.Less(Away, 3.9f);
        cam.Turn(-90f);
        Run(3f);
        Assert.AreEqual(cam.distance, Away, 0.1f, "and back again");
    }

    [Test]
    public void AWallCloseBehindTheCarKeepsItOnTheFreeSide()
    {
        for (float a = -80f; a <= 80f; a += 4f) Post(a, 3f, 0.6f, Layers.Building);
        Run(1f);
        Run(200f, () => Assert.IsFalse(Covered(), $"at {cam.angle:0}"));
    }

    [Test]
    public void BetweenPostsEverywhereItStillShowsSomething()
    {
        for (float a = 0f; a < 360f; a += 10f) Post(a, 4f);
        Run(20f);
        Assert.IsFalse(Covered()); Assert.Less(Away, 3.9f); Assert.Greater(Away, 2f);
    }
}
