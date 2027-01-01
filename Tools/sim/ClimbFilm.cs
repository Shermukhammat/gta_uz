// sim.sh climb <folder> [jet=j10] [who=bolta] [every=0.25] [way=table|in|out]
// The hero gets into a fighter or out of it, with the real plane numbers, people and the game's own camera, without pictures: writes film.json for
// Tools/pose/jet.py, which draws it with the real shaders. table = only the poses of JetClimb, nothing of the scene.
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

    public static int Run(string[] a)
    {
        string folder = a[0]; Directory.CreateDirectory(folder); var o = a.Skip(1).ToDictionary(x => x.Split('=')[0], x => x.Substring(x.IndexOf('=') + 1)); string Get(string k, string d) => o.TryGetValue(k, out var v) ? v : d;
        string id = Get("jet", "j10"), who = Get("who", "bolta"), way = Get("way", "table"); float every = float.Parse(Get("every", "0.25"), CultureInfo.InvariantCulture);
        Play.Enter(); Time.captureDeltaTime = 1f / 30f; var json = new StringBuilder($"{{\"jet\":\"{id}\",\"who\":\"{who}\",\"frames\":["); int shots = 0; bool good = true;
        void Shot(float t, string say, Jet j, Person p, Camera cam)
        {
            if (shots++ > 0) json.Append(",\n"); json.Append($"{{\"t\":{N(t)},\"say\":\"{say}\",\"plane\":{M(j.transform.localToWorldMatrix)},\"lid\":{M(j.roof.lid.localToWorldMatrix)},\"steps\":[{string.Join(",", j.roof.steps.Where(x => x.gameObject.activeSelf).Select(x => M(x.localToWorldMatrix)))}]");
            if (cam) json.Append($",\"eye\":{V(cam.transform.position)},\"at\":{V(cam.transform.position + cam.transform.forward)},\"fov\":{N(cam.fieldOfView)}");
            json.Append($",\"bones\":[{(p ? string.Join(",", p.bones.Select(x => M(x.localToWorldMatrix))) : "")}]}}");
        }
        var jet = UnityEngine.Object.Instantiate((GameObject)Assets.Load($"Assets/Planes/Prefabs/{id}.prefab", typeof(GameObject))).GetComponent<Jet>(); jet.transform.position = Vector3.up * jet.numbers.stand;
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
            Console.WriteLine($"{id} {who}: ladder {w.climb:F2} s, then {w.time - w.climb:F2} s");
        }
        json.Append("]}"); File.WriteAllText(folder + "/film.json", json.ToString());
        foreach (var l in Debug.lines) if (l.StartsWith("error") || l.StartsWith("exception")) Console.WriteLine("  " + l);
        if (Play.Broken != null) { Console.WriteLine(Play.Broken); good = false; } Play.Leave(); return good ? 0 : 1;
    }
}
