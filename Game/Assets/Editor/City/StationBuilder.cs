using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// Puts the gas stations and charging places of the table Stations into the finished city: yard, ways to the street, posts, totem and paint.
/// Called by GameBuilder.BuildScene after the airfields, so a change here needs no new city.
public static partial class CityBuilder
{
    const string ChargerPicture = WorldDir + "/Signs/charger";
    const float YardSeen = 350f, PostSeen = 180f, Lens = 1.041f;                 // metres; height of the picture per metre away

    public static void AddStations(Transform game, RoadNetwork roads)
    {
        Physics.SyncTransforms();
        var root = Child(game, "Stations").transform; var file = MeshFile("Stations");
        var world = Object.FindAnyObjectByType<CityWorld>(FindObjectsInactive.Include);
        var hide = new List<int>(); int triangles = 0;

        // First all the shapes: what they put on the ground must not be ground for the next one.
        var pumps = Stations.All.Where(s => !s.charges && !s.old).Select(s => (s, shape: new StationShape(s.at, s.yaw, q => Ground(q, s.at.y)))).ToArray();
        foreach (var p in pumps) p.shape.Build();
        var plugs = Stations.All.Where(s => s.charges).Select(s => Plugs(s, roads)).Where(p => p != null).ToArray();
        var solids = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.sharedMesh && (c.name == "Props" || c.name == "Walls")).ToArray();

        foreach (var (s, shape) in pumps)
        {
            var t = Child(root, s.Title).transform;
            var house = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("fuel_station").prefab); house.transform.SetParent(t, false);
            house.transform.SetPositionAndRotation(s.at, Quaternion.Euler(0f, s.yaw, 0f));
            var g = Child(t, "Ground").transform;
            var r = View(g, "Edge and ways", Keep(file, GroundMesh(shape.mesh.single, s.Title)), groundMat, Layers.Ground, 0, false);
            Until(g, YardSeen, r);
            foreach (var kv in shape.mesh.single.solid) if (kv.Value.tri.Count > 0) Solid(t, "Solid " + kv.Key, Keep(file, SimpleMesh($"{s.Title} {kv.Key}", kv.Value.v, kv.Value.tri)), Layers.Ground, (SurfaceType)(byte)kv.Key);
            triangles += shape.mesh.single.tri.Count / 3;

            // What stood there goes away. A street lamp in the way comes back beside it.
            int gone = 0;
            if (world && world.data) for (int i = 0; i < world.data.copies.Length; i++)
            {
                var c = world.data.copies[i]; if (!shape.InWay(c.pos)) continue;
                hide.Add(i); gone++;
                string name = world.data.models[c.model].name; if (!name.StartsWith("lamp_")) continue;
                var q = shape.In(new Vector2(c.pos.x, c.pos.z)); var to = shape.At(Mathf.Sign(q.x) * (StationShape.WayX + StationShape.WayHalf + 1.4f), q.y);
                var lamp = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(name).prefab); lamp.transform.SetParent(t, false);
                lamp.transform.SetPositionAndRotation(new Vector3(to.x, c.pos.y, to.y), Quaternion.Euler(0f, c.yaw, 0f)); lamp.transform.localScale = Vector3.one * c.scale;
            }
            var cuts = AssetDatabase.LoadAssetAtPath<CityMeshes>(CutMeshes);
            foreach (var c in solids) { var b = c.sharedMesh.bounds; b.Expand(60f); if (b.Contains(s.at)) Sink(c, shape.InWay, cuts); }
            Debug.Log($"[Stations] {s.Title}: {gone} things out of the way, kerb {shape.Kerb(-StationShape.WayX):F1} and {shape.Kerb(StationShape.WayX):F1} m in front of it");
        }

        var paint = Charger();
        foreach (var p in plugs)
        {
            var t = Child(root, p.of.Title).transform;
            var m = new Mesh { name = p.of.Title }; m.SetVertices(p.shape.v); m.SetNormals(p.shape.n); m.SetUVs(0, p.shape.uv);
            m.SetColors(Enumerable.Repeat(new Color32(255, 255, 255, 255), p.shape.v.Count).ToList()); m.SetTriangles(p.shape.tri, 0); m.RecalculateBounds();
            var posts = View(t, "Posts", Keep(file, m), paint, Layers.Prop, 0, true);
            var places = View(t, "Places", Keep(file, GroundMesh(p.ground.single, p.of.Title + " places")), groundMat, Layers.Ground, 0, false);
            Until(t, PostSeen, posts, places);
            foreach (var (at, look, size) in p.boxes)
            {
                var b = Child(t, "Post", Layers.Prop); b.transform.SetPositionAndRotation(at, look);
                var box = b.AddComponent<BoxCollider>(); box.center = Vector3.up * (size.y * 0.5f - 0.1f); box.size = size; b.AddComponent<Surface>().type = SurfaceType.Metal;
            }
            triangles += p.shape.tri.Count / 3 + p.ground.single.tri.Count / 3;
        }

        if (hide.Count > 0) { var gap = Child(root, "Gap").AddComponent<RoadGap>(); gap.world = world; gap.copies = hide.Distinct().ToArray(); }
        AssetDatabase.SaveAssets(); Physics.SyncTransforms();
        Debug.Log($"[Stations] {pumps.Length} gas stations and {plugs.Length} charging places added, {triangles} triangles, {hide.Count} things out of the way");
    }

    /// Height of the ground there: of what one really drives on, so the paint lies on it.
    static float Ground(Vector2 q, float near) => Physics.Raycast(new Vector3(q.x, near + 9f, q.y), Vector3.down, out var hit, 20f, 1 << Layers.Ground, QueryTriggerInteraction.Ignore) ? hit.point.y : CityHeight.At(q);

    /// Not drawn any more from so many metres on.
    static void Until(Transform t, float metres, params Renderer[] r)
    {
        var g = t.gameObject.AddComponent<LODGroup>(); g.SetLODs(new[] { new LOD(0.01f, r) }); g.RecalculateBounds();
        g.SetLODs(new[] { new LOD(Mathf.Clamp(g.size / (Lens * metres), 0.002f, 0.9f), r) });
    }

    // ------------------------------------------------------------------ charging places
    class PlugPlace { public Stations.Station of; public readonly ChargerShape shape = new ChargerShape(); public readonly GroundBuilder ground = new GroundBuilder { single = new GroundChunk() }; public readonly List<(Vector3 at, Quaternion look, Vector3 size)> boxes = new List<(Vector3, Quaternion, Vector3)>(); }

    static PlugPlace Plugs(Stations.Station s, RoadNetwork roads)
    {
        var bays = Stations.Bays(s, roads);
        if (bays.Count < Stations.Plugged) { Debug.LogError($"[Stations] {s.Title} has {bays.Count} parking places"); return null; }
        var p = new PlugPlace { of = s };
        Vector3 At(Stations.Bay b, float x, float z) { var v = b.pos + Quaternion.Euler(0f, b.yaw, 0f) * new Vector3(x, 0f, z); v.y = Ground(new Vector2(v.x, v.z), s.at.y); return v; }
        foreach (var b in bays)
        {
            var look = Quaternion.Euler(0f, b.yaw + 180f, 0f); var foot = At(b, Stations.PostX, Stations.PostZ);
            p.shape.Post(foot, look); p.boxes.Add((foot, look, new Vector3(0.60f, 2.05f, 0.42f)));
            Place(p.ground, (x, z) => At(b, x, z) + Vector3.up * 0.012f);
        }
        var mid = bays.OrderBy(b => (b.pos - s.at).sqrMagnitude).First();
        var sign = At(mid, -0.63f, 3.35f); var q = Quaternion.Euler(0f, mid.yaw + 180f, 0f);
        p.shape.Totem(sign, q); p.boxes.Add((sign, q, new Vector3(1.2f, 3.5f, 0.32f)));
        return p;
    }

    static readonly Vector2[] Bolt = { new Vector2(0.16f, -0.5f), new Vector2(-0.30f, 0.08f), new Vector2(-0.02f, 0.08f), new Vector2(-0.16f, 0.5f), new Vector2(0.30f, -0.10f), new Vector2(0.02f, -0.10f) };
    static readonly int[] BoltTris = { 0, 1, 2, 0, 2, 5, 5, 2, 3, 5, 3, 4 };

    /// The painted parking place: turquoise with a white bolt. One sheet for the colour, the bolt a hair above it.
    static void Place(GroundBuilder g, Func<float, float, Vector3> at)
    {
        g.surface = SurfaceKind.None;
        Color32 blue = GroundBuilder.Tint(0.24f, 1.02f, 0.94f), white = GroundBuilder.Tint(1.8f);
        const float X = 1.13f, Z = 2.42f; const int N = 4;
        GV V(float x, float z, Color32 c, float up) { var v = GroundBuilder.Flat(at(x, z) + Vector3.up * up, GroundLayer.Concrete, c, Vector3.up); v.wear = 0; return v; }
        for (int i = 0; i < N; i++) { float a = Mathf.Lerp(-Z, Z, i / (float)N), b = Mathf.Lerp(-Z, Z, (i + 1f) / N); g.Quad(V(-X, a, blue, 0f), V(X, a, blue, 0f), V(X, b, blue, 0f), V(-X, b, blue, 0f)); }
        // read by the driver who comes in: its top points at the post
        var p = Bolt.Select(k => V(-k.x * 1.7f, k.y * 1.7f - 0.35f, white, 0.004f)).ToArray();
        for (int i = 0; i < BoltTris.Length; i += 3) g.Tri(p[BoltTris[i]], p[BoltTris[i + 1]], p[BoltTris[i + 2]]);
    }

    static Material Charger()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(ChargerPicture + ".mat");
        if (!m) { m = new Material(Shader.Find("UZ/KitBuilding")); AssetDatabase.CreateAsset(m, ChargerPicture + ".mat"); }
        m.SetTexture("_BaseMap", PoliceBuilder.Picture(ChargerPicture + ".png")); m.SetFloat("_Relief", 0f); m.SetFloat("_Reflect", 0.5f); m.enableInstancing = true; EditorUtility.SetDirty(m);
        return m;
    }
}
