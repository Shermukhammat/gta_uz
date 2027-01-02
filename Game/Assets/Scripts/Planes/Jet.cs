using System;
using System.Collections.Generic;
using UnityEngine;

/// A plane the player can fly, jet fighter or airliner. Stands at its place until JetPilot takes it, then moves by JetFlight.
/// Made by PlaneBuilder: pivot in the middle of the plane, wheels numbers.stand below it.
public partial class Jet : MonoBehaviour
{
    public string id, title;
    public JetNumbers numbers = new JetNumbers();
    public JetTank tank = new JetTank();
    public readonly JetDrum drum = new JetDrum();     // rounds of its gun
    public Vector3 port, portOut = Vector3.left;      // where the fuel hose goes in, and which way that side looks; zero = nowhere
    public Transform eye;                     // of the pilot
    public JetGear gear;                      // wheels that fold in
    public JetCockpit cockpit;                // its inside with stick, lever and screens; an airliner has none
    public JetRoof roof;                      // the glass roof that opens, and the ladder; an airliner has none
    public JetLift lift;                      // the doors, the fan and the nozzle of one that can stand on its jets
    public JetSurfaces surfaces;              // ailerons, rudders and what else moves; an airliner has none
    public Transform[] nozzles = new Transform[0];
    public Collider[] solids = new Collider[0];
    public Renderer[] views = new Renderer[0];
    public Material flame;                    // see-through with vertex colours
    [Tooltip("Points that must not touch anything: nose, wing tips, tail. In the jet's own space.")]
    public Vector3[] feelers = new Vector3[0];
    public float length = 15f;
    public float belly = 1.1f;                // metres from its middle down to its belly
    public float wide;                        // half of the body's width, as far as it matters for people beside it
    [Tooltip("An airliner stands with its nose to the terminal: from its place it is towed to the start of the runway.")]
    public bool towed;
    public Vector3 start; public float startYaw;                  // there, on the ground

    public JetFlight Flight { get; private set; }
    public bool Flown { get; private set; }
    public bool Broken { get; private set; }
    /// The player's own one (Hangar). The others are filled whenever they stand at their place again.
    public bool Mine;
    /// A hose hangs in it: nobody gets in.
    public bool Held;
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
    readonly float[] ahead = { float.MinValue, float.MinValue }, room = { Free, Free, Free };
    const float Free = 1e9f;
    int turn, side; bool backwards;
    Transform[] flames;
    Vector3[] was;
    static readonly RaycastHit[] hits = new RaycastHit[8];
    static Mesh cone;

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    void Awake()
    {
        Flight = new JetFlight(numbers) { belly = belly }; levels = GetComponent<LODGroup>();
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
        Flown = true; if (surfaces) surfaces.Wake(true);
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
        Flown = false; Flight.velocity = Vector3.zero; Burn(0f); if (surfaces) surfaces.Wake(false);
        foreach (var c in solids) if (c) c.enabled = true;
    }

    /// It belongs here from now on: a point on the ground, and where its nose looks.
    public void Settle(Vector3 ground, float yaw) { home = ground; homeYaw = yaw; GoHome(); }

    /// Back to its own place, whole again.
    public void GoHome()
    {
        Broken = Empty = false; Flight.Place(home, homeYaw); Ground = home.y;
        foreach (var r in views) if (r) r.enabled = true;
        Mend(); Held = false; if (!Mine) Fuel(1f);
        if (roof) roof.Put(false, false);
        LegsAtOnce();
        Leave(); Show(); Lift(0f);
    }

    /// How full the tank is, 0..1.
    public void Fuel(float share) { tank.Set(share); Flight.dry = tank.Empty; }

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
        if (!Empty) tank.Burn(dt, JetTank.Flow(Flight.Power, Flight.Burner, Flight.Jets, Flight.grounded)); Flight.dry = tank.Empty; if (Flight.dry) { input.throttle = 0f; input.burner = false; }
        Remember();
        LookAhead(); Legs(dt, input, legs); float free = Room(input.pitch); KeepOff(ref input);
        for (int k = 0; k < n; k++)
        {
            Ground = Look(Flight.position);
            if (!Flight.Step(dt / n, input, Ground, Mathf.Max(ahead[0], ahead[1]), free)) { Show(); Break(Flight.position, Mathf.Max(40f, -Flight.velocity.y)); return; }
        }
        Show(); Lift(dt); Surfaces(dt, input);
        if (Flight.Bump > 0f) { float b = Flight.Bump; Flight.Bump = 0f; Landed(b); }
        if (Hits(dt)) return;
        Slide(dt); if (Burns(dt)) { Break(transform.position); return; }
        Burn(Mathf.MoveTowards(Fire, input.burner ? 1f : Mathf.Max(input.throttle, Flight.Jets * Flight.Power) * 0.12f, dt * 4f));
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
        if (Flight.Lies) { if (gear && !gear.In) gear.Put(false); return; }                  // broken off, or never out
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
        bool jets = Flight.Jets > 0f && !Flight.grounded;
        if (Flight.grounded || !jets && Flight.Speed < 20f) { ahead[0] = ahead[1] = float.MinValue; return; }
        turn ^= 1;
        Vector3 v = Flight.velocity, p = Flight.position;
        if (jets) { v.y = 0f; if (v.sqrMagnitude < 16f) v = Flat(transform.forward).normalized * 4f; p += v.normalized * (length * 0.5f); }           // slow: what its nose will be over
        p += v * (turn + 1); p.y = Mathf.Max(p.y, Flight.position.y) + 120f;
        ahead[turn] = Look(p);
    }

    /// Free metres before its nose and its wing tips, or behind it when it goes backwards, while it stands on its jets: it stops before it touches a house.
    /// One ray a frame, by turns.
    float Room(float stick)
    {
        if (!Flight.Hover || Flight.grounded || feelers.Length < 3) { room[0] = room[1] = room[2] = Free; return Free; }
        Vector3 nose = Flat(transform.forward).normalized; bool back = stick < -0.05f || stick < 0.05f && Vector3.Dot(Flight.velocity, nose) < -0.1f;
        if (back == backwards) { side = (side + 1) % 3; Measure(side, back ? -nose : nose); }
        else { backwards = back; for (int k = 0; k < 3; k++) Measure(k, back ? -nose : nose); }
        return Mathf.Min(room[0], Mathf.Min(room[1], room[2]));
    }

    void Measure(int k, Vector3 way)
    {
        float r = k == 0 ? 1.2f : 0.7f, own = k == 0 ? length * 0.5f : 0.5f, best = Free;
        int n = Physics.SphereCastNonAlloc(k == 0 ? transform.position : transform.TransformPoint(feelers[k]), r, way, hits, 60f + own, Against & ~(1 << Layers.Ground), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (hits[i].collider.name != Border && hits[i].distance > 0f) best = Mathf.Min(best, hits[i].distance + r - own);
        room[k] = Mathf.Max(0f, best);
    }

    /// When it last touched something while standing on its jets: there is no room for it.
    public float Touched { get; private set; } = -9f;
    /// Nothing stands where it would come down: no car, no fence, no lamp.
    public bool Clear { get; private set; } = true;

    /// It never comes down on a car: it waits above it until there is room.
    void KeepOff(ref JetInput input)
    {
        if (!Flight.Hover || Flight.grounded || Height > 40f) { Clear = true; return; }
        if (++beat % 4 == 0) Clear = Vacant();
        const float Over = 4.5f; if (!Clear && Height < Over + 3f) input.rise = Mathf.Max(input.rise, Mathf.Clamp((Over - Height) * 0.5f, -1f, 1f));
    }

    bool Vacant()
    {
        Vector3 p = transform.position; p.y = Ground + 1.35f;
        int n = Physics.OverlapBoxNonAlloc(p, new Vector3(3f, 0.8f, length * 0.4f), found, Quaternion.Euler(0f, Flight.heading, 0f), Against & ~(1 << Layers.Ground), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (found[i].name != Border) return false;
        return true;
    }
    int beat; static readonly Collider[] found = new Collider[8];

    /// Height of whatever is below: ground, roofs, bridges.
    float Look(Vector3 p)
    {
        int n = Physics.RaycastNonAlloc(p + Vector3.up * 1.5f, Vector3.down, hits, 4000f, Below, QueryTriggerInteraction.Ignore);
        float best = float.MinValue;
        for (int i = 0; i < n; i++) if (hits[i].collider.name != Border && hits[i].normal.y > 0.3f) best = Mathf.Max(best, hits[i].point.y);
        return best > float.MinValue ? best : Ground;
    }

    void Remember() { for (int i = 0; i < feelers.Length; i++) was[i] = transform.TransformPoint(feelers[i]); }

    void Show() => transform.SetPositionAndRotation(Flight.position, Flight.Attitude);

    /// Ailerons, rudders and flaps follow the stick.
    void Surfaces(float dt, JetInput i)
    {
        if (!surfaces) return;
        float slow = Flight.Jets > 0.5f ? 0.6f : Mathf.InverseLerp(numbers.liftOff * 1.75f, numbers.liftOff * 1.25f, Flight.Speed) * (Flight.gearDown ? 1f : 0.5f); bool still = Flight.grounded && Flight.Speed < 1f;
        surfaces.Show(Flight.Aileron, Flight.Elevator, Mathf.Clamp(Flight.Aileron * 0.5f + (Flight.grounded ? i.roll * 0.5f : 0f), -1f, 1f), still ? 0f : slow, i.brake && !still ? 1f : 0f, Flight.grounded, dt);
    }

    /// The doors and the nozzle as far as they are, and the fan.
    void Lift(float dt) { if (lift) lift.Show(Flight.Jets, Flight.Jets, dt); }

    void Update()
    {
        if (Game.Paused) return;
        if (Empty && !Broken) Alone(Time.deltaTime);
        if (Flown) return;
        if (!Broken) { if (Burns(Time.deltaTime)) { Break(transform.position); return; } if (Flight.Jets > 0f) { Flight.Close(Time.deltaTime); Lift(Time.deltaTime); } Forgotten(); return; }
        mend -= Time.deltaTime; Fall(Time.deltaTime); Burns(Time.deltaTime);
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
