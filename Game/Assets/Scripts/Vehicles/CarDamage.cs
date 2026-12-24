using System.Collections.Generic;
using UnityEngine;

/// What crashes do to one car: dents where it was hit, smoke from the engine, then fire, then an explosion.
/// Added by every CarController at the start. The dents are made in the car shaders (UZCarCommon.hlsl), so the shared
/// meshes stay untouched and nothing is copied. CrashEffects draws the smoke and the flames.
[DisallowMultipleComponent]
public class CarDamage : MonoBehaviour
{
    public const float SmokeAt = 60f, DarkAt = 35f, FireAt = 12f;
    const float FirstHarm = 2.2f;                    // m/s of lost speed that a bumper takes without harm
    const float BurnRate = 1.7f;                     // health per second while it burns: time to get out
    const int Dents = 4;
    const float OneCrash = 0.5f;                     // s: hits closer together than this belong to the same crash
    float hitAt = -9f, hitWorst;

    /// Cars that smoke or burn, for CrashEffects.
    public static readonly List<CarDamage> Active = new List<CarDamage>(8);

    public float Health { get; private set; } = 100f;
    public bool Burning => !Exploded && Health <= FireAt;
    public bool Exploded { get; private set; }
    /// Seconds since the explosion.
    public float Since { get; private set; }
    public CarController Car => car;
    public bool Hurt => Health < 99.5f || used > 0;
    public int DentCount => used;

    internal float smokeDue, fireDue, soundDue;       // used by CrashEffects

    struct Dent { public Vector3 at, dir; public float radius, depth; }
    readonly Dent[] dents = new Dent[Dents];
    int used;
    float char_;
    CarController car;
    Renderer[] skins;
    int painted;                                      // the first skins use the paint shader, the others are glass
    bool shown;                                       // the shaders know about dents
    Matrix4x4[] toSkin;                               // car space to the space of each skin
    bool listening;

    static MaterialPropertyBlock mpb;
    static readonly int[] DentId = { Shader.PropertyToID("_Dent0"), Shader.PropertyToID("_Dent1"), Shader.PropertyToID("_Dent2"), Shader.PropertyToID("_Dent3") };
    static readonly int[] PushId = { Shader.PropertyToID("_Push0"), Shader.PropertyToID("_Push1"), Shader.PropertyToID("_Push2"), Shader.PropertyToID("_Push3") };
    static readonly int CharId = Shader.PropertyToID("_Char");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => Active.Clear();

    public static CarDamage Of(ICar c) => c.Alive() && c.transform.TryGetComponent<CarDamage>(out var d) ? d : null;

    void Awake() => Init();

    /// Safe to call more than once; tests in edit mode call it themselves.
    public void Init()
    {
        if (listening) return;
        car = GetComponent<CarController>();
        if (!car) return;
        car.Init();
        car.Impact += Hit;
        listening = true;
        FindSkins();
    }

    void OnEnable() => Repair();                      // a pooled car comes back as a new one
    void OnDisable() => Active.Remove(this);
    void OnDestroy() { if (listening) car.Impact -= Hit; }

    void FindSkins()
    {
        var list = new List<Renderer>();
        var rig = car.Rig;
        if (rig && rig.paintRenderers != null) foreach (var r in rig.paintRenderers) if (r) list.Add(r);
        painted = list.Count;
        if (rig && rig.body)
            foreach (var r in rig.body.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial && r.sharedMaterial.shader.name == "UZ/CarGlass") list.Add(r);
        skins = list.ToArray();
        toSkin = new Matrix4x4[skins.Length];
        for (int i = 0; i < skins.Length; i++) toSkin[i] = skins[i].transform.worldToLocalMatrix * transform.localToWorldMatrix;
    }

    // ------------------------------------------------------------------ hits
    public void Hit(CarImpact hit)
    {
        float mass = Mathf.Max(1f, car.Body.mass), lost = hit.impulse / mass;
        bool ground = hit.other && hit.other.gameObject.layer == Layers.Ground;
        var other = hit.other && hit.other.attachedRigidbody ? hit.other.attachedRigidbody.GetComponent<CarController>() : null;
        // A car that traffic code moves counts as endlessly heavy for the physics engine; the harm is that of two real cars.
        lost = Mathf.Min(lost, hit.speed * (other ? CarController.CrashShare(mass, other.Body.mass) * 1.15f : 1.2f));
        if (ground) lost = lost * 0.6f - 2f;           // landing after a jump: the wheels take most of it
        // One crash is many contacts in a row: together they do the harm of the hardest one, not of all added up.
        if (Time.time - hitAt > OneCrash || Time.time < hitAt) hitWorst = 0f;
        hitAt = Time.time;
        float harm = Harm(lost) - Harm(hitWorst);
        if (harm <= 0f) return;
        float more = Mathf.Max(0f, lost - 10f) - Mathf.Max(0f, hitWorst - 10f);
        hitWorst = lost;
        if (!ground) AddDent(hit.point, hit.normal, lost);
        CrashEffects.Crash(hit.point, hit.normal, lost);
        if (ReferenceEquals(Game.PlayerCar, car)) global::Health.Hurt(more * 2.2f);
        Damage(harm);
    }

    /// Health a car loses when a crash takes this much speed (m/s) from it: 50 km/h into a wall about a third.
    public static float Harm(float lost) => lost <= FirstHarm ? 0f : Mathf.Pow(lost - FirstHarm, 1.5f) * 0.75f;

    public void Damage(float amount)
    {
        if (Exploded || amount <= 0f) return;
        bool burnt = Burning;
        Health -= amount;
        if (!burnt && Health <= FireAt)
        {
            Health = Mathf.Max(Health, FireAt * 0.6f);                 // always some seconds to jump out
            if (ReferenceEquals(Game.PlayerCar, car)) Toast.Say("Mashina yonyapti! Tez chiqing!");
        }
        Changed();
    }

    void Changed()
    {
        car.Weak = Mathf.Clamp01((SmokeAt - Health) / (SmokeAt - FireAt));
        bool on = Exploded || Health < SmokeAt;
        if (on && isActiveAndEnabled) { if (!Active.Contains(this)) Active.Add(this); CrashEffects.Wake(); }
        else if (!on) Active.Remove(this);
    }

    /// As new: another car from the pool, or a rest in the garage.
    public void Repair()
    {
        if (!listening) return;
        hitAt = -9f; hitWorst = 0f;
        Health = 100f; Exploded = false; Since = 0f; used = 0; char_ = 0f; smokeDue = fireDue = soundDue = 0f;
        car.Wrecked = false;
        Changed();
        Show();
    }

    void Update()
    {
        if (Exploded) { Since += Time.deltaTime; if (Since > 45f) Active.Remove(this); return; }
        if (!Burning) return;
        Health -= BurnRate * Time.deltaTime;
        float c = Mathf.Clamp01(1f - Health / FireAt) * 0.6f;           // the paint turns black in the heat
        if (c > char_ + 0.04f) { char_ = c; Show(); }
        if (Health <= 0f) Explode();
    }

    // ------------------------------------------------------------------ dents
    void AddDent(Vector3 point, Vector3 normal, float lost)
    {
        Vector3 at = transform.InverseTransformPoint(point), dir = transform.InverseTransformDirection(normal);
        var b = car.Rig ? car.Rig.bounds : new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.7f, 1.4f, 4.4f));
        if (Vector3.Dot(dir, b.center - at) < 0f) dir = -dir;                                     // always into the car
        // The colliders are simple boxes: the dent belongs on the outline of the real body.
        at = new Vector3(Mathf.Clamp(at.x, b.min.x, b.max.x), Mathf.Clamp(at.y, b.min.y + 0.35f, b.max.y), Mathf.Clamp(at.z, b.min.z, b.max.z));
        float depth = Mathf.Clamp(0.022f * lost, 0.05f, 0.36f);
        if (Mathf.Abs(dir.x) > 0.7f || dir.y < -0.7f) depth *= 0.6f;                               // people sit behind doors and roof
        AddLocal(at, dir, 0.55f + depth * 1.9f, depth);
        Show();
    }

    void AddLocal(Vector3 at, Vector3 dir, float radius, float depth)
    {
        int pick = -1;
        for (int i = 0; i < used; i++)
            if ((dents[i].at - at).sqrMagnitude < 0.3f && Vector3.Dot(dents[i].dir, dir) > 0.5f) pick = i;
        if (pick >= 0)
        {
            ref var d = ref dents[pick];                                                            // the same corner again: deeper
            d.depth = Mathf.Min(0.42f, d.depth + depth * 0.5f); d.radius = Mathf.Min(1.35f, Mathf.Max(d.radius, radius) + 0.06f);
            return;
        }
        if (used < Dents) pick = used++;
        else { pick = 0; for (int i = 1; i < Dents; i++) if (dents[i].depth < dents[pick].depth) pick = i; if (dents[pick].depth > depth) return; }
        dents[pick] = new Dent { at = at, dir = dir.normalized, radius = radius, depth = depth };
    }

    /// Hands the dents to the shaders.
    void Show()
    {
        bool clean = used == 0 && char_ == 0f;
        if (skins == null || clean && !shown) return;
        shown = !clean;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        for (int s = 0; s < skins.Length; s++)
        {
            if (!skins[s]) continue;
            if (clean && s >= painted) { skins[s].SetPropertyBlock(null); continue; }          // healthy glass is drawn in one batch
            skins[s].GetPropertyBlock(mpb);                                                         // keeps paint, lamps and plate
            for (int i = 0; i < Dents; i++)
            {
                bool on = i < used;
                Vector3 at = on ? toSkin[s].MultiplyPoint3x4(dents[i].at) : Vector3.zero, push = on ? toSkin[s].MultiplyVector(dents[i].dir) * dents[i].depth : Vector3.zero;
                mpb.SetVector(DentId[i], new Vector4(at.x, at.y, at.z, on ? 1f / dents[i].radius : 0f));
                mpb.SetVector(PushId[i], push);
            }
            mpb.SetFloat(CharId, char_);
            skins[s].SetPropertyBlock(mpb);
        }
    }

    // ------------------------------------------------------------------ the end
    static readonly List<ICar> around = new List<ICar>(16);

    public void Explode()
    {
        if (Exploded) return;
        bool player = ReferenceEquals(Game.PlayerCar, car);
        Exploded = true; Health = 0f; Since = 0f; char_ = 1f;
        var b = car.Rig ? car.Rig.bounds : new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.7f, 1.4f, 4.4f));
        AddLocal(new Vector3(0f, b.max.y * 0.75f, b.max.z - 0.7f), Vector3.up, 1.1f, 0.22f);        // the bonnet flies open
        AddLocal(new Vector3(0.25f, b.max.y, b.center.z - 0.2f), new Vector3(0.1f, -1f, 0f), 0.9f, 0.16f);
        Show();

        if (!car.Simulated) car.Simulated = true;
        car.Driver = null; car.Wrecked = true;
        if (car.Rig) car.Rig.SetLamps(Lamps.None);
        if (Application.isPlaying && TrafficManager.Instance && !CarRegistry.Kept.Contains(car)) TrafficManager.Instance.Adopt(car);
        Changed();

        Vector3 centre = transform.TransformPoint(b.center);
        var rb = car.Body;
        rb.AddForce(Vector3.up * (rb.mass * Random.Range(4.2f, 5.4f)), ForceMode.Impulse);
        rb.AddTorque((transform.right * Random.Range(-1f, 1f) + transform.forward * Random.Range(-1f, 1f)) * (rb.mass * 1.3f), ForceMode.Impulse);
        CrashEffects.Explosion(centre);
        Blast(centre);
        if (player) global::Health.Hurt(1000f);
    }

    /// Cars are thrown away and hurt (they may burn too), the player falls over, people run.
    void Blast(Vector3 centre)
    {
        const float far = 8.5f;
        around.Clear();
        for (int i = 0; i < CarRegistry.All.Count; i++) around.Add(CarRegistry.All[i]);
        foreach (var c in around)
        {
            if (!c.Alive() || ReferenceEquals(c, car) || !c.Body) continue;
            Vector3 to = c.Body.worldCenterOfMass - centre;
            float k = 1f - to.magnitude / far;
            if (k <= 0f) continue;
            if (!c.Simulated) { if (TrafficManager.Instance) TrafficManager.Instance.Shove(c); else c.Simulated = true; }
            if (!c.Body.isKinematic) c.Body.AddForce((to.normalized + Vector3.up * 0.5f) * (c.Body.mass * 7f * k), ForceMode.Impulse);
            var d = Of(c);
            if (d) { d.AddDent(c.Body.worldCenterOfMass - to.normalized * 1.2f, to.normalized, 9f * k); d.Damage(85f * k); }
            if (ReferenceEquals(c, Game.PlayerCar)) global::Health.Hurt(45f * k);
        }
        if (!Application.isPlaying) return;
        if (Game.Mode == PlayerMode.OnFoot && Game.Focus)
        {
            Vector3 to = Game.Focus.position + Vector3.up - centre;
            float k = 1f - to.magnitude / far;
            if (k > 0f)
            {
                if (Game.Focus.TryGetComponent<PlayerOnFoot>(out var who)) who.Blast(new Vector3(to.x, 0f, to.z).normalized * (4f + 7f * k));
                global::Health.Hurt(130f * k);
            }
        }
        if (PedestrianManager.Instance) PedestrianManager.Instance.Frighten(centre, 40f);
    }
}
