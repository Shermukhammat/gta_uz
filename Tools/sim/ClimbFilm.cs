// sim.sh climb <folder> [jet=j10] [who=bolta] [every=0.25] [way=table|in|out|lift|eject] [from=left|right|tail|nose|far] [view=Near|Far|Seat] [hurry=seconds]
// The hero gets into a fighter or out of it, with the real plane numbers, people and the game's own camera, without pictures: writes film.json for
// Tools/pose/jet.py, which draws it with the real shaders. table = only the poses of JetClimb, nothing of the scene. lift = the F-35 goes straight up, moves, comes down.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

public static class ClimbFilm
{
    static string N(float x) => x.ToString("0.#####", CultureInfo.InvariantCulture);
    static string V(Vector3 v) => $"[{N(v.x)},{N(v.y)},{N(v.z)}]";
    static string M(Matrix4x4 m) => "[" + string.Join(",", new[] { m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23 }.Select(N)) + "]";

    /// Reads the input before everybody else, as GameRoot does.
    [DefaultExecutionOrder(-1000)]
    class Reader : MonoBehaviour { void Update() => GameInput.Poll(); }

    public static int Run(string[] a)
    {
        string folder = a[0]; Directory.CreateDirectory(folder); var o = a.Skip(1).ToDictionary(x => x.Split('=')[0], x => x.Substring(x.IndexOf('=') + 1)); string Get(string k, string d) => o.TryGetValue(k, out var v) ? v : d;
        string id = Get("jet", "j10"), who = Get("who", "bolta"), way = Get("way", "table"); float every = float.Parse(Get("every", "0.25"), CultureInfo.InvariantCulture);
        Play.Enter(); Time.captureDeltaTime = 1f / 30f; var json = new StringBuilder($"{{\"jet\":\"{id}\",\"who\":\"{who}\",\"frames\":["); int shots = 0; bool good = true;
        void Shot(float t, string say, Jet j, Person p, Camera cam)
        {
            if (shots++ > 0) json.Append(",\n"); json.Append($"{{\"t\":{N(t)},\"say\":\"{say}\",\"plane\":{M(j.transform.localToWorldMatrix)},\"lid\":{M(j.roof.lid.localToWorldMatrix)},\"steps\":[{string.Join(",", j.roof.steps.Where(x => x.gameObject.activeSelf).Select(x => M(x.localToWorldMatrix)))}]{(j.roof.door ? ",\"door\":" + M(j.roof.door.localToWorldMatrix) : "")}{(j.lift ? ",\"lift\":[" + string.Join(",", j.lift.joints.Append(j.lift.fan).Select(x => M(x.localToWorldMatrix))) + "]" : "")}");
            foreach (var m in UnityEngine.Object.FindObjectsByType<Marker>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) json.Append($",\"{m.name}\":{V(m.transform.position)}");
            foreach (var n in new[] { "Parachute", "Seat" }) foreach (var f in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (f.name == n && f.sharedMesh) json.Append($",\"{n}\":{M(f.transform.localToWorldMatrix)}");
            if (cam) json.Append($",\"eye\":{V(cam.transform.position)},\"at\":{V(cam.transform.position + cam.transform.forward)},\"fov\":{N(cam.fieldOfView)}");
            json.Append($",\"bones\":[{(p && p.seen ? string.Join(",", p.bones.Select(x => M(x.localToWorldMatrix))) : "")}]}}");
        }
        var jet = UnityEngine.Object.Instantiate((GameObject)Assets.Load($"Assets/Planes/Prefabs/{id}.prefab", typeof(GameObject))).GetComponent<Jet>(); jet.transform.position = Vector3.up * jet.numbers.stand; jet.gameObject.SetActive(true);
        if (way == "table")
        {
            var p = Bones.Make(who); var w = new JetClimb(jet.roof, p.scale, p.seatHip); var body = new ClimbBody(p); Play.Frame(); jet.roof.Put(true, true); jet.transform.SetPositionAndRotation(Vector3.up * jet.numbers.stand, Quaternion.identity); string[] names = { "left foot", "right foot", "left hand", "right hand" };
            bool sat = false; float since = 0f;
            for (float t = 0f; t <= w.time + 0.01f; t += Time.captureDeltaTime)
            {
                bool sits = w.SitsIn(t); if (sits != sat || t == 0f) { p.Do(sits ? PersonAction.Sit : PersonAction.Idle, 0f); sat = sits; since = t; } p.clock = t - since; Bones.Pose(p);
                var q = w.At(t); p.transform.SetPositionAndRotation(jet.transform.TransformPoint(q.root), jet.transform.rotation * Quaternion.Euler(0f, q.yaw, 0f)); body.Show(jet.transform, q);
                string far = string.Join(", ", names.Select((n, i) => (n, body.off[i])).Where(x => x.Item2 > 0.03f).Select(x => $"{x.n} {x.Item2 * 100f:F0} cm")); if (far != "") Console.WriteLine($"{t,6:F2} ({t - w.climb,5:F2})  {far}");
                if (t >= shots * every - 0.01f) Shot(t, far, jet, p, null);
            }
            Console.WriteLine($"{id} {who}: up {w.climb:F2} s, then {w.time - w.climb:F2} s");
        }
        else
        {
            Ui.Skin = ScreenPages.Skin(); var said = new List<string>(); Health.Restore(); Wanted.Set(0); var world = new GameObject("World"); world.AddComponent<Reader>();
            var floor = new GameObject("Floor") { layer = Layers.Ground }; floor.AddComponent<BoxCollider>().size = new Vector3(4000f, 1f, 4000f); floor.transform.position = Vector3.down * 0.5f;
            var cam = new GameObject("Camera") { tag = "MainCamera" }.AddComponent<Camera>(); Camera.main = cam; cam.farClipPlane = 1400f; cam.fieldOfView = 55f; var chase = cam.gameObject.AddComponent<ChaseCamera>();
            var ui = new GameObject("UI"); ui.SetActive(false); var hud = ui.AddComponent<Hud>(); hud.chaseCamera = chase; ui.SetActive(true);
            var g = new GameObject("Player"); var hero = g.AddComponent<PlayerOnFoot>(); hero.person = Bones.Make(who); hero.person.transform.SetParent(g.transform, false);
            var h = new GameObject("Pilot"); h.SetActive(false); var pilot = h.AddComponent<JetPilot>(); pilot.hud = hud; pilot.player = hero; pilot.chase = chase; pilot.cam = cam; pilot.cloth = new Material(Shader.Find("Sprites/Default")); h.SetActive(true); Toast.Show = said.Add;
            Game.ModeChanged += Walks; void Walks(PlayerMode m) { if (m == PlayerMode.OnFoot) chase.Follow(g.transform, true); }
            float side = jet.length * 0.5f; var from = Get("from", "left") switch { "right" => new Vector3(4f, 0f, 2f), "tail" => new Vector3(-1f, 0f, -side - 3f), "nose" => new Vector3(1f, 0f, side + 2f), "far" => new Vector3(-9f, 0f, 9f), _ => new Vector3(-4.5f, 0f, 1f) };
            hero.BeginOnFoot(from, Quaternion.LookRotation(-from).eulerAngles.y); float t0 = Time.time, next = 0f, hurry = float.Parse(Get("hurry", "99"), CultureInfo.InvariantCulture);
            void Step(string say) { if (Time.time - t0 > hurry) { hurry = 99f; JetEntry.Hurry(); } Play.Frame(); if (Time.time - t0 >= next - 0.01f) { next += every; Shot(Time.time - t0, say, jet, hero.person, cam); } }
            bool Until(Func<bool> so, float most, string say) { for (float t = 0f; !so(); t += Time.captureDeltaTime) { if (t > most || Play.Broken != null) { Console.WriteLine($"{Time.time - t0,7:F2}  never: {say}"); return good = false; } Step(say); } Console.WriteLine($"{Time.time - t0,7:F2}  {say}"); return true; }
            void Then(float s, string say) { float end = Time.time + s; Until(() => Time.time >= end, s + 1f, say); }
            if (Enum.TryParse<JetCamera.View>(Get("view", ""), out var view)) cam.GetComponent<JetCamera>().view = view;
            if (way == "in")
            {
                Then(0.6f, "stands there"); GameInput.Touch.enterExit = true;
                if (Until(() => JetEntry.Playing, 0.5f, "the scene begins") && Until(() => jet.roof.Opens, 0.5f, "roof and ladder move")) { Until(() => Game.Mode == PlayerMode.Flying, 15f, "goes there and climbs in"); Until(() => jet.roof.Shut, 4f, "the roof shuts"); Then(1f, "at the controls"); }
            }
            else if (way == "eject")
            {
                foreach (var (n, m) in new[] { ("Parachute", JetEject.Dome()), ("Seat", JetEject.Chair()) }) File.WriteAllText($"{folder}/{n}.json", $"{{\"p\":[{string.Join(",", m.vertices.Select(V))}],\"n\":[{string.Join(",", m.normals.Select(V))}],\"c\":[{string.Join(",", m.colors32.Select(c => $"[{c.r},{c.g},{c.b}]"))}],\"t\":[{string.Join(",", m.triangles)}]}}");
                while (Time.time < 0.3f) Play.Frame(); pilot.Sit(jet); jet.Flight.Place(Vector3.up * 120f, 0f); jet.Flight.grounded = false; jet.Flight.velocity = jet.Flight.Forward * jet.numbers.cruise * 0.9f; GameInput.Touch.throttle = 0.7f; for (int i = 0; i < 20; i++) Play.Frame(); t0 = Time.time; Then(0.3f, "flies"); pilot.Eject();
                Until(() => pilot.Seat.Way.Open >= 1f, 5f, "the parachute is open"); Then(2f, "hangs"); GameInput.Touch.move = new Vector2(1f, 0.3f); Then(4f, "steers"); GameInput.Touch.move = Vector2.zero; Until(() => !pilot.Seat.Hangs, 80f, "comes down"); Then(3f, "stands");
            }
            else if (way == "lift")
            {
                while (Time.time < 0.3f) Play.Frame(); pilot.Sit(jet); for (int i = 0; i < 40; i++) Play.Frame(); t0 = Time.time; Then(0.2f, "on its wheels"); pilot.Vertical(); Until(() => jet.Flight.Jets >= 1f, 5f, "the doors open");
                GameInput.Touch.throttle = 1f; Until(() => jet.Height > 16f, 9f, "goes up"); GameInput.Touch.throttle = 0f; Then(1.5f, "stays there"); GameInput.Touch.move = new Vector2(0.4f, 1f); Then(2f, "moves"); GameInput.Touch.move = Vector2.zero; Then(1.5f, "stops");
                pilot.Land(); Until(() => jet.Flight.grounded, 20f, "comes down"); Then(0.5f, "stands"); pilot.Vertical(); Then(2.8f, "shuts");
            }
            else
            {
                while (Time.time < 0.3f) Play.Frame(); pilot.Sit(jet); for (int i = 0; i < 20; i++) Play.Frame(); t0 = Time.time; Then(0.6f, "sits in it"); GameInput.Touch.enterExit = true;
                if (Until(() => JetEntry.Playing, 0.5f, "the scene begins")) { Until(() => !JetEntry.Playing, 10f, "climbs out"); Then(1.2f, "stands there"); hero.Put(g.transform.position + new Vector3(-6.5f, 0f, 2f), g.transform.rotation); Until(() => jet.roof.Shut, 5f, "goes away"); }
            }
            Console.WriteLine($"{id} {who}: {Time.time - t0:F2} s, said: {string.Join(" | ", said)}"); Game.ModeChanged -= Walks; Toast.Show = null;
        }
        json.Append("]}"); File.WriteAllText(folder + "/film.json", json.ToString());
        foreach (var l in Debug.lines) if (l.StartsWith("error") || l.StartsWith("exception")) Console.WriteLine("  " + l);
        if (Play.Broken != null) { Console.WriteLine(Play.Broken); good = false; } Play.Leave(); return good ? 0 : 1;
    }
}
