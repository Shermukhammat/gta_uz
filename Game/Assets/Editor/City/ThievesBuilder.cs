using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// Puts the thieves' garage into the two yards of the table Thieves.Places: three old steel garages side by side, the middle one stands open and has light.
/// The model comes from Blender/kit/thieves.py, the picture with its board and the number plates from Tools/ui/thieves.py.
/// Called by GameBuilder.BuildScene after the gas stations, so a change here needs no new city.
public static partial class CityBuilder
{
    /// Its objects have this name: NightBuilder finds their lamps by it (LampMap).
    public const string ThiefHouse = "thieves";
    const string ThiefPicture = WorldDir + "/Signs/thieves";
    // How much lighter than the kit's own material the room with the lamp and the tyres are. The same numbers stand in Blender/kit/thieves.py.
    const float RoomBright = 6f, RubberBright = 2.6f;
    static readonly float[] ThiefLevels = { 25f, 80f };                         // metres, the last level stays to the horizon

    public static void AddThieves(Transform game)
    {
        Physics.SyncTransforms();
        var root = Child(game, "Thieves").transform; var file = MeshFile("Thieves");
        var world = Object.FindAnyObjectByType<CityWorld>(FindObjectsInactive.Include);
        var solids = Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(c => c.sharedMesh && (c.name == "Props" || c.name == "Walls")).ToArray();
        var levels = KitMeshFile.Read($"{HallDir}/thieves.bytes");
        var meshes = levels.Select((d, i) => { var m = new Mesh { name = $"thieves {i}" }; KitMeshFile.Fill(m, d); return Keep(file, m); }).ToArray();
        var paints = ThiefPaints(); var hide = new List<int>();

        foreach (var (at, yaw, house) in Thieves.Places)
        {
            var t = Child(root, ThiefHouse).transform; t.SetPositionAndRotation(house, Quaternion.Euler(0f, yaw, 0f));
            bool InWay(Vector3 p) => ThiefYard.InWay(t.InverseTransformPoint(p));
            float metres = Tracks(t, file);                                     // before the floor is solid: it asks for the ground

            var shell = Child(t, "Shell", Layers.Building);
            var r = meshes.Select((m, i) =>
            {
                var v = View(shell.transform, "LOD" + i, m, null, Layers.Building, 0, i < 2);
                v.sharedMaterials = levels[i].mats.Select(x => paints[x]).ToArray(); return (Renderer)v;
            }).ToArray();
            var group = shell.AddComponent<LODGroup>(); group.SetLODs(r.Select((x, i) => new LOD(0.9f - 0.1f * i, new[] { x })).ToArray()); group.RecalculateBounds();
            group.SetLODs(r.Select((x, i) => new LOD(i < ThiefLevels.Length ? group.size / (1.1547f * ThiefLevels[i]) : 0.001f, new[] { x })).ToArray());

            Boxes(t, "Floor", Layers.Ground, SurfaceType.Concrete, ThiefYard.Floor);
            Boxes(t, "Walls", Layers.Building, SurfaceType.Metal, ThiefYard.Steel);
            Boxes(t, "Things", Layers.Building, SurfaceType.Dirt, ThiefYard.Things);

            int gone = 0;
            if (world && world.data) for (int i = 0; i < world.data.copies.Length; i++) if (InWay(world.data.copies[i].pos)) { hide.Add(i); gone++; }
            var cuts = AssetDatabase.LoadAssetAtPath<CityMeshes>(CutMeshes);
            foreach (var c in solids) { var b = c.sharedMesh.bounds; b.Expand(30f); if (b.Contains(house)) Sink(c, InWay, cuts); }
            Debug.Log($"[Thieves] garages at {house}: {gone} things out of the way, {metres:F1} m from the floor to the paved way, the ring lies {Ground(new Vector2(at.x, at.z), at.y) - at.y:F2} m over its place");
        }
        if (hide.Count > 0) { var gap = Child(root, "Gap").AddComponent<RoadGap>(); gap.world = world; gap.copies = hide.Distinct().ToArray(); }
        AssetDatabase.SaveAssets(); Physics.SyncTransforms();
        Debug.Log($"[Thieves] {Thieves.Places.Length} yards, {levels[0].tris.Sum(x => x.Length) / 3} triangles each, {hide.Count} things out of the way");
    }

    static void Boxes(Transform t, string name, int layer, SurfaceType type, params ThiefYard.Box[] all)
    {
        var g = Child(t, name, layer); g.AddComponent<Surface>().type = type;
        foreach (var b in all)
        {
            var o = g;
            if (b.yaw != 0f) { o = Child(g.transform, "Turned", layer); o.AddComponent<Surface>().type = type; o.transform.localPosition = b.middle; o.transform.localRotation = Quaternion.Euler(0f, b.yaw, 0f); }
            var c = o.AddComponent<BoxCollider>(); c.size = b.size; c.center = b.yaw != 0f ? Vector3.zero : b.middle;
        }
    }

    /// Two rows of old slabs for the wheels over the grass, from the floor to the paved way. It lies a little lower: there they end.
    static float Tracks(Transform t, CityMeshes file)
    {
        const float Half = 0.22f, Out = 0.74f, Step = 0.5f, Gap = 0.03f, Lower = 0.035f, Most = 9f;
        var g = new GroundBuilder { single = new GroundChunk(), surface = SurfaceKind.None }; float far = 0f;
        float High(float x, float z) { var p = t.TransformPoint(new Vector3(x, 0f, z)); return Ground(new Vector2(p.x, p.z), t.position.y); }
        GV V(float x, float z, Color32 c, float up) { var p = t.TransformPoint(new Vector3(x, 0f, z)); p.y = High(x, z) + up; var v = GroundBuilder.Flat(p, GroundLayer.Concrete, c, Vector3.up); v.wear = 0; return v; }
        foreach (float side in new[] { -Out, Out })
            for (float z = ThiefYard.Front; z < Most; z += Step)
            {
                if (High(side, z + Step) < High(side, z) - Lower) { far = Mathf.Max(far, z); break; }
                float shade = 0.90f + 0.16f * Mathf.Repeat(z * 7.3f + side * 3.1f, 1f); var c = GroundBuilder.Tint(shade, shade * 0.99f, shade * 0.95f);       // no slab is like the next
                g.Quad(V(side - Half, z + Gap, c, 0.02f), V(side + Half, z + Gap, c, 0.02f), V(side + Half, z + Step - Gap, c, 0.02f), V(side - Half, z + Step - Gap, c, 0.02f));
            }
        if (g.single.tri.Count == 0) return far;
        var name = $"Slabs {Mathf.RoundToInt(t.position.x)}"; var o = Child(t, "Slabs").transform;
        Until(o, 90f, View(o, "Slabs", Keep(file, GroundMesh(g.single, name)), groundMat, Layers.Ground, 0, false));
        return far;
    }

    /// The materials of its parts, by their names in the model.
    static Dictionary<string, Material> ThiefPaints()
    {
        var props = AssetDatabase.LoadAssetAtPath<Material>(KitDir + "/Materials/Kit_props.mat");
        if (!props) Debug.LogError("[Thieves] no material for the walls");
        Material Like(string name, float bright)                                // the kit's own pictures, lighter
        {
            string path = $"{ThiefPicture}_{name}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m) { m = new Material(props); AssetDatabase.CreateAsset(m, path); }
            m.shader = props.shader; m.CopyPropertiesFromMaterial(props); Bright(m, bright); return m;
        }
        void Bright(Material m, float bright) { m.SetFloat("_Bright", bright); m.SetFloat("_Windows", 0f); m.enableInstancing = true; EditorUtility.SetDirty(m); }
        var own = AssetDatabase.LoadAssetAtPath<Material>(ThiefPicture + ".mat");
        if (!own) { own = new Material(Shader.Find("UZ/KitBuilding")); AssetDatabase.CreateAsset(own, ThiefPicture + ".mat"); }
        own.SetTexture("_BaseMap", PoliceBuilder.Picture(ThiefPicture + ".png")); own.SetFloat("_Relief", 0f); Bright(own, RoomBright);
        return new Dictionary<string, Material> { ["props"] = props, ["room"] = Like("room", RoomBright), ["rubber"] = Like("rubber", RubberBright), ["thieves"] = own };
    }
}
