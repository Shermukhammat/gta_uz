using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// The player's own field west of the city: a short runway, an apron and a steel hall for three jets and six cars. The meshes of the hall come
/// from Blender/kit/hangar.py; ground, fence, gate and road are laid by AirfieldBuilder like those of the airport. The game part is Hangar.
public static partial class CityBuilder
{
    const string HallDir = PlaneBuilder.Dir + "/Hangar";
    const float HallAt = 29f, HallHalfW = 33f, HallHalfD = 16f;                    // w of its middle; half of its width and depth
    static readonly string[] HangarJets = { "j10", "f35", "su57", "f22" };

    /// The front of the hall looks west, away from the city: that is where the sun of the game stands.
    static Field OwnField() => new Field
    {
        name = Garages.Hangar.name, middle = new Vector2(-1175f, 450f), u = Vector2.down, w = Vector2.right,
        halfU = 480f, lowW = -95f, highW = 95f, runway = -62f, touch = 290f, sign = "sign_hangar", arch = GroundBuilder.Tint(0.30f, 0.32f, 0.37f)
    };

    static List<Area> OwnPavement(Field f)
    {
        var l = new List<Area>(); float R = f.runway;
        void Put(float u0, float w0, float u1, float w1, GroundLayer layer, Color32 c, bool tracks = false) => Add(l, u0, w0, u1, w1, layer, c, tracks);
        Color32 road = GroundBuilder.Tint(0.95f), slab = GroundBuilder.Tint(0.8f, 0.9f, 1.02f), sun = GroundBuilder.Tint(1.75f, 0.85f, 0.3f);
        Put(-460, R - 18, 460, R + 18, GroundLayer.AsphaltOld, GroundBuilder.Tint(0.75f));
        Put(-450, R - 15, 450, R + 15, GroundLayer.Asphalt, GroundBuilder.Tint(0.82f), true);
        Put(-48, R + 18, 48, HallAt - HallHalfD, GroundLayer.Concrete, slab);                         // apron
        Put(-36, HallAt - HallHalfD, 36, HallAt + HallHalfD, GroundLayer.Concrete, slab);             // a rim around the hall
        Put(-36, HallAt + HallHalfD, 43, 78, GroundLayer.Asphalt, road); Put(34, -20, 43, 78, GroundLayer.Asphalt, road);     // yard behind it, way round it
        Put(-GateHalf + 2f, 78, GateHalf - 2f, f.highW, GroundLayer.Asphalt, road);
        // The hall brings its own floor, only the collider goes on under it.
        l.Add(new Area { u0 = -HallHalfW + 0.3f, u1 = HallHalfW - 0.3f, w0 = HallAt - HallHalfD, w1 = HallAt + HallHalfD - 0.3f, hole = true });
        l.Add(new Area { u0 = 19.6f, u1 = 25.2f, w0 = HallAt + HallHalfD - 0.3f, w1 = HallAt + HallHalfD + 0.1f, hole = true });
        // paint of the runway
        foreach (float s in new[] { -1f, 1f })
        {
            Put(-450, R + s * 14.2f, 450, R + s * 13.5f, GroundLayer.Concrete, Line);
            foreach (float side in new[] { -1f, 1f }) for (int k = 0; k < 4; k++) Put(s * 444, R + side * (2.2f + k * 2.9f), s * 420, R + side * (3.9f + k * 2.9f), GroundLayer.Concrete, Line);
            foreach (float t in new[] { 4.5f, -7.5f }) Put(s * 310, R + t, s * 272, R + t + 3f, GroundLayer.Concrete, Line);
        }
        for (float u = -395f; u < 380f; u += 50f) Put(u, R - 0.4f, u + 30f, R + 0.4f, GroundLayer.Concrete, Line);
        // from the stands to the runway, with a line to stop at
        foreach (float x in new[] { -8.25f, 8.25f, 24.75f }) Put(-x - 0.1f, R + 21.4f, -x + 0.1f, HallAt - HallHalfD, GroundLayer.Concrete, Yellow);
        Put(-46, R + 20.6f, 46, R + 21f, GroundLayer.Concrete, Yellow); for (float u = -46f; u < 45f; u += 3f) Put(u, R + 19.6f, u + 1.8f, R + 20f, GroundLayer.Concrete, Yellow);
        Put(-47.5f, HallAt - HallHalfD - 0.6f, 33, HallAt - HallHalfD - 0.3f, GroundLayer.Concrete, sun);
        for (float w = 80f; w < f.highW - 3f; w += 5f) Put(-0.08f, w, 0.08f, w + 2.6f, GroundLayer.Concrete, Line);
        return l;
    }

    static Hangar OwnHangar(Field f, Dictionary<string, GameObject> planes, CityMeshes file)
    {
        // Its own axes: x to the right when one looks out of the doors, z towards the runway.
        var hall = Child(f.root, "Hall", Layers.Building).transform; hall.SetPositionAndRotation(f.P(0f, HallAt, -0.02f), f.Face(0f, -1f));
        var h = hall.gameObject.AddComponent<Hangar>();
        Levels(hall, "Shell", HallMeshes("hangar", file), 120f, 475f);
        HallWalls(hall);

        Transform Hang(string name, Mesh[] m, float wide, Vector3 at)                                 // a door: hangs from its upper edge
        {
            var d = Levels(hall, name, m, 90f); d.localPosition = at;
            var c = d.gameObject.AddComponent<BoxCollider>(); c.center = new Vector3(0f, -at.y * 0.5f, 0f); c.size = new Vector3(wide, at.y, 0.4f);
            return d;
        }
        Mesh[] cloth = HallMeshes("jet_door", file), steel = HallMeshes("car_door", file);
        var stand = new[] { -8.25f, 8.25f, 24.75f };
        h.doors = stand.Select((x, i) => Hang("Door " + (i + 1), cloth, 16.5f, new Vector3(x, 8.2f, 15.72f))).Append(Hang("Car door", steel, 5.6f, new Vector3(-22.4f, 4.2f, -15.88f))).ToArray();

        Transform Point(string name, float x, float z, float yaw) { var p = Child(hall, name).transform; p.localPosition = new Vector3(x, 0.02f, z); p.localRotation = Quaternion.Euler(0f, yaw, 0f); return p; }
        h.stands = stand.Select((x, i) => Point("Stand" + (i + 1), x, -1f, 0f)).ToArray();
        h.cars = Enumerable.Range(0, Garages.Hangar.places).Select(i => Point("Car" + (i + 1), -29.4f, -12.9f + 4.2f * i, 90f)).ToArray();
        h.desks = new[] { Point("Desk", 0f, -20.5f, 180f), Point("Desk inside", -22.5f, 12.2f, 180f) };
        h.models = HangarJets.Where(planes.ContainsKey).Select(id => planes[id].GetComponent<Jet>()).ToArray();
        if (h.models.Length < MyJets.Kinds.Length) Debug.LogError("[Hangar] a jet of the shop has no model");

        Tanker(hall, file);

        Vector3 At(float x, float y, float z) => hall.TransformPoint(new Vector3(x, y, z));
        Sign(f, "sign_hangar", At(-24.75f, 7.85f, 16.22f), hall.rotation, 13f, 1.63f); Sign(f, "sign_hangar", At(0f, 5.75f, -16.14f), hall.rotation * Quaternion.Euler(0f, 180f, 0f), 11.2f, 1.4f);
        h.forSale = new[] { Sign(f, "sign_sale", At(-24.75f, 4.9f, 16.22f), hall.rotation, 7f, 1.75f), Sign(f, "sign_sale", At(0f, 3.95f, -16.14f), hall.rotation * Quaternion.Euler(0f, 180f, 0f), 7f, 1.75f) };

        foreach (float s in new[] { -1f, 1f }) House(f, "lamp_double", s * 22f, 80f, 0f, 1f);
        for (float u = 14f; u < 96f; u += 9f) { House(f, "poplar", u, 87f, 0f, 1f); House(f, "poplar", -u, 87f, 0f, 1f); }
        Windsock(f, -60f, -30f);
        return h;
    }

    static Mesh[] HallMeshes(string name, CityMeshes file) => KitMeshFile.Read($"{HallDir}/{name}.bytes").Select((d, i) => { var m = new Mesh { name = $"{name} {i}" }; KitMeshFile.Fill(m, d); return Keep(file, m); }).ToArray();

    /// One object with its levels. far: how far each but the last is shown, m.
    static Transform Levels(Transform parent, string name, Mesh[] meshes, params float[] far)
    {
        var g = Child(parent, name, Layers.Building); var mat = AssetDatabase.LoadAssetAtPath<Material>(KitDir + "/Materials/Kit_props.mat");
        if (!mat) Debug.LogError("[Hangar] no material for the hall");
        var r = meshes.Select((m, i) => (Renderer)View(g.transform, "LOD" + i, m, mat, Layers.Building, 0, i < 2)).ToArray();
        var group = g.AddComponent<LODGroup>(); group.SetLODs(r.Select((x, i) => new LOD(0.9f - 0.1f * i, new[] { x })).ToArray()); group.RecalculateBounds();
        // Distance to a share of the picture height, for a 60 degree camera. The last level stays to the horizon.
        group.SetLODs(r.Select((x, i) => new LOD(i < far.Length ? group.size / (1.1547f * far[i]) : 0.001f, new[] { x })).ToArray());
        return g.transform;
    }

    /// The fuel truck at its place on the apron (Blender/planes/truck.py): body and six wheels, three levels each.
    static void Tanker(Transform hall, CityMeshes file)
    {
        var g = Child(hall, "Fuel truck", Layers.Prop); var t = g.AddComponent<FuelTruck>(); t.toolMaterial = GameBuilder.ToolMaterial();
        var mat = AssetDatabase.LoadAssetAtPath<Material>(KitDir + "/Materials/Kit_props.mat"); Mesh[] body = HallMeshes("fuel_truck", file), wheel = HallMeshes("fuel_wheel", file);
        var levels = body.Select((m, i) => new System.Collections.Generic.List<Renderer> { View(g.transform, "Body" + i, m, mat, Layers.Prop, 0, i < 2) }).ToArray();
        t.wheels = FuelTruck.Wheels.Select((at, k) =>
        {
            var w = Child(g.transform, "Wheel" + k, Layers.Prop).transform; w.localPosition = at; w.localRotation = Quaternion.Euler(0f, at.x < 0f ? 180f : 0f, 0f);
            for (int i = 0; i < levels.Length; i++) levels[i].Add(View(w, "LOD" + i, wheel[Mathf.Min(i, wheel.Length - 1)], mat, Layers.Prop, 0, i < 1));
            return w;
        }).ToArray();
        var group = g.AddComponent<LODGroup>(); group.SetLODs(levels.Select((l, i) => new LOD(0.9f - 0.1f * i, l.ToArray())).ToArray()); group.RecalculateBounds(); float[] far = { 22f, 70f, 420f };
        group.SetLODs(levels.Select((l, i) => new LOD(group.size / (1.1547f * far[i]), l.ToArray())).ToArray());
        var rb = g.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.interpolation = RigidbodyInterpolation.None;
        void Box(Vector3 at, Vector3 size) { var c = g.AddComponent<BoxCollider>(); c.center = at; c.size = size; }
        Box(new Vector3(0f, 1.42f, -1.35f), new Vector3(2.94f, 1.75f, 5.2f)); Box(new Vector3(0f, 1.50f, 2.6f), new Vector3(2.7f, 1.9f, 2.7f));
        g.AddComponent<Surface>().type = SurfaceType.Metal;
        g.transform.localPosition = FuelTruck.Place; g.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
    }

    /// Thick boxes: nothing drives or flies through them. The openings of the doors stay free, the doors have their own.
    static void HallWalls(Transform hall)
    {
        var g = Child(hall, "Walls", Layers.Building); g.AddComponent<Surface>().type = SurfaceType.Metal;
        void Block(float x0, float y0, float z0, float x1, float y1, float z1) { var c = g.AddComponent<BoxCollider>(); c.center = new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f; c.size = new Vector3(x1 - x0, y1 - y0, z1 - z0); }
        const float W = HallHalfW, D = HallHalfD, T = 0.45f, High = 9.6f, Ridge = 12.4f;
        Block(-W, -0.5f, -D, -W + T, High, D); Block(W - T, -0.5f, -D, W, High, D);                                   // ends
        Block(-W, -0.5f, -D, -25.2f, High, -D + T); Block(-19.6f, -0.5f, -D, W, High, -D + T); Block(-25.2f, 4.2f, -D, -19.6f, High, -D + T);     // back, with the way in for cars
        Block(-W, -0.5f, D - T, -16.2f, High, D + 0.1f); Block(-16.5f, 8.2f, D - 0.9f, W, High, D + 0.1f);          // front beside and above the doors
        Block(-32.2f, 0f, 15f, -28.9f, 2.5f, D); Block(-26.6f, 0f, 14.8f, -20.4f, 1f, D); Block(-19.3f, 0f, 14.2f, -17.4f, 1f, D);          // shelf, bench, barrels
        foreach (float s in new[] { -1f, 1f })
        {
            var roof = Child(hall, "Roof", Layers.Building); roof.AddComponent<Surface>().type = SurfaceType.Metal;
            float slope = Mathf.Atan2(Ridge - High, D) * Mathf.Rad2Deg, along = new Vector2(D, Ridge - High).magnitude;
            roof.transform.localPosition = new Vector3(0f, (High + Ridge) * 0.5f, s * D * 0.5f); roof.transform.localRotation = Quaternion.Euler(s * slope, 0f, 0f);
            roof.AddComponent<BoxCollider>().size = new Vector3(2f * W + 0.9f, 0.3f, along + 0.9f);
        }
    }

    /// A mast with a striped sleeve that shows the wind.
    static void Windsock(Field f, float u, float w)
    {
        Box(f, u, w, 0f, 0.14f, 0.14f, 6.2f, GroundLayer.Concrete, GroundBuilder.Tint(1.4f)); Box(f, u, w, 0f, 0.9f, 0.9f, 0.25f, GroundLayer.Concrete, GroundBuilder.Tint(1.1f));
        const int Sides = 8, Bands = 5; f.mesh.surface = SurfaceKind.None;
        Vector3 from = f.P(u, w, 5.95f), along = new Vector3(f.u.x, -0.16f, f.u.y).normalized, side = Vector3.Cross(Vector3.up, along).normalized, up = Vector3.Cross(along, side);
        for (int b = 0; b < Bands; b++) for (int i = 0; i < Sides; i++)
        {
            GV P(int k, int j) { float a = j * Mathf.PI * 2f / Sides, r = Mathf.Lerp(0.42f, 0.2f, (float)k / Bands); Vector3 n = side * Mathf.Cos(a) + up * Mathf.Sin(a); return Wall(from + along * (0.15f + 0.62f * k) + n * r, n, GroundLayer.Concrete, b % 2 == 0 ? GroundBuilder.Tint(1.75f, 0.7f, 0.2f) : GroundBuilder.Tint(1.6f)); }
            f.mesh.Quad(P(b, i), P(b, i + 1), P(b + 1, i + 1), P(b + 1, i));
        }
    }
}
