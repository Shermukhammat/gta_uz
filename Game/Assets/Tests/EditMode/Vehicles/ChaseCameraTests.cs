using System;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

/// The views of the camera: order, first person in the car and on foot, how far the head turns, and that it stays in the seat.
public class ChaseCameraTests
{
    static string F(float v, string f = "F1") => v.ToString(f, CultureInfo.InvariantCulture);
    ChaseCamera cam;
    int changes; bool told;

    [SetUp]
    public void MakeCamera()
    {
        var go = new GameObject("Test camera");
        go.AddComponent<Camera>().nearClipPlane = 0.2f;
        cam = go.AddComponent<ChaseCamera>();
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

    /// The player turns the view to the front of the car: it stays there while he drives and steers. A double tap brings it back
    /// behind the car. The camera button changes the view with every press, the new one starts in its normal place.
    [Test]
    public void TheFreeViewStaysWhereItIsPut([Values(CameraView.Near, CameraView.Far)] CameraView view)
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.Place(Vector3.zero); cam.SetView(view); cam.Follow(b.car.transform, false); Film(b, 0.3f);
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

            cam.SetView(view); cam.free = false; Film(b, 0.6f); Swipe(180f, 0f); Film(b, 5f); Assert.Less(Around(), 6f, "without the free view it goes back by itself");
        }
    }

    [Test]
    public void HeadTurnsWithTheFingerAndLooksAheadAgainWhenDriving()
    {
        using (var b = new DriveBench("nexia2"))
        {
            b.Place(Vector3.zero); cam.SetView(CameraView.Driver); cam.Follow(b.car.transform, false); Film(b, 0.3f);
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
            Assert.That(car.x / car.z, Is.InRange(0.3f, 0.65f), "the car stands right of the middle and inside the picture"); Assert.Less(Mathf.Abs(car.y / car.z), 0.25f);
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
