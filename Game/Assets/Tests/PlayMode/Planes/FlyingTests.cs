using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// The player and the planes with everything that belongs to it: the real planes, the flying screen, the camera, the wheels and the landing pilot.
/// Runs without Unity too (Tools/sim).
public class FlyingTests
{
    const float Ground = 1.8f;
    static readonly Vector3 A = new Vector3(-350f, Ground, -1320f), B = new Vector3(750f, Ground, -1320f);      // the runway of the airport

    GameObject world;
    Hud hud; PlayerOnFoot player; JetPilot pilot; Camera cam;
    readonly List<string> said = new List<string>();

    /// Reads the input before everybody else, like GameRoot, but leaves the picture quality alone.
    [DefaultExecutionOrder(-1000)]
    class Reader : MonoBehaviour { void Update() => GameInput.Poll(); }

    void Make()
    {
        Time.captureDeltaTime = 1f / 25f;
        world = new GameObject("World"); world.AddComponent<Reader>();
        Box("Floor", Layers.Ground, new Vector3(0f, Ground - 0.5f, 0f), new Vector3(9000f, 1f, 9000f));
        cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 1400f; cam.fieldOfView = 55f;
        var chase = cam.gameObject.AddComponent<ChaseCamera>();
#if UNITY_EDITOR
        Ui.Skin = UnityEditor.AssetDatabase.LoadAssetAtPath<UiSkin>("Assets/UI/UiSkin.asset");
#endif
        var ui = new GameObject("UI"); ui.SetActive(false); ui.transform.SetParent(world.transform); hud = ui.AddComponent<Hud>(); hud.chaseCamera = chase; ui.SetActive(true);
        var g = new GameObject("Player"); g.transform.SetParent(world.transform);
        var body = g.AddComponent<CharacterController>(); body.height = 1.76f; body.radius = 0.27f; body.center = new Vector3(0f, 0.9f, 0f); body.stepOffset = 0.32f; body.minMoveDistance = 0f;
        player = g.AddComponent<PlayerOnFoot>();
        var p = new GameObject("Pilot"); p.SetActive(false); p.transform.SetParent(world.transform);
        pilot = p.AddComponent<JetPilot>(); pilot.hud = hud; pilot.player = player; pilot.chase = chase; pilot.cam = cam; pilot.cloth = new Material(Shader.Find("Sprites/Default")); p.SetActive(true);
        said.Clear(); Toast.Show = said.Add;
        Health.Restore(); Wanted.Set(0);
    }

    GameObject Box(string name, int layer, Vector3 at, Vector3 size)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.layer = layer; g.transform.SetParent(world.transform); g.transform.localScale = size; g.transform.position = at;
        return g;
    }

    Runway Strip(string title, Vector3 a, Vector3 b, float half) { var r = new GameObject("Runway").AddComponent<Runway>(); r.transform.SetParent(world.transform); r.title = title; r.a = a; r.b = b; r.half = half; return r; }

    Jet Plane(string id, Vector3 ground, float yaw)
    {
        GameObject model = null;
#if UNITY_EDITOR
        model = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Planes/Prefabs/{id}.prefab");
#endif
        var kind = model.GetComponent<Jet>(); Assert.IsNotNull(kind, $"nobody can fly {id}");
        return Object.Instantiate(model, ground + Vector3.up * kind.numbers.stand, Quaternion.Euler(0f, yaw, 0f), world.transform).GetComponent<Jet>();
    }

    [TearDown]
    public void Clean()
    {
        GameInput.Scripted = null; GameInput.Touch.Release(); Toast.Show = null; Radar.Gps.Clear();
        if (world) Object.DestroyImmediate(world);
        foreach (var p in Object.FindObjectsByType<PlayerOnFoot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        Game.ShowMenu(null); Health.Restore(); Ui.Skin = null;
        Time.captureDeltaTime = 0f;
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }
    static IEnumerator Until(System.Func<bool> done, float most, string what)
    {
        float t = 0f; while (!done() && t < most) { t += Time.deltaTime; yield return null; }
        Assert.IsTrue(done(), $"{what}: not after {most} s");
    }
    static void Press() => GameInput.Touch.enterExit = true;
    bool Said(string part) => said.Exists(x => x.Contains(part));
    static float Flat(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));

    /// He walks up to the plane and gets in.
    IEnumerator GetIn(Jet j)
    {
        player.BeginOnFoot(j.transform.position - Vector3.up * (j.numbers.stand - 0.05f) - j.transform.right * (j.wide + 3f) + j.transform.forward * 2f, 0f);
        yield return Wait(0.3f);
        Assert.IsTrue(hud.CanEnterCar(), "no button beside the plane");
        Press(); yield return Until(() => Game.Mode == PlayerMode.Flying, 5f, "getting in"); yield return null;
        Assert.AreSame(j, pilot.Now); Assert.IsTrue(j.Flown);
    }

    /// Full gas, and up when it is fast enough.
    IEnumerator TakeOff(Jet j, float runway)
    {
        Vector3 from = j.transform.position; var f = j.Flight;
        GameInput.Touch.throttle = 1f; yield return Until(() => f.Speed > j.numbers.liftOff * 1.02f, 30f, "getting fast");
        GameInput.Touch.throttle = 0f; GameInput.Touch.move = new Vector2(0f, 0.5f); yield return Until(() => !f.grounded, 4f, "leaving the ground");
        Assert.Less(Flat(from, j.transform.position), runway, "needs more than the runway");
        Assert.IsTrue(j.WheelsDown, "the wheels must not fold on the ground"); Assert.IsTrue(j.gear.Out);
    }

    /// The button "QO‘NISH" does the rest.
    IEnumerator Lands(Jet j, Runway on, float most)
    {
        pilot.Land(); Assert.IsNotNull(pilot.Auto, "the landing button does nothing"); Assert.AreSame(on, pilot.Goal);
        yield return Until(() => pilot.Auto == null, most, "landing");
        var f = j.Flight;
        Assert.IsFalse(j.Broken); Assert.IsTrue(Said("Qo‘ndingiz"), string.Join(" | ", said)); Assert.IsTrue(f.grounded); Assert.Less(f.Speed, 1.5f);
        Assert.AreEqual(100f, Health.Now, 0.01f, "hurt by a soft landing"); Assert.IsTrue(j.gear.Out, "the wheels are out");
        Vector3 along = (on.b - on.a).normalized, d = f.position - on.a; d.y = 0f;
        Assert.Less(Mathf.Abs(Vector3.Dot(d, Vector3.Cross(Vector3.up, along))), on.half, "beside the runway"); Assert.That(Vector3.Dot(d, along), Is.InRange(0f, (on.b - on.a).magnitude), "not on the runway");
        Assert.AreEqual(Ground + j.numbers.stand, f.position.y, 0.05f);
    }

    /// Out again, on his feet beside it.
    IEnumerator GetOut(Jet j)
    {
        yield return Wait(0.3f); Press(); yield return Until(() => Game.Mode == PlayerMode.OnFoot, 3f, "getting out");
        Assert.IsNull(pilot.Now); Assert.IsFalse(j.Flown); Assert.That(j.Away(player.transform.position), Is.InRange(1.5f, 6f), "beside the plane"); Assert.AreEqual(Ground, player.transform.position.y, 0.2f);
        Assert.AreEqual(1400f, cam.farClipPlane, 0.1f, "the far sight of the plane stays on");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator UpWithAFighterAndDownByTheButton()
    {
        Make(); var strip = Strip("Aeroport", A, B, 22.5f); var j = Plane("f35", A + new Vector3(60f, 0f, 0f), 90f); yield return null;
        yield return GetIn(j); yield return TakeOff(j, 600f);
        yield return Until(() => j.gear.In, 9f, "the wheels fold"); Assert.Greater(j.Height, 8f);
        GameInput.Touch.move = new Vector2(0.7f, 0.15f); yield return Wait(6f); GameInput.Touch.move = Vector2.zero; yield return Wait(4f);
        Assert.IsFalse(j.Broken); Assert.Greater(j.Height, 20f); Assert.Less(Mathf.Abs(j.Flight.bank), 4f, "it flies level again by itself");
        yield return Lands(j, strip, 150f); yield return GetOut(j);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator ABoeingIsTowedOutAndFlies([Values("uzairways", "b787")] string id)
    {
        Make(); var strip = Strip("Aeroport", A, B, 22.5f); Strip("Angar", new Vector3(-1237f, Ground, 0f), new Vector3(-1237f, Ground, 900f), 15f);
        Vector3 gate = new Vector3(152f, Ground, -1188f); var j = Plane(id, gate, 0f); j.towed = true; j.start = A + new Vector3(38f, 0f, 0f); j.startYaw = 90f; yield return null;
        yield return GetIn(j);
        Assert.Less(Flat(j.transform.position, j.start), 1f, "not at the start of the runway"); Assert.AreEqual(90f, j.Flight.heading, 0.5f); Assert.IsTrue(j.Flight.grounded); Assert.AreEqual(Ground + j.numbers.stand, j.transform.position.y, 0.05f);
        yield return TakeOff(j, 1000f);
        yield return Until(() => j.gear.In, 20f, "the wheels fold"); GameInput.Touch.move = new Vector2(0f, 0.3f); GameInput.Touch.throttle = 0f; yield return Wait(12f); GameInput.Touch.move = Vector2.zero;
        Assert.IsFalse(j.Broken); Assert.Greater(j.Height, 90f);
        yield return Lands(j, strip, 260f); yield return GetOut(j);                                    // not on the small strip of the hangar, though that is nearer at times
        // Nobody is there any more: it stands at the terminal again.
        player.BeginOnFoot(new Vector3(0f, Ground, 900f), 0f); yield return Wait(2f);
        Assert.Less(Flat(j.transform.position, gate), 1f, "left on the runway for ever"); Assert.AreEqual(0f, Mathf.DeltaAngle(j.transform.eulerAngles.y, 0f), 0.5f);
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator WhoTakesTheStickFliesHimself()
    {
        Make(); Strip("Aeroport", A, B, 22.5f); var j = Plane("su57", A, 90f); yield return null; yield return GetIn(j); Fly(j, new Vector3(300f, 260f, 300f), 200f);
        yield return Wait(0.5f); pilot.Land(); yield return Wait(3f); Assert.IsNotNull(pilot.Auto);
        GameInput.Touch.move = new Vector2(1f, 0f); yield return Wait(0.5f); Assert.IsNull(pilot.Auto, "he cannot take it back"); Assert.IsTrue(Said("Boshqaruv sizda")); Assert.IsFalse(j.Broken);
        GameInput.Touch.move = Vector2.zero; pilot.Land(); yield return null; Assert.IsNotNull(pilot.Auto); pilot.Land(); Assert.IsNull(pilot.Auto, "pressed again, the button lets go");
    }

    /// The same rule as in the cars: turned with the finger the view stays a moment and then comes back behind the plane by itself, standing still it stays.
    [UnityTest, Timeout(120000)]
    public IEnumerator TheViewComesBackBehindThePlane([Values("su57", "b787")] string id)
    {
        bool mine = Settings.FreeCamera; Settings.FreeCamera = false;
        try
        {
            Make(); var j = Plane(id, A, 90f); yield return null; yield return GetIn(j); var eye = cam.GetComponent<JetCamera>(); float k = Screen.height / 200f;
            float Side() => Mathf.Abs(Mathf.DeltaAngle(j.transform.eulerAngles.y, cam.transform.eulerAngles.y));
            eye.Orbit(new Vector2(150f * k, 0f)); yield return Wait(5f); Assert.AreEqual(150f, Side(), 4f, "on the ground he looks at his plane as long as he likes"); eye.Behind(); yield return Wait(1.5f); Assert.Less(Side(), 4f, "a double tap");
            Fly(j, new Vector3(0f, 300f, 0f), 0f); yield return Wait(2f); Assert.Less(Side(), 4f);
            Vector3 seen = cam.WorldToViewportPoint(j.transform.position); Assert.That(seen.y, Is.InRange(0.2f, 0.45f), "the plane stands low in the picture, the way ahead is seen"); Assert.That(seen.x, Is.InRange(0.45f, 0.55f));
            Assert.Greater(cam.transform.position.y - j.transform.position.y, j.length * 0.28f, "seen from above, not from behind its tail");
            eye.Finger = true; eye.Orbit(new Vector2(120f * k, 0f)); yield return Wait(3f); Assert.AreEqual(120f, Side(), 5f, "the finger is still on the screen");
            eye.Finger = false; yield return Wait(LookBack.Hold - 0.2f); Assert.AreEqual(120f, Side(), 5f, "a moment longer"); yield return Wait(3f); Assert.Less(Side(), 4f, "back again"); Assert.IsFalse(j.Broken);
        }
        finally { Settings.FreeCamera = mine; }
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator HisOwnWheelsButton()
    {
        Make(); var j = Plane("j10", A, 90f); yield return null; yield return GetIn(j);
        j.MoveWheels(); Assert.IsTrue(j.WheelsDown, "it lies on its belly now");
        Fly(j, new Vector3(0f, 300f, 0f), 0f); GameInput.Touch.move = new Vector2(0f, 0.3f); yield return Until(() => j.gear.In, 8f, "the wheels fold when it climbs");
        j.MoveWheels(); yield return Until(() => j.gear.Out, 6f, "the wheels come out"); yield return Wait(5f); Assert.IsTrue(j.gear.Out, "they went in again by themselves");
    }

    [UnityTest, Timeout(120000)]
    public IEnumerator AWingInAHouseIsTheEnd([Values("f22", "b787")] string id)
    {
        Make(); var j = Plane(id, A, 90f); yield return null; yield return GetIn(j);
        float side = id == "b787" ? 15f : 2f;                                                          // in the way of half a wing of the big one, and of the nose of the small one
        Box("House", Layers.Building, new Vector3(side, 60f, 500f), new Vector3(4f, 120f, 4f));
        Fly(j, new Vector3(0f, 80f, 0f), 0f); GameInput.Touch.move = Vector2.zero; yield return Until(() => j.Broken, 12f, "the crash"); Assert.Less(Health.Now, 1f); Assert.Less(j.transform.position.z, 530f);
    }

    /// Only the end of a wing caught on something: it breaks off, and he flies on.
    [UnityTest, Timeout(120000)]
    public IEnumerator AWingTipBreaksOffAndHeFliesOn([Values("j10", "su57", "f22", "f35")] string id)
    {
        Make(); var j = Plane(id, A, 90f); yield return null; yield return GetIn(j);
        float tip = 0f; for (int k = 0; k < j.feelers.Length; k++) tip = Mathf.Max(tip, j.feelers[k].x);
        Box("Mast", Layers.Building, new Vector3(tip, 60f, 500f), new Vector3(0.6f, 140f, 0.6f));
        Fly(j, new Vector3(0f, 80f, 0f), 0f); GameInput.Touch.move = Vector2.zero; yield return Until(() => j.Harm.Hull < 1f, 12f, "the hit"); int k0 = j.surfaces.Find(JetSurfaces.Kind.Tip, 1);
        Assert.IsTrue(j.surfaces.Lost(k0)); Assert.IsFalse(j.surfaces.Lost(j.surfaces.Find(JetSurfaces.Kind.Tip, -1))); Assert.IsFalse(j.Broken); Assert.AreEqual(1f, j.Flight.lame); Assert.IsTrue(Said("Qanot uchi"));
        for (float t = 0f; t < 8f; t += Time.deltaTime) { GameInput.Touch.move = new Vector2(Mathf.Clamp(-j.Flight.bank / 30f, -1f, 1f), j.Height < 60f ? -0.6f : 0f); yield return null; }
        Assert.IsFalse(j.Broken, "it can be held"); Assert.Greater(j.Height, 20f); Assert.Greater(Health.Now, 20f);
        j.GoHome(); Assert.IsFalse(j.surfaces.Lost(k0)); Assert.IsTrue(j.Harm.Whole); Assert.AreEqual(0f, j.Flight.lame);
    }

    /// Rolling into something on the ground is a dent, not a fireball.
    [UnityTest, Timeout(120000)]
    public IEnumerator RollingIntoAWallIsNoExplosion([Values(5f, 14f)] float speed)
    {
        Make(); var j = Plane("f35", A, 90f); yield return null; yield return GetIn(j);
        Box("Wall", Layers.Building, j.transform.position + new Vector3(j.feelers[0].z + 3f, 0f, 0f), new Vector3(1f, 20f, 60f)); GameInput.Touch.throttle = 0f; j.Flight.velocity = j.Flight.Forward * speed;
        yield return Until(() => j.Harm.Hull < 1f, 9f, "the touch"); yield return Wait(3f);
        Assert.IsFalse(j.Broken); Assert.IsFalse(j.Harm.Burning); Assert.Greater(Health.Now, 85f); Assert.Less(j.Flight.Speed, 2f); Assert.Less(j.transform.position.x, A.x + 30f, "it went through the wall");
    }

    /// Into a wall harder: the nose is crushed and it burns; after a while it explodes, and who got away in time lives.
    [UnityTest, Timeout(120000)]
    public IEnumerator ACrushedNoseBurnsFirstAndExplodesLater()
    {
        Make(); var j = Plane("j10", A, 90f); yield return null; yield return GetIn(j);
        Box("Wall", Layers.Building, j.transform.position + new Vector3(j.feelers[0].z + 4f, 0f, 0f), new Vector3(1f, 20f, 60f)); GameInput.Touch.throttle = 0f; j.Flight.velocity = j.Flight.Forward * 27f;
        yield return Until(() => j.Harm.Burning, 5f, "the fire"); Assert.IsFalse(j.Broken); Assert.Greater(Health.Now, 30f); yield return Wait(1f);
        Press(); yield return Until(() => !pilot.Now, 3f, "getting out"); player.BeginOnFoot(A + new Vector3(-40f, 0f, 0f), 0f); yield return null; float left = Health.Now;
        yield return Until(() => j.Broken, JetHarm.Burns + 2f, "the explosion"); Assert.AreEqual(left, Health.Now, 15f); Assert.Greater(Health.Now, 20f);
    }

    /// The handle of the seat: out, parachute, on his feet. The plane flies on and crashes without him.
    [UnityTest, Timeout(200000)]
    public IEnumerator HeShootsHimselfOutAndLandsOnHisFeet([Values("j10", "f35")] string id)
    {
        Make(); var j = Plane(id, A, 90f); yield return null; yield return GetIn(j);
        Fly(j, new Vector3(0f, 220f, 0f), 90f); yield return Wait(0.5f); Assert.IsTrue(pilot.CanEject); pilot.Eject(); yield return null;
        Assert.IsNull(pilot.Now); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode); Assert.IsTrue(j.Empty); Assert.IsFalse(j.roof.lid.gameObject.activeSelf); Assert.IsTrue(pilot.Seat.Hangs); float top = player.transform.position.y; yield return Wait(1f); Assert.Greater(player.transform.position.y, top + 8f);
        yield return Until(() => pilot.Seat.Way.Open >= 1f, 5f, "the parachute"); Assert.IsTrue(Said("Parashyut")); Assert.Greater(Vector3.Distance(j.transform.position, player.transform.position), 60f);
        yield return Until(() => !pilot.Seat.Hangs, 80f, "the ground"); yield return Wait(0.5f); Assert.AreEqual(PlayerOnFoot.State.Walking, player.Now); Assert.AreEqual(Ground, player.transform.position.y, 0.4f); Assert.Greater(Health.Now, 90f); Assert.AreEqual(3.1f, pilot.chase.walkDistance, 0.01f);
        yield return Until(() => j.Broken || !j.Empty, 60f, "the end of the plane"); yield return Until(() => !j.Broken, 20f, "a new one"); Assert.IsTrue(j.roof.lid.gameObject.activeSelf); Assert.IsTrue(j.Harm.Whole);
    }

    /// Nobody falls out by accident: a short touch does nothing, and there is no handle in an airliner or while the plane stands.
    [UnityTest, Timeout(120000)]
    public IEnumerator TheHandleHasToBeHeld()
    {
        Make(); var j = Plane("f22", A, 90f); yield return null; yield return GetIn(j); Assert.IsFalse(pilot.CanEject, "it stands");
        Fly(j, new Vector3(0f, 200f, 0f), 90f); yield return Wait(0.2f); var hold = Key("eject").GetComponent<HoldTouch>(); hold.Held(true); yield return Wait(0.3f); hold.Held(false); yield return Wait(1f); Assert.IsNotNull(pilot.Now, "a short touch is enough");
        hold.Held(true); yield return Wait(0.9f); Assert.IsNull(pilot.Now); Assert.IsTrue(pilot.Seat.Hangs);
    }

    [UnityTest, Timeout(200000)]
    public IEnumerator TheEdgeOfTheWorldSendsItBack([Values("f35", "uzairways")] string id)
    {
        Make(); var j = Plane(id, A, 90f); yield return null; yield return GetIn(j);
        Fly(j, new Vector3(1500f, 250f, 0f), 90f); GameInput.Touch.throttle = 1f; float most = 0f;
        for (float t = 0f; t < 70f; t += Time.deltaTime) { most = Mathf.Max(most, Flat(j.transform.position, Vector3.zero)); yield return null; }
        Assert.IsFalse(j.Broken); Assert.Less(most, 3150f, "past the end of the land"); Assert.IsTrue(Said("Chegara"));
    }

    /// In the air already.
    static void Fly(Jet j, Vector3 at, float heading)
    {
        var f = j.Flight; f.Place(at, heading); f.grounded = false; f.velocity = f.Forward * j.numbers.cruise * 0.9f; GameInput.Touch.throttle = 0.7f;
    }

    // ------------------------------------------------------------------ the F-35 on its jets
    TapButton Key(string name) { foreach (var b in hud.GetComponentInChildren<JetHud>(true).GetComponentsInChildren<TapButton>(true)) if (b.name == name) return b; Assert.Fail("no button " + name); return null; }

    /// Up by the lever: the script holds the gas.
    IEnumerator Rise(Jet j, float metres)
    {
        pilot.Vertical(); Assert.IsTrue(j.Flight.Hover); GameInput.Touch.throttle = 1f; yield return Until(() => j.Height > metres, 4f + metres / 5f, "going up"); GameInput.Touch.throttle = 0f;
        yield return Wait(2f); Assert.Less(j.Flight.Speed, 0.2f, "it does not stay");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator TheF35GoesStraightUpAndStraightDown()
    {
        Make(); Vector3 at = new Vector3(400f, Ground, 300f); var j = Plane("f35", at, 30f); yield return null; yield return GetIn(j);
        Assert.IsTrue(Key("hover").gameObject.activeInHierarchy, "no button for it"); Key("hover").Tapped(); Assert.IsTrue(j.Flight.Hover); Assert.IsTrue(Said("Vertikal"), string.Join(" | ", said));
        yield return Until(() => Key("hover").on, 1f, "the button shines");      // it blinks while the nozzle turns
        Key("hover").Tapped(); Assert.IsFalse(j.Flight.Hover); yield return Wait(0.5f);
        yield return Rise(j, 15f); Assert.Less(Vector3.Angle(-j.nozzles[0].forward, Vector3.down), 10f, "the nozzle looks down"); var fan = j.lift.fan.localRotation; yield return null; Assert.Greater(Quaternion.Angle(fan, j.lift.fan.localRotation), 2f, "the fan stands still");
        Assert.Less(Flat(at, j.transform.position), 0.5f, "not straight up"); Assert.IsTrue(j.gear.Out); Assert.IsFalse(Key("legs").gameObject.activeInHierarchy, "the wheels stay out"); Assert.IsFalse(Key("reset").gameObject.activeInHierarchy, "no stunts here");
        Press(); yield return null; yield return null; Assert.AreSame(j, pilot.Now, "he got out in the air");
        GameInput.Touch.move = new Vector2(0f, 1f); yield return Wait(3f); GameInput.Touch.move = Vector2.zero; yield return Wait(3f);
        Assert.Greater(Vector3.Dot(j.transform.position - at, Quaternion.Euler(0f, 30f, 0f) * Vector3.forward), 20f, "the stick does not move it");
        Key("landing").Tapped(); Assert.IsNull(pilot.Auto, "no runway is needed"); yield return Until(() => j.Flight.grounded, 20f, "coming down by itself"); Assert.IsFalse(j.Broken); Assert.AreEqual(100f, Health.Now, 0.01f);
        yield return Wait(0.5f); Assert.IsTrue(Said("Qo‘ndingiz"), string.Join(" | ", said)); Assert.Less(Vector3.Angle(j.transform.up, Vector3.up), 1f);
        yield return GetOut(j); yield return Wait(3f); Assert.AreEqual(0f, j.Flight.Jets, "the doors stay open"); foreach (var p in j.lift.joints) Assert.Less(Quaternion.Angle(Quaternion.identity, p.localRotation), 0.1f, p.name); Assert.Less(Vector3.Angle(-j.nozzles[0].forward, -j.transform.forward), 0.1f);
    }

    Marker Ring(string name) { foreach (var m in pilot.GetComponentsInChildren<Marker>(true)) if (m.name == name) return m; return null; }
    bool Seen(string name) { var m = Ring(name); return m && m.gameObject.activeSelf; }

    /// The ring on the ground, and the view that looks down to it while the plane sinks.
    [UnityTest, Timeout(300000)]
    public IEnumerator ARingShowsWhereTheF35ComesDown()
    {
        Make(); Vector3 at = new Vector3(400f, Ground, 300f); var j = Plane("f35", at, 30f); yield return null; yield return GetIn(j); Assert.IsFalse(Seen("Place")); yield return Rise(j, 15f);
        Assert.IsTrue(Seen("Place"), "no ring"); Assert.IsFalse(Seen("NoPlace")); Vector3 p = Ring("Place").transform.position; Assert.Less(Flat(p, j.transform.position), 0.2f); Assert.AreEqual(Ground, p.y, 0.1f);
        float before = cam.transform.forward.y; Key("landing").Tapped(); yield return Wait(1.6f); Assert.IsFalse(j.Flight.grounded);
        Vector3 ring = cam.WorldToViewportPoint(Ring("Place").transform.position), plane = cam.WorldToViewportPoint(j.transform.position); Assert.Less(cam.transform.forward.y, before - 0.15f);
        Assert.That(ring.y, Is.InRange(0.02f, 0.5f), "he sees the ring"); Assert.That(plane.y, Is.InRange(0.3f, 0.95f), "and the plane");
        yield return Until(() => j.Flight.grounded, 20f, "coming down"); yield return Wait(0.2f); Assert.IsFalse(Seen("Place")); yield return Wait(3f); Assert.Greater(cam.transform.forward.y, before - 0.05f, "the view stays down");
    }

    /// A car stands where it would come down: it waits above it, and says so.
    [UnityTest, Timeout(300000)]
    public IEnumerator TheF35DoesNotComeDownOnACar()
    {
        Make(); var j = Plane("f35", new Vector3(400f, Ground, 300f), 0f); yield return null; yield return GetIn(j); yield return Rise(j, 14f);
        var car = Box("Car", Layers.Car, new Vector3(400.5f, Ground + 0.7f, 302f), new Vector3(1.7f, 1.4f, 4.4f)); yield return Wait(0.4f); Assert.IsTrue(Seen("NoPlace"), "the ring is not red"); Assert.IsFalse(Seen("Place"));
        Key("landing").Tapped(); yield return Wait(12f); Assert.IsFalse(j.Flight.grounded, "it stands on a car"); Assert.That(j.Height, Is.InRange(3.5f, 6f)); Assert.Less(j.Flight.Speed, 0.3f); Assert.IsTrue(pilot.Sinking);
        Object.DestroyImmediate(car); yield return Until(() => j.Flight.grounded, 10f, "coming down when the car is gone"); yield return Wait(0.2f); Assert.IsFalse(j.Broken); Assert.IsFalse(pilot.Sinking, "it goes on sinking");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator TheF35FliesAwayAndStopsInTheAir()
    {
        Make(); var j = Plane("f35", new Vector3(400f, Ground, 300f), 30f); yield return null; yield return GetIn(j); yield return Rise(j, 30f); var f = j.Flight;
        pilot.Vertical(); Assert.IsFalse(f.Hover); float low = 99f;
        for (float t = 0f; t < 12f; t += Time.deltaTime) { low = Mathf.Min(low, j.Height); yield return null; }
        Assert.Greater(low, 27f, "it sinks"); Assert.Greater(f.Speed, 75f, "and then the engine stops"); Assert.AreEqual(0f, f.Jets); Assert.IsFalse(j.WheelsDown);
        float from = j.Height; pilot.Vertical(); yield return Until(() => f.Speed < 1f, 18f, "stopping"); Assert.Greater(j.Height, from - 8f); Assert.IsTrue(j.WheelsDown); yield return Wait(1f); Assert.IsTrue(j.gear.Out); Assert.IsFalse(j.Broken);
        GameInput.Touch.run = true; yield return Wait(1f); GameInput.Touch.run = false; Assert.IsFalse(f.Hover, "the afterburner takes it away"); yield return Wait(7f); Assert.Greater(f.Speed, 75f); Assert.IsFalse(j.Broken);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator TheF35StopsBeforeAHouseAndLandsOnItsRoof()
    {
        Make(); Box("House", Layers.Building, new Vector3(400f, Ground + 10f, 400f), new Vector3(50f, 20f, 50f)); var j = Plane("f35", new Vector3(400f, Ground, 300f), 0f); yield return null; yield return GetIn(j); yield return Rise(j, 8f);
        GameInput.Touch.move = new Vector2(0f, 1f); yield return Wait(12f); Assert.IsFalse(j.Broken); Assert.Less(j.transform.position.z, 375f - 8f, "its nose is in the house"); Assert.Greater(j.transform.position.z, 345f); GameInput.Touch.move = Vector2.zero;
        GameInput.Touch.throttle = 1f; yield return Until(() => j.Height > 24f, 9f, "over the roof"); GameInput.Touch.throttle = 0f; GameInput.Touch.move = new Vector2(0f, 1f); yield return Until(() => j.transform.position.z > 396f, 9f, "to its middle"); GameInput.Touch.move = Vector2.zero; yield return Wait(3f);
        GameInput.Touch.brake = 1f; yield return Until(() => j.Flight.grounded, 20f, "down"); GameInput.Touch.brake = 0f; Assert.AreEqual(Ground + 20f + j.numbers.stand, j.transform.position.y, 0.1f); Assert.IsFalse(j.Broken);
        yield return Wait(1f); Press(); yield return Until(() => Game.Mode == PlayerMode.OnFoot, 3f, "getting out"); Assert.AreEqual(Ground + 20f, player.transform.position.y, 0.3f, "he stands on the roof");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator TheOthersNeedTheirRunway([Values("f22", "su57", "j10")] string id)
    {
        Make(); var j = Plane(id, new Vector3(400f, Ground, 300f), 0f); yield return null; yield return GetIn(j); yield return null;
        Assert.IsFalse(Key("hover").gameObject.activeInHierarchy); pilot.Vertical(); Assert.IsFalse(j.Flight.Hover); Assert.IsTrue(Key("reset").gameObject.activeInHierarchy);
    }
}
