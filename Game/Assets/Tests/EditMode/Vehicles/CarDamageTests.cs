using NUnit.Framework;
using UnityEngine;

/// Crashes hurt a car in steps: nothing, dents, smoke, fire, explosion.
public class CarDamageTests
{
    static CarDamage On(DriveBench b) { var d = b.car.gameObject.AddComponent<CarDamage>(); d.Init(); return d; }

    /// Physics does not report contacts in edit mode, so the crash is handed over by hand: a wall in front.
    static CarDamage IntoWall(DriveBench b, float kmh)
    {
        var d = On(b); b.Place(Vector3.zero); b.Run(0.3f);
        float v = kmh / 3.6f;
        d.Hit(new CarImpact { point = new Vector3(0f, 0.6f, b.spec.size.z * 0.5f), normal = Vector3.back, impulse = b.car.Body.mass * v * 1.05f, speed = v });
        return d;
    }

    [Test]
    public void ATouchDoesNothing()
    {
        using (var b = new DriveBench("nexia3")) { var d = IntoWall(b, 6f); Assert.AreEqual(100f, d.Health); Assert.AreEqual(0, d.DentCount); }
    }

    [Test]
    public void AWallAtFiftyDentsButDoesNotBurn()
    {
        using (var b = new DriveBench("nexia3"))
        {
            var d = IntoWall(b, 50f);
            Assert.That(d.Health, Is.InRange(50f, 85f)); Assert.AreEqual(1, d.DentCount); Assert.IsFalse(d.Burning);
        }
    }

    [Test]
    public void AWallAtFullSpeedBurns()
    {
        using (var b = new DriveBench("nexia3"))
        {
            var d = IntoWall(b, 130f);
            Assert.IsTrue(d.Burning); Assert.IsFalse(d.Exploded, "time to get out"); Assert.Greater(b.car.Weak, 0.9f);
        }
    }

    [Test]
    public void ManyContactsOfOneCrashCountOnce()
    {
        using (var b = new DriveBench("nexia3"))
        {
            var d = IntoWall(b, 50f); float once = d.Health; var hit = new CarImpact { point = new Vector3(0f, 0.6f, b.spec.size.z * 0.5f), normal = Vector3.back, impulse = b.car.Body.mass * 12f, speed = 12f };
            for (int i = 0; i < 10; i++) d.Hit(hit);
            Assert.AreEqual(once, d.Health, 0.01f);
        }
    }

    [Test]
    public void NormalDrivingDoesNotHurt()
    {
        using (var b = new DriveBench("nexia3"))
        {
            var d = On(b); b.Place(new Vector3(0f, 0.8f, 0f)); b.Run(1f);          // dropped from 80 cm
            b.hands.gas = 1f; b.Run(10f); b.hands.gas = 0f; b.hands.brake = 1f; b.Run(4f);
            Assert.AreEqual(100f, d.Health);
        }
    }

    [Test]
    public void AfterTheExplosionNobodyDrives()
    {
        using (var b = new DriveBench("nexia3"))
        {
            var d = On(b); b.Place(Vector3.zero); b.Run(0.3f);
            d.Explode(); float high = 0f; b.Run(4f, () => high = Mathf.Max(high, b.car.Body.position.y));
            Assert.IsTrue(d.Exploded); Assert.IsNull(b.car.Driver);
            b.car.Driver = b.hands; Assert.IsNull(b.car.Driver, "a wreck takes no driver");
            Assert.That(high, Is.InRange(0.4f, 3f), "jumps");
            d.Repair(); b.car.Driver = b.hands; Assert.IsNotNull(b.car.Driver); Assert.AreEqual(100f, d.Health);
        }
    }

    [Test]
    public void AnExplosionHurtsTheCarBeside()
    {
        using (var b = new DriveBench("nexia3"))
        {
            var d = On(b); b.Place(Vector3.zero);
            var o = CarFactory.Build(b.spec); o.Init(); var e = o.gameObject.AddComponent<CarDamage>(); e.Init();
            CarRegistry.Add(o); CarRegistry.Add(b.car);
            o.Teleport(new Vector3(3f, 0f, 0f), Quaternion.identity); Physics.SyncTransforms(); b.Run(0.2f);
            d.Explode();
            CarRegistry.Remove(o); CarRegistry.Remove(b.car);
            Assert.Less(e.Health, 70f);
        }
    }
}
