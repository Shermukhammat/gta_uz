// sim measure climb <way.txt> <out.txt> <car> <view> <eyes|behind> <degrees>: what the game's own camera does while the hero walks up to a car, gets in, drives, gets out.
// way.txt (written by Tools/pose/climb.py), one line for every 0.02 s: phase, feet x y z, where he looks, eyes x y z, in the space of the car.
// out.txt: for every line the place of the camera, where it looks (yaw, pitch), its picture angle, 1 = through his eyes, and whether the car is drawn.
using System;
using System.Globalization;
using System.IO;
using UnityEngine;

static class Climb
{
    public static int Run(string[] a)
    {
        var lines = File.ReadAllLines(a[0]); using var b = new DriveBench(a[2]); b.Place(Vector3.zero); b.hands.handbrake = true; CarRegistry.Add(b.car);
        if (a.Length > 6) { var rig = b.car.Rig; var n = Array.ConvertAll(a[6].Split(','), x => float.Parse(x, CultureInfo.InvariantCulture)); rig.driverSeat = new Vector3(n[0], n[1], n[2]); rig.driverEye = new Vector3(n[3], n[4], n[5]); rig.bounds = new Bounds(new Vector3(0f, n[7] * 0.5f, n[9]), new Vector3(n[6], n[7], n[8])); }
        var go = new GameObject("View"); go.AddComponent<Camera>().nearClipPlane = 0.25f; var cam = go.AddComponent<ChaseCamera>(); var clear = go.AddComponent<CameraClear>(); cam.remember = false;
        cam.SetView((CameraView)Enum.Parse(typeof(CameraView), a[3], true)); cam.SetWalkView(a[4] == "eyes");
        Transform feet = new GameObject("Hero").transform, eye = new GameObject("Eye").transform; cam.eye = eye; string was = ""; var w = new StreamWriter(a[1]);
        for (int i = 0; i < lines.Length; i++)
        {
            var p = lines[i].Split(' '); float N(int k) => float.Parse(p[k], CultureInfo.InvariantCulture); string phase = p[0];
            feet.SetPositionAndRotation(new Vector3(N(1), N(2), N(3)), Quaternion.Euler(0f, N(4), 0f)); eye.position = new Vector3(N(5), N(6), N(7));
            if (phase != was)
            {
                if (phase == "Walk") { cam.Follow(feet, true); b.Run(0.02f, () => cam.Step(0.02f)); cam.Turn(Mathf.DeltaAngle(cam.transform.eulerAngles.y, float.Parse(a[5], CultureInfo.InvariantCulture)), 0f); b.Run(1f, () => cam.Step(0.02f)); }
                if (phase == "Reach") cam.Climb(feet, b.car, true); if (phase == "Settle") cam.Follow(b.car.transform, false); if (phase == "Push") cam.Climb(feet, b.car, false); if (phase == "Gone") cam.Follow(feet, true);
                was = phase;
            }
            b.Run(0.02f, () => { cam.Step(0.02f); clear.Step(); }); var t = cam.transform;
            w.WriteLine(FormattableString.Invariant($"{t.position.x:F4} {t.position.y:F4} {t.position.z:F4} {t.forward.x:F5} {t.forward.y:F5} {t.forward.z:F5} {go.GetComponent<Camera>().fieldOfView:F2} {(cam.FirstPerson ? 1 : 0)} {(clear.Hidden == null ? 1 : 0)}"));
        }
        w.Close(); return 0;
    }
}
