using NUnit.Framework;
using UnityEngine;

/// The cushions in the finished cars: where they come out, that they leave the driver room, and that they are there again after saving.
public class AirbagTests
{
    static DriveBench Bench(string id)
    {
        var p = CarFactory.Prefab(id);
        if (!p) Assert.Ignore("no model yet");
        var b = new DriveBench(id, prefab: p);
        b.Place(Vector3.zero); b.Run(0.4f);
        return b;
    }

    static CarDamage On(DriveBench b) { var d = b.car.GetComponent<CarDamage>(); if (!d) d = b.car.gameObject.AddComponent<CarDamage>(); d.Init(); return d; }

    [SetUp] public void NothingLeftFromTheTestBefore() => Airbags.Step(0f);

    /// at and into in the space of the car.
    static void Crash(DriveBench b, CarDamage d, float kmh, Vector3 at, Vector3 into)
    {
        float v = kmh / 3.6f;
        d.Hit(new CarImpact { point = b.car.transform.TransformPoint(at), normal = b.car.transform.TransformDirection(into), impulse = b.car.Body.mass * v * 1.05f, speed = v });
    }

    static void Front(DriveBench b, CarDamage d, float kmh) => Crash(b, d, kmh, new Vector3(0f, 0.55f, b.car.Rig.bounds.max.z), Vector3.back);

    static void Wait(float seconds) { for (float t = 0f; t < seconds; t += 0.02f) Airbags.Step(0.02f); }

    static Transform Bag(DriveBench b, int n)
    {
        foreach (var f in b.car.GetComponentsInChildren<MeshFilter>()) if (f.name == "Airbag" && n-- == 0) return f.transform;
        return null;
    }

    static Bounds InCar(DriveBench b, Transform t)
    {
        var m = t.GetComponent<MeshFilter>().sharedMesh; var box = new Bounds(b.car.transform.InverseTransformPoint(t.TransformPoint(m.vertices[0])), Vector3.zero);
        foreach (var p in m.vertices) box.Encapsulate(b.car.transform.InverseTransformPoint(t.TransformPoint(p)));
        return box;
    }

    [Test]
    public void TheCushionEndsInFrontOfTheDriver([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id))
        {
            if (b.car.Spec.airbags == 0) Assert.Ignore("an old car");
            var d = On(b); Front(b, d, 45f); Wait(0.12f);
            Assert.AreEqual(Bags.Driver | Bags.Passenger, Airbags.Of(b.car), id); Assert.AreEqual(2, Airbags.Count);
            Vector3 eye = b.car.Rig.driverEye; var full = InCar(b, Bag(b, 0));
            Assert.AreEqual(eye.x, full.center.x, 0.08f, "in front of the driver");
            Assert.That(eye.z - full.min.z, Is.InRange(-0.45f, -0.10f), "room for the chest");
            Assert.Greater(full.size.x, 0.5f); Assert.Greater(full.max.y, eye.y - 0.25f, "in front of the face"); Assert.Less(full.max.y, eye.y + 0.14f, "one still sees over it");
            var other = InCar(b, Bag(b, 1)); Assert.AreEqual(-full.center.x, other.center.x, 0.06f, "the passenger's");
            Wait(2.2f);
            var empty = InCar(b, Bag(b, 0));
            Assert.Less(empty.max.y, eye.y - 0.12f, "empty: the road is free again"); Assert.Less(empty.size.z, full.size.z);
            Airbags.Fold(b.car); Assert.AreEqual(0, Airbags.Count);
        }
    }

    [Test]
    public void OldCarsHaveNone([Values("nexia1", "nexia2", "tico", "damas")] string id)
    {
        using (var b = Bench(id)) { var d = On(b); Front(b, d, 80f); Assert.AreEqual(Bags.None, d.OpenBags); Assert.AreEqual(0, Airbags.Count); CarDebris.Sweep(); }
    }

    [Test]
    public void CurtainsComeDownOnTheSideThatWasHit()
    {
        using (var b = Bench("onix"))
        {
            var d = On(b); var box = b.car.Rig.bounds;
            Crash(b, d, 48f, new Vector3(box.min.x, 0.7f, 0f), Vector3.right);
            Assert.AreEqual(Bags.CurtainL, d.OpenBags); Wait(0.12f);
            var c = InCar(b, Bag(b, 0)); Assert.Less(c.max.x, b.car.Rig.driverEye.x - 0.1f, "between the driver and the window"); Assert.Greater(c.min.x, box.min.x, "inside"); Assert.Greater(c.size.z, 0.9f);
            Airbags.Fold(b.car); CarDebris.Sweep();
        }
    }

    [Test]
    public void TheyHangThereUntilTheCarIsRepaired()
    {
        string sheet;
        using (var b = Bench("cobalt"))
        {
            var d = On(b); Front(b, d, 60f); Wait(2.5f); sheet = JsonUtility.ToJson(d.Save());
            Front(b, d, 60f); Assert.AreEqual(2, Airbags.Count, "never twice");
            CarDebris.Sweep(); d.Repair(); Assert.AreEqual(0, Airbags.Count); Assert.AreEqual(Bags.None, d.OpenBags);
        }
        using (var b = Bench("cobalt"))
        {
            var d = On(b); d.Load(JsonUtility.FromJson<DamageSheet>(sheet));
            Assert.AreEqual(Bags.Driver | Bags.Passenger, Airbags.Of(b.car), "saved with the damage"); Assert.Less(InCar(b, Bag(b, 0)).max.y, b.car.Rig.driverEye.y - 0.12f, "and empty");
            Airbags.Fold(b.car);
        }
    }

    [Test]
    public void ThereAreNeverMoreThanFourteen()
    {
        using (var b = Bench("cobalt"))
        {
            CarController last = b.car;
            for (int i = 0; i < 9; i++) { last = CarFactory.FromPrefab(b.spec, CarFactory.Prefab("cobalt")); last.transform.position = new Vector3(4f * i, 0f, 30f); Airbags.Open(last, Bags.Driver | Bags.Passenger); }
            Assert.LessOrEqual(Airbags.Count, 14); Assert.AreEqual(Bags.Driver | Bags.Passenger, Airbags.Of(last), "the newest crash has them");
            foreach (var c in Object.FindObjectsByType<CarController>(FindObjectsSortMode.None)) Airbags.Fold(c);
            Assert.AreEqual(0, Airbags.Count);
        }
    }
}
