using System.Globalization;
using NUnit.Framework;
using UnityEngine;

/// Things a player notices at once when they are wrong: creeping, jumping, spinning, rolling over. In real Unity physics.
public class CarBehaviourTests
{
    public static readonly string[] Cars = CarSpecLibrary.Ids;
    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);
    static float Pace(string id, float kmh) => id == "bus" ? kmh * 0.6f : id is "damas" or "labo" ? kmh * 0.85f : kmh;

    [Test]
    public void StandsStillOnAHill([ValueSource(nameof(Cars))] string id)
    {
        const float slope = 8.53f;                                                    // 15 %
        foreach (bool empty in new[] { false, true })
            foreach (float yaw in new[] { 0f, 180f, 90f, 40f })
                using (var b = new DriveBench(id, false))
                {
                    CarFactory.Block("Hill", new Vector3(0f, 0f, 0f), new Vector3(200f, 2f, 200f), Quaternion.Euler(-slope, 0f, 0f));
                    b.car.Driver = empty ? null : b.hands;
                    b.Place(new Vector3(0f, 1.2f, 0f), yaw);
                    b.Run(id == "bus" ? 5f : 3f);                                 // until it no longer rocks on its springs
                    Vector3 p = b.car.Body.position; float fastest = 0f;
                    b.Run(15f, () => fastest = Mathf.Max(fastest, b.Velocity.magnitude));
                    Assert.Less((b.car.Body.position - p).magnitude, 0.005f, $"moved, m (yaw {yaw}, empty {empty})");
                    Assert.Less(fastest, 0.006f, $"speed, m/s (yaw {yaw}, empty {empty})");
                }
    }

    [Test]
    public void ClimbsAKerb([ValueSource(nameof(Cars))] string id, [Values(8f, 20f, 40f)] float kmh)
    {
        using (var b = new DriveBench(id, false))
        {
            CarFactory.Ground(400f);
            CarFactory.Block("Pavement", new Vector3(0f, -0.425f, 60f), new Vector3(100f, 1.15f, 100f), Quaternion.identity);   // from z = 10, 15 cm high
            b.Place(new Vector3(0f, 0f, 10f - b.spec.size.z * 0.5f - 3f));
            b.Run(0.5f); b.SetSpeed(kmh);
            float y0 = b.car.Body.position.y, high = 0f, pitch = 0f;
            for (int i = 0; i < 50 * 8 && b.car.Body.position.z < 10f + b.spec.size.z + 6f; i++)
            {
                b.hands.gas = b.Forward < kmh / 3.6f ? 0.8f : 0f;
                b.Step();
                high = Mathf.Max(high, b.car.Body.position.y - y0); pitch = Mathf.Max(pitch, Mathf.Abs(b.Pitch));
            }
            b.hands.gas = 0f; b.Run(1.5f);
            Assert.AreEqual(y0 + 0.15f, b.car.Body.position.y, 0.03f, "all wheels on the pavement");
            Assert.Less(high, 0.15f + 0.22f, "thrown up, m"); Assert.Less(pitch, 14f, "pitch");
            Assert.Less(Mathf.Abs(b.Drift), 10f);
        }
    }

    /// Left, right, left ... with the full button like a player, at 80 km/h.
    [Test]
    public void SlalomDoesNotSpin([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id))
        {
            float kmh = Pace(id, 80f), drift = 0f, roll = 0f; int up = 0;
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh); b.time = 0f;
            b.Run(12f, () =>
            {
                Buttons((int)(b.time / 0.9f) % 2 == 0 ? 1f : -1f, b.Kmh < kmh ? 1f : 0f, 0f, false);
                drift = Mathf.Max(drift, Mathf.Abs(b.Drift)); roll = Mathf.Max(roll, Mathf.Abs(b.Roll)); up = Mathf.Max(up, b.WheelsUp);
            });
            Debug.Log($"[SLALOM] {id,-8} at {F(kmh, "F0")} km/h: drift {F(drift)}  roll {F(roll)}  wheels up {up}");
            Assert.Less(drift, 45f, "drift angle"); Assert.Less(roll, 9f, "roll"); Assert.Less(up, 3);
        }
    }

    /// Full button at every speed for 4 s: no rolling over, no spin, and straight again after letting go.
    [Test]
    public void FullSteeringIsSafe([ValueSource(nameof(Cars))] string id, [Values(30f, 60f, 90f, 120f)] float speed)
    {
        float kmh = Pace(id, speed);
        using (var b = new DriveBench(id))
        {
            float drift = 0f, roll = 0f; int up = 0;
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh);
            b.Run(4f, () => { Buttons(1f, b.Kmh < kmh ? 0.6f : 0.1f, 0f, false); drift = Mathf.Max(drift, Mathf.Abs(b.Drift)); roll = Mathf.Max(roll, Mathf.Abs(b.Roll)); up = Mathf.Max(up, b.WheelsUp); });
            // In a long bus at full lock the middle moves sideways even without any sliding.
            Assert.Less(drift, id == "bus" ? 28f : 25f, "drift angle"); Assert.Less(roll, 8f, "roll"); Assert.Less(up, 2, "wheels in the air");
            Buttons(0f, 0f, 0f, false); b.Run(1.6f);
            Assert.Less(Mathf.Abs(b.YawRate), 0.06f, "still turning 1.6 s after letting go, rad/s");
        }
    }

    /// What the player asked for: the car turns at once when he presses the arrow, also at speed, and stops soon.
    [Test]
    public void ThePlayerTurnsAtOnceAndStopsSoon([ValueSource(nameof(Cars))] string id)
    {
        if (id == "bus") Assert.Ignore("a bus stays a bus");
        bool van = id == "damas" || id == "labo";
        foreach (float kmh in new[] { 30f, 60f, 90f })
            using (var b = new DriveBench(id))
            {
                b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(Pace(id, kmh)); b.Run(0.2f, () => Buttons(0f, 0.4f, 0f, false));
                float turned = 0f; b.Run(0.5f, () => { Buttons(1f, 0.4f, 0f, false); turned += b.YawRate * DriveBench.Dt * Mathf.Rad2Deg; });
                Assert.Greater(turned, kmh < 40f ? 20f : kmh < 70f ? 13f : 8.5f, $"degrees turned half a second after pressing the arrow at {kmh} km/h");
            }
        using (var b = new DriveBench(id))
        {
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(100f); b.travelled = Vector3.zero;
            for (int i = 0; i < 400 && b.Forward > 0.1f; i++) { Buttons(0f, 0f, 1f, false); b.Step(); }
            Assert.Less(b.travelled.magnitude, van ? 42f : 34f, "metres to stop from 100 km/h");
        }
    }

    /// "It moves too much in sharp turns" (0.3.1). On a fast road a short press is a small correction, not a jump into the next lane,
    /// and a held button asks for what a hurried driver asks for, not for all that the helped tyres can do.
    [Test]
    public void AShortPressOnAFastRoadIsASmallCorrection([ValueSource(nameof(Cars))] string id)
    {
        if (id == "bus") Assert.Ignore("a bus stays a bus");
        using (var b = new DriveBench(id))
        {
            float kmh = Pace(id, 100f), pull = 0f;
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh); b.Run(0.3f, () => Buttons(0f, 0.4f, 0f, false)); b.travelled = Vector3.zero;
            void Feel(float steer) { Buttons(steer, 0.4f, 0f, false); pull = Mathf.Max(pull, Mathf.Abs(b.YawRate) * b.Velocity.magnitude / 9.81f); }
            Vector3 right = b.car.Body.rotation * Vector3.right;
            b.Run(0.12f, () => Feel(1f)); b.Run(1f, () => Feel(0f));
            float aside = Vector3.Dot(b.travelled, right);
            Debug.Log($"[TAP] {id} {F(kmh, "F0")} km/h: {F(pull, "F2")} g, {F(aside, "F2")} m sideways a second later");
            Assert.Less(pull, 0.65f, "g after a tap of 0.12 s"); Assert.That(aside, Is.InRange(0.15f, 1.1f), "metres sideways a second after a tap");
        }
        foreach (float kmh in new[] { 60f, 90f })
            using (var b = new DriveBench(id))
            {
                float pull = 0f;
                b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(Pace(id, kmh)); b.Run(1.5f, () => { Buttons(1f, 0.6f, 0f, false); pull = Mathf.Max(pull, Mathf.Abs(b.YawRate) * b.Velocity.magnitude / 9.81f); });
                Assert.That(pull, Is.InRange(0.9f, 1.55f), $"g with the arrow held at {kmh} km/h");
            }
    }

    /// The buttons are on or off, the steering wheel in the car is not: a short press moves it a little, holding the button turns
    /// it as far as the speed allows, and it comes back smoothly.
    [Test]
    public void AShortPressMovesTheSteeringWheelALittle([Values(15f, 40f, 80f)] float kmh)
    {
        using (var b = new DriveBench("nexia2"))
        {
            Transform wheel = b.car.Rig.steeringWheel; Quaternion rest = wheel.localRotation;
            float turned = 0f, before = 0f;
            void Film(float seconds, float steer, System.Action each)
            {
                for (int i = 0; i < seconds * 50f; i++)
                {
                    Buttons(steer, 0.3f, 0f, false); b.Step(); b.car.Show(1f, 0.02f);
                    float now = (Quaternion.Inverse(rest) * wheel.localRotation).eulerAngles.z; turned -= Mathf.DeltaAngle(before, now); before = now; each?.Invoke();
                }
            }
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh); Film(0.3f, 0f, null);
            float tap = 0f, full = 0f, most = 0f;
            Film(0.12f, 1f, () => tap = Mathf.Max(tap, turned)); Film(0.8f, 0f, () => tap = Mathf.Max(tap, turned)); float left = turned;
            Film(1.2f, 1f, () => most = Mathf.Max(most, turned)); full = turned; Film(0.8f, 0f, null);
            Debug.Log($"[WHEEL] {F(kmh, "F0")} km/h: short press {F(tap, "F0")}, held {F(full, "F0")} (most {F(most, "F0")}) degrees");
            Assert.That(tap, Is.InRange(4f, 60f), "short press, degrees"); Assert.Less(Mathf.Abs(left), 3f, "back in the middle");
            Assert.Greater(full, tap * 1.3f, "holding turns it further"); Assert.Less(most, kmh < 20f ? 165f : kmh < 50f ? 130f : 60f, "held, degrees"); Assert.Less(Mathf.Abs(turned), 4f, "back in the middle again");
        }
    }

    /// The player's car leans a little in quick left and right turns, does not rock, and stands straight soon after he lets go.
    [Test]
    public void TheBodyStaysCalmInSharpTurns([ValueSource(nameof(Cars))] string id)
    {
        foreach (float kmh in new[] { 40f, 80f })
            using (var b = new DriveBench(id))
            {
                float roll = 0f, late = 0f;
                b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(Pace(id, kmh));
                for (int k = 0; k < 5; k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    b.Run(0.6f, () => { Buttons(side, 0.3f, 0f, false); roll = Mathf.Max(roll, Mathf.Abs(b.Roll)); });
                }
                b.Run(id == "bus" ? 1.2f : 0.8f, () => Buttons(0f, 0.3f, 0f, false));
                b.Run(0.6f, () => late = Mathf.Max(late, Mathf.Abs(b.Roll)));
                Assert.Less(roll, 5f, $"leans to the side, degrees at {kmh} km/h"); Assert.Less(late, 0.6f, $"still rocking after he let go at {kmh} km/h");
            }
    }

    /// Springs and shock absorbers like in a real car: the nose dips under the brakes, comes back up when the car stands,
    /// swings once or twice and is calm again.
    [Test]
    public void TheNoseDipsAndSettles([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(Pace(id, 60f)); b.Run(0.4f, () => Buttons(0f, 0.3f, 0f, false));
            float dive = 0f, back = -9f, late = 0f;
            for (int i = 0; i < 300 && b.Forward > 0.1f; i++) { Buttons(0f, 0f, 1f, false); b.Step(); dive = Mathf.Min(dive, b.Pitch); }
            float stopped = b.Pitch; Buttons(0f, 0f, 0f, true);
            b.Run(0.8f, () => back = Mathf.Max(back, b.Pitch)); b.Run(1.2f); float calm = b.Pitch;
            b.Run(0.6f, () => late = Mathf.Max(late, Mathf.Abs(b.Pitch - calm)));
            Assert.That(-dive, id == "bus" ? Is.InRange(0.8f, 6f) : Is.InRange(2.8f, 6f), "dip of the nose, degrees");
            Assert.Greater(back - stopped, id == "bus" ? 0.8f : 2.5f, "the nose comes back up");
            Assert.Less(late, 0.4f, "calm 2 s after the stop");
        }
    }

    /// Foot off the gas in the middle of a fast bend tightens the line but does not spin the car.
    [Test]
    public void LiftOffInABend([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id))
        {
            float kmh = Pace(id, 75f), drift = 0f;
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh);
            b.Run(3f, () => Buttons(1f, 1f, 0f, false));
            b.Run(2f, () => { Buttons(1f, 0f, 0f, false); drift = Mathf.Max(drift, Mathf.Abs(b.Drift)); });
            Assert.Less(drift, 25f, "drift angle after lifting");
        }
    }

    [Test]
    public void HandbrakeSwingsTheTailAndTheCarCanBeCaught([ValueSource(nameof(Cars))] string id)
    {
        if (id == "bus") Assert.Ignore("not in a bus");
        using (var b = new DriveBench(id))
        {
            float most = 0f;
            b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(55f); b.time = 0f;
            b.Run(1.5f, () => { Buttons(1f, 0f, 0f, b.time > 0.25f && b.time < 1.15f); most = Mathf.Max(most, Mathf.Abs(b.Drift)); });
            float left = b.Kmh;
            b.Run(4f, () => { Buttons(0f, 0.6f, 0f, false); });
            Debug.Log($"[HANDBRAKE] {id,-8} drift {F(most, "F0")} deg, {F(left, "F0")} km/h left");
            Assert.Greater(most, 22f, "the tail must step out");
            Assert.Less(Mathf.Abs(b.YawRate), 0.15f, "calm again"); Assert.Less(Mathf.Abs(b.Drift), 6f);
        }
    }

    [Test]
    public void BrakePedalBacksUp([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero); b.Run(1f);
            b.hands.brake = 1f; b.Run(3f);
            Assert.That(b.Forward, Is.InRange(-11f, -1.5f)); Assert.AreEqual(-1, b.car.Gear);
            b.hands.brake = 0f; b.hands.gas = 1f; b.Run(id == "bus" ? 8f : 5f);
            Assert.Greater(b.Forward, 2f); Assert.GreaterOrEqual(b.car.Gear, 1);
        }
    }

    /// Traffic code moves the car, then it becomes real: no jump, same speed.
    [Test]
    public void HandOverFromTraffic([ValueSource(nameof(Cars))] string id, [Values(0f, 50f)] float kmh)
    {
        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero); b.car.Simulated = false;
            float v = kmh / 3.6f; Vector3 p = Vector3.zero;
            for (int i = 0; i < 100; i++)
            {
                p += Vector3.forward * (v * DriveBench.Dt);
                b.car.Body.MovePosition(p); b.car.Tick(DriveBench.Dt); Physics.Simulate(DriveBench.Dt);
            }
            Assert.AreEqual(kmh, b.car.SpeedKmh, 1f);
            b.car.Simulated = true;
            float y = b.car.Body.position.y, off = 0f, z = b.car.Body.position.z;
            b.hands.gas = kmh > 0f ? 0.15f : 0f;
            b.Run(1f, () => off = Mathf.Max(off, Mathf.Abs(b.car.Body.position.y - y)));
            Assert.Less(off, 0.03f, "jump, m"); Assert.AreEqual(kmh, b.Kmh, 5f, "speed after 1 s");
            Assert.AreEqual(v, b.car.Body.position.z - z, 1.2f, "distance in 1 s");
        }
    }

    /// Half on a kerb, against a wall, on a hill: the car settles, it does not fly.
    [Test]
    public void AwkwardSpawns([ValueSource(nameof(Cars))] string id)
    {
        foreach (int place in new[] { 0, 1, 2 })
            using (var b = new DriveBench(id, false))
            {
                CarFactory.Ground(400f);
                float w = b.spec.size.x;
                if (place == 0) CarFactory.Block("Kerb", new Vector3(5f, -0.425f, 0f), new Vector3(10f, 1.15f, 60f), Quaternion.identity);      // right wheels on it
                if (place == 1) CarFactory.Block("Wall", new Vector3(w * 0.5f + 0.9f, 1f, 0f), new Vector3(2f, 4f, 60f), Quaternion.identity, Layers.Building);  // 10 cm inside
                if (place == 2) CarFactory.Block("Edge", new Vector3(0f, -0.425f, 5f + b.spec.wheelbase * 0.4f), new Vector3(20f, 1.15f, 10f), Quaternion.identity);  // front wheels just on it
                b.Place(Vector3.zero);
                float y = b.car.Body.position.y, up = 0f, fast = 0f;
                b.Run(3f, () => { up = Mathf.Max(up, b.car.Body.position.y - y); fast = Mathf.Max(fast, b.Velocity.magnitude); });
                Assert.Less(up, 0.1f, $"case {place}: rose, m"); Assert.Less(fast, 3.2f, $"case {place}: speed, m/s");
                Assert.Less(b.Velocity.magnitude, 0.02f, $"case {place}: settled"); Assert.Less(Mathf.Abs(b.Roll), 10f, $"case {place}: roll");
            }
    }

    [Test]
    public void CrashIntoAWallStaysSane([ValueSource(nameof(Cars))] string id)
    {
        using (var b = new DriveBench(id, false))
        {
            CarFactory.Ground(400f);
            CarFactory.Block("Wall", new Vector3(0f, 2f, 21f), new Vector3(40f, 6f, 2f), Quaternion.Euler(0f, 20f, 0f), Layers.Building);
            b.Place(Vector3.zero); b.Run(0.3f); b.SetSpeed(60f);
            float high = 0f; b.Run(4f, () => high = Mathf.Max(high, b.car.Body.position.y));
            Assert.Less(high, 1.2f, "m above the road"); Assert.IsFalse(float.IsNaN(b.car.Body.position.x));
            Assert.Greater((b.car.Body.rotation * Vector3.up).y, 0.7f, "upright");
        }
    }

    /// Full throttle to 120: every gear once, in order.
    [Test]
    public void ShiftsUpOnceThroughTheGears([ValueSource(nameof(Cars))] string id)
    {
        if (System.Array.IndexOf(CarSpecLibrary.Electric, id) >= 0) Assert.Ignore("one gear");
        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero); b.Run(1f); b.hands.gas = 1f;
            int gear = b.car.Gear, shifts = 0; string log = "";
            b.Run(45f, () => { if (b.car.Gear == gear) return; Assert.Greater(b.car.Gear, gear, "went down with the pedal on the floor"); gear = b.car.Gear; shifts++; log += $" {gear}@{b.Kmh:F0}"; });
            Debug.Log($"[SHIFTS] {id,-8}{log}");
            Assert.Greater(shifts, 1);
        }
    }

    /// The tyres you see: on the road at rest, at speed, in a bend, braking and on a hill; rolling as fast as the road passes.
    [Test]
    public void VisibleTyresStandOnTheRoadAndRoll([ValueSource(nameof(Cars))] string id)
    {
        string log = "";
        foreach (var (name, kmh, steer, gas, brake) in new[] { ("rest", 0f, 0f, 0f, 0f), ("town", 40f, 0f, 0.2f, 0f), ("fast", 100f, 0f, 0.5f, 0f), ("bend", 50f, 1f, 0.3f, 0f), ("brake", 70f, 0f, 0f, 0.6f), ("back", -12f, 0f, 0f, 0.4f) })
            using (var b = new DriveBench(id))
            {
                b.car.Driver = Player(b); b.Place(Vector3.zero); b.Run(0.6f);
                if (kmh != 0f) b.SetSpeed(Pace(id, kmh));
                var look = new WheelCheck(b.car);
                b.Run(0.7f, () => { Buttons(steer, gas, brake, false); b.car.Show(1f); });        // let the hill-hold go first
                b.Run(1.3f, () => { Buttons(steer, gas, brake, false); b.car.Show(1f); look.Look(); });
                log += $" {name} {F(look.lowest)}..{F(look.highest)}";
                Assert.Greater(look.lowest, -10f, name + ": tyre sinks into the road, mm"); Assert.Less(look.highest, 6f, name + ": tyre floats, mm");
                if (name == "town" || name == "fast" || name == "back") Assert.That(look.spinLow, Is.InRange(0.94f, 1.03f), name + ": spin against road speed"); 
                if (name == "town" || name == "fast" || name == "back") Assert.That(look.spinHigh, Is.InRange(0.97f, 1.08f), name + ": spin against road speed");
                if (name == "rest") Assert.Less(look.tremble, 0.05f, "wheels tremble at rest, mm");
                if (name == "fast") Assert.Less(look.tremble, 1.5f, "wheels tremble at speed, mm per picture");
                if (name == "bend") Assert.Greater(b.car.Machine.wheels[1].steer, b.car.Machine.wheels[0].steer + 0.1f, "the inner wheel turns more");
            }
        Debug.Log($"[TYRES] {id,-8} mm above the road:{log}");
    }

    /// Up and down kerbs, straight and at an angle, forwards and backwards: the round tyre follows the edge without cutting into it.
    [Test]
    public void VisibleTyresOnKerbs([ValueSource(nameof(Cars))] string id)
    {
        string log = "";
        foreach (var (name, yaw, kmh) in new[] { ("up", 0f, 18f), ("up45", 45f, 18f), ("up60", 60f, 20f), ("down", 180f, 15f), ("down45", 225f, 15f), ("reverse", 180f, -8f) })
            using (var b = new DriveBench(id, false))
            {
                CityKerb();
                bool high = Mathf.Abs(yaw - 200f) < 40f && kmh > 0f;                            // starts on the pavement
                float reach = b.spec.size.z * 0.5f * Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)) + b.spec.size.x * 0.5f * Mathf.Abs(Mathf.Sin(yaw * Mathf.Deg2Rad)) + 0.8f;
                b.Place(new Vector3(0f, high ? 0.17f : 0f, high ? reach + 0.2f : -reach), yaw); b.Run(0.4f); b.SetSpeed(kmh);
                float sunk = 0f, most = Mathf.Abs(kmh) / 3.6f; int bad = 0, n = 0;
                b.Run(2f * (reach + 1f) / (most * Mathf.Max(0.4f, Mathf.Abs(Mathf.Cos(yaw * Mathf.Deg2Rad)))), () =>
                {
                    float pedal = Mathf.Abs(b.Forward) < most ? 0.6f : 0.05f;
                    if (kmh > 0f) b.hands.gas = pedal; else b.hands.brake = pedal;
                    b.car.Show(1f);
                    for (int i = 0; i < 4; i++) { float c = WheelCheck.Clearance(b.car, i); sunk = Mathf.Min(sunk, c); n++; if (c < -0.012f) bad++; }
                });
                log += $" {name} {F(sunk * 1000f)}";
                Assert.Less(bad / (float)n, 0.01f, name + ": share of pictures with the tyre more than 12 mm inside the kerb, deepest " + F(sunk * 1000f) + " mm");
                if (name == "up" || name == "down" || name == "reverse") Assert.Greater(sunk, -0.02f, name + ": tyre inside the kerb, m");
                Assert.AreEqual(high ? 0f : 0.17f, b.car.Body.position.y, 0.06f, name + ": all wheels got over it");
            }
        Debug.Log($"[TYRES] {id,-8} deepest in a kerb, mm:{log}");
    }

    /// The kerb of our streets, as the city builds it: one-sided faces, a kerb stone 18 cm wide and 15 cm high, then grass a bit
    /// higher, then the footpath. The road ends at z = 0.
    static void CityKerb()
    {
        var p = new System.Collections.Generic.List<Vector3>(); var t = new System.Collections.Generic.List<int>();
        void Strip(float z0, float y0, float z1, float y1)
        {
            int i = p.Count;
            p.Add(new Vector3(-60f, y0, z0)); p.Add(new Vector3(60f, y0, z0)); p.Add(new Vector3(-60f, y1, z1)); p.Add(new Vector3(60f, y1, z1));
            t.AddRange(new[] { i, i + 2, i + 1, i + 1, i + 2, i + 3 });
        }
        Strip(-60f, 0f, 0f, 0f); Strip(0f, -0.05f, 0f, 0.15f); Strip(0f, 0.15f, 0.18f, 0.15f); Strip(0.18f, 0.165f, 1.6f, 0.17f); Strip(1.6f, 0.17f, 60f, 0.17f);
        var mesh = new Mesh(); mesh.SetVertices(p); mesh.SetTriangles(t, 0);
        var g = new GameObject("Street") { layer = Layers.Ground };
        g.AddComponent<MeshCollider>().sharedMesh = mesh;
        Physics.SyncTransforms();
    }

    /// Off a ramp: the wheels hang in the air and come back without a jump.
    [Test]
    public void VisibleTyresInTheAir([ValueSource(nameof(Cars))] string id, [Values(40f, 60f)] float kmh)
    {
        if (id == "bus") Assert.Ignore("not with a bus");
        using (var b = new DriveBench(id, false))
        {
            CarFactory.Ground(600f);
            CarFactory.Block("Ramp", new Vector3(0f, 0.2f, 30f), new Vector3(8f, 1f, 9f), Quaternion.Euler(-8f, 0f, 0f));
            b.Place(Vector3.zero); b.Run(0.4f); b.SetSpeed(kmh); if (b.spec.electric) b.hands.gas = 0.22f;      // foot off would brake it with the motor
            float pitch = 0f, hang = 0f, jump = 0f; var before = new float[4]; var fell = new float[4]; bool air = false;
            for (int i = 0; i < 4; i++) before[i] = b.car.Rig.wheels[i].localPosition.y;
            b.Run(4f, () =>
            {
                b.car.Show(1f);
                pitch = Mathf.Max(pitch, Mathf.Abs(b.Pitch));
                int up = 0; for (int i = 0; i < 4; i++) if (!b.car.GetWheel(i).grounded) up++;
                if (up == 4) air = true;
                for (int i = 0; i < 4; i++)
                {
                    float y = b.car.Rig.wheels[i].localPosition.y;
                    if (up == 4) hang = Mathf.Min(hang, y - b.car.Rig.WheelRest(i).y);
                    // A wheel on the ground moves in the body as fast as the body comes down at that corner, not faster.
                    float falls = Mathf.Abs(b.car.Body.GetPointVelocity(b.car.transform.TransformPoint(b.car.Rig.WheelRest(i))).y) * DriveBench.Dt;
                    if (air) jump = Mathf.Max(jump, Mathf.Abs(y - before[i]) - Mathf.Max(falls, fell[i]));      // from take-off on; the ramp itself begins with a small step
                    before[i] = y; fell[i] = falls;
                }
            });
            Debug.Log($"[TYRES] {id,-8} jump at {F(kmh, "F0")}: pitch {F(pitch)}, wheels hang {F(-hang * 100f)} cm, biggest move after take-off {F(jump * 1000f)} mm in one step more than that corner falls");
            Assert.IsTrue(air, "left the ground"); Assert.Less(hang, -b.spec.travel * 0.45f, "wheels must droop in the air");
            Assert.Less(jump, 0.05f, "wheel jumps, m per step");
            b.Run(1.2f);                                                     // some cars are still in the air after 4 s
            Assert.Less(pitch, 32f, "pitch in the jump"); Assert.Greater((b.car.Body.rotation * Vector3.up).y, 0.95f, "lands on its wheels"); Assert.Greater(b.Kmh, kmh * 0.4f, "rolls on");
        }
    }

    /// Somebody gets in or out: the car may not creep. First the "driver" of the walking code (only the handbrake), then nobody,
    /// then the player with no pedal pressed.
    [Test]
    public void StandsStillWhileSomebodyGetsIn([ValueSource(nameof(Cars))] string id)
    {
        foreach (float slope in new[] { 0f, 8.53f })
            foreach (float yaw in new[] { 0f, 180f })
                using (var b = new DriveBench(id, false))
                {
                    CarFactory.Block("Hill", Vector3.zero, new Vector3(200f, 2f, 200f), Quaternion.Euler(-slope, 0f, 0f));
                    b.car.Driver = null; b.Place(new Vector3(0f, 1.2f, 0f), yaw); b.Run(id == "bus" ? 5f : 2.5f);
                    Vector3 p = b.car.Body.position; float fastest = 0f;
                    void Watch(float seconds, string who)
                    {
                        b.Run(seconds, () => fastest = Mathf.Max(fastest, b.Velocity.magnitude));
                        Assert.Less((b.car.Body.position - p).magnitude, 0.006f, $"{who}: moved, m (slope {slope}, yaw {yaw})");
                        Assert.Less(fastest, 0.02f, $"{who}: speed, m/s (slope {slope}, yaw {yaw})");
                    }
                    b.hands.handbrake = true; b.car.Driver = b.hands; Watch(3f, "getting in");
                    b.car.Driver = Player(b); Watch(3f, "sitting, no pedal");
                    b.car.Driver = b.hands; Watch(2f, "getting out");
                    b.car.Driver = null; Watch(4f, "empty");
                    b.hands.handbrake = false; b.hands.gas = 1f; b.car.Driver = b.hands; b.Run(id == "bus" ? 6f : 4f);
                    Assert.Greater(b.Kmh, 5f, "drives off afterwards");
                }
    }

    [Test]
    public void EmptyCarFallsAsleep()
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.car.Driver = null; b.Place(Vector3.zero); b.Run(4f);
            Assert.IsTrue(b.car.Body.IsSleeping()); Assert.IsFalse(b.car.EngineOn); Assert.AreEqual(0, b.car.Gear);
            b.car.Driver = b.hands; b.hands.gas = 1f; b.Run(4f);
            Assert.Greater(b.Kmh, 15f, "drives again when somebody gets in");
        }
    }

    // ---- the player's own driver class, fed through GameInput like on the phone
    static PlayerDriver Player(DriveBench b) { Game.Drive(b.car); Buttons(0f, 0f, 0f, false); return new PlayerDriver(); }

    static void Buttons(float steer, float gas, float brake, bool hand)
    {
        GameInput.Touch.steer = steer; GameInput.Touch.steerAnalog = false; GameInput.Touch.throttle = gas; GameInput.Touch.brake = brake; GameInput.Touch.handbrake = hand;
        GameInput.Poll();
    }

    [TearDown] public void Release() { GameInput.Touch.Release(); GameInput.Poll(); }
}
