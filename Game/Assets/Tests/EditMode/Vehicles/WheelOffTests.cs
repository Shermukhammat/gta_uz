using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// A car that lost a wheel: it sinks on that corner, drags over the road, pulls to that side and can only crawl.
public class WheelOffTests
{
    static void Hands(float steer, float gas, float brake) { GameInput.Touch.steer = steer; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Poll(); }
    [TearDown] public void Off() => Hands(0f, 0f, 0f);

    static DriveBench Standing(string id)
    {
        var b = new DriveBench(id); Game.Drive(b.car); b.car.Driver = new PlayerDriver(); Hands(0f, 0f, 0f); b.Place(Vector3.zero); b.Run(1f);
        return b;
    }

    static float Low(CarController c, int i) { var w = c.Rig.WheelRest(i); return c.transform.TransformPoint(new Vector3(w.x, 0.3f, w.z)).y - 0.3f; }

    static void Sane(CarController c)
    {
        Vector3 p = c.Body.position, v = c.Body.linearVelocity;
        Assert.IsFalse(float.IsNaN(p.x + p.y + p.z + v.x + v.y + v.z), "not a number");
        Assert.Greater(c.transform.up.y, 0.85f, "it fell over");
        Assert.That(p.y, Is.InRange(-0.35f, 0.4f), "height of the car");
    }

    [Test] public void ItSinksOnThatCorner([Values("nexia2", "damas", "malibu2", "tracker", "tesla")] string id, [Values(0, 1, 2, 3)] int i)
    {
        using var b = Standing(id); var before = new float[4]; for (int k = 0; k < 4; k++) before[k] = Low(b.car, k);
        b.car.LoseWheel(i); b.Run(1.5f); Sane(b.car);
        float sank = before[i] - Low(b.car, i);
        Debug.Log($"[WHEEL] {id} {i}: the corner is {sank * 100f:F0} cm lower, the others {100f * (before[i ^ 1] - Low(b.car, i ^ 1)):F0}, {100f * (before[i ^ 2] - Low(b.car, i ^ 2)):F0}, {100f * (before[i ^ 3] - Low(b.car, i ^ 3)):F0}");
        Assert.That(sank, Is.InRange(0.06f, 0.16f), "metres lower");
        Assert.Less(b.car.Body.linearVelocity.magnitude, 0.05f, "it stands"); Assert.AreEqual(1 << i, b.car.WheelsOff);
    }

    [Test] public void ItCrawlsAndPullsToThatSide([Values("nexia2", "damas", "malibu2", "tesla")] string id, [Values(0, 1, 2, 3)] int i)
    {
        using var b = Standing(id); b.car.LoseWheel(i); b.Run(1f);
        float top = 0f, turned = 0f, yaw = b.car.transform.eulerAngles.y;
        b.Run(12f, () => { Hands(0f, 1f, 0f); float y = b.car.transform.eulerAngles.y; turned += Mathf.DeltaAngle(yaw, y); yaw = y; top = Mathf.Max(top, b.car.SpeedKmh); });
        Sane(b.car);
        Debug.Log($"[WHEEL] {id} {i}: full gas 12 s: {b.travelled.magnitude:F0} m, at most {top:F0} km/h, turned {turned:F0} degrees");
        Assert.Greater(top, 8f, "it still moves"); Assert.Less(top, 65f, "but it is no race car any more");
        Assert.Greater(i % 2 == 0 ? -turned : turned, 15f, "it pulls to the side without the wheel");
    }

    [Test] public void AgainstTheWheelItGoesStraight([Values("nexia2", "damas", "malibu2")] string id, [Values(0, 1, 2, 3)] int i)
    {
        using var b = Standing(id); b.car.LoseWheel(i); b.Run(1f); float off = 0f;
        b.Run(8f, () => { float yaw = Mathf.DeltaAngle(0f, b.car.transform.eulerAngles.y); Hands(Mathf.Clamp(-yaw * 0.08f - b.car.Body.angularVelocity.y * 0.6f, -1f, 1f), 0.7f, 0f); off = Mathf.Max(off, Mathf.Abs(yaw)); });
        Debug.Log($"[WHEEL] {id} {i}: held straight, 70 % gas: {b.travelled.magnitude:F0} m in 8 s, {b.car.SpeedKmh:F0} km/h, at most {off:F0} degrees off");
        Sane(b.car); Assert.Less(off, 25f, "degrees off the straight way"); Assert.Greater(b.travelled.magnitude, 5f, "metres");
    }

    [Test] public void LosingItAtSpeedDoesNotTurnItOver([Values("nexia2", "damas", "tracker", "malibu2")] string id, [Values(0, 3)] int i, [Values(50f, 90f)] float kmh)
    {
        using var b = Standing(id); b.SetSpeed(kmh); b.car.LoseWheel(i); float t = 0f;
        b.Run(8f, () => { Hands(0f, 0f, b.car.ForwardSpeed > 1f ? 1f : 0f); Sane(b.car); if (b.car.SpeedKmh > 3f) t = b.time; });
        Debug.Log($"[WHEEL] {id} {i} lost at {kmh} km/h: stands after {t:F1} s, {b.travelled.magnitude:F0} m, turned {Mathf.DeltaAngle(0f, b.car.transform.eulerAngles.y):F0} degrees");
        Assert.Less(b.car.SpeedKmh, 3f, "it came to a stop");
    }

    [Test] public void TheRepairShopPutsItBack([Values("nexia2", "malibu2")] string id)
    {
        using var b = Standing(id); float high = b.car.transform.position.y; b.car.LoseWheel(0); b.car.LoseWheel(3); b.Run(1f);
        Assert.AreEqual(9, b.car.WheelsOff); b.car.Straighten(); b.Run(1.5f);
        Assert.AreEqual(0, b.car.WheelsOff); Assert.AreEqual(high, b.car.transform.position.y, 0.01f);
        b.Run(5f, () => Hands(0f, 1f, 0f)); Assert.Greater(b.car.SpeedKmh, 40f, "as good as new");
    }

    /// Nobody can drive a car on two or no wheels, but it must not dance either.
    [Test] public void ACarOnTwoWheelsOrNoneStaysCalm([Values(3, 6, 15)] int gone)
    {
        using var b = Standing("nexia2"); for (int i = 0; i < 4; i++) if ((gone & 1 << i) != 0) b.car.LoseWheel(i);
        b.Run(4f, () => Hands(0f, 1f, 0f)); Sane(b.car); b.Run(5f, () => Hands(0f, 0f, b.car.ForwardSpeed > 0.5f ? 1f : 0f)); Sane(b.car);
        Assert.Less(b.car.Body.linearVelocity.magnitude, 0.1f);
    }

    [Test] public void AHardHitNextToAWheelTakesItAndASmallOneDoesNot()
    {
        using var b = Standing("cobalt"); var w = b.car.Rig.WheelRest(0); Vector3 at = new Vector3(w.x - 0.1f, 0.4f, w.z);
        Assert.AreEqual(-1, b.car.TearsOff(at, Vector3.right, 0f, 6f, 0f), "20 km/h"); Assert.AreEqual(0, b.car.TearsOff(at, Vector3.right, 0f, 25f, 0f), "90 km/h, the wheel that was hit");
        Assert.AreEqual(-1, b.car.TearsOff(at, Vector3.right, 25f, 25.5f, 0.99f), "asked once per crash, not once per contact");
        b.car.LoseWheel(0); Assert.AreEqual(-1, b.car.TearsOff(at, Vector3.right, 0f, 12f, 0f), "gone already, the others are far away");
    }
}
