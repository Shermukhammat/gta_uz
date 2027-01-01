// sim.sh film <job.json>: a film of the planes (Tools/ci/{planes,climb}.json, keys as in PlayCapture) without pictures. Says what the plane does at every shot, so that the
// times in the file fit before the slow build machine draws it.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEngine;

public static class Film
{
    [Serializable] public class Key { public float t, throttle, brake, moveX, moveY; public bool run, handbrake; public string press = ""; }
    [Serializable] public class Job { public float seconds = 10f, step = 1f / 30f; public Key[] keys; public float[] shots; }

    /// Every plane where AirfieldBuilder puts it, on flat ground.
    static readonly (string id, float x, float z, float yaw)[] Stands = { ("uzairways", 75f, -1188f, 0f), ("b787", 152f, -1188f, 0f), ("uzairways", 255f, -1188f, 0f), ("b787", 332f, -1188f, 0f), ("j10", 1286f, 64f, 90f), ("su57", 1286f, 106f, 90f), ("f22", 1286f, 214f, 90f), ("f35", 1286f, 256f, 90f) };

    public static int Run(string[] a)
    {
        var job = JsonUtility.FromJson<Job>(File.ReadAllText(a[0])); Play.Enter(); Time.captureDeltaTime = job.step; Ui.Skin = ScreenPages.Skin();
        var ground = new GameObject("Ground") { layer = 6 }; var box = ground.AddComponent<BoxCollider>(); box.size = new Vector3(9000f, 2f, 9000f); ground.transform.position = new Vector3(0f, -1f, 0f);
        var cam = new GameObject("Camera").AddComponent<Camera>(); Camera.main = cam; var chase = cam.gameObject.AddComponent<ChaseCamera>(); cam.farClipPlane = 1400f;
        foreach (var (t, x0, z0, x1, z1, half) in new[] { ("Aeroport", -350f, -1320f, 750f, -1320f, 22.5f), ("Harbiy baza", 1420f, -390f, 1420f, 710f, 22.5f), ("Angar", -1237f, 0f, -1237f, 900f, 15f) })
        { var r = new GameObject("Runway").AddComponent<Runway>(); r.title = t; r.a = new Vector3(x0, 0f, z0); r.b = new Vector3(x1, 0f, z1); r.half = half; }
        var jets = new List<Jet>();
        foreach (var (id, x, z, yaw) in Stands)
        {
            var model = (GameObject)Assets.Load($"Assets/Planes/Prefabs/{id}.prefab", typeof(GameObject)); var kind = model.GetComponent<Jet>();
            var j = UnityEngine.Object.Instantiate(model, new Vector3(x, kind.numbers.stand, z), Quaternion.Euler(0f, yaw, 0f)).GetComponent<Jet>(); j.gameObject.SetActive(true); jets.Add(j);
            if (kind.numbers.heavy) { j.towed = true; j.start = new Vector3(-312f, 0f, -1320f); j.startYaw = 90f; }
        }
        var ui = new GameObject("UI"); ui.SetActive(false); var hud = ui.AddComponent<Hud>(); hud.chaseCamera = chase; ui.SetActive(true);
        var hero = new GameObject("Hero"); var walker = hero.AddComponent<PlayerOnFoot>(); var g = new GameObject("Pilot"); g.SetActive(false); var p = g.AddComponent<JetPilot>(); p.hud = hud; p.chase = chase; p.cam = cam; p.player = walker; g.SetActive(true);
        Toast.Show = s => Console.WriteLine($"{Time.time,7:F1}      \"{s}\""); void Body(string who) { if (walker.person) UnityEngine.Object.Destroy(walker.person.gameObject); walker.person = Bones.Make(who); walker.person.transform.SetParent(hero.transform, false); } Body("bolta"); walker.BeginOnFoot(new Vector3(0f, 0f, 0f), 0f);
        int next = 0, shot = 0; var now = new Key(); float t0 = Time.time; GameInput.Scripted = null; float said = -9f;
        while (Time.time - t0 < job.seconds && Play.Broken == null)
        {
            float t = Time.time - t0;
            while (next < job.keys.Length && job.keys[next].t <= t) { now = job.keys[next++]; if (now.press != "") { Console.WriteLine($"{t,7:F1}   {now.press}"); if (now.press == "bolta" || now.press == "aziza") Body(now.press); else Do(now.press, jets, walker, p); } }
            GameInput.Touch.throttle = now.throttle; GameInput.Touch.brake = now.brake; GameInput.Touch.run = now.run; GameInput.Touch.handbrake = now.handbrake; GameInput.Touch.move = new Vector2(now.moveX, now.moveY); GameInput.Poll();
            Play.Frame();
            bool take = shot < job.shots.Length && t >= job.shots[shot]; if (take) shot++;
            if (take || a.Length > 1 && t - said >= 1f)
            {
                said = t; var j = p.Now; Console.WriteLine(!j ? $"{t,7:F1} {(take ? "##" : "  ")} {Game.Mode} {walker.transform.position.ToString("F1")}{(JetEntry.Playing ? " gets in or out" : "")} {string.Join(" ", jets.Where(x => x.roof && (x.roof.Open > 0f || x.roof.Down > 0f)).Select(x => $"{x.id} roof {x.roof.Open:F2} ladder {x.roof.Down:F2}"))}"
                    : $"{t,7:F1} {(take ? "##" : "  ")} {j.id,-9} {j.transform.position:F0} up {j.Height:F0} m {j.Flight.Speed * 3.6f:F0} km/h gas {j.Flight.Power:F2}{(j.Flight.Burner > 0.1f ? "+" : "")} wheels {(j.gear ? j.gear.K : 0f):F2}{(j.Flight.grounded ? " on the ground" : "")} bank {j.Flight.bank:F0} pitch {j.Flight.pitch:F0}{(p.Auto != null ? $" auto {p.Auto.Now} {p.Auto.Left:F0} m" : "")}{(j.Broken ? " BROKEN" : "")}");
            }
        }
        foreach (var l in Debug.lines) if (l.StartsWith("error") || l.StartsWith("exception")) Console.WriteLine("  " + l);
        if (Play.Broken != null) Console.WriteLine(Play.Broken); int bad = Play.Broken != null ? 1 : 0; Play.Leave(); return bad;
    }

    static void Do(string press, List<Jet> jets, PlayerOnFoot walker, JetPilot p)
    {
        var w = press.Split('_'); float N(int i) => float.Parse(w[i], CultureInfo.InvariantCulture);
        void Put(Vector3 at, float yaw) { var f = p.Now.Flight; f.Place(at, yaw); p.Now.transform.SetPositionAndRotation(f.position, f.Rotation); }
        switch (w[0])
        {
            case "enterExit": GameInput.Touch.enterExit = true; break;
            case "camera": GameInput.Touch.camera = true; break;
            case "jet": foreach (var j in jets) if (j.id == w[1]) walker.BeginOnFoot(j.transform.position - j.transform.right * 3.6f + j.transform.forward * 4f - Vector3.up * j.numbers.stand, j.transform.eulerAngles.y + 90f); break;
            case "runway": Put(new Vector3(1420f, 0f, -360f), 0f); break;
            case "fly": Put(new Vector3(N(1), N(2), N(3)), N(4)); p.Now.Flight.grounded = false; p.Now.Flight.velocity = p.Now.Flight.Forward * (N(5) / 3.6f); break;
            case "press": foreach (var b in UnityEngine.Object.FindObjectsByType<TapButton>(FindObjectsSortMode.None)) if (b.gameObject.activeInHierarchy && b.label && b.label.text.StartsWith(press.Substring(6))) { b.Tapped?.Invoke(); return; } Console.WriteLine("     no such button: " + press); break;
        }
    }
}
