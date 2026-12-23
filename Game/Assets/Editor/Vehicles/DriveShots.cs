using System;
using System.IO;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Drives the test car by script without play mode and takes pictures from any side at exact moments:
///   Tools/unity.ps1 -Method DriveShots.Run -Extra '-drive','C:\...\drive.json'
/// drive.json: { "out":"C:/.../shots", "keys":[ { "t":0, "gas":1, "steer":0, "brake":0, "hand":false } ], "startKmh":0,
///               "pos":[0,0,0], "yaw":0, "shots":[ { "t":2, "name":"side", "from":[7,1,0], "look":[0,0.6,0], "fov":35 } ] }
/// "from" and "look" are metres from the car, turned with its heading. With "view":"Driver" (Near, Far, Bonnet) in the job the
/// pictures come from the game camera instead, and "swipe":[-90,0] in a shot turns the view first (degrees right, up).
public static class DriveShots
{
    [Serializable] class Key { public float t, gas, brake, steer; public bool hand; }
    [Serializable] class Shot { public float t; public string name = "shot"; public float[] from = { 7f, 1f, 0f }; public float[] look = { 0f, 0.6f, 0f }; public float[] swipe = { 0f, 0f }; public float fov = 35f; }
    [Serializable] class Job { public string @out = "Shots"; public string view = ""; public float startKmh; public float[] pos = { 0f, 0f, 0f }; public float yaw; public Key[] keys = new Key[0]; public Shot[] shots = new Shot[0]; public int width = 1200, height = 540; }

    static Vector3 V(float[] f) => new Vector3(f[0], f[1], f[2]);

    public static void Run()
    {
        var args = Environment.GetCommandLineArgs();
        var job = JsonUtility.FromJson<Job>(File.ReadAllText(args[Array.IndexOf(args, "-drive") + 1]));
        Directory.CreateDirectory(job.@out);
        EditorSceneManager.OpenScene(DriveFeelScene.ScenePath, OpenSceneMode.Single);
        QualitySettings.SetQualityLevel(0, true);
        DynamicGI.UpdateEnvironment();
        Physics.simulationMode = SimulationMode.Script;
        Physics.SyncTransforms();

        var car = UnityEngine.Object.FindAnyObjectByType<TestDrive>().car;
        car.Init();
        car.Driver = new PlayerDriver();
        car.Machine.SetIgnition(true, true);
        Game.Drive(car);
        car.Teleport(V(job.pos), Quaternion.Euler(0f, job.yaw, 0f));

        var cam = new GameObject("DriveShotCam") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Camera>();
        cam.nearClipPlane = 0.1f; cam.farClipPlane = 700f;
        cam.gameObject.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;

        ChaseCamera chase = null;
        if (job.view != "")
        {
            chase = UnityEngine.Object.FindAnyObjectByType<ChaseCamera>();
            chase.remember = false; chase.SetView((CameraView)Enum.Parse(typeof(CameraView), job.view)); chase.Follow(car.transform, false);
        }

        const float dt = 0.02f;
        int key = 0, shot = 0;
        for (int i = 0; i < 25; i++) { car.Tick(dt); Physics.Simulate(dt); }
        if (job.startKmh > 0f) { car.Body.linearVelocity = car.transform.forward * (job.startKmh / 3.6f); car.Machine.MatchSpeed(job.startKmh / 3.6f); }
        for (float t = 0f; shot < job.shots.Length && t < 60f; t += dt)
        {
            while (key < job.keys.Length && job.keys[key].t <= t) key++;
            var k = key > 0 ? job.keys[key - 1] : new Key();
            GameInput.Touch.throttle = k.gas; GameInput.Touch.brake = k.brake; GameInput.Touch.steer = k.steer; GameInput.Touch.handbrake = k.hand;
            GameInput.Poll();
            car.Tick(dt);
            Physics.Simulate(dt);
            if (chase) chase.Step(dt);
            while (shot < job.shots.Length && job.shots[shot].t <= t)
            {
                var s = job.shots[shot++];
                car.Show(1f);
                if (chase)
                {
                    Vector2 swipe = new Vector2(s.swipe[0], s.swipe[1]) * (Screen.height / chase.degreesPerScreenHeight);
                    chase.Orbit(swipe); chase.Step(0f);
                    ShotTool.Capture(chase.GetComponent<Camera>(), job.width, job.height, Path.Combine(job.@out, s.name + ".png"));
                    chase.Orbit(-swipe);
                    Debug.Log($"[Drive] {s.name} t={t:F2} kmh={car.SpeedKmh:F0} view {chase.view}, first person {chase.FirstPerson}, camera in the car {car.transform.InverseTransformPoint(chase.transform.position)}, steering wheel {car.SteerAngle * 13f:F0}");
                    continue;
                }
                Quaternion yaw = Quaternion.Euler(0f, car.transform.eulerAngles.y, 0f);
                Vector3 p = car.transform.position;
                cam.fieldOfView = s.fov;
                cam.transform.position = p + yaw * V(s.from);
                cam.transform.LookAt(p + yaw * V(s.look));
                ShotTool.Capture(cam, job.width, job.height, Path.Combine(job.@out, s.name + ".png"));
                var w = car.Machine.wheels;
                Debug.Log($"[Drive] {s.name} t={t:F2} kmh={car.SpeedKmh:F0} roll={-Mathf.Asin(car.transform.right.y) * Mathf.Rad2Deg:F1} pitch={Mathf.Asin(car.transform.forward.y) * Mathf.Rad2Deg:F1} travel cm {w[0].travel * 100f:F1} {w[1].travel * 100f:F1} {w[2].travel * 100f:F1} {w[3].travel * 100f:F1} radius {w[0].radius:F3}, tyre to ground mm {WheelCheck.Clearance(car, 0) * 1000f:F1} {WheelCheck.Clearance(car, 1) * 1000f:F1} {WheelCheck.Clearance(car, 2) * 1000f:F1} {WheelCheck.Clearance(car, 3) * 1000f:F1}, steer {w[0].steer:F1} {w[1].steer:F1}");
            }
        }
        UnityEngine.Object.DestroyImmediate(cam.gameObject);
        Physics.simulationMode = SimulationMode.FixedUpdate;
    }
}
