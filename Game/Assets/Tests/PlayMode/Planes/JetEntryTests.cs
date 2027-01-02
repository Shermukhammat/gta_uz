using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// Getting into a fighter so that one can watch it, and out again, with the real planes and a hero with real bones: the glass roof opens, he goes there, climbs in
/// and the roof shuts over him. Runs without Unity too (Tools/sim).
public class JetEntryTests
{
    static readonly string[] Jets = { "j10", "su57", "f22", "f35" };

    GameObject world; Hud hud; PlayerOnFoot hero; JetPilot pilot; Camera cam; ChaseCamera chase; Jet jet;
    readonly List<string> said = new List<string>();

    [DefaultExecutionOrder(-1000)]
    class Reader : MonoBehaviour { void Update() => GameInput.Poll(); }

    static T Load<T>(string path) where T : Object
    {
#if UNITY_EDITOR
        return UnityEditor.AssetDatabase.LoadAssetAtPath<T>(path);
#else
        return null;
#endif
    }

    [SetUp]
    public void Make()
    {
        Time.captureDeltaTime = 1f / 30f; Health.Restore(); Wanted.Set(0);
        world = new GameObject("World"); world.AddComponent<Reader>();
        Box("Floor", Layers.Ground, new Vector3(0f, -0.5f, 0f), new Vector3(3000f, 1f, 3000f));
        cam = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); cam.transform.SetParent(world.transform); cam.farClipPlane = 1400f; cam.fieldOfView = 55f; cam.transform.position = new Vector3(0f, 3f, -20f);
        chase = cam.gameObject.AddComponent<ChaseCamera>(); Ui.Skin = Load<UiSkin>("Assets/UI/UiSkin.asset");
        var ui = new GameObject("UI"); ui.SetActive(false); ui.transform.SetParent(world.transform); hud = ui.AddComponent<Hud>(); hud.chaseCamera = chase; ui.SetActive(true);
        var g = new GameObject("Player") { layer = Layers.Player }; g.transform.SetParent(world.transform);
        var cc = g.AddComponent<CharacterController>(); cc.height = 1.76f; cc.radius = 0.27f; cc.center = new Vector3(0f, 0.9f, 0f); cc.stepOffset = 0.32f; cc.minMoveDistance = 0f;
        hero = g.AddComponent<PlayerOnFoot>();
        var p = new GameObject("Pilot"); p.SetActive(false); p.transform.SetParent(world.transform);
        pilot = p.AddComponent<JetPilot>(); pilot.hud = hud; pilot.player = hero; pilot.chase = chase; pilot.cam = cam; p.SetActive(true);
        said.Clear(); Toast.Show = said.Add;                                       // after the Hud, which takes it for itself
    }

    [TearDown]
    public void Clean()
    {
        GameInput.Touch.Release(); Toast.Show = null; Wanted.Set(0);
        if (world) Object.DestroyImmediate(world);
        foreach (var p in Object.FindObjectsByType<PlayerOnFoot>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        foreach (var p in Object.FindObjectsByType<Person>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (p) Object.DestroyImmediate(p.gameObject);
        foreach (var j in Object.FindObjectsByType<Jet>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (j) Object.DestroyImmediate(j.gameObject);
        Game.ShowMenu(null); Health.Restore(); Ui.Skin = null; Time.captureDeltaTime = 0f;
    }

    GameObject Box(string name, int layer, Vector3 at, Vector3 size)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube); g.name = name; g.layer = layer; g.transform.SetParent(world.transform); g.transform.localScale = size; g.transform.position = at; return g;
    }

    static IEnumerator Wait(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) yield return null; }
    IEnumerator Until(System.Func<bool> so, float most, string what, System.Action each = null)
    {
        took = 0f; while (!so()) { Assert.Less(took, most, what); each?.Invoke(); yield return null; took += Time.deltaTime; }
    }
    float took;

    /// The plane, and the hero beside it. from: metres to its right and ahead of its middle.
    IEnumerator Stand(string id, string who, Vector2 from, float yaw = 30f)
    {
        var model = Load<GameObject>($"Assets/Planes/Prefabs/{id}.prefab"); jet = Object.Instantiate(model, new Vector3(20f, model.GetComponent<Jet>().numbers.stand, 40f), Quaternion.Euler(0f, yaw, 0f), world.transform).GetComponent<Jet>();
        hero.person = Object.Instantiate(Load<GameObject>($"Assets/People/Prefabs/{who}.prefab")).GetComponent<Person>(); hero.person.transform.SetParent(hero.transform, false);
        Vector3 at = jet.transform.TransformPoint(new Vector3(from.x, 0f, from.y)); at.y = 0f; hero.BeginOnFoot(at, 0f); yield return Wait(0.3f);
    }

    static void Press() => GameInput.Touch.enterExit = true;
    Vector3 Here => jet.transform.InverseTransformPoint(hero.transform.position);
    bool Rides => hero.transform.parent == jet.transform;
    static bool Near(Vector3 a, Vector3 b, float d) => (a - b).magnitude < d;

    /// His head is in the picture.
    void Seen(string when)
    {
        Vector3 h = cam.transform.InverseTransformPoint(hero.person.head.position); float up = Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        Assert.Greater(h.z, 1f, $"{when}: he is behind the camera"); Assert.Less(Mathf.Abs(h.y / h.z), up * 0.98f, $"{when}: above or below the picture"); Assert.Less(Mathf.Abs(h.x / h.z), up * 1.75f, $"{when}: beside the picture");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator HeClimbsInAndTheRoofShutsOverHim([ValueSource(nameof(Jets))] string id)
    {
        yield return Stand(id, "bolta", new Vector2(-4.5f, 1f)); Assert.IsTrue(hud.CanEnterCar(), "no button beside the plane"); Assert.IsTrue(jet.roof.Shut);
        Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin"); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode); Assert.IsFalse(hud.CanEnterCar(), "the button stays there");
        Vector3 was = hero.transform.position; float top = -99f, moved = 0f; bool high = false;
        yield return Until(() => Game.Mode == PlayerMode.Flying, 12f, "he never sits in it", () =>
        {
            Vector3 at = hero.transform.position; moved = Mathf.Max(moved, (at - was).magnitude / Mathf.Max(0.001f, Time.deltaTime)); was = at; top = Mathf.Max(top, Here.y); high |= Here.y > -jet.numbers.stand + 0.6f;
            if (took > 0.2f) Seen($"{took:F1} s"); if (high) { Assert.AreEqual(1f, jet.roof.Open, 0.01f, "he climbs in through a shut roof"); Assert.IsTrue(jet.roof.Stands, "before the ladder stands"); }
        });
        Assert.IsTrue(high, "he never climbed"); Assert.Less(moved, 5.6f, "he jumps"); Assert.Less(took, 10f, "it takes too long");
        Assert.AreSame(jet, pilot.Now); Assert.IsTrue(jet.Flown); Assert.IsFalse(JetEntry.Playing); Assert.IsTrue(Rides, "he is not in the plane");
        Assert.IsTrue(Near(Here + Vector3.up * (hero.person.seatHip * hero.person.scale), jet.roof.roof.seat, 0.03f), $"he does not sit in the seat: {Here}"); Assert.AreEqual(PersonAction.Sit, hero.person.Action);
        Assert.Greater(Vector3.Dot(hero.transform.forward, jet.transform.forward), 0.99f, "he looks the wrong way");
        Assert.IsTrue(said.Contains(jet.title)); yield return Until(() => jet.roof.Shut, 2.2f, "the roof stays open"); Assert.AreEqual(id == "f35", jet.roof.steps.Length > 0, "a ladder"); foreach (var s in jet.roof.steps) Assert.IsFalse(s.gameObject.activeSelf, "the ladder stays out");
        yield return Wait(2f); Assert.Less(Vector3.Dot(cam.transform.position - jet.transform.position, jet.transform.forward), -jet.length * 0.8f, "the view is not behind the plane"); Assert.AreEqual(0f, jet.Flight.Speed, 0.01f);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator HeClimbsOutAndTheRoofShutsWhenHeLeaves([ValueSource(nameof(Jets))] string id)
    {
        yield return Stand(id, "aziza", new Vector2(-4.5f, 1f)); pilot.Sit(jet); yield return Wait(1f); Assert.AreEqual(PlayerMode.Flying, Game.Mode); Assert.IsTrue(Rides);
        Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin"); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode); Assert.IsFalse(jet.Flown); Assert.IsNull(pilot.Now);
        float low = 99f; yield return Until(() => !JetEntry.Playing, 9f, "he never gets out", () => { low = Mathf.Min(low, Here.y); if (jet.roof.Open < 0.5f) Assert.Less((Here - jet.roof.roof.seat).magnitude, 0.6f, "he leaves the seat through the glass"); Seen($"{took:F1} s"); });
        Assert.AreEqual(PlayerOnFoot.State.Walking, hero.Now); Assert.AreEqual(0f, hero.transform.position.y, 0.1f, "he does not stand on the ground"); Assert.Greater(low, -jet.numbers.stand - 0.06f, "he sank into the ground");
        Assert.That(new Vector2(Here.x, Here.z - jet.roof.ladder.foot.z).magnitude, Is.InRange(0.8f, 2.4f), "he is not below the cockpit");
        yield return Wait(1.5f); Assert.IsTrue(jet.roof.Opens, "the roof shuts while he stands there"); Assert.IsTrue(hud.CanEnterCar(), "he cannot get in again"); Assert.AreEqual(1400f, cam.farClipPlane, 0.1f);
        hero.BeginOnFoot(jet.transform.position - Vector3.up * jet.numbers.stand - jet.transform.right * 16f, 0f); yield return Until(() => jet.roof.Shut, 3f, "the roof stays open behind him");
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator FromEverySideHeFindsTheLadder([Values("j10", "f35")] string id)
    {
        float half = 8f;
        foreach (var from in new[] { new Vector2(4f, 2f), new Vector2(-1f, -half - 2f), new Vector2(-4.9f, -3f), new Vector2(1f, half + 2.5f) })
        {
            yield return Stand(id, "bolta", from); Press(); yield return Until(() => JetEntry.Playing, 0.3f, $"no scene from {from}");
            yield return Until(() => Game.Mode == PlayerMode.Flying, 14f, $"he never sits in it, from {from}", () =>
            {
                Vector3 l = Here; if (l.y > -jet.numbers.stand + 0.3f) return;
                foreach (var c in jet.solids)
                {
                    if (!(c is BoxCollider b) || b.center.y - b.size.y * 0.5f > 1.7f - jet.numbers.stand) continue;
                    float back = b.center.z - b.size.z * 0.5f, front = b.center.z + b.size.z * 0.5f; var foot = jet.roof.ladder.foot; if (Mathf.Abs(foot.x - b.center.x) < b.size.x * 0.5f) front = Mathf.Min(front, foot.z - 0.3f);
                    Assert.Greater(Mathf.Max(Mathf.Abs(l.x - b.center.x) - b.size.x * 0.5f, back - l.z, l.z - front), 0.05f, $"he walks through the plane at {l.ToString("F2")}, from {from.ToString("F1")}");
                }
            });
            hero.BeginOnFoot(Vector3.zero, 0f); yield return null; Object.Destroy(jet.gameObject); Object.Destroy(hero.person.gameObject); yield return Wait(0.2f);
        }
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator WhoIsInAHurryIsInAtOnce()
    {
        yield return Stand("f22", "bolta", new Vector2(-4.5f, 1f)); Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin"); yield return Wait(0.5f);
        JetEntry.Hurry(); yield return Until(() => Game.Mode == PlayerMode.Flying, 1f, "the button does nothing"); Assert.IsTrue(jet.roof.Shut, "the roof is still open"); Assert.IsTrue(Rides); yield return Wait(0.6f);
        Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin"); yield return Wait(0.5f); JetEntry.Hurry(); yield return Until(() => !JetEntry.Playing, 1f, "the button does nothing on the way out");
        Assert.AreEqual(PlayerOnFoot.State.Walking, hero.Now); Assert.AreEqual(0f, hero.transform.position.y, 0.1f);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator WithThePoliceBehindHimHeDoesNotClimb()
    {
        yield return Stand("su57", "bolta", new Vector2(-3.5f, 2f)); Wanted.Set(2); Press(); yield return Until(() => Game.Mode == PlayerMode.Flying, 0.3f, "he cannot flee"); Assert.IsFalse(JetEntry.Playing); Assert.IsTrue(jet.roof.Shut); Assert.IsTrue(Rides);
        yield return Wait(0.5f); Press(); yield return Until(() => Game.Mode == PlayerMode.OnFoot, 0.3f, "he cannot get out"); Assert.IsFalse(JetEntry.Playing); Assert.AreEqual(PlayerOnFoot.State.Walking, hero.Now); Assert.That(jet.Away(hero.transform.position), Is.InRange(1.5f, 6f));
    }

    /// A wall where he would stand, or right beside the cockpit: the short way.
    [UnityTest, Timeout(300000)]
    public IEnumerator WithoutRoomForTheLadderHeGetsInTheShortWay()
    {
        yield return Stand("f22", "bolta", new Vector2(-3.5f, -2f)); Vector3 foot = jet.transform.TransformPoint(new Vector3(jet.roof.ladder.foot.x - 0.5f, 0f, jet.roof.ladder.foot.z)); foot.y = 1.5f; Box("Wall", Layers.Building, foot, new Vector3(1f, 3f, 1f)); yield return null;
        Press(); yield return Until(() => Game.Mode == PlayerMode.Flying, 0.3f, "he cannot get in"); Assert.IsFalse(JetEntry.Playing); Assert.IsTrue(Rides); Assert.IsTrue(jet.roof.Shut);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator WhoIsKnockedOutOnTheLadderLiesOnTheGround()
    {
        yield return Stand("j10", "bolta", new Vector2(-4.5f, 2f)); Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin");
        yield return Until(() => hero.transform.position.y > 1f, 9f, "he never climbs"); Health.Hurt(1000f); yield return Until(() => !JetEntry.Playing, 0.3f, "the scene goes on"); yield return Wait(0.3f);
        Assert.AreEqual(0f, hero.transform.position.y, 0.1f, "he hangs in the air"); Assert.AreNotEqual(PlayerMode.Flying, Game.Mode); Assert.IsNull(pilot.Now);
    }

    /// Through the pilot's own eyes: his hands lie on stick and lever, but his own head is not in the way.
    [UnityTest, Timeout(300000)]
    public IEnumerator InsideTheCockpitHisHeadIsNotInTheWay()
    {
        yield return Stand("f22", "bolta", new Vector2(-4.5f, 1f)); pilot.Sit(jet); yield return Wait(0.3f); Assert.IsTrue(Shown, "he is not seen in his plane");
        GameInput.Touch.camera = true; yield return null; yield return null; Assert.IsTrue(Shown, "not from far"); GameInput.Touch.camera = true; yield return null; yield return null; Assert.IsTrue(Shown, "his hands are missing"); Assert.IsFalse(hero.person.HeadShown, "his own head is in the way");
        GameInput.Touch.camera = true; yield return null; yield return null; Assert.IsTrue(Shown && hero.person.HeadShown, "he stays hidden"); Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin"); Assert.IsTrue(Shown);
    }

    [UnityTest, Timeout(300000)]
    public IEnumerator WhoClimbsOutHasHisHeadAgain()
    {
        yield return Stand("f22", "bolta", new Vector2(-4.5f, 1f)); pilot.Sit(jet); yield return Wait(0.3f); for (int i = 0; i < 2; i++) { GameInput.Touch.camera = true; yield return null; yield return null; }
        Assert.IsFalse(hero.person.HeadShown); Press(); yield return Until(() => JetEntry.Playing, 0.3f, "the scene does not begin"); yield return null; Assert.IsTrue(Shown && hero.person.HeadShown, "he climbs out without a head");
    }
    bool Shown => hero.person.Visible;
}
