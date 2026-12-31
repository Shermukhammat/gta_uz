using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Pictures of the cars in the Showroom from the game's cameras.
///   Tools/unity.ps1 -Method CarShots.Run -NoQuit -Extra '-shots','C:\...\cars.json'
/// { "out":"C:/.../shots", "width":1200, "height":600, "quality":0, "shots":[ { "car":"nexia2", "view":"chase", "paint":[.86,.87,.86], "lamps":0, "lod":-1, "plate":"01A274KB", "dust":0.2 } ] }
/// "taken": true shows the car after the player took it from its driver. "hits": [ { "at":[0,0.6,3], "into":[0,0,-1], "kmh":60 } ] crashes it
/// before the picture, "blow": true throws every part off, "wait" is the time until the parts lie still.
public static class CarShots
{
    [Serializable] class Shot { public string car = "nexia2", view = "chase", name = ""; public float[] paint; public int lamps = 0, lod = -1; public string plate = "01A274KB"; public float dust = 0.2f; public float[] pos, look; public float fov = 0f; public float door = 0f, steer = 0f, bump = 0f, turn = 0f, wait = 3f; public bool taken, blow; public CrashedCar.Knock[] hits; }
    [Serializable] class Job { public string scene = "Assets/Scenes/Showroom.unity", @out = "Shots"; public int width = 1200, height = 600, quality = 0; public Shot[] shots; }

    /// Prefabs, showroom and pictures in one start of Unity.
    public static void BuildAndShoot() { ShowroomBuilder.BuildEverything(); Run(); }

    static Job job; static int frames;

    /// Needs -NoQuit: reflection probes only reach the renderers after a few editor frames, until then every
    /// reflection is black.
    public static void Run()
    {
        var a = Environment.GetCommandLineArgs(); int k = Array.IndexOf(a, "-shots");
        job = JsonUtility.FromJson<Job>(File.ReadAllText(a[k + 1]));
        EditorSceneManager.OpenScene(job.scene, OpenSceneMode.Single);
        QualitySettings.SetQualityLevel(job.quality, true); DynamicGI.UpdateEnvironment(); Directory.CreateDirectory(job.@out);
        frames = 0; EditorApplication.update += Tick;
    }

    static void Tick()
    {
        EditorApplication.QueuePlayerLoopUpdate();
        if (++frames < 8) return;
        EditorApplication.update -= Tick;
        int code = 0;
        try { Shoot(); } catch (Exception e) { Debug.LogException(e); code = 1; }
        EditorApplication.Exit(code);
    }

    static void Shoot()
    {
        var rigs = UnityEngine.Object.FindObjectsByType<CarRig>(FindObjectsSortMode.None);
        var go = new GameObject("ShotCam") { hideFlags = HideFlags.HideAndDontSave }; var cam = go.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f; cam.farClipPlane = 900f; go.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        foreach (var s in job.shots)
        {
            var rig = rigs.FirstOrDefault(r => r.name == s.car);
            if (!rig) { Debug.LogError("[Cars] no car " + s.car); continue; }
            if (s.taken) TakenCar.Take(rig.GetComponent<CarController>());                // like in the game: the level is chosen by distance
            rig.lod.ForceLOD(s.lod);
            rig.SetLamps(Lamps.None); rig.SetPaint(s.paint != null && s.paint.Length > 2 ? new Color(s.paint[0], s.paint[1], s.paint[2]) : new Color(0.86f, 0.87f, 0.86f)); rig.SetLamps((Lamps)s.lamps);
            rig.GetComponent<CarLook>().Set(s.plate, s.dust);
            CarDamage hurt = s.blow || s.hits != null && s.hits.Length > 0 ? CrashedCar.Crash(rig.GetComponent<CarController>(), s.hits, s.wait, s.blow) : null;
            if (!hurt) rig.SetDoor(s.door);
            rig.TurnSteeringWheel(s.steer * 14f); rig.SetInside(s.view.StartsWith("eye"));
            for (int q = 0; q < 4; q++) rig.PoseWheel(q, s.bump, q < 2 ? s.steer : 0f, s.turn);
            var b = rig.bounds; float half = b.size.z * 0.5f, h = b.size.y, w = b.size.x * 0.5f; Vector3 mid = new Vector3(0, h * 0.46f, b.center.z), p, l; float f;
            switch (s.view)
            {
                case "chase": p = new Vector3(0, Mathf.Max(1.45f, h * 1.05f), b.min.z - 4f); l = new Vector3(0, h * 0.62f, 1f); f = 58; break;
                case "front34": p = new Vector3(-w - 1.9f, 1.35f, b.max.z + 2.2f); l = mid + new Vector3(0.05f, 0, half * 0.25f); f = 38; break;
                case "front34r": p = new Vector3(w + 1.9f, 1.35f, b.max.z + 2.2f); l = mid + new Vector3(-0.05f, 0, half * 0.25f); f = 38; break;
                case "rear34": p = new Vector3(-w - 1.9f, 1.45f, b.min.z - 2.2f); l = mid + new Vector3(0.05f, 0, -half * 0.25f); f = 38; break;
                case "side": p = new Vector3(-w - 6.2f, 0.95f, b.center.z); l = mid; f = 27; break;
                case "front": p = new Vector3(0, 0.95f, b.max.z + 3.6f); l = mid + Vector3.forward * half; f = 32; break;
                case "rear": p = new Vector3(0, 1.05f, b.min.z - 3.6f); l = mid - Vector3.forward * half; f = 32; break;
                case "wheel": var c = rig.wheels[0].localPosition; p = c + new Vector3(-1.05f, 0.30f, 0.75f); l = c + new Vector3(0.1f, 0.10f, -0.05f); f = 46; break;
                case "lamp": p = new Vector3(-w - 0.55f, 0.95f, b.max.z + 1.0f); l = new Vector3(-w * 0.55f, h * 0.44f, b.max.z - 0.15f); f = 42; break;
                case "tail": p = new Vector3(-w - 0.55f, 1.05f, b.min.z - 1.0f); l = new Vector3(-w * 0.45f, h * 0.52f, b.min.z + 0.15f); f = 42; break;
                case "cabin": p = new Vector3(-w - 1.1f, h + 0.05f, b.center.z + 1.6f); l = new Vector3(0, h * 0.62f, b.center.z - 0.1f); f = 45; break;
                case "eye": p = rig.driverEye; l = p + new Vector3(0.05f, -0.20f, 1f); f = 62; break;
                case "eyeright": p = rig.driverEye; l = p + new Vector3(1f, -0.32f, 0.75f); f = 62; break;
                case "eyeleft": p = rig.driverEye; l = p + new Vector3(-1f, -0.35f, 0.65f); f = 62; break;
                case "eyeback": p = rig.driverEye + new Vector3(0.36f, 0.02f, 0.45f); l = p + new Vector3(0f, -0.28f, -1f); f = 70; break;
                case "door": p = new Vector3(-w - 1.7f, 1.45f, rig.driverEye.z - 1.35f); l = new Vector3(-0.42f, h * 0.55f, rig.driverEye.z + 0.25f); f = 46; break;
                case "doorfront": p = new Vector3(-w - 1.5f, 1.5f, rig.driverEye.z + 2.2f); l = new Vector3(-0.5f, h * 0.5f, rig.driverEye.z); f = 46; break;
                case "far": p = new Vector3(-9f, 3f, -20f); l = mid; f = 20; break;
                default: p = new Vector3(s.pos[0], s.pos[1], s.pos[2]); l = new Vector3(s.look[0], s.look[1], s.look[2]); f = 45; break;
            }
            if (s.pos != null && s.pos.Length > 2 && s.view != "") { }
            cam.fieldOfView = s.fov > 0 ? s.fov : f;
            go.transform.position = rig.transform.TransformPoint(p); go.transform.LookAt(rig.transform.TransformPoint(l));
            ShotTool.Capture(cam, job.width, job.height, Path.Combine(job.@out, (s.name != "" ? s.name : s.car + "_" + s.view) + ".png"));
            if (hurt) { hurt.Repair(); CarDebris.Sweep(); }
            rig.lod.ForceLOD(-1); rig.SetDoor(0f); rig.TurnSteeringWheel(0f); rig.SetInside(false);
            for (int q = 0; q < 4; q++) rig.PoseWheel(q, 0f, 0f, 0f);
        }
        UnityEngine.Object.DestroyImmediate(go);
        Debug.Log($"[Cars] {job.shots.Length} pictures in {job.@out}");
    }
}
