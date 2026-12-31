using System.Collections.Generic;
using UnityEngine;

/// Parts of cars that lie on the road after a crash. They stay there: only when there are too many, the oldest one that nobody
/// sees goes. Everything comes from pools, so a crash makes no garbage once a few parts have fallen. One object, made when first needed.
/// A part never holds a car: for the physics engine the two do not touch. What comes under a bumper is kicked away (Brush).
public class CarDebris : MonoBehaviour
{
    const float Seen = 115f, Safe = 60f;                 // m: farther parts are not drawn, nearer ones are never taken away

    static CarDebris instance;
    readonly List<CarDebrisPiece> lying = new List<CarDebrisPiece>(48);       // the oldest first
    readonly Stack<CarDebrisPiece> bodies = new Stack<CarDebrisPiece>();
    readonly Stack<PieceLook> looks = new Stack<PieceLook>();
    float wait;

    /// How many parts may lie around.
    public static int Most => Quality.Tier == QualityTier.Low ? 16 : Quality.Tier == QualityTier.Medium ? 30 : 48;
    public static int Count => instance ? instance.lying.Count : 0;
    public static IReadOnlyList<CarDebrisPiece> All => instance ? instance.lying : none;
    static readonly List<CarDebrisPiece> none = new List<CarDebrisPiece>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => instance = null;

    static CarDebris Get()
    {
        if (instance) return instance;
        instance = new GameObject("CarDebris") { hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave }.AddComponent<CarDebris>();
        // Parts touch the ground and buildings. People, cars, wheels and each other they do not.
        for (int l = 0; l < 32; l++)
            Physics.IgnoreLayerCollision(Layers.Debris, l, !(l == 0 || l == Layers.Ground || l == Layers.Building || l == Layers.Prop));
        return instance;
    }

    /// Something to draw a loose part with.
    public static PieceLook Look() { var d = Get(); return d.looks.Count > 0 ? Use(d.looks.Pop()) : new PieceLook(); }
    static PieceLook Use(PieceLook l) { l.go.SetActive(true); return l; }

    public static void Back(PieceLook look)
    {
        if (look == null || !look.go) return;
        look.Rest();
        if (!instance) { if (Application.isPlaying) Destroy(look.go); else DestroyImmediate(look.go); return; }
        look.t.SetParent(instance.transform, false); look.go.SetActive(false);
        instance.looks.Push(look);
    }

    /// A part leaves its car and flies on. It keeps the place it had, speed and spin are in world space.
    public static CarDebrisPiece Throw(PieceLook look, float mass, Vector3 speed, Vector3 spin, CarController from, Vector2 wheel = default)
    {
        var d = Get();
        CarDebrisPiece b = null;
        while (d.bodies.Count > 0 && !b) b = d.bodies.Pop();
        if (!b) b = CarDebrisPiece.Make();
        d.lying.Add(b);
        b.Begin(look, mass, speed, spin, wheel);
        d.Limit();
        return b;
    }

    /// A wheel leaves its car and rolls on. speed in world space.
    public static CarDebrisPiece ThrowWheel(CarController car, int i, Vector3 speed)
    {
        var wheel = car.Rig ? car.Rig.wheels[i] : null; if (!wheel) return null;
        MeshFilter near = null, rough = null;
        foreach (var f in wheel.GetComponentsInChildren<MeshFilter>(true)) if (f.sharedMesh && f.name != "Disc") { if (!near) near = f; else if (!rough) rough = f; }
        if (!near || !near.TryGetComponent<Renderer>(out var like)) return null;
        float radius = car.Machine.wheels[i].tall, half = car.Spec.tyreWidth * 0.5f;
        var look = Look();
        look.WearWheel(new CarPiece { part = CarPart.Rest, size = new Vector3(half * 2f, radius * 2f, radius * 2f), mesh = near.sharedMesh }, like, rough ? rough.sharedMesh : null);
        look.t.SetParent(car.transform, false); look.t.SetPositionAndRotation(wheel.position + Vector3.up * Mathf.Max(0f, radius - car.Machine.wheels[i].radius), near.transform.rotation);
        Vector3 axle = car.transform.right; float roll = Vector3.Dot(speed, car.transform.forward) / radius;
        var d = Throw(look, 15f, speed, axle * roll + car.transform.forward * Random.Range(-0.6f, 0.6f) + Vector3.up * Random.Range(-0.7f, 0.7f), car, new Vector2(half, radius));
        d.Face = Mathf.Sign(car.Rig.WheelRest(i).x * Vector3.Dot(d.transform.right, axle));
        return d;
    }

    /// Everything off the road: a new game, a rest at home.
    public static void Sweep() { if (instance) while (instance.lying.Count > 0) instance.Take(instance.lying.Count - 1); }

    void Take(int i)
    {
        var b = lying[i]; lying.RemoveAt(i);
        if (!b) return;
        Back(b.End()); b.transform.SetParent(transform, false); bodies.Push(b);
    }

    void Limit()
    {
        int most = Most;
        for (int i = 0; i < lying.Count - 1 && lying.Count > most;)
        {
            if (lying[i] && InTheWay(lying[i].transform.position)) i++;
            else Take(i);
        }
        while (lying.Count > most * 3 / 2) Take(0);
    }

    /// Near enough, or in the picture: may not vanish.
    static bool InTheWay(Vector3 at)
    {
        if (!Game.Focus) return false;
        if ((at - Game.Focus.position).sqrMagnitude < Safe * Safe) return true;
        var c = Camera.main;
        if (!c) return false;
        Vector3 v = c.WorldToViewportPoint(at);
        return v.z > 0f && v.z < Seen && v.x > -0.05f && v.x < 1.05f && v.y > -0.05f && v.y < 1.05f;
    }

    void FixedUpdate()
    {
        if (lying.Count == 0) return;
        for (int i = 0; i < CarRegistry.All.Count; i++) if (CarRegistry.All[i] is CarController c && c && c.Simulated) Brush(c);
    }

    /// Kicks everything out of the way that the front of this car (or its tail in reverse) has reached. Returns how many parts.
    public static int Brush(CarController car)
    {
        if (!instance || !car.Rig || car.Body.isKinematic) return 0;
        Vector3 v = car.Body.linearVelocity; float speed = v.magnitude; int kicked = 0;
        if (speed < 0.3f) return 0;
        var t = car.transform; var b = car.Rig.bounds; float way = Mathf.Sign(Vector3.Dot(v, t.forward)), far = b.extents.z + b.extents.x + 1f;
        for (int i = 0; i < instance.lying.Count; i++)
        {
            var p = instance.lying[i];
            if (!p || !p.Ready || (p.transform.position - t.position).sqrMagnitude > far * far) continue;
            Vector3 l = t.InverseTransformPoint(p.transform.position) - b.center;
            float ahead = b.extents.z - l.z * way;                                                   // m behind the edge that goes first
            if (Mathf.Abs(l.x) > b.extents.x + 0.15f || ahead < -0.25f || ahead > 0.9f || l.y > 0.2f) continue;
            if (Vector3.Dot(p.Body.linearVelocity, v) > speed * speed * 0.9f) continue;              // it is already faster
            float side = Mathf.Abs(l.x) < 0.1f ? (i % 2 == 0 ? 1f : -1f) : Mathf.Sign(l.x);
            p.Kick(v * 0.95f + t.right * (side * (1f + speed * 0.14f)) + t.up * Mathf.Min(2.2f, 0.4f + speed * 0.1f), speed);
            kicked++;
        }
        return kicked;
    }

    void Update()
    {
        wait -= Time.deltaTime;
        if (wait > 0f) return;
        wait = 0.4f;
        Vector3 eye = Game.Focus ? Game.Focus.position : transform.position;
        for (int i = lying.Count - 1; i >= 0; i--)
        {
            var b = lying[i];
            if (!b || b.transform.position.y < -40f) { Take(i); continue; }                    // fell out of the world
            float far = (b.transform.position - eye).magnitude; b.See(far < Seen); b.Look?.Away(far);
        }
        Limit();
    }
}
