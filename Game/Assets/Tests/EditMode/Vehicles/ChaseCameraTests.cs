using System;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

/// The views of the camera: order, first person in the car and on foot, how far the head turns, and that it stays in the seat.
public class ChaseCameraTests
{
    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);
    ChaseCamera cam; CameraClear clear;
    int changes; bool told;

    [SetUp]
    public void MakeCamera()
    {
        var go = new GameObject("Test camera");
        go.AddComponent<Camera>().nearClipPlane = 0.2f;
        cam = go.AddComponent<ChaseCamera>(); clear = go.AddComponent<CameraClear>();
        cam.remember = false;
        changes = 0; told = false;
        cam.FirstPersonChanged += on => { changes++; told = on; };
    }

    [TearDown]
    public void Clean()
    {
        if (cam) UnityEngine.Object.DestroyImmediate(cam.gameObject);
        GameInput.Touch.Release(); GameInput.Poll();
    }

    /// The car drives and the camera takes one picture per physics step.
    void Film(DriveBench b, float seconds, Action each = null) => b.Run(seconds, () => { GameInput.Poll(); cam.Step(DriveBench.Dt); each?.Invoke(); });

    void Press(DriveBench b) { GameInput.Touch.camera = true; Film(b, DriveBench.Dt); }

    /// Turns the head like a finger on the screen, in degrees.
    void Swipe(float right, float up)
    {
        cam.BeginOrbit();
        cam.Orbit(new Vector2(right, up) * (Screen.height / cam.degreesPerScreenHeight));
        cam.EndOrbit();
    }

    static float Yaw(Transform t, Transform car) => Mathf.DeltaAngle(car.eulerAngles.y, t.eulerAngles.y);
    static float Down(Transform t) => Mathf.DeltaAngle(0f, t.eulerAngles.x);

    [Test]
    public void ButtonGoesThroughTheViewsAndBothChoicesAreSeparate()
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.Place(Vector3.zero); cam.Follow(b.car.transform, false); Film(b, 0.1f);
            Assert.AreEqual(CameraView.Near, cam.view); Assert.IsFalse(cam.FirstPerson);
            Film(b, 0.4f); float Away() => Vector3.Distance(cam.transform.position, b.car.transform.position);
            float close = Away(); cam.Zoom(4f); Film(b, 0.4f);
            Press(b); Assert.AreEqual(CameraView.Far, cam.view); Film(b, 0.3f); Assert.Greater(Away(), close * 1.6f, "far is clearly another view, and there after 0.3 s");
            Press(b); Assert.AreEqual(CameraView.Driver, cam.view);
            Assert.IsTrue(cam.FirstPerson); Assert.IsTrue(told); Assert.AreEqual(1, changes);
            Press(b); Assert.AreEqual(CameraView.Bonnet, cam.view); Assert.IsFalse(cam.FirstPerson); Assert.IsFalse(told);
            Press(b); Assert.AreEqual(CameraView.Near, cam.view); Film(b, 0.3f); Assert.AreEqual(close, Away(), 0.4f, "every view starts without the zoom of the one before");
            cam.SetView(CameraView.Driver); Film(b, 0.1f); changes = 0;

            var person = new GameObject("Person").transform; person.position = new Vector3(-1.4f, 0f, 0.3f);
            try
            {
                cam.Follow(person, true); Film(b, 0.1f);
                Assert.IsFalse(cam.FirstPerson, "on foot it is still the view from behind"); Assert.AreEqual(1, changes);
                Press(b); Assert.IsTrue(cam.WalkInHead); Assert.IsTrue(cam.FirstPerson);
                Assert.AreEqual(CameraView.Driver, cam.view, "the choice for the car stays"); changes = 0;
                cam.Follow(b.car.transform, false); Film(b, 1f);
                Assert.IsTrue(cam.FirstPerson); Assert.AreEqual(0, changes, "from head to head nothing changes");
                Assert.Less(Vector3.Distance(cam.transform.position, b.car.transform.TransformPoint(b.car.Rig.driverEye)), 0.05f);
                cam.Release(); Assert.IsFalse(cam.FirstPerson, "a menu camera shows the head again"); Assert.IsFalse(told);
            }
            finally { UnityEngine.Object.DestroyImmediate(person.gameObject); }
        }
    }

    /// Full throttle, full brake, fast bends and a kerb: the eyes stay in the seat and the head moves, but only a little.
    [Test]
    public void DriversEyesStayInTheSeat([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = new DriveBench(id))
        {
            CarFactory.Block("Plate", new Vector3(0f, 0.02f, 60f), new Vector3(200f, 0.1f, 0.4f), Quaternion.identity);
            b.Place(Vector3.zero); cam.SetView(CameraView.Driver); cam.Follow(b.car.transform, false);
            Transform car = b.car.transform, t = cam.transform;
            float moved = 0f, lean = 0f, brakeNod = 0f, side = 0f; Vector3 last = Vector3.zero, before = Vector3.zero; float tremble = 0f; int n = 0;
            void Watch()
            {
                Vector3 now = car.InverseTransformPoint(t.position) - b.car.Rig.driverEye;
                moved = Mathf.Max(moved, now.magnitude); lean = Mathf.Max(lean, Vector3.Angle(t.up, Quaternion.AngleAxis(Down(t), Vector3.Cross(Vector3.up, t.forward)) * Vector3.up));
                if (++n > 3) tremble = Mathf.Max(tremble, (now - 2f * last + before).magnitude);
                before = last; last = now;
            }
            Film(b, 0.5f, Watch); Assert.Less(moved, 0.001f, "at rest"); 
            Assert.AreEqual(cam.eyeTilt, Down(t), 1.5f); Assert.LessOrEqual(t.GetComponent<Camera>().nearClipPlane, 0.0601f);
            b.hands.gas = 1f; Film(b, id == "bus" ? 9f : 6f, Watch);
            b.hands.gas = 0f; b.hands.brake = 1f; Film(b, 1.2f, () => { Watch(); brakeNod = Mathf.Max(brakeNod, (car.InverseTransformPoint(t.position) - b.car.Rig.driverEye).z); });
            b.hands.brake = 0f; b.SetSpeed(id == "bus" ? 35f : 60f); b.hands.steerDegrees = 5f;
            Film(b, 0.8f); n = 0;                                                  // the test itself pushed the car: not a movement to judge
            Film(b, 3f, () => { Watch(); side = Mathf.Min(side, (car.InverseTransformPoint(t.position) - b.car.Rig.driverEye).x); });
            Debug.Log($"[EYES] {id,-8} moved at most {F(moved * 100f)} cm, forwards when braking {F(brakeNod * 100f)} cm, out of a right bend {F(-side * 100f)} cm, horizon tilts {F(lean)} degrees, tremble {F(tremble * 1000f, "F2")} mm");
            Assert.Less(moved, 0.075f, "leaves the seat, m"); Assert.Greater(brakeNod, 0.005f, "braking pulls the head forwards"); Assert.Greater(-side, id == "bus" ? 0.002f : 0.01f, "a right bend pushes it to the left");
            Assert.Less(tremble, 0.004f, "jumps, m per picture"); Assert.Less(lean, 7f);
        }
    }

    /// The main view stands so high that the whole car and the road in front of it are seen: from behind a low camera the roof hides his own lane.
    [Test]
    public void TheMainViewShowsTheWholeCarAndTheRoad([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = new DriveBench(id))
        {
            b.Place(Vector3.zero); cam.SetView(CameraView.Near); cam.Follow(b.car.transform, false); Transform car = b.car.transform, t = cam.transform; var size = b.spec.size;
            foreach (float kmh in new[] { 0f, 60f })
            {
                if (kmh > 0f) b.SetSpeed(kmh); Film(b, 1.5f);
                float half = Mathf.Tan(cam.GetComponent<Camera>().fieldOfView * 0.5f * Mathf.Deg2Rad), low = 9f, top = -9f;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 p = t.InverseTransformPoint(car.position + car.rotation * new Vector3((i & 1) == 0 ? -size.x / 2f : size.x / 2f, (i & 2) == 0 ? 0f : size.y, (i & 4) == 0 ? -size.z / 2f : size.z / 2f));
                    low = Mathf.Min(low, p.y / p.z / half); top = Mathf.Max(top, p.y / p.z / half);
                }
                string say = $"{id} at {kmh}: from {F(50f + 50f * low)} to {F(50f + 50f * top)} % of the picture";
                Assert.Greater(low, -0.9f, say + ": the tyres are seen"); Assert.Less(top, 0.2f, say + ": it does not fill the picture"); Assert.Greater(top - low, 0.45f, say + ": and is not small");
                Vector3 eye = car.InverseTransformPoint(t.position); float free = eye.y / (eye.y - size.y) * (-eye.z) + eye.z;
                Assert.Less(free, size.y > 2.4f ? 25f : 14f, $"{id} at {kmh}: over its roof the road is seen from {F(free)} m on");
                Assert.That(Down(t), Is.InRange(5f, 12f), "a calm view ahead");
            }
        }
    }

    /// Turned with the finger the view stays as long as the finger is there and a moment longer. Then it goes back by itself, never in a jump, and only while
    /// the car moves.
    [TestCase(CameraView.Near, 170f)] [TestCase(CameraView.Far, -120f)] [TestCase(CameraView.Bonnet, 60f)] [TestCase(CameraView.Driver, 80f)]
    public void TheViewGoesBackByItself(CameraView view, float side)
    {
        using (var b = new DriveBench("cobalt"))
        {
            b.Place(Vector3.zero); cam.SetView(view); cam.Follow(b.car.transform, false); Film(b, 0.4f); Transform car = b.car.transform, t = cam.transform;
            float Around() => Mathf.Abs(Yaw(t, car)); float turned = Mathf.Abs(side);
            Swipe(side, 0f); Film(b, 6f); Assert.AreEqual(turned, Around(), 3f, "standing still he looks around as long as he likes"); Assert.IsTrue(cam.Turned);
            b.hands.gas = 0.6f; while (b.Kmh < 15f && b.time < 30f) Film(b, 0.1f); Film(b, 3.5f); Assert.Less(Around(), 4f, "he drives off, the view comes back"); Assert.IsFalse(cam.Turned);

            cam.BeginOrbit(); cam.Orbit(new Vector2(side * Screen.height / cam.degreesPerScreenHeight, 0f)); Film(b, 2f); Assert.AreEqual(turned, Around(), 4f, "the finger is still on the screen");
            cam.EndOrbit(); Film(b, LookBack.Hold - 0.1f); Assert.AreEqual(turned, Around(), 4f, "a moment longer");
            float last = Yaw(t, car), fastest = 0f; Film(b, 3f, () => { float y = Yaw(t, car); fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(last, y)) / DriveBench.Dt); last = y; });
            Assert.Less(Around(), 4f, "back again"); Assert.Less(fastest, 1.5f * turned + 20f, "degrees per second: no jump");
        }
    }

    /// Backwards he needs to see what is behind the car.
    [Test]
    public void ReversingMovesTheViewBackAndUp()
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.Place(Vector3.zero); cam.SetView(CameraView.Near); cam.Follow(b.car.transform, false); Film(b, 1f); Transform car = b.car.transform, t = cam.transform;
            Vector3 stands = car.InverseTransformPoint(t.position); b.hands.brake = 1f; Film(b, 3f); Assert.Less(b.Forward, -1f, "it reverses");
            Vector3 eye = car.InverseTransformPoint(t.position); Assert.Less(eye.z, stands.z - 0.8f, "further back"); Assert.Greater(eye.y, stands.y + 0.4f, "and higher"); Assert.Less(Mathf.Abs(Yaw(t, car)), 2f);
            b.hands.brake = 0f; b.hands.gas = 0.6f; Film(b, 4f); Assert.Greater(b.Forward, 3f); eye = car.InverseTransformPoint(t.position); Assert.AreEqual(stands.y, eye.y, 0.15f);
        }
    }

    /// The free view (a setting): the player turns it to the front of the car and it stays there while he drives and steers. A double tap brings it back
    /// behind the car. The camera button changes the view with every press, the new one starts in its normal place.
    [Test]
    public void TheFreeViewStaysWhereItIsPut([Values(CameraView.Near, CameraView.Far)] CameraView view)
    {
        using (var b = new DriveBench("nexia2"))
        {
            cam.free = true; b.Place(Vector3.zero); cam.SetView(view); cam.Follow(b.car.transform, false); Film(b, 0.3f);
            Transform car = b.car.transform, t = cam.transform;
            float Around() => Mathf.Abs(Yaw(t, car));
            Assert.Less(Around(), 2f); Assert.IsFalse(cam.Turned);
            Swipe(180f, 0f); Film(b, 0.1f); Assert.Greater(Around(), 175f, "looks at the front of the car"); Assert.IsTrue(cam.Turned);
            b.hands.gas = 0.7f; Film(b, 5f); Assert.Greater(b.Kmh, 30f); Assert.Greater(Around(), 172f, "still there after 5 s of driving");
            b.hands.steerDegrees = 3f; float least = 180f; Film(b, 3f, () => least = Mathf.Min(least, Around())); Assert.Greater(least, 160f, "also in a bend");
            b.hands.steerDegrees = 0f; Film(b, 1f);
            Vector3 front = car.InverseTransformPoint(t.position); Assert.Greater(front.z, 2.5f, "the camera is in front of the car");
            Swipe(0f, -60f); Film(b, 0.3f); float high = Down(t); Assert.Greater(high, 45f, "from high above"); Film(b, 4f); Assert.AreEqual(high, Down(t), 4f, "stays up there");

            Press(b); Film(b, 0.3f); Assert.AreNotEqual(view, cam.view, "one press changes a turned view too"); Assert.Less(Around(), 4f, "and starts from the normal place"); Assert.IsFalse(cam.Turned);
            cam.SetView(view); Film(b, 0.5f);
            Swipe(90f, 0f); Film(b, 0.1f); Assert.Greater(Around(), 80f); cam.Behind(); Film(b, 1.2f); Assert.Less(Around(), 4f, "double tap");
            Swipe(5f, 0f); Film(b, 4f); Assert.Less(Around(), 2f, "a thumb that slipped glides back");
        }
    }

    [Test]
    public void HeadTurnsWithTheFingerAndLooksAheadAgainWhenDriving()
    {
        using (var b = new DriveBench("nexia2"))
        {
            cam.free = true; b.Place(Vector3.zero); cam.SetView(CameraView.Driver); cam.Follow(b.car.transform, false); Film(b, 0.3f);
            Transform car = b.car.transform, t = cam.transform;
            Swipe(-300f, 0f); Film(b, 0.1f); Assert.AreEqual(-100f, Yaw(t, car), 1.5f, "left window");
            Film(b, 4f); Assert.AreEqual(-100f, Yaw(t, car), 1.5f, "stays there while parked");
            Swipe(400f, 0f); Film(b, 0.1f); Assert.AreEqual(100f, Yaw(t, car), 1.5f, "right window");
            Swipe(-100f, 90f); Film(b, 0.1f); Assert.AreEqual(cam.eyeTilt - 25f, Down(t), 1.5f, "up");
            Swipe(0f, -90f); Film(b, 0.1f); Assert.AreEqual(cam.eyeTilt + 35f, Down(t), 1.5f, "down");
            Swipe(60f, 20f); b.hands.gas = 0.6f; Film(b, 5f); Assert.AreEqual(60f, Yaw(t, car), 4f, "free view: he keeps looking there while driving");
            cam.free = false; Film(b, 4f);
            Assert.Less(Mathf.Abs(Yaw(t, car)), 3f, "looks ahead again when driving"); Assert.AreEqual(cam.eyeTilt, Down(t), 3f);
        }
    }

    [Test]
    public void EyesOnFoot()
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.Place(new Vector3(30f, 0f, 0f));
            var person = new GameObject("Person").transform; person.position = new Vector3(2f, 0.15f, 3f); person.rotation = Quaternion.Euler(0f, 40f, 0f);
            var skull = new GameObject("Eyes").transform; skull.SetParent(person, false); skull.localPosition = new Vector3(0f, 1.50f, 0.1f);
            try
            {
                cam.SetWalkView(true); cam.Follow(person, true); Film(b, 0.3f);
                Transform t = cam.transform;
                Assert.AreEqual(0.15f + 1.62f, t.position.y, 0.01f); Assert.Less(new Vector2(t.position.x - 2f, t.position.z - 3f).magnitude, 0.12f);
                Assert.AreEqual(40f, t.eulerAngles.y, 0.5f, "looks where the person looks"); Assert.LessOrEqual(t.GetComponent<Camera>().nearClipPlane, 0.0601f);
                Swipe(0f, 200f); Film(b, 0.05f); Assert.AreEqual(-75f, Down(t), 0.5f); Swipe(0f, -400f); Film(b, 0.05f); Assert.AreEqual(75f, Down(t), 0.5f);
                Swipe(170f, 71f); Film(b, 3f); Assert.AreEqual(210f, t.eulerAngles.y, 1f, "turns freely and stays");
                cam.eye = skull; Film(b, 1.5f); Assert.AreEqual(0.15f + 1.50f, t.position.y, 0.01f, "the eyes of the model");
            }
            finally { UnityEngine.Object.DestroyImmediate(person.gameObject); }
        }
    }

    // ================================================================================================ into the car and out of it
    /// A hero without a body: his feet, his eyes, and the numbers of CarEntry for the way from the handle to the seat.
    class Climber : IDisposable
    {
        public readonly Transform feet = new GameObject("Hero").transform, eyes = new GameObject("Eye").transform; readonly Transform car; readonly CarRig rig; float ground;
        public Climber(DriveBench b) { car = b.car.transform; rig = b.car.Rig; eyes.SetParent(feet, false); Stand(0f); }
        static float E(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3f - 2f * x); }
        /// Beside the handle, looking at the door.
        public void Stand(float away) { var s = rig.driverSeat; Put(new Vector3(rig.bounds.min.x - 0.4f - away, ground, s.z - 0.45f), 60f, new Vector3(0f, 1.60f, 0.08f)); }
        /// 0..1 from the handle to the open doorway.
        public void Open(float k) { var s = rig.driverSeat; k = E(0.35f, 1f, k); Put(Vector3.Lerp(new Vector3(rig.bounds.min.x - 0.4f, ground, s.z - 0.45f), new Vector3(s.x - 0.78f, ground, s.z), k), Mathf.Lerp(60f, 55f, k), new Vector3(0f, 1.60f, 0.08f)); }
        /// 0..1 from outside the open door to the seat: the head goes ahead of the feet and down under the roof.
        public void In(float k)
        {
            var s = rig.driverSeat; float move = E(0.1f, 0.7f, k), sits = s.y - 0.46f; Vector3 way = new Vector3(s.x - 0.78f, ground, s.z), seat = new Vector3(s.x, sits, s.z);
            Put(Vector3.Lerp(way, seat, move), 55f * (1f - E(0.1f, 0.62f, k)), Vector3.Lerp(new Vector3(0f, 1.60f, 0.08f), new Vector3(0f, 1.14f, -0.06f), move) + new Vector3(0f, 0f, 0.45f * Mathf.Sin(Mathf.PI * E(0.05f, 0.75f, k))));
        }
        /// And out again, looking to the side.
        public void Out(float k)
        {
            var s = rig.driverSeat; float move = E(0.24f, 0.9f, k); Vector3 way = new Vector3(s.x - 0.78f, ground, s.z), seat = new Vector3(s.x, s.y - 0.46f, s.z);
            Put(Vector3.Lerp(seat, way, move), -60f * E(0.08f, 0.72f, k), Vector3.Lerp(new Vector3(0f, 1.14f, -0.06f), new Vector3(0f, 1.60f, 0.08f), move) + new Vector3(0f, 0f, 0.5f * Mathf.Sin(Mathf.PI * E(0.05f, 0.95f, k))));
        }
        void Put(Vector3 at, float yaw, Vector3 eye) { feet.SetPositionAndRotation(car.TransformPoint(at), car.rotation * Quaternion.Euler(0f, yaw, 0f)); eyes.localPosition = eye; }
        public void Dispose() { UnityEngine.Object.DestroyImmediate(feet.gameObject); }
    }

    /// Outside of the sheet metal by this much, in the space of the car. Negative = the camera is in it.
    static float Outside(DriveBench b, Vector3 at)
    {
        var box = b.car.Rig.bounds; Vector3 l = b.car.transform.InverseTransformPoint(at) - box.center; var e = box.extents;
        return Mathf.Max(Mathf.Abs(l.x) - e.x, Mathf.Max(Mathf.Abs(l.y) - e.y, Mathf.Abs(l.z) - e.z));
    }

    /// On foot: the camera looks this way, 0 = where the car points.
    void LookAlong(DriveBench b, float yaw) { Film(b, DriveBench.Dt); cam.Turn(Mathf.DeltaAngle(cam.transform.eulerAngles.y, b.car.transform.eulerAngles.y + yaw), 0f); }

    /// The whole way as the game plays it: he walks up, climbs in, drives, stops, climbs out and walks on. Each picture is given to the test.
    void WholeWay(DriveBench b, Climber who, float lookFrom, Action<string> each)
    {
        Transform car = b.car.transform; cam.eye = who.eyes;
        void Now(string phase, float seconds, Action<float> move) { float t = 0f; Film(b, seconds, () => { t += DriveBench.Dt; move?.Invoke(Mathf.Clamp01(t / seconds)); clear.Step(); each(phase); }); }
        who.Stand(1f); cam.Follow(who.feet, true); LookAlong(b, lookFrom);
        Now("walks", 1.2f, k => who.Stand(1f - k)); cam.Climb(who.feet, b.car, true);
        Now("in", 0.75f, who.Open); Now("in", 0.95f, who.In);
        Game.Drive(b.car); cam.Follow(car, false); Now("shuts", 0.4f, null); Now("sits", 2.2f, null);
        Game.Walk(who.feet); cam.Climb(who.feet, b.car, false);
        Now("out", 0.3f, null); Now("out", 0.9f, who.Out); Now("out", 0.55f, k => { who.Out(1f); });
        cam.Follow(who.feet, true); Now("away", 1f, null);
        Game.ShowMenu(null);
    }

    /// "Some times car not appearing": whatever views he has chosen and wherever the camera stands, the car he uses is drawn in every picture, the camera is never in
    /// its sheet metal, and nothing jumps except into his eyes and out of them.
    [Test]
    public void TheCarIsAlwaysThereWhileHeClimbs([Values(false, true)] bool eyesOnFoot, [Values(CameraView.Near, CameraView.Far, CameraView.Driver, CameraView.Bonnet)] CameraView view, [Values(0f, 90f, 180f, -90f)] float from)
    {
        using (var b = new DriveBench("nexia2")) using (var who = new Climber(b))
        {
            CarRegistry.Add(b.car); b.Place(Vector3.zero); b.hands.handbrake = true; cam.SetView(view); cam.SetWalkView(eyesOnFoot); Transform car = b.car.transform, t = cam.transform;
            bool allEyes = eyesOnFoot && view == CameraView.Driver, first = true, wasHead = false; Vector3 last = Vector3.zero; float fastest = 0f, nearest = 99f, since = 0f; string worst = "", cuts = "", before = "", stage = "";
            try
            {
                WholeWay(b, who, from, phase =>
                {
                    Assert.IsNull(clear.Hidden, $"{phase}: the car is not drawn");
                    bool head = cam.FirstPerson, climbs = phase == "in" || phase == "out";
                    if (climbs) Assert.AreEqual(allEyes, head, phase + ": from outside, unless he looks through his own eyes everywhere");
                    if (!head && view != CameraView.Bonnet) { float o = Outside(b, t.position); if (o < nearest) { nearest = o; worst = phase; } }
                    if (phase != stage) { stage = phase; since = 0f; } since += DriveBench.Dt;
                    if (climbs && !head && since > 0.5f) { Vector3 c = t.InverseTransformPoint(car.position + Vector3.up * 0.7f); Assert.Greater(c.z, 1.8f); Assert.Less(Mathf.Abs(c.x / c.z), 0.85f, "the car is in the picture"); Assert.Less(Mathf.Abs(c.y / c.z), 0.4f); }
                    if (head != wasHead && !first) cuts += phase + " ";
                    float v = (t.position - last).magnitude / DriveBench.Dt; if (!first && head == wasHead && view != CameraView.Bonnet && v > fastest) { fastest = v; before = phase; }
                    first = false; wasHead = head; last = t.position;
                });
            }
            finally { CarRegistry.Remove(b.car); cam.eye = null; }
            string say = $"{view}, {(eyesOnFoot ? "own eyes" : "from behind")} on foot, from {from}: never nearer than {F(nearest * 100f)} cm ({worst}), fastest {F(fastest)} m/s ({before}), cuts: {cuts}"; Debug.Log("[CLIMB] " + say);
            Assert.Greater(nearest, 0.05f, say); Assert.Less(fastest, view == CameraView.Far ? 20f : 16f, say);
            Assert.AreEqual(allEyes ? "" : view == CameraView.Driver ? eyesOnFoot ? "" : "shuts out " : eyesOnFoot ? "in away " : "", cuts, "cuts into his eyes and out of them, nowhere else");
        }
    }

    /// Seen from outside the camera stands on the driver's side soon, and when he sits it goes behind the car without being asked.
    [Test]
    public void FromOutsideTheDoorIsSeen([Values(0f, 45f, 90f, 135f, 180f, -45f, -90f, -135f)] float from)
    {
        using (var b = new DriveBench("nexia2")) using (var who = new Climber(b))
        {
            b.Place(Vector3.zero); b.hands.handbrake = true; cam.SetView(CameraView.Near); Transform car = b.car.transform, t = cam.transform; cam.eye = who.eyes;
            try
            {
                cam.Follow(who.feet, true); LookAlong(b, from); Film(b, 1f); cam.Climb(who.feet, b.car, true); string path = ""; int n = 0; Film(b, 1.7f, () => { if (n++ % 10 == 0) path += F(Yaw(t, car), "F0") + " "; });
                Vector3 eye = car.InverseTransformPoint(t.position); Assert.Less(eye.x, -0.9f, "on the side of the driver's door"); float yaw = Yaw(t, car); Assert.That(yaw, Is.InRange(12f, 100f), path);
                cam.Follow(car, false); Film(b, 2.4f); Assert.Less(Mathf.Abs(Yaw(t, car)), 4f, "behind the car when the engine runs"); Assert.Less(Mathf.Abs(car.InverseTransformPoint(t.position).x), 0.5f);
            }
            finally { cam.eye = null; }
        }
    }

    /// "User without head": with his own eyes the camera is where his eyes are all the time, never behind his shoulders, under the roof when he goes in, and the car
    /// shows its inside.
    [TestCase("nexia2")] [TestCase("damas")] [TestCase("equinox")]
    public void HisOwnEyesStayInHisHeadWhileHeClimbs(string id)
    {
        using (var b = new DriveBench(id)) using (var who = new Climber(b))
        {
            b.Place(Vector3.zero); b.hands.handbrake = true; cam.SetView(CameraView.Driver); cam.SetWalkView(true); changes = 0; told = false; Transform car = b.car.transform, t = cam.transform; var rig = b.car.Rig; float off = 0f, high = -9f; string when = "";
            float settle = 0f; string phaseWas = "";
            try
            {
                WholeWay(b, who, 60f, phase =>
                {
                    Assert.IsTrue(cam.FirstPerson); if (phase != phaseWas) { settle = 0f; phaseWas = phase; } settle += DriveBench.Dt;
                    if (phase != "in" && phase != "out") return;
                    Assert.IsTrue(rig.SeenFromInside, "the car shows its inside"); if (settle < 0.4f) return;
                    Vector3 d = t.position - who.eyes.position; float side = new Vector2(d.x, d.z).magnitude; if (side > off) { off = side; when = phase; }
                    Vector3 l = car.InverseTransformPoint(t.position); if (Mathf.Abs(l.x) < rig.bounds.extents.x - 0.3f) high = Mathf.Max(high, l.y - rig.bounds.max.y);
                });
            }
            finally { cam.eye = null; }
            Assert.AreEqual(1, changes, "into his eyes once, at the start"); Assert.Less(off, 0.15f, $"never away from his face ({when})"); Assert.Less(high, -0.1f, "under the roof, not through it"); Assert.IsFalse(rig.SeenFromInside, "outside again");
        }
    }

    /// A parked car behind him: the camera rises over its roof instead of going into it, and it comes down again behind the car.
    [Test]
    public void TheCameraRisesOverAParkedCar([Values("nexia2", "damas", "tracker")] string id, [Values(0f, 90f, 200f)] float way)
    {
        using (var b = new DriveBench(id))
        {
            CarRegistry.Add(b.car); b.Place(Vector3.zero, 20f); b.hands.handbrake = true; var person = new GameObject("Person").transform; Transform t = cam.transform;
            try
            {
                Vector3 go = Quaternion.Euler(0f, way, 0f) * Vector3.forward; person.position = go * -8f; person.rotation = Quaternion.LookRotation(go); cam.Follow(person, true); Film(b, 1f);
                float nearest = 99f, fastest = 0f, low = t.position.y, top = low; Vector3 last = t.position;
                Film(b, 9f, () => { person.position += go * 2f * DriveBench.Dt; clear.Step(); Assert.IsNull(clear.Hidden, "every car is drawn"); nearest = Mathf.Min(nearest, Outside(b, t.position)); fastest = Mathf.Max(fastest, (t.position - last).magnitude / DriveBench.Dt); last = t.position; top = Mathf.Max(top, t.position.y); });
                Debug.Log($"[OVER] {id} {way}: {F(nearest * 100f)} cm from the metal, up to {F(top, "F2")} m, {F(fastest)} m/s");
                Assert.Greater(nearest, 0.05f, "never in the car"); Assert.Less(fastest, 6f, "no jump"); Assert.Greater(top, b.car.Rig.bounds.max.y + 0.1f); Assert.AreEqual(low, t.position.y, 0.05f, "down again");
            }
            finally { CarRegistry.Remove(b.car); UnityEngine.Object.DestroyImmediate(person.gameObject); }
        }
    }

    /// A bus the camera is pushed into is not drawn as long as the camera is in it. Through his own eyes nothing is ever taken away.
    [Test]
    public void OnlyAStrangeCarIsTakenAwayAndNeverBeforeHisEyes()
    {
        using (var b = new DriveBench("bus"))
        {
            CarRegistry.Add(b.car); b.Place(Vector3.zero); b.hands.handbrake = true; var person = new GameObject("Person").transform; person.position = new Vector3(0f, 0f, b.car.Rig.bounds.max.z + 1f);
            try
            {
                cam.Follow(person, true); Film(b, 1f, () => clear.Step()); Assert.AreEqual(b.car, clear.Hidden, "the camera is in the bus");
                cam.SetWalkView(true); Film(b, 0.1f, () => clear.Step()); Assert.IsNull(clear.Hidden, "his eyes are outside: there it is again");
                person.position = new Vector3(b.car.Rig.bounds.min.x - 0.15f, 0f, 0f); Film(b, 0.1f, () => clear.Step()); Assert.IsNull(clear.Hidden, "also close beside it");
            }
            finally { CarRegistry.Remove(b.car); UnityEngine.Object.DestroyImmediate(person.gameObject); }
        }
    }

    /// While he climbs the camera button chooses the view that comes next, and it does so at once.
    [Test]
    public void TheButtonWorksWhileHeClimbs()
    {
        using (var b = new DriveBench("cobalt")) using (var who = new Climber(b))
        {
            b.Place(Vector3.zero); b.hands.handbrake = true; cam.SetView(CameraView.Far); cam.SetWalkView(true); cam.eye = who.eyes;
            try
            {
                cam.Follow(who.feet, true); Film(b, 0.3f); Assert.IsTrue(cam.FirstPerson); cam.Climb(who.feet, b.car, true); Film(b, 0.2f); Assert.IsFalse(cam.FirstPerson, "the car from outside");
                Press(b); Assert.AreEqual(CameraView.Driver, cam.view); Assert.IsTrue(cam.WalkInHead); Assert.IsTrue(cam.FirstPerson, "now his own eyes all the way"); Film(b, 0.2f);
                cam.Follow(b.car.transform, false); Film(b, 1f); Assert.IsTrue(cam.FirstPerson); Assert.Less(Vector3.Distance(cam.transform.position, b.car.transform.TransformPoint(b.car.Rig.driverEye)), 0.05f);
                cam.Climb(who.feet, b.car, false); Film(b, 0.2f); Assert.IsTrue(cam.FirstPerson); Press(b); Assert.IsFalse(cam.WalkInHead, "out of the car: the view on foot"); Assert.AreEqual(CameraView.Driver, cam.view); Assert.IsFalse(cam.FirstPerson);
                cam.Follow(who.feet, true); Film(b, 1f); Assert.IsFalse(cam.FirstPerson); Assert.IsFalse(cam.Climbing);
            }
            finally { cam.eye = null; }
        }
    }

    /// The results of a race lie over the left half of the picture: the car shows its face in the right half, whatever view he drives with.
    [TestCase(CameraView.Driver)] [TestCase(CameraView.Near)] [TestCase(CameraView.Bonnet)]
    public void TheCarIsPresentedFromTheFront(CameraView mine)
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.Place(Vector3.zero); cam.SetView(mine); cam.Follow(b.car.transform, false); Film(b, 0.5f); bool inside = cam.FirstPerson;
            cam.Present(155f, 4f, 2.6f); Film(b, 2.5f);
            Assert.IsFalse(cam.FirstPerson); Assert.AreEqual(mine, cam.view, "his own choice stays"); Transform t = cam.transform;
            Vector3 eye = b.car.transform.InverseTransformPoint(t.position), car = t.InverseTransformPoint(b.car.transform.position + Vector3.up * 0.7f);
            Assert.Greater(eye.z, 2.5f, "from the front"); Assert.Greater(eye.y, 0.3f, "above the road"); Assert.Greater(car.z, 3f); Assert.Less(car.z, 11f);
            Assert.That(car.x / car.z, Is.InRange(0.24f, 0.65f), "the car stands right of the middle and inside the picture"); Assert.Less(Mathf.Abs(car.y / car.z), 0.25f);
            cam.Behind(); Film(b, 1.5f); Assert.AreEqual(inside, cam.FirstPerson); Assert.Less(Mathf.Abs(Yaw(t, b.car.transform)), 4f, "ahead again");
        }
    }

    /// The device remembers both choices. Leaves the settings of this computer as they were.
    [Test]
    public void ChoicesAreKept()
    {
        string[] keys = { "camera.car", "camera.walk" }; var old = new int[2]; var had = new bool[2];
        for (int i = 0; i < 2; i++) { had[i] = PlayerPrefs.HasKey(keys[i]); old[i] = PlayerPrefs.GetInt(keys[i], 0); }
        ChaseCamera Fresh() { var go = new GameObject("Second camera"); go.AddComponent<Camera>(); return go.AddComponent<ChaseCamera>(); }
        ChaseCamera one = Fresh(), two = null;
        try
        {
            one.SetView(CameraView.Near); one.SetView(CameraView.Bonnet); one.SetWalkView(false); one.SetWalkView(true);
            two = Fresh(); var target = new GameObject("Target"); two.Follow(target.transform, true);
            Assert.AreEqual(CameraView.Bonnet, two.view); Assert.IsTrue(two.WalkInHead); Assert.IsTrue(two.FirstPerson);
            UnityEngine.Object.DestroyImmediate(target);
        }
        finally
        {
            for (int i = 0; i < 2; i++) if (had[i]) PlayerPrefs.SetInt(keys[i], old[i]); else PlayerPrefs.DeleteKey(keys[i]);
            PlayerPrefs.Save();
            UnityEngine.Object.DestroyImmediate(one.gameObject); if (two) UnityEngine.Object.DestroyImmediate(two.gameObject);
        }
    }

    /// The steering wheel turns about 6 degrees for one at the tyres, less near the lock, to the same side, and not in one jump.
    [Test]
    public void SteeringWheelFollowsTheTyres()
    {
        using (var b = new DriveBench("nexia2"))
        {
            Transform wheel = b.car.Rig.steeringWheel; Quaternion rest = wheel.localRotation;
            float Turn() => (Quaternion.Inverse(rest) * wheel.localRotation).eulerAngles.z;
            b.Place(Vector3.zero); b.Run(0.3f); b.car.Show(1f);
            b.hands.steerDegrees = 20f; float before = Turn(), fastest = 0f, turned = 0f;
            for (int i = 0; i < 90; i++)
            {
                if (i % 2 == 0) b.Step();
                b.car.Show(1f, 1f / 60f);
                float step = -Mathf.DeltaAngle(before, Turn()); turned += step; fastest = Mathf.Max(fastest, Mathf.Abs(step) * 60f);
                before = Turn();
            }
            Assert.AreEqual(b.car.SteerAngle * 6.5f / (1f + b.car.SteerAngle / 70f), turned, 3f, "to the right"); Assert.Less(fastest, 500f, "degrees per second");
        }
    }
}
