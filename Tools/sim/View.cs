// sim measure view <out.json> <x,z> <car>[:<view>[:<km/h>[:<degrees of a swipe>]]] ...: what the game's own camera sees on a street of the city,
// as jobs for Tools/shade/city.js (Tools/shade/drive.py draws them), and in numbers: how big the car is in the picture and where the road comes into view.
// <field>=<number> tries another value of ChaseCamera for all of them.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

static class View
{
    static string I(FormattableString s) => FormattableString.Invariant(s);

    public static int Run(string[] a)
    {
        var roads = ScreenPages.Roads(); var at = a[1].Split(',').Select(float.Parse).ToArray();
        int lane = roads.NearestLane(new Vector3(at[0], 0f, at[1]), 60f, out float s); roads.lanes[lane].Sample(s, out Vector3 spot, out Vector3 way);
        float yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg; var turn = Quaternion.Euler(0f, yaw, 0f); var jobs = new List<string>();
        var tried = a.Skip(2).Where(x => x.Contains('=')).Select(x => x.Split('=')).ToArray();
        foreach (string job in a.Skip(2).Where(x => !x.Contains('=')))
        {
            var p = job.Split(':'); string id = p[0]; var view = p.Length > 1 ? (CameraView)Enum.Parse(typeof(CameraView), p[1], true) : CameraView.Near; float kmh = p.Length > 2 ? float.Parse(p[2]) : 50f, swipe = p.Length > 3 ? float.Parse(p[3]) : 0f;
            using var b = new DriveBench(id); b.Place(Vector3.zero);
            var go = new GameObject("View"); go.AddComponent<Camera>().nearClipPlane = 0.25f; var cam = go.AddComponent<ChaseCamera>(); cam.remember = false; foreach (var q in tried) typeof(ChaseCamera).GetField(q[0]).SetValue(cam, float.Parse(q[1])); cam.SetView(view); cam.Follow(b.car.transform, false);
            b.Run(0.4f, () => cam.Step(DriveBench.Dt)); if (kmh > 1f) b.SetSpeed(kmh);
            b.Run(2f, () => { b.hands.gas = b.Kmh < kmh ? 0.6f : 0f; b.hands.brake = 0f; cam.Step(DriveBench.Dt); });
            if (swipe != 0f) { cam.BeginOrbit(); cam.Orbit(new Vector2(swipe * Screen.height / cam.degreesPerScreenHeight, 0f)); cam.Step(DriveBench.Dt); cam.EndOrbit(); }
            Transform t = cam.transform, c = b.car.transform; Vector3 eye = t.position - c.position, ahead = t.forward; float fov = go.GetComponent<Camera>().fieldOfView, half = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            // The car as a box: where its edges are in the picture, 0 below, 1 above.
            float top = -9f, low = 9f, side = 0f, roof = 99f; var size = b.spec.size;
            for (int i = 0; i < 8; i++)
            {
                Vector3 q = Quaternion.Inverse(t.rotation) * (new Vector3((i & 1) == 0 ? -size.x / 2f : size.x / 2f, (i & 2) == 0 ? 0f : size.y, (i & 4) == 0 ? -size.z / 2f : size.z / 2f) - eye);
                if (q.z < 0.1f) continue; if ((i & 2) == 0 || (i & 4) == 0) { low = Mathf.Min(low, q.y / q.z / half); side = Mathf.Max(side, Mathf.Abs(q.x / q.z / half)); } top = Mathf.Max(top, q.y / q.z / half);
            }
            float drop = eye.y - size.y; if (drop > 0.02f) roof = eye.y / drop * (-eye.z - 0.1f * size.z) - -eye.z;         // over the middle of the roof: from here on the road is free, metres in front of the middle
            Console.WriteLine(I($"{job,-22} camera {-eye.z:F1} m behind the middle, {eye.y:F2} m high, looks down {Mathf.DeltaAngle(0f, t.eulerAngles.x):F1}, fov {fov:F0} | car from {low * 50f + 50f:F0} to {top * 50f + 50f:F0} % of the height, {side * 2f * 1080f / 2f:F0} px wide of 2436 | horizon at {50f + 50f * Mathf.Tan(Mathf.DeltaAngle(0f, t.eulerAngles.x) * Mathf.Deg2Rad) / half:F0} % | road seen from {roof:F0} m"));
            Vector3 e = spot + turn * eye, to = spot + turn * (eye + ahead * 10f);
            jobs.Add(I($"{{\"name\":\"{job.Replace(':', '_')}\",\"eye\":[{e.x:F3},{e.y:F3},{e.z:F3}],\"at\":[{to.x:F3},{to.y:F3},{to.z:F3}],\"fov\":{fov:F2},\"cars\":[{{\"id\":\"{id}\",\"pos\":[{spot.x:F3},{spot.y:F3},{spot.z:F3}],\"yaw\":{yaw:F2}}}]}}"));
            UnityEngine.Object.DestroyImmediate(go);
        }
        File.WriteAllText(a[0], "[" + string.Join(",\n", jobs) + "]");
        return 0;
    }
}
