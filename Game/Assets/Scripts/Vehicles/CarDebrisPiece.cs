using UnityEngine;

/// One part of a car on the road: a light body with one box around it. Cars kick it aside (CarDebris.Brush), it clatters when it falls.
/// A lost wheel is round: it rolls away upright as long as it is fast, then it falls over.
public class CarDebrisPiece : MonoBehaviour
{
    public Rigidbody Body { get; private set; }
    public CarPart Part { get; private set; }
    public PieceLook Look { get; private set; }
    /// Half the width and the radius of a wheel, zero = no wheel.
    public Vector2 Wheel { get; private set; }
    /// The side with the rim, along its own X axis: that one ends up on top. 0 = as it falls.
    public float Face { get; internal set; }
    BoxCollider box;
    MeshCollider round;
    const float Drag = 1.8f;                            // m/s² a rolling wheel loses, on top of the air
    float free, quiet;                                  // s until a car may kick it, s until the next sound
    internal bool Ready => free <= 0f;
    static PhysicsMaterial metal, rubber;
    static Mesh barrel;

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

    /// wheel = half its width and its radius: it rolls around its X axis.
    internal void Begin(PieceLook look, float mass, Vector3 speed, Vector3 spin, Vector2 wheel = default)
    {
        Look = look; Part = look.Of.part; Wheel = wheel; Face = 0f;
        gameObject.SetActive(true); Shape(wheel);
        Vector3 at = look.t.TransformPoint(look.Of.center); Quaternion turn = look.t.rotation;
        transform.SetParent(null, false); transform.SetPositionAndRotation(at, turn);
        look.t.SetParent(transform, false); look.t.localRotation = Quaternion.identity; look.t.localPosition = -look.Of.center;
        look.Shadow(true);
        // A little smaller than the part: panels are bent, a box around them would let them float over the road.
        Vector3 s = look.Of.size; box.size = new Vector3(Mathf.Max(0.05f, s.x * 0.94f), Mathf.Max(0.05f, s.y * 0.86f), Mathf.Max(0.05f, s.z * 0.88f));
        Body.mass = mass; Body.position = at; Body.rotation = turn;
        Body.linearVelocity = speed; Body.angularVelocity = spin; Body.WakeUp();
        quiet = 0.08f; free = 0.5f;
        enabled = true;
    }

    /// A wheel gets a round collider: a barrel, thinner at its edges, so it does not stay standing on its tread.
    void Shape(Vector2 wheel)
    {
        bool rolls = wheel.y > 0f;
        box.enabled = !rolls; Body.maxAngularVelocity = rolls ? 90f : 16f; Body.angularDamping = rolls ? 0.35f : 0.6f;
        if (round) round.gameObject.SetActive(rolls);
        if (!rolls) return;
        if (!round)
        {
            if (!rubber) rubber = new PhysicsMaterial("Tyre") { dynamicFriction = 0.75f, staticFriction = 0.8f, bounciness = 0.42f, frictionCombine = PhysicsMaterialCombine.Average, bounceCombine = PhysicsMaterialCombine.Maximum };
            var g = new GameObject("Round") { layer = Layers.Debris }; g.transform.SetParent(transform, false);
            round = g.AddComponent<MeshCollider>(); round.convex = true; round.sharedMesh = barrel ? barrel : barrel = Barrel(); round.sharedMaterial = rubber;
        }
        round.transform.localScale = new Vector3(wheel.x, wheel.y, wheel.y);
    }

    /// Radius 1 in the middle, half width 1.
    static Mesh Barrel()
    {
        const int n = 24; var p = new Vector3[n * 3]; var t = new int[n * 12 + (n - 2) * 6]; int k = 0;
        for (int i = 0; i < n; i++)
        {
            float a = i * 2f * Mathf.PI / n; Vector3 o = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a)); int j = (i + 1) % n;
            p[i] = o * 0.87f + Vector3.left; p[n + i] = o; p[2 * n + i] = o * 0.87f + Vector3.right;
            for (int s = 0; s < 2; s++) { int b = s * n; t[k++] = b + i; t[k++] = b + j; t[k++] = b + n + i; t[k++] = b + j; t[k++] = b + n + j; t[k++] = b + n + i; }
            if (i > 1) { t[k++] = 0; t[k++] = i; t[k++] = i - 1; t[k++] = 2 * n; t[k++] = 2 * n + i - 1; t[k++] = 2 * n + i; }
        }
        return new Mesh { name = "Wheel", vertices = p, triangles = t, hideFlags = HideFlags.DontSave };
    }

    /// A turning wheel holds itself upright and follows its own lean. The physics engine leaves that out, so it is added while it is fast.
    /// The road wears its speed down; when it is slow it tips over, onto its inner side.
    void Balance()
    {
        Vector3 axle = transform.right, v = Body.linearVelocity, way = Vector3.Cross(axle, Vector3.up);                  // where it rolls
        float turn = Vector3.Dot(Body.angularVelocity, axle), turning = Mathf.Abs(turn) * Wheel.y, much = Mathf.Clamp01((turning - 1.6f) / 3.5f);
        if (way.sqrMagnitude < 0.25f) return;                                                                            // it lies
        way.Normalize(); v.y = 0f;
        if (v.sqrMagnitude > 0.25f) Body.AddForce(v.normalized * -Drag, ForceMode.Acceleration);
        if (much < 0.1f && Face != 0f) Body.AddTorque(way * (Face * 14f), ForceMode.Acceleration);
        if (turning < 0.3f) return;
        // The slower it gets the more it leans to its inner side, so that is the side it falls on (tried with 400 falls of three sizes).
        float lean = Mathf.Asin(Mathf.Clamp(axle.y, -1f, 1f)), leans = Vector3.Dot(Body.angularVelocity, way), want = Face * (1f - much) * 0.45f;
        Body.AddTorque(way * (Mathf.Max(much, 0.35f) * ((want - lean) * 55f - leans * 9f)) - Vector3.up * (much * lean * 2.5f * Mathf.Sign(turn)), ForceMode.Acceleration);
    }

    /// Gives back what it looks like and rests in the pool.
    internal PieceLook End()
    {
        var l = Look; Look = null;
        gameObject.SetActive(false);
        return l;
    }

    internal void See(bool on) => Look?.Hide(!on);

    /// A car runs into it: it flies on with this speed.
    internal void Kick(Vector3 speed, float carSpeed)
    {
        free = 0.3f; enabled = true;
        Body.linearVelocity = speed; Body.angularVelocity = Random.onUnitSphere * Mathf.Min(9f, 1f + carSpeed * 0.5f); Body.WakeUp();
        if (quiet > 0f || carSpeed < 1f) return;
        quiet = 0.25f;
        bool light = Body.mass < 7f || Wheel.y > 0f;
        Sfx.Play(light ? "bump" : "crash_light", transform.position, Mathf.Clamp01(0.1f + carSpeed * 0.03f), Wheel.y > 0f ? 0.8f : light ? 1.5f : 1.4f);
    }

    void FixedUpdate()
    {
        Step(Time.fixedDeltaTime);
        if (free <= 0f && Body.IsSleeping()) enabled = false;                // costs nothing until something touches it
    }

    /// One step of the physics engine. Pictures and tests outside of the game call it by themselves.
    public void Step(float dt)
    {
        quiet -= dt; free -= dt;
        if (Wheel.y > 0f) Balance();
    }

    void OnCollisionEnter(Collision c)
    {
        enabled = true;
        float hard = c.relativeVelocity.magnitude;
        if (quiet > 0f || hard < 1f || c.contactCount == 0) return;
        quiet = 0.12f;
        if (Wheel.y > 0f) { if (hard > 1.6f) Sfx.Play("bump", c.GetContact(0).point, Mathf.Clamp01(hard * 0.09f), 0.85f); return; }          // rubber bounces
        bool light = Body.mass < 7f;                                            // bumpers and mirrors are plastic
        Sfx.Play(light ? "bump" : "crash_light", c.GetContact(0).point, Mathf.Clamp01(0.08f + hard * (light ? 0.05f : 0.045f)), light ? 1.55f : 1.45f);
        if (!light && hard > 4f) CrashEffects.Sparks(c.GetContact(0).point, Body.linearVelocity, 3);
    }
}
