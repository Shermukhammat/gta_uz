using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Builds every car prefab from Assets/Cars/Models (<id>.fbx, <id>.json, <id>_albedo.png, <id>_mask.png).
///   Tools/unity.ps1 -Method CarAssembler.BuildAll
/// Prefab layout is the one described in CarRig. Safe to run again at any time: prefabs keep their GUIDs.
public static class CarAssembler
{
    const string Models = "Assets/Cars/Models", Mats = "Assets/Cars/Materials", Prefabs = "Assets/Prefabs/Cars", Specs = "Assets/Data/Cars";
    static readonly string[] Corner = { "FL", "FR", "RL", "RR" };

    [Serializable] public class Box { public Vector3 c, s; }
    [Serializable] public class Hand { public string kind; public Vector3 at; public float tilt, zero, full, top, size; }
    /// Written by Blender/cars/finish.py next to the FBX. Unity axes, metres.
    [Serializable] public class Info
    {
        public string id;
        public Vector3 boundsMin, boundsMax;
        public Vector3[] wheels;                    // FL FR RL RR centres
        public float wheelRadius = 0.3f, tyreWidth = 0.18f, wheelbase = 2.5f, mass = 1050f;
        public Vector3 driverSeat, driverDoor, driverEye, exhaust, backSeat;
        public Vector3 fill, fillOut, plug, plugOut, valve;     // where fuel, the charger and gas go in and which way the body looks there (Blender/cars/filler.py)
        public bool hatch;                                      // the rear window opens together with the boot lid
        public bool hasDoor; public Vector3 doorPivot, doorHinge;   // the door meshes are made around doorPivot, the door turns around doorHinge (Blender/cars/hinges.py)
        public Vector3 wheelHub; public float wheelTilt;        // steering wheel centre and column angle, 0 = none
        public bool oldInside;                                  // <id>_cabin.fbx is the inside of the model with screens and hands added, not a new one
        public Hand[] needles = new Hand[0];                    // needles of the instruments, when the car has its own cabin (<id>_cabin.fbx)
        public Vector3[] headLamps, tailLamps, turnLamps = new Vector3[0];
        public Box[] colliders;
        public Vector2 plateStep; public int plateCols = 1, plateRows = 1;
        public CarPieceBuilder.Entry[] parts;                   // what can come off in a crash (Blender/cars/parts.py)
        public Color paint = new Color(0.86f, 0.87f, 0.86f);
        public float glassTint = 0.62f;
    }

    [MenuItem("UZ/Cars/Build all car prefabs")]
    public static void BuildAll()
    {
        CarSpecBuilder.BuildAll();                          // first: a prefab without its numbers would drive like the car of the defaults
        var ids = Directory.GetFiles(Models, "*.json").Select(Path.GetFileNameWithoutExtension).OrderBy(x => x).ToArray();
        Directory.CreateDirectory(Mats); Directory.CreateDirectory(Prefabs);
        var glass = Glass(); cabin = Inside("Cabin", "cabin");
        int ok = 0;
        foreach (var id in ids)
        {
            try { Build(id, glass); ok++; }
            catch (Exception e) { Debug.LogException(e); }
        }
        AssetDatabase.SaveAssets();
        foreach (string id in CarSpecLibrary.Ids) if (CarSpecLibrary.ModelOf(id) != id) Twin(CarSpecLibrary.ModelOf(id), id);
        Debug.Log($"[Cars] {ok} of {ids.Length} prefabs built in {Prefabs}");
        if (ok < ids.Length) throw new Exception($"[Cars] {ids.Length - ok} cars could not be made, the old prefabs do not fit the new models");
    }

    /// Another version of a car that looks the same: its own numbers on the same model.
    static void Twin(string of, string id)
    {
        var root = PrefabUtility.LoadPrefabContents($"{Prefabs}/{of}.prefab");
        try
        {
            root.name = id;
            var spec = AssetDatabase.LoadAssetAtPath<CarSpec>($"{Specs}/{id}.asset");
            Belongs(root, spec);
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{id}.prefab");
            if (!spec.prefab) { spec.prefab = prefab; EditorUtility.SetDirty(spec); }
            Debug.Log($"[Cars] {id}: the model of {of}, spec yes");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void Belongs(GameObject car, CarSpec spec)
    {
        if (!spec) throw new Exception($"[Cars] no numbers for {car.name}: is it in CarSpecLibrary.Ids?");
        car.GetComponent<Rigidbody>().mass = spec.mass;
        var so = new SerializedObject(car.GetComponent<CarController>());
        so.FindProperty("spec").objectReferenceValue = spec; so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static Info Load(string id) => JsonUtility.FromJson<Info>(File.ReadAllText($"{Models}/{id}.json"));

    static T Asset<T>(string path, Func<T> make) where T : UnityEngine.Object
    {
        var a = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!a) { a = make(); AssetDatabase.CreateAsset(a, path); }
        return a;
    }

    static Material Glass()
    {
        var m = Asset($"{Mats}/CarGlass.mat", () => new Material(Shader.Find("UZ/CarGlass")));
        m.shader = Shader.Find("UZ/CarGlass"); EditorUtility.SetDirty(m); return m;
    }

    static PhysicsMaterial Bodywork()
    {
        var p = Asset("Assets/Cars/Materials/CarBody.physicMaterial", () => new PhysicsMaterial("CarBody"));
        p.dynamicFriction = 0.28f; p.staticFriction = 0.32f; p.bounciness = 0.06f;      // slides along walls instead of sticking
        p.frictionCombine = PhysicsMaterialCombine.Average; EditorUtility.SetDirty(p); return p;
    }

    static Material cabin;          // one interior texture for all cars

    static Material Inside(string name, string files)
    {
        var m = Textured(name, files); m.SetFloat("_Fill", 2.6f); m.SetFloat("_Dirt", 0f); m.SetFloat("_Glow", 1.2f); EditorUtility.SetDirty(m);
        return m;
    }

    static Material Textured(string name, string files)
    {
        var m = Asset($"{Mats}/{name}.mat", () => new Material(Shader.Find("UZ/CarPaint")));
        m.shader = Shader.Find("UZ/CarPaint");
        m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Models}/{files}_albedo.png"));
        m.SetTexture("_MaskMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Models}/{files}_mask.png"));
        EditorUtility.SetDirty(m);
        return m;
    }

    static Material Paint(Info i)
    {
        var m = Textured(i.id, i.id);
        m.SetColor("_PaintColor", i.paint);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void Build(string id, Material glass)
    {
        var info = Load(id);
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{id}.fbx");
        if (!fbx) throw new Exception("[Cars] no model for " + id);
        var parts = new Dictionary<string, MeshFilter>();
        foreach (var f in fbx.GetComponentsInChildren<MeshFilter>(true)) parts[f.name] = f;
        // Blender/cars/cabin makes a better inside: it takes the place of the one in the model.
        var cab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{id}_cabin.fbx");
        if (cab) foreach (var f in cab.GetComponentsInChildren<MeshFilter>(true)) parts[f.name] = f;
        var mat = Paint(info);
        // A model with a good picture of its own inside keeps it; the needles and figures are in the shared one.
        var seats = File.Exists($"{Models}/{id}_cabin_albedo.png") ? Inside(id + "_Cabin", id + "_cabin") : cabin;

        var root = new GameObject(id) { layer = Layers.Car };
        try
        {
            var body = Child(root.transform, "Body", Vector3.zero);
            Renderer Part(string name, Transform parent, Material m, bool shadow = false, string rename = null)
            {
                if (!parts.TryGetValue(name, out var src)) return null;
                if (Quaternion.Angle(src.transform.rotation, Quaternion.identity) > 0.1f || (src.transform.lossyScale - Vector3.one).magnitude > 1e-3f)
                    throw new Exception($"[Cars] {id}/{name} is not clean: rotation {src.transform.eulerAngles}, scale {src.transform.lossyScale}");
                var t = Child(parent, rename ?? name, Vector3.zero);
                t.gameObject.AddComponent<MeshFilter>().sharedMesh = src.sharedMesh;
                var r = t.gameObject.AddComponent<MeshRenderer>();
                r.sharedMaterial = m;
                r.shadowCastingMode = shadow ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.Off;
                r.receiveShadows = !shadow;
                r.reflectionProbeUsage = shadow ? ReflectionProbeUsage.Off : ReflectionProbeUsage.BlendProbes;
                r.lightProbeUsage = shadow ? LightProbeUsage.Off : LightProbeUsage.BlendProbes;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                return r;
            }

            var lods = new List<Renderer>[4];
            for (int l = 0; l < 4; l++) lods[l] = new List<Renderer> { Part($"Body_LOD{l}", body, mat) };
            var paint = lods.Select(l => l[0]).Where(r => r).ToList();
            var windows = new List<Renderer> { Part("Glass", body, glass) };
            var inner = new List<Renderer> { Part("Interior", body, seats) };
            Transform door = null, steering = null;
            if (info.hasDoor)                               // own transform on the hinge; from LOD2 on it is part of the body
            {
                Vector3 hinge = info.doorHinge == Vector3.zero ? info.doorPivot : info.doorHinge;
                door = Child(body, "Door", hinge);
                Renderer Leaf(string name, Material m, string rename) { var r = Part(name, door, m, rename: rename); if (r) r.transform.localPosition = info.doorPivot - hinge; return r; }
                var d0 = Leaf("Door_LOD0", mat, "LOD0"); var d1 = Leaf("Door_LOD1", mat, "LOD1");
                lods[0].Add(d0); lods[1].Add(d1); paint.Add(d0); paint.Add(d1);
                windows.Add(Leaf("DoorGlass", glass, "Glass"));
                inner.Add(Leaf("DoorCard", seats, "Card"));
            }
            if (info.wheelTilt > 0f)
            {
                steering = Child(body, "SteeringWheel", info.wheelHub);
                steering.localRotation = Quaternion.Euler(info.wheelTilt, 0f, 0f);      // +Z along the column, away from the driver
                inner.Add(Part("SteeringWheel", steering, seats, rename: "LOD0"));
            }
            CabinGauges gauges = null;
            if (cab && info.needles != null && info.needles.Length > 0)
            {
                gauges = Child(body, "Gauges", Vector3.zero).gameObject.AddComponent<CabinGauges>();
                gauges.needles = info.needles.Select((h, i) =>
                {
                    var r = Part("Needle" + i, gauges.transform, cabin); inner.Add(r);
                    r.transform.localPosition = h.at; r.transform.localRotation = Quaternion.Euler(h.tilt, 0f, 0f);
                    return new CabinGauges.Needle { hand = r.transform, rpm = h.kind == "rpm", zero = h.zero, full = h.full, top = h.top, rest = r.transform.localRotation, figures = h.kind == "digits" ? h.size : 0f };
                }).ToArray();
                gauges.gameObject.SetActive(false);
            }
            inner.RemoveAll(r => !r); windows.RemoveAll(r => !r);
            lods[0].AddRange(windows);
            lods[0].AddRange(inner);
            var bodies = paint.Where(r => r).ToArray();
            var shadow = Part("Shadow", body, mat, shadow: true);
            lods[0].Add(shadow); lods[1].Add(shadow); lods[2].Add(shadow);

            var rig = root.AddComponent<CarRig>();
            for (int w = 0; w < 4; w++)
            {
                var t = Child(root.transform, "Wheel_" + Corner[w], info.wheels[w]);
                rig.wheels[w] = t;
                for (int l = 0; l < 2; l++) lods[l].Add(Part($"Wheel_{Corner[w]}_LOD{l}", t, mat, rename: "LOD" + l));
            }

            var cols = Child(root.transform, "Colliders", Vector3.zero);
            var phys = Bodywork();
            foreach (var b in info.colliders)
            {
                var c = cols.gameObject.AddComponent<BoxCollider>();
                c.center = b.c; c.size = b.s; c.sharedMaterial = phys;
            }

            // Distances at the game's 58 degree camera; Unity scales them with QualitySettings.lodBias.
            var group = root.AddComponent<LODGroup>();
            float size = Mathf.Max(info.boundsMax.x - info.boundsMin.x, info.boundsMax.y, info.boundsMax.z - info.boundsMin.z);
            float At(float d) => Mathf.Clamp(size / (2f * d * Mathf.Tan(29f * Mathf.Deg2Rad)), 0.004f, 0.95f);
            float k = Mathf.Max(1f, size / 5.5f);                     // a bus is big on the screen for longer
            group.SetLODs(new[]
            {
                new LOD(At(11f * k), lods[0].Where(r => r).ToArray()),
                new LOD(At(34f * k), lods[1].Where(r => r).ToArray()),
                new LOD(At(85f * k), lods[2].Where(r => r).ToArray()),
                new LOD(At(450f * k), lods[3].Where(r => r).ToArray()),
            });
            group.fadeMode = LODFadeMode.None;
            group.localReferencePoint = new Vector3(0f, info.boundsMax.y * 0.5f, (info.boundsMin.z + info.boundsMax.z) * 0.5f);
            group.size = size;

            rig.body = body; rig.lod = group;
            rig.paintRenderers = bodies; rig.lampRenderers = bodies; rig.cabinRenderers = inner.ToArray(); rig.cabinColours = cabin; rig.cabinPaint = cab && !info.oldInside; rig.gauges = gauges;
            rig.glassRenderers = windows.ToArray();
            rig.pieces = CarPieceBuilder.Make(id, info.parts, info.doorPivot, parts, info.hatch);
            rig.bounds = new Bounds((info.boundsMin + info.boundsMax) * 0.5f, info.boundsMax - info.boundsMin);
            rig.wheelRadius = info.wheelRadius;
            rig.driverSeat = info.driverSeat; rig.backSeat = info.backSeat; rig.driverDoor = info.driverDoor; rig.driverEye = CarRig.EyeFor(info.driverSeat, info.driverEye); rig.exhaust = info.exhaust;
            rig.fill = info.fill; rig.fillOut = info.fillOut; rig.plug = info.plug; rig.plugOut = info.plugOut; rig.valve = info.valve;
            rig.door = door; rig.steeringWheel = steering;
            rig.headLamps = info.headLamps; rig.tailLamps = info.tailLamps; rig.turnLamps = info.turnLamps;

            var spec = AssetDatabase.LoadAssetAtPath<CarSpec>($"{Specs}/{id}.asset");
            var rb = root.AddComponent<Rigidbody>();
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            root.AddComponent<CarController>();
            Belongs(root, spec);

            root.AddComponent<CarLook>();

            foreach (var t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = Layers.Car;
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{Prefabs}/{id}.prefab");
            if (!spec.prefab) { spec.prefab = prefab; EditorUtility.SetDirty(spec); }
            string Tris(int l) => lods[l].Where(r => r && r != shadow).Sum(r => { var f = r.GetComponent<MeshFilter>().sharedMesh; return (long)f.GetIndexCount(0) / 3; }).ToString();
            Debug.Log($"[Cars] {id}: LOD triangles {Tris(0)} / {Tris(1)} / {Tris(2)} / {Tris(3)}, size {rig.bounds.size.x:F3} x {rig.bounds.size.y:F3} x {rig.bounds.size.z:F3}, submeshes {bodies[0].GetComponent<MeshFilter>().sharedMesh.subMeshCount}, spec yes");
        }
        finally { UnityEngine.Object.DestroyImmediate(root); }
    }

    static Transform Child(Transform parent, string name, Vector3 at)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false); t.localPosition = at;
        return t;
    }
}
