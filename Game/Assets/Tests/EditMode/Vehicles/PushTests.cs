using NUnit.Framework;
using UnityEngine;

/// Cars that push other cars out of the way, and what a hit does to them. Everything with real physics: whether traffic on
/// rails wakes up in time is tested in play mode (TrafficPushTests).
public class PushTests
{
    /// A driver who stands at a red light with his foot on the brake.
    sealed class Waiting : ICarDriver
    {
        public CarInput Read(ICar car, float dt) => new CarInput { brake = DriverFoot.Brake(car.ForwardSpeed, car.Shoved) };
    }

    static void Hands(float steer, float gas, float brake) { GameInput.Touch.steer = steer; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Poll(); }
    [TearDown] public void Off() => Hands(0f, 0f, 0f);

    /// The player's car stands with its nose 3 cm from another car. yaw: how the other one stands, side: its place sideways.
    static DriveBench Nose(string mine, string id, float yaw, float side, bool parked, out CarController other)
    {
        var b = new DriveBench(mine); Game.Drive(b.car); b.car.Driver = new PlayerDriver(); Hands(0f, 0f, 0f); b.Place(Vector3.zero);
        var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id);
        float half = (yaw == 0f ? s.size.z : s.size.x) * 0.5f;
        other = b.Add(s, new Vector3(side, 0f, b.spec.size.z * 0.5f + half + 0.03f), yaw, parked ? null : new Waiting());
        b.Run(0.8f);
        return b;
    }

    [Test] public void AFullPushFromBehindMovesACar([Values("spark", "cobalt", "damas", "tracker", "malibu2")] string id, [Values(true, false)] bool parked)
    {
        using var b = Nose("nexia2", id, 0f, 0f, parked, out var other); Vector3 from = other.Body.position;
        b.Run(4f, () => Hands(0f, 1f, 0f));
        float moved = (other.Body.position - from).magnitude;
        Debug.Log($"[PUSH] {id} {(parked ? "parked" : "driver waits")}: {moved:F1} m in 4 s");
        Assert.Greater(moved, other.Body.mass < 1300f ? 3f : 1.5f, "metres it moved");
        Assert.Less(moved, 16f, "it is a car, not a football");
    }

    [Test] public void AFullPushIntoItsSideMovesACar([Values("spark", "cobalt", "damas", "tracker", "malibu2")] string id, [Values(true, false)] bool parked)
    {
        using var b = Nose("nexia2", id, 90f, 0f, parked, out var other); Vector3 from = other.Body.position;
        b.Run(4f, () => Hands(0f, 1f, 0f));
        float moved = (other.Body.position - from).magnitude;
        Debug.Log($"[PUSH] {id} from the side, {(parked ? "parked" : "driver waits")}: {moved:F1} m in 4 s");
        Assert.Greater(moved, other.Body.mass < 1300f ? 1.5f : 0.7f, "metres it moved");
    }

    [Test] public void APushAtItsTailTurnsACar([Values("spark", "cobalt", "tracker")] string id)
    {
        using var b = Nose("nexia2", id, 90f, 1.7f, true, out var other); float from = other.transform.eulerAngles.y;
        b.Run(4f, () => Hands(0f, 1f, 0f));
        Assert.Greater(Mathf.Abs(Mathf.DeltaAngle(from, other.transform.eulerAngles.y)), 25f, "degrees it turned");
    }

    [Test] public void AParkedCarStaysOnAHillAndStopsAfterAPush([Values("spark", "damas", "malibu2")] string id)
    {
        using var b = new DriveBench(id, false); CarFactory.Block("Hill", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 120f), Quaternion.Euler(-10f, 0f, 0f), Layers.Ground);
        b.Place(Vector3.zero); b.car.Driver = null; b.Run(1f); Vector3 from = b.car.Body.position;
        b.Run(5f);
        Assert.Less((b.car.Body.position - from).magnitude, 0.03f, "it creeps down the hill");
        b.car.Body.linearVelocity = b.car.transform.forward * -2f;
        b.Run(4f);
        Assert.Less(b.car.SpeedKmh, 0.3f, "km/h: it rolls away after a push");
        Assert.Less((b.car.Body.position - from).magnitude, 4f, "metres it rolled");
    }

    [Test] public void AHitCarSlidesThenItsTyresHoldAgain()
    {
        using var b = new DriveBench("cobalt"); b.Place(Vector3.zero); b.car.Driver = null; b.Run(1f);
        Assert.AreEqual(1f, b.car.Machine.footing, 0.001f, "standing by itself");
        b.car.Body.linearVelocity = new Vector3(6f, 0f, 0f); b.Run(0.1f);
        Assert.Less(b.car.Machine.footing, 0.6f, "right after a hit from the side");
        float x = b.car.Body.position.x; b.Run(3f);
        Assert.Greater(b.car.Body.position.x - x, 2.5f, "metres it slides on"); Assert.Less(b.car.Body.position.x - x, 8f);
        Assert.Less(b.car.SpeedKmh, 0.5f); Assert.AreEqual(1f, b.car.Machine.footing, 0.001f, "its tyres hold again");
    }

    [Test] public void DrivingBySelfIsNeverAShove([Values("nexia2", "damas", "tesla")] string id)
    {
        using var b = new DriveBench(id); b.Place(Vector3.zero); float worst = 0f;
        for (int i = 0; i < 500; i++) { b.hands.gas = i < 200 ? 1f : 0f; b.hands.brake = i > 260 && i < 400 ? 1f : 0f; b.hands.steerDegrees = i > 120 && i < 330 ? 12f : 0f; b.Step(); worst = Mathf.Max(worst, b.car.Shoved); }
        Assert.AreEqual(0f, worst, "gas, brakes, bends and the road are not a push from outside");
    }

    [Test] public void MyCarSwingsAfterAHardHitButNotAfterATouch()
    {
        using var b = new DriveBench("nexia2"); Game.Drive(b.car); b.car.Driver = new PlayerDriver(); b.Place(Vector3.zero); b.SetSpeed(40f); b.Run(0.4f, () => Hands(0f, 0.3f, 0f));
        b.car.Body.linearVelocity += new Vector3(0.5f, 0f, -0.5f); b.Step();
        Assert.AreEqual(1f, b.car.Machine.footing, 0.001f, "a touch changes nothing");
        b.car.Body.linearVelocity += new Vector3(5f, 0f, -4f); b.Step();
        Assert.Less(b.car.Machine.footing, 0.8f, "a hard hit");
        b.Run(1.2f, () => Hands(0f, 0.3f, 0f));
        Assert.AreEqual(1f, b.car.Machine.footing, 0.001f, "a second later he has the car in hand again");
    }

    [Test] public void ItGetsAwayFromAWall([Values(0f, 30f, 50f)] float turn)
    {
        using var b = new DriveBench("nexia2"); Game.Drive(b.car); b.car.Driver = new PlayerDriver(); b.Place(Vector3.zero);
        CarFactory.Block("Wall", Quaternion.Euler(0f, turn, 0f) * new Vector3(0f, 1f, 6f), new Vector3(40f, 2f, 0.4f), Quaternion.Euler(0f, turn, 0f), Layers.Building);
        b.Run(3f, () => Hands(0f, 1f, 0f)); Vector3 from = b.car.Body.position;
        b.Run(3f, () => Hands(0f, 0f, 1f));
        Assert.Greater((b.car.Body.position - from).magnitude, 3f, "metres it got away backwards");
    }
}
