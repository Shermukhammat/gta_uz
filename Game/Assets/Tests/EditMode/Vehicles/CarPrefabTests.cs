using System.Globalization;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// The finished car models (Assets/Prefabs/Cars/<id>.prefab) on the physics: do the wheels sit right, does the body clear a kerb?
/// Cars without a model yet are skipped.
public class CarPrefabTests
{
    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);

    static GameObject Model(string id)
    {
        var p = CarFactory.Prefab(id);
        if (!p) Assert.Ignore("no model yet");
        return p;
    }

    [Test]
    public void ModelFitsThePhysics([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = new DriveBench(id, prefab: Model(id)))
        {
            var rig = b.car.Rig; var spec = b.spec;
            b.Place(Vector3.zero); b.Run(1.5f); b.car.Show(1f);
            float wheelbase = rig.WheelRest(0).z - rig.WheelRest(2).z, floor = b.car.GetComponentsInChildren<Collider>().Min(c => c.bounds.min.y);
            string gap = string.Join(" ", Enumerable.Range(0, 4).Select(i => F(WheelCheck.Clearance(b.car, i) * 1000f)));
            Vector3 eye = rig.driverEye; Bounds box = rig.bounds;
            Debug.Log($"[MODEL] {id,-8} size {F(box.size.x, "F2")} x {F(box.size.y, "F2")} x {F(box.size.z, "F2")} m (spec {F(spec.size.x, "F2")} x {F(spec.size.y, "F2")} x {F(spec.size.z, "F2")}), wheelbase {F(wheelbase, "F2")} ({F(spec.wheelbase, "F2")}), tyre {F(b.car.Machine.wheels[0].radius, "F3")} (rig {F(rig.wheelRadius, "F3")}, spec {F(spec.wheelRadius, "F3")}), tyres above the road {gap} mm, body {F(floor * 100f, "F0")} cm above it, door {(rig.door ? "yes" : "NO")}, steering wheel {(rig.steeringWheel ? "yes" : "NO")}, eye {eye}");
            for (int i = 0; i < 4; i++)
            {
                Assert.IsTrue(rig.wheels[i], "wheel " + i); Assert.That(WheelCheck.Clearance(b.car, i), Is.InRange(-0.008f, 0.008f), $"wheel {i} on the road, m");
                Assert.AreEqual(rig.WheelRest(i).x, -rig.WheelRest(i ^ 1).x, 0.02f, "left and right wheel mirror each other");
            }
            Assert.AreEqual(spec.wheelbase, wheelbase, spec.wheelbase * 0.05f, "wheelbase"); Assert.AreEqual(spec.size.z, box.size.z, spec.size.z * 0.06f, "length");
            Assert.Greater(floor, 0.20f, "body boxes this low get stuck on kerbs, m");
            Assert.IsTrue(eye.x < -0.15f && eye.y > box.size.y * 0.6f && eye.y < box.max.y && eye.z < box.max.z && eye.z > box.min.z, "driver's eye is inside the car, on the left");
        }
    }

    /// The lamps that were measured in the models: a pair in front, a pair behind, and a turn light at each corner.
    [Test]
    public void HasItsLampsAtTheCorners([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        var rig = Model(id).GetComponent<CarRig>(); var box = rig.bounds;
        void Pair(Vector3[] l, int i, float end, string what)
        {
            Assert.AreEqual(-l[i].x, l[i + 1].x, 0.06f, what + ": not the same on both sides"); Assert.Less(l[i].x, -box.size.x * 0.22f, what + ": too near the middle");
            foreach (var p in new[] { l[i], l[i + 1] }) { Assert.Less(Mathf.Abs(p.z - end), 0.75f, $"{what} at {p}, the car ends at {end}"); Assert.That(p.y, Is.InRange(0.35f, 1.45f), what + ": height"); }
        }
        Assert.AreEqual(2, rig.headLamps.Length); Assert.AreEqual(2, rig.tailLamps.Length); Assert.AreEqual(4, rig.turnLamps.Length);
        Pair(rig.headLamps, 0, box.max.z, "headlights"); Pair(rig.tailLamps, 0, box.min.z, "tail lamps"); Pair(rig.turnLamps, 0, box.max.z, "front turn lights"); Pair(rig.turnLamps, 2, box.min.z, "rear turn lights");
        for (int i = 0; i < 4; i++) Assert.AreEqual(i, LampRules.Corner(rig.turnLamps[i]));
    }

    /// The game makes cars from the prefab alone. One without its numbers drives, sounds and is saved like the car of the defaults, a Nexia 2:
    /// so did every new car in 0.3.4 and 0.3.5, because its prefab was made before its numbers were written.
    [Test]
    public void KnowsItsOwnNumbers([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        var car = Model(id).GetComponent<CarController>();
        Assert.IsTrue(car.spec, "no numbers in the prefab"); Assert.AreEqual(id, car.spec.id);
        Assert.AreEqual(car.spec.mass, car.GetComponent<Rigidbody>().mass, 0.5f, "weight");
    }

    /// Most insides share one picture. A car with its own (Han) shows it on the seats, while airbags and bare brake discs,
    /// which are made for the shared one, still find that. So do the needles: their colours lie in the shared one.
    [Test]
    public void InsideWearsTheRightPicture([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        var rig = Model(id).GetComponent<CarRig>();
        string Picture(Material m) => m && m.GetTexture("_BaseMap") ? m.GetTexture("_BaseMap").name : "none";
        string own = $"{id}_cabin_albedo", seats = System.IO.File.Exists($"Assets/Cars/Models/{own}.png") ? own : "cabin_albedo";
        Assert.AreEqual("cabin_albedo", Picture(rig.cabinColours), "airbags and brake discs");
        foreach (var r in rig.cabinRenderers) if (r && !r.name.StartsWith("Needle")) Assert.AreEqual(seats, Picture(r.sharedMaterial), r.name);
    }

    [Test]
    public void ModelGetsOverKerbs([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id, [Values(8f, 25f, 45f)] float kmh)
    {
        using (var b = new DriveBench(id, false, prefab: Model(id)))
        {
            CarFactory.Ground(400f);
            CarFactory.Block("Pavement", new Vector3(0f, -0.415f, 60f), new Vector3(100f, 1.17f, 100f), Quaternion.identity);      // from z = 10, 17 cm high like in the city
            b.Place(new Vector3(0f, 0f, 10f - b.spec.size.z * 0.5f - 3f)); b.Run(0.5f); b.SetSpeed(kmh);
            float slowest = 999f; int hits = 0; b.car.Impact += _ => hits++;
            for (int i = 0; i < 50 * 8 && b.car.Body.position.z < 10f + b.spec.size.z + 4f; i++)
            {
                b.hands.gas = b.Forward < kmh / 3.6f ? 0.8f : 0f; b.Step(); slowest = Mathf.Min(slowest, b.Kmh);
            }
            Assert.AreEqual(0.17f, b.car.Body.position.y, 0.08f, "on the pavement"); Assert.AreEqual(0, hits, "body hits the kerb");
            Assert.Greater(slowest, kmh * 0.25f, "nearly stopped by the kerb, km/h");
        }
    }
}
