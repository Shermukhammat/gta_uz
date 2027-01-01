// sim.sh fill <folder> [who=bolta] [car=nexia2] [fuel=petrol|propane|methane|plug] [station=Turkiston] [bay=0] [every=0.25] [side=1]
// One filling from the first press to driving on, with the real car, people, stations and the game's own camera, without pictures: writes film.json and film.bin
// for Tools/pose/fill.py, which draws it with the real shaders. side = -1: the car stands the other way round.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

public static class FillFilm
{
    static string N(float x) => x.ToString("0.#####", CultureInfo.InvariantCulture);
    static string V(Vector3 v) => $"[{N(v.x)},{N(v.y)},{N(v.z)}]";
    static string M(Matrix4x4 m) => "[" + string.Join(",", new[] { m.m00, m.m01, m.m02, m.m03, m.m10, m.m11, m.m12, m.m13, m.m20, m.m21, m.m22, m.m23 }.Select(N)) + "]";

    public static int Run(string[] a)
    {
        string folder = a[0]; Directory.CreateDirectory(folder); var o = a.Skip(1).ToDictionary(x => x.Split('=')[0], x => x.Substring(x.IndexOf('=') + 1)); string Get(string k, string d) => o.TryGetValue(k, out var v) ? v : d;
        string id = Get("car", "nexia2"), what = Get("fuel", "petrol"); var fuel = what == "propane" ? Fuel.Propane : what == "methane" ? Fuel.Methane : what == "plug" ? Fuel.Power : Fuel.Petrol;
        float every = float.Parse(Get("every", "0.25"), CultureInfo.InvariantCulture); var place = Get("station", fuel == Fuel.Power ? "" : "Turkiston");
        Play.Enter(); Time.captureDeltaTime = 1f / 30f; Ui.Skin = ScreenPages.Skin(); Wallet.Add(500000000, "film"); Toast.Show = s => Console.WriteLine($"{Time.time,7:F1}  \"{s}\"");
        var roads = ScreenPages.Roads(); var s = Stations.All.First(x => x.charges == (fuel == Fuel.Power) && x.name.StartsWith(place));
        var world = new GameObject("World"); var floor = new GameObject("Floor") { layer = Layers.Ground }; var box = floor.AddComponent<BoxCollider>(); box.size = new Vector3(4000f, 2f, 4000f); 
        var cam = new GameObject("Camera").AddComponent<Camera>(); Camera.main = cam; var chase = cam.gameObject.AddComponent<ChaseCamera>(); cam.farClipPlane = 1400f; cam.transform.position = s.at + Vector3.up * 3f;
        var root = new GameObject("GameRoot"); root.SetActive(false); root.AddComponent<GameRoot>().roads = roads; root.SetActive(true); world.AddComponent<SignalController>();
        var traffic = world.AddComponent<TrafficManager>(); traffic.count = 0; traffic.parked = 0; traffic.catalog = new List<CarSpec>();
        world.AddComponent<PedestrianManager>().prefabs = new[] { ((GameObject)Assets.Load("Assets/People/Prefabs/m_worker.prefab", typeof(GameObject))).GetComponent<Person>() };
        var g = new GameObject("Player"); var hero = g.AddComponent<PlayerOnFoot>(); hero.person = Bones.Make(Get("who", "bolta")); hero.person.transform.SetParent(g.transform, false);
        var shops = new GameObject("Shops"); shops.SetActive(false); var chargers = shops.AddComponent<Chargers>(); var play = shops.AddComponent<Fuelling>(); play.hero = hero; play.chase = chase; play.chargers = chargers; play.toolMaterial = new Material(); Hose.Rubber = new Material(); shops.AddComponent<PumpTools>().toolMaterial = play.toolMaterial; shops.SetActive(true);

        var b = Stations.Bays(s, roads)[int.Parse(Get("bay", "0"))]; floor.transform.position = new Vector3(0f, b.pos.y - 1f, 0f); bool round = Get("side", "1") == "-1"; var model = (GameObject)Assets.Load($"Assets/Prefabs/Cars/{id}.prefab", typeof(GameObject));
        var car = UnityEngine.Object.Instantiate(model).GetComponent<CarController>(); car.spec = (CarSpec)Assets.Load($"Assets/Data/Cars/{id}.asset", typeof(CarSpec)); car.Init(); var paint = new GameObject("Paint").AddComponent<MeshRenderer>(); paint.transform.SetParent(car.transform, false); paint.sharedMaterial = new Material((Shader)null); car.Rig.paintRenderers = new Renderer[] { paint }; car.Teleport(b.pos, Quaternion.Euler(0f, b.yaw + (round ? 180f : 0f), 0f));
        void Run(float t) { for (float k = 0f; k < t; k += Time.captureDeltaTime) Play.Frame(); }
        Run(0.4f); var f = CarFuel.Of(car); if (Fuels.IsGas(fuel)) f.sheet.kit = (int)fuel; hero.BeginInCar(car); Run(1.2f); car.Ignition = false;

        var json = new StringBuilder($"{{\"station\":\"{s.name}\",\"car\":\"{id}\",\"who\":\"{hero.person.who}\",\"frames\":["); int shots = 0, corners = 0; float next = -1f, t0 = Time.time; using var bin = new BinaryWriter(File.Create(folder + "/film.bin"));
        // the posts of a charging place are not in the city that fill.py draws
        var posts = new List<(Mesh, Matrix4x4)>();
        if (s.charges)
        {
            var bays = Stations.Bays(s, roads); var made = new ChargerShape(); var mid = bays.OrderBy(x => (x.pos - s.at).sqrMagnitude).First();
            foreach (var x in bays) made.Post(x.pos + Quaternion.Euler(0f, x.yaw, 0f) * new Vector3(Stations.PostX, 0f, Stations.PostZ), Quaternion.Euler(0f, x.yaw + 180f, 0f));
            made.Totem(mid.pos + Quaternion.Euler(0f, mid.yaw, 0f) * new Vector3(-0.63f, 0f, 3.35f), Quaternion.Euler(0f, mid.yaw + 180f, 0f));
            var mesh = new Mesh(); mesh.vertices = made.v.ToArray(); mesh.triangles = made.tri.ToArray(); posts.Add((mesh, Matrix4x4.identity));
        }
        void Put(Mesh mesh, Matrix4x4 to, string name)
        {
            var v = mesh.vertices; var t = mesh.triangles; var col = mesh.colors32;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 p0 = to.MultiplyPoint3x4(v[t[i]]), p1 = to.MultiplyPoint3x4(v[t[i + 1]]), p2 = to.MultiplyPoint3x4(v[t[i + 2]]), flat = Vector3.Cross(p1 - p0, p2 - p0).normalized;
                for (int k = 0; k < 3; k++)
                {
                    var p = k == 0 ? p0 : k == 1 ? p1 : p2; foreach (float x in new[] { p.x, p.y, p.z, flat.x, flat.y, flat.z }) bin.Write(x);
                    Color32 q = name == "Hose" ? new Color32(46, 46, 50, 255) : name == "Post" ? new Color32(208, 212, 216, 255) : name == "Lid" ? new Color32(0, 0, 0, 0) : col.Length > 0 ? col[t[i + k]] : new Color32(255, 0, 255, 255); bin.Write(q.r); bin.Write(q.g); bin.Write(q.b); bin.Write((byte)(name == "Lid" ? 1 : 255)); corners++;
                }
            }
        }
        void Shot(string say)
        {
            if (Time.time < next) return; next = Mathf.Max(next, Time.time - 0.5f * every) + every; if (shots == 0) next = Time.time + every;
            var c = cam.transform; if (shots++ > 0) json.Append(",\n"); json.Append($"{{\"t\":{N(Time.time - t0)},\"say\":\"{say}\",\"eye\":{V(c.position)},\"at\":{V(c.position + c.forward)},\"fov\":{N(cam.fieldOfView)},\"car\":{M(car.transform.localToWorldMatrix)},\"hood\":{N(CarDoors.HowFar(car, CarPart.Hood))}");
            json.Append(",\"people\":["); int n = 0;
            foreach (var p in UnityEngine.Object.FindObjectsByType<Person>(FindObjectsSortMode.None)) if (p.bones != null && !p.transform.IsChildOf(car.transform)) json.Append((n++ > 0 ? "," : "") + $"{{\"who\":\"{p.who}\",\"bones\":[{string.Join(",", p.bones.Select(x => M(x.localToWorldMatrix)))}]}}");
            int first = corners;
            foreach (var (mesh, to, m) in Graphics.drawn) Put(mesh, to, m == Hose.Rubber ? "Hose" : "Tool"); if (fuel == Fuel.Power) foreach (var (mesh, to) in posts) Put(mesh, to, "Post");
            foreach (var m in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                string name = m.name; if (name != "Tool" && name != "Hose" && name != "Flap" && name != "Lid") continue; if (!m.gameObject.activeInHierarchy) continue;
                Put(m.sharedMesh, m.transform.localToWorldMatrix, name);
            }
            json.Append($"],\"first\":{first},\"count\":{corners - first}}}");
        }
        bool Until(Func<bool> so, float most, string say) { for (float t = 0f; !so(); t += Time.captureDeltaTime) { if (t > most || Play.Broken != null) { Console.WriteLine($"{Time.time - t0,7:F1}  never: {say}"); return false; } Play.Frame(); Shot(say); } Console.WriteLine($"{Time.time - t0,7:F1}  {say}"); return true; }
        void Then(float t, string say) { float end = Time.time + t; Until(() => Time.time >= end, t + 1f, say); }

        bool good = true;
        if (fuel == Fuel.Power)
        {
            good &= Fuelling.Plug(car); if (!good) Console.WriteLine("nobody can plug it in here"); good &= good && Until(() => Chargers.Fills(car), 20f, "goes and plugs it in"); Until(() => !Fuelling.Playing, 3f, "lets go"); Then(1.5f, "it charges");
            good &= Fuelling.Unplug(car); Until(() => !Fuelling.Playing, 20f, "pulls it out and hangs it back"); Then(0.5f, "done");
        }
        else
        {
            if (fuel != Fuel.Petrol) { float end = Time.time + 6f; Until(() => { Fuelling.Expect(s, car); return Time.time >= end; }, 8f, "the man comes"); }
            Fuelling.Paged = true; good &= Fuelling.Bring(s, car, fuel); if (!good) Console.WriteLine("nobody can bring it here"); good &= good && Until(() => Fuelling.In(fuel), 20f, "brings it"); Then(2f, "it runs");
            Fuelling.Back(); Until(() => !Fuelling.Playing, 20f, "hangs it back"); if (fuel != Fuel.Petrol) Then(5f, "the man goes"); Then(0.5f, "done");
        }
        json.Append("]}"); File.WriteAllText(folder + "/film.json", json.ToString()); Console.WriteLine($"{shots} pictures, {corners / 3} triangles");
        foreach (var l in Debug.lines) if (l.StartsWith("error") || l.StartsWith("exception")) Console.WriteLine("  " + l);
        if (Play.Broken != null) { Console.WriteLine(Play.Broken); good = false; } Play.Leave(); return good ? 0 : 1;
    }
}
