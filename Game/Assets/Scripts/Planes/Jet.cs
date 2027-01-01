using System;
using System.Collections.Generic;
using UnityEngine;

/// A plane the player can fly, jet fighter or airliner. Stands at its place until JetPilot takes it, then moves by JetFlight.
/// Made by PlaneBuilder: pivot in the middle of the plane, wheels numbers.stand below it.
public class Jet : MonoBehaviour
{
    public string id, title;
    public JetNumbers numbers = new JetNumbers();
    public Transform eye;                     // of the pilot
    public JetGear gear;                      // wheels that fold in
    public JetRoof roof;                      // the glass roof that opens, and the ladder; an airliner has none
    public Transform[] nozzles = new Transform[0];
    public Collider[] solids = new Collider[0];
    public Renderer[] views = new Renderer[0];
    public Material flame;                    // see-through with vertex colours
    [Tooltip("Points that must not touch anything: nose, wing tips, tail. In the jet's own space.")]
    public Vector3[] feelers = new Vector3[0];
    public float length = 15f;
    public float wide;                        // half of the body's width, as far as it matters for people beside it
    [Tooltip("An airliner stands with its nose to the terminal: from its place it is towed to the start of the runway.")]
    public bool towed;
    public Vector3 start; public float startYaw;                  // there, on the ground

    public JetFlight Flight { get; private set; }
    public bool Flown { get; private set; }
    public bool Broken { get; private set; }
    public float Ground { get; private set; }
    public float Height => Flight.HeightOver(Ground);
    public float Fire { get; private set; }   // 0..1 length of the flame
    /// Broken: where.
    public event Action<Vector3> Crashed;
    /// What happens some time after it broke. null = a new one stands at its place.
    public Action Gone;
    /// Every jet in the world that can be flown: those of the harbiy baza and the player's own.
    public static readonly List<Jet> All = new List<Jet>();

    const int Below = (1 << Layers.Ground) | (1 << Layers.Building) | (1 << Layers.Prop) | 1, Against = Below | (1 << Layers.Car);
    public const string Border = "EdgeOfWorld";                    // invisible walls for cars and people, not for jets

    Vector3 home; float homeYaw, mend, look;
    readonly WheelRule wheels = new WheelRule();
    readonly float[] ahead = { float.MinValue, float.MinValue };
    int turn;
    Transform[] flames;
    Vector3[] was;
    static readonly RaycastHit[] hits = new RaycastHit[8];
    static Mesh cone;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Awake()
    {
        Flight = new JetFlight(numbers);
        home = transform.position - Vector3.up * numbers.stand; homeYaw = transform.eulerAngles.y;
        was = new Vector3[feelers.Length];
        Flight.Place(home, homeYaw); Ground = home.y;
        flames = new Transform[nozzles.Length];
        if (!cone) cone = Cone();
        for (int i = 0; i < nozzles.Length; i++)
        {
            var g = new GameObject("Flame"); g.transform.SetParent(nozzles[i], false);
            g.AddComponent<MeshFilter>().sharedMesh = cone;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = flame; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            flames[i] = g.transform; g.SetActive(false);
        }
    }

    public void Take()
    {
        Flown = true;
        foreach (var c in solids) if (c) c.enabled = false;
        Remember();
    }

    /// It stands at its own place.
    public bool AtHome => !Broken && (Flat(Flight.position) - Flat(home)).sqrMagnitude < 9f;

    /// To the start of the runway, behind a dark screen.
    public void Tow() { Flight.Place(start, startYaw); Ground = start.y; Ground = Look(Flight.position); Flight.Place(new Vector3(start.x, Ground, start.z), startYaw); Show(); }

    /// The pilot got out here, on the ground.
    public void Leave()
    {
        Flown = false; Flight.velocity = Vector3.zero; Burn(0f);
        foreach (var c in solids) if (c) c.enabled = true;
    }

    /// It belongs here from now on: a point on the ground, and where its nose looks.
    public void Settle(Vector3 ground, float yaw) { home = ground; homeYaw = yaw; GoHome(); }

    /// Back to its own place, whole again.
    public void GoHome()
    {
        Broken = false; Flight.Place(home, homeYaw); Ground = home.y;
        foreach (var r in views) if (r) r.enabled = true;
        if (roof) roof.Put(false, false);
        LegsAtOnce();
        Leave(); Show();
    }

    /// Distance from a person to the body of the jet.
    public float Away(Vector3 p)
    {
        Vector3 l = transform.InverseTransformPoint(p); l.y = 0f;
        l.x = Mathf.Max(0f, Mathf.Abs(l.x) - wide); l.z = Mathf.Max(0f, Mathf.Abs(l.z) - length * 0.4f);
        return l.magnitude;
    }

    /// legs: where the autopilot wants the wheels. null = they go up and down by themselves.
    public void Fly(float dt, JetInput input, bool? legs = null)
    {
        if (Broken || !Flown) return;
        int n = Mathf.Clamp(Mathf.CeilToInt(dt / 0.02f), 1, 5);
        Remember();
        LookAhead(); Legs(dt, input, legs);
        for (int k = 0; k < n; k++)
        {
            Ground = Look(Flight.position);
            if (!Flight.Step(dt / n, input, Ground, Mathf.Max(ahead[0], ahead[1]))) { Show(); Break(Flight.position); return; }
        }
        Show();
        if (Hits(out var at)) { Break(at); return; }
        Burn(Mathf.MoveTowards(Fire, input.burner ? 1f : input.throttle * 0.12f, dt * 4f));
    }

    // ------------------------------------------------------------------ wheels
    /// Where the lever of the wheels is, and whether the legs are on their way.
    public bool WheelsDown => wheels.Down;
    public bool WheelsMove => gear && !gear.Out && !gear.In;
    /// He wants to land, but is too fast for the wheels.
    public bool TooFast => wheels.TooFast;

    /// Up after the start, down again before a landing (WheelRule). The player never has to think of them.
    void Legs(float dt, JetInput input, bool? order)
    {
        bool was = wheels.Down;
        if (!order.HasValue) wheels.Step(dt, Flight, Height, input); else if (order.Value != was) wheels.Put(order.Value);
        Flight.gearDown = wheels.Down;
        if (Flight.grounded) { if (gear && !gear.Out) gear.Put(true); return; }
        if (was != wheels.Down) LegSound();
        if (gear) gear.Step(dt, wheels.Down);
    }

    void LegsAtOnce() { wheels.Put(true); Flight.gearDown = true; if (gear) gear.Put(true); }

    /// The pilot's button.
    public void MoveWheels()
    {
        string no = wheels.Toggle(Flight);
        if (no != null) { Sfx.Play2D("ui_back"); Toast.Say(no); return; }
        Flight.gearDown = wheels.Down; LegSound();
    }

    void LegSound() => Sfx.Play2D(numbers.heavy ? "legs_big" : "legs", 0.45f);

    // ------------------------------------------------------------------ what is below and before it
    /// The highest thing under the way of the next two seconds, so that it climbs in time. One ray a frame, by turns.
    void LookAhead()
    {
        if (Flight.grounded || Flight.Speed < 20f) { ahead[0] = ahead[1] = float.MinValue; return; }
        turn ^= 1;
        Vector3 p = Flight.position + Flight.velocity * (turn + 1); p.y = Mathf.Max(p.y, Flight.position.y) + 120f;
        ahead[turn] = Look(p);
    }

    /// Height of whatever is below: ground, roofs, bridges.
    float Look(Vector3 p)
    {
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.5f, Vector3.down, hits, 4000f, Below, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < n; i++) if (hits[i].collider.name != Border && hits[i].normal.y > 0.3f) best = Mathf.Max(best, hits[i].point.y);
        return best > float.MinValue ? best : Ground;
    }

    void Remember() { for (int i = 0; i < feelers.Length; i++) was[i] = transform.TransformPoint(feelers[i]); }

    /// Did a wing tip, the nose or the tail go through something since the last frame?
    bool Hits(out Vector3 at)
    {
        for (int i = 0; i < feelers.Length; i++)
        {
            Vector3 to = transform.TransformPoint(feelers[i]), d = to - was[i]; float far = d.magnitude;
            if (far < 0.001f) continue;
            int n = Physics.SphereCastNonAlloc(was[i], 0.35f, d / far, hits, far, Flight.grounded ? Against & ~(1 << Layers.Ground) : Against, QueryTriggerInteraction.Ignore);
            for (int k = 0; k < n; k++)
            {
                if (hits[k].collider.name == Border || hits[k].distance <= 0f) continue;
                at = hits[k].point;
                if (Flight.Speed > 9f) return true;
                Flight.velocity = Vector3.zero;                                  // rolled gently against a wall: it stops there
                Flight.position -= d; Show();
                return false;
            }
        }
        at = default;
        return false;
    }

    void Show() => transform.SetPositionAndRotation(Flight.position, Flight.Rotation);

    void Break(Vector3 at)
    {
        Broken = true; Flight.velocity = Vector3.zero; Burn(0f);
        CrashEffects.Explosion(at); CrashEffects.Explosion(transform.position);
        foreach (var r in views) if (r) r.enabled = false;
        LegsAtOnce();
        mend = 9f;
        Crashed?.Invoke(at);
    }

    void Update()
    {
        if (Flown || Game.Paused) return;
        if (!Broken) { Forgotten(); return; }
        mend -= Time.deltaTime;
        if (mend > 0f) return;
        if (Gone != null) { var g = Gone; Gone = null; g(); } else GoHome();
    }

    /// Left somewhere else, and nobody is near it or its place: it stands at home again.
    void Forgotten()
    {
        if (Time.time < look || AtHome) return;
        look = Time.time + 1f;
        if (!Game.Focus) return;
        Vector3 me = Flat(Game.Focus.position); const float Far = 500f * 500f;
        if ((me - Flat(Flight.position)).sqrMagnitude > Far && (me - Flat(home)).sqrMagnitude > Far) GoHome();
    }

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    void Burn(float k)
    {
        Fire = k;
        float flicker = 0.9f + 0.1f * Mathf.Sin(Time.time * 61f) + 0.05f * Mathf.Sin(Time.time * 97f);
        foreach (var f in flames)
        {
            bool on = k > 0.02f;
            if (f.gameObject.activeSelf != on) f.gameObject.SetActive(on);
            if (on) f.localScale = new Vector3(0.45f + 0.12f * k, 0.45f + 0.12f * k, 4.6f * k * flicker);
        }
    }

    /// Flame along -z, 1 long and 1 in radius: blue at the nozzle, orange behind.
    static Mesh Cone()
    {
        const int N = 12; float[] z = { 0f, 0.18f, 0.55f, 1f }, r = { 0.85f, 1f, 0.6f, 0.05f };
        Color[] c = { new Color(0.65f, 0.75f, 1f, 0.85f), new Color(1f, 0.72f, 0.42f, 0.7f), new Color(1f, 0.48f, 0.16f, 0.38f), new Color(1f, 0.3f, 0.08f, 0f) };
        var v = new Vector3[N * 4]; var col = new Color[N * 4]; var t = new int[N * 18];
        for (int k = 0; k < 4; k++) for (int i = 0; i < N; i++) { float a = i * Mathf.PI * 2f / N; v[k * N + i] = new Vector3(Mathf.Cos(a) * r[k], Mathf.Sin(a) * r[k], -z[k]); col[k * N + i] = c[k]; }
        for (int k = 0, q = 0; k < 3; k++) for (int i = 0; i < N; i++)
        {
            int a = k * N + i, b = k * N + (i + 1) % N;
            t[q++] = a; t[q++] = b; t[q++] = b + N; t[q++] = a; t[q++] = b + N; t[q++] = a + N;
        }
        var m = new Mesh { name = "JetFlame", vertices = v, colors = col, triangles = t };
        m.RecalculateBounds(); m.RecalculateNormals();
        return m;
    }
}
