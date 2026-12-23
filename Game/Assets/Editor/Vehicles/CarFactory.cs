using UnityEngine;

/// Builds plain test cars and test grounds in code: body boxes, CarRig, CarController. For tests and tuning scenes.
public static class CarFactory
{
    /// The finished model of this car, or null while it does not exist.
    public static GameObject Prefab(string id) => UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Cars/{id}.prefab");

    /// The real car from its prefab, ready to drive.
    public static CarController FromPrefab(CarSpec spec, GameObject prefab)
    {
        var go = Object.Instantiate(prefab);
        go.name = "Car " + spec.id;
        var car = go.GetComponent<CarController>();
        if (!car) car = go.AddComponent<CarController>();
        car.spec = spec;
        car.Init();
        Physics.SyncTransforms();
        return car;
    }

    /// A box car with the sizes of the spec. No model needed.
    public static CarController Build(CarSpec spec, Vector3 position = default, Quaternion? rotation = null)
    {
        var go = new GameObject("Car " + spec.id) { layer = Layers.Car };
        go.SetActive(false);                                       // CarController wakes up when everything is in place
        go.transform.SetPositionAndRotation(position, rotation ?? Quaternion.identity);
        go.AddComponent<Rigidbody>();

        var rig = go.AddComponent<CarRig>();
        rig.wheelRadius = spec.wheelRadius;
        rig.bounds = new Bounds(new Vector3(0f, spec.size.y * 0.5f, 0f), spec.size);
        rig.driverEye = new Vector3(-spec.size.x * 0.22f, spec.size.y * (spec.size.y > 1.8f ? 0.75f : 0.81f), spec.size.y > 1.8f ? spec.size.z * 0.33f : 0f);
        rig.body = new GameObject("Body").transform;
        rig.body.SetParent(go.transform, false);
        for (int i = 0; i < 4; i++)
        {
            var w = new GameObject("Wheel_" + (i < 2 ? "F" : "R") + (i % 2 == 0 ? "L" : "R")).transform;
            w.SetParent(go.transform, false);
            float track = i < 2 ? spec.trackFront : spec.trackRear;
            w.localPosition = new Vector3((i % 2 == 0 ? -0.5f : 0.5f) * track, spec.wheelRadius, (i < 2 ? 0.5f : -0.5f) * spec.wheelbase);
            rig.wheels[i] = w;
        }
        rig.steeringWheel = new GameObject("SteeringWheel").transform;
        rig.steeringWheel.SetParent(rig.body, false);
        rig.steeringWheel.SetLocalPositionAndRotation(rig.driverEye + new Vector3(0f, -0.32f, 0.45f), Quaternion.Euler(-25f, 0f, 0f));
        AddColliders(go.transform, spec);

        var car = go.AddComponent<CarController>();
        car.spec = spec;
        go.SetActive(true);
        car.Init();
        Physics.SyncTransforms();
        return car;
    }

    /// Simple visible shape: a box for the body, one for the cabin, cylinders for the tyres.
    public static void AddBoxLook(CarController car, Material paint, Material dark)
    {
        var spec = car.spec; var rig = car.Rig;
        float w = spec.size.x, h = spec.size.y, l = spec.size.z; bool tall = h > 1.8f;
        void Part(Vector3 centre, Vector3 size, Material m)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(rig.body, false); g.transform.localPosition = centre; g.transform.localScale = size;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
        }
        float low = spec.wheelRadius * 0.7f, waist = tall ? h * 0.42f : h * 0.62f;
        Part(new Vector3(0f, (low + waist) * 0.5f, 0f), new Vector3(w, waist - low, l), paint);
        Part(new Vector3(0f, (waist + h) * 0.5f, tall ? 0f : -l * 0.04f), new Vector3(w * (tall ? 0.97f : 0.8f), h - waist, l * (tall ? 0.985f : 0.5f)), dark);
        for (int i = 0; i < 4; i++)
        {
            var g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(rig.wheels[i], false); g.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            g.transform.localScale = new Vector3(spec.wheelRadius * 2f, spec.tyreWidth * 0.5f, spec.wheelRadius * 2f);
            g.GetComponent<MeshRenderer>().sharedMaterial = dark;
        }
    }

    /// Boxes that clear a 15 cm kerb also when the nose dives: the bumpers start higher than the floor.
    public static void AddColliders(Transform car, CarSpec spec)
    {
        float w = spec.size.x, h = spec.size.y, l = spec.size.z, r = spec.wheelRadius;
        bool tall = h > 1.8f;                                       // van, bus: one box up to the roof
        var root = new GameObject("Colliders") { layer = Layers.Car }.transform;
        root.SetParent(car, false);
        float floor = r * 0.85f, sill = r * 1.15f, waist = tall ? h * 0.97f : h * 0.64f;
        Box(root, new Vector3(0f, (floor + waist) * 0.5f, 0f), new Vector3(w * 0.96f, waist - floor, spec.wheelbase * 0.95f));
        Box(root, new Vector3(0f, (sill + waist) * 0.5f, 0f), new Vector3(w * 0.94f, waist - sill, l * 0.98f));
        if (!tall) Box(root, new Vector3(0f, h * 0.79f, -l * 0.04f), new Vector3(w * 0.74f, h * 0.38f, l * 0.48f));
    }

    static void Box(Transform parent, Vector3 centre, Vector3 size)
    {
        var b = parent.gameObject.AddComponent<BoxCollider>();
        b.center = centre; b.size = size;
    }

    /// Flat ground, top at y = 0.
    public static GameObject Ground(float size = 2400f, SurfaceType surface = SurfaceType.Asphalt)
    {
        var g = Block("Ground", new Vector3(0f, -1f, 0f), new Vector3(size, 2f, size), Quaternion.identity);
        if (surface != SurfaceType.Asphalt) g.AddComponent<Surface>().type = surface;
        return g;
    }

    /// A box on the ground layer (kerb, ramp, slope) or, with layer, a wall.
    public static GameObject Block(string name, Vector3 centre, Vector3 size, Quaternion rotation, int layer = Layers.Ground)
    {
        var g = new GameObject(name) { layer = layer };
        g.transform.SetPositionAndRotation(centre, rotation);
        g.AddComponent<BoxCollider>().size = size;
        Physics.SyncTransforms();
        return g;
    }
}
