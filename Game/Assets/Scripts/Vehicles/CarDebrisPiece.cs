using UnityEngine;

/// One part of a car on the road: a light body with one box around it. Cars push it aside, it clatters when it falls.
public class CarDebrisPiece : MonoBehaviour
{
    public Rigidbody Body { get; private set; }
    public CarPart Part { get; private set; }
    public PieceLook Look { get; private set; }
    BoxCollider box;
    CarController from;
    float free, quiet;                                  // s until it may touch its own car, s until the next sound
    static PhysicsMaterial metal;

    internal static CarDebrisPiece Make()
    {
        if (!metal) metal = new PhysicsMaterial("CarPart") { dynamicFriction = 0.45f, staticFriction = 0.5f, bounciness = 0.22f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Maximum };
        var g = new GameObject("Part") { layer = Layers.Debris, hideFlags = Application.isPlaying ? HideFlags.None : HideFlags.DontSave };
        var p = g.AddComponent<CarDebrisPiece>();
        p.box = g.AddComponent<BoxCollider>(); p.box.sharedMaterial = metal;
        p.Body = g.AddComponent<Rigidbody>();
        p.Body.interpolation = RigidbodyInterpolation.Interpolate; p.Body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        p.Body.maxDepenetrationVelocity = 2.5f; p.Body.maxAngularVelocity = 16f; p.Body.linearDamping = 0.12f; p.Body.angularDamping = 0.6f;
        return p;
    }

    internal void Begin(PieceLook look, float mass, Vector3 speed, Vector3 spin, CarController car)
    {
        Look = look; Part = look.Of.part; from = car;
        gameObject.SetActive(true);
        Vector3 at = look.t.TransformPoint(look.Of.center); Quaternion turn = look.t.rotation;
        transform.SetParent(null, false); transform.SetPositionAndRotation(at, turn);
        look.t.SetParent(transform, false); look.t.localRotation = Quaternion.identity; look.t.localPosition = -look.Of.center;
        look.Shadow(true);
        // A little smaller than the part: panels are bent, a box around them would let them float over the road.
        Vector3 s = look.Of.size; box.size = new Vector3(Mathf.Max(0.05f, s.x * 0.94f), Mathf.Max(0.05f, s.y * 0.86f), Mathf.Max(0.05f, s.z * 0.88f));
        Body.mass = mass; Body.position = at; Body.rotation = turn;
        Body.linearVelocity = speed; Body.angularVelocity = spin; Body.WakeUp();
        quiet = 0.08f; free = 0f;
        if (from) { free = 0.5f; Touch(false); }
        enabled = true;
    }

    /// Gives back what it looks like and rests in the pool.
    internal PieceLook End()
    {
        if (free > 0f) { free = 0f; Touch(true); }
        var l = Look; Look = null; from = null;
        gameObject.SetActive(false);
        return l;
    }

    internal void See(bool on) => Look?.Hide(!on);

    static readonly System.Collections.Generic.List<Collider> own = new System.Collections.Generic.List<Collider>(8);
    void Touch(bool on)
    {
        if (!from) return;
        from.GetComponentsInChildren(true, own);
        foreach (var c in own) if (c) Physics.IgnoreCollision(box, c, !on);
        own.Clear();
    }

    void FixedUpdate()
    {
        quiet -= Time.fixedDeltaTime;
        if (free > 0f && (free -= Time.fixedDeltaTime) <= 0f) { free = 0f; Touch(true); from = null; }
        if (free <= 0f && Body.IsSleeping()) enabled = false;                // costs nothing until something touches it
    }

    void OnCollisionEnter(Collision c)
    {
        enabled = true;
        float hard = c.relativeVelocity.magnitude;
        if (quiet > 0f || hard < 1f || c.contactCount == 0) return;
        quiet = 0.12f;
        bool light = Body.mass < 7f;                                            // bumpers and mirrors are plastic
        Sfx.Play(light ? "bump" : "crash_light", c.GetContact(0).point, Mathf.Clamp01(0.08f + hard * (light ? 0.05f : 0.045f)), light ? 1.55f : 1.45f);
        if (!light && hard > 4f) CrashEffects.Sparks(c.GetContact(0).point, Body.linearVelocity, 3);
    }
}
