using System.Collections.Generic;
using UnityEngine;

/// What crashes do to one car: dents where it was hit, parts that come off (CarPieces), dead lamps, a folded bonnet, a cracked
/// windscreen, steam and smoke from the engine, then fire, then an explosion. Added by every CarController at the start.
/// Everything is drawn by the car shaders (UZCarDent.hlsl), so the shared meshes stay untouched and nothing is copied.
/// CrashEffects draws the smoke and the flames.
[DisallowMultipleComponent]
public class CarDamage : MonoBehaviour
{
    public const float SmokeAt = 60f, DarkAt = 35f, FireAt = 12f;
    const float FirstHarm = 2.2f;                    // m/s of lost speed that a bumper takes without harm
    const float BurnRate = 1.7f;                     // health per second while it burns: time to get out
    const float OneCrash = 0.5f;                     // s: hits closer together than this belong to the same crash
    const float Grow = 0.10f;                        // s until a dent has its full depth, like in a real crash
    const float SteamFrom = 9f, SteamFor = 40f;      // a front hit this hard breaks the radiator; s it steams
    public const int Dents = 6;
    float hitAt = -9f, hitWorst;
    Bags bags, fresh;                                // airbags that have opened, and those of them that opened in this crash

    /// Cars that smoke or burn, for CrashEffects.
    public static readonly List<CarDamage> Active = new List<CarDamage>(8);

    public float Health { get; private set; } = 100f;
    /// The engine alone: smoke and lost power come from it. A hit from behind hardly touches it.
    public float Engine { get; private set; } = 100f;
    /// Seconds of white steam from a broken radiator that are left.
    public float Steam { get; private set; }
    public bool Burning => !Exploded && Health <= FireAt;
    public bool Exploded { get; private set; }
    /// Seconds since the explosion.
    public float Since { get; private set; }
    public CarController Car => car;
    public CarPieces Pieces { get; private set; }
    public bool Hurt => Health < 99.5f || used > 0 || Pieces && Pieces.Any;
    public int DentCount => used;
    /// Airbags that have opened since the car was new or repaired.
    public Bags OpenBags => bags;
    /// Lamps that are broken: front left, front right, rear left, rear right.
    public Vector4 Dead => dead;

    internal float smokeDue, fireDue, soundDue;       // used by CrashEffects

    struct Dent { public Vector3 at, dir; public float radius, depth, seen, had; }      // had = depth before this crash
    readonly Dent[] dents = new Dent[Dents];
    int used;
    float char_, pull;
    Vector4 dead, crack;                              // crack: where the windscreen was hit (car space) and how far the cracks go
    float fold;                                       // 0..1 of the bonnet
    CarController car;
    Renderer[] skins;
    int painted, glazed;                              // the first skins use the paint shader, then come windows, then the inside
    bool shown, growing;                              // the shaders know about the damage
    Matrix4x4[] toSkin;                               // car space to the space of each skin
    bool listening;

    static MaterialPropertyBlock mpb;
    static readonly int[] DentId = Ids("_Dent"), PushId = Ids("_Push");
    static readonly int CharId = Shader.PropertyToID("_Char"), GoneId = Shader.PropertyToID("_Gone"), DeadId = Shader.PropertyToID("_Dead"), FoldId = Shader.PropertyToID("_Fold"), CrackId = Shader.PropertyToID("_Crack");
    static int[] Ids(string name) { var a = new int[Dents]; for (int i = 0; i < Dents; i++) a[i] = Shader.PropertyToID(name + i); return a; }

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
        if (car.Rig && car.Rig.pieces != null && car.Rig.pieces.Length > 0)
        {
            Pieces = GetComponent<CarPieces>(); if (!Pieces) Pieces = gameObject.AddComponent<CarPieces>();
            Pieces.Init(car, this);
        }
    }

    void OnEnable() => Repair();                      // a pooled car comes back as a new one
    void OnDisable() { Active.Remove(this); if (bags != Bags.None) Airbags.Fold(car); }
    void OnDestroy() { if (listening) car.Impact -= Hit; }

    void FindSkins()
    {
        var list = new List<Renderer>();
        var rig = car.Rig;
        if (rig && rig.paintRenderers != null) foreach (var r in rig.paintRenderers) if (r) list.Add(r);
        painted = list.Count;
        if (rig && rig.glassRenderers != null && rig.glassRenderers.Length > 0) { foreach (var r in rig.glassRenderers) if (r) list.Add(r); }
        else if (rig && rig.body)
            foreach (var r in rig.body.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial && r.sharedMaterial.shader.name == "UZ/CarGlass") list.Add(r);
        glazed = list.Count;
        if (rig && rig.cabinRenderers != null && rig.cabinRenderers.Length > 0 && rig.cabinRenderers[0])
        {
            list.Add(rig.cabinRenderers[0]);                                                        // the inside, with the lining of the right door
            foreach (var r in rig.cabinRenderers) if (r && rig.door && r != list[glazed] && r.transform.IsChildOf(rig.door)) list.Add(r);      // the lining of the driver's door
        }
        skins = list.ToArray();
        toSkin = new Matrix4x4[skins.Length];
        for (int i = 0; i < skins.Length; i++) toSkin[i] = skins[i].transform.worldToLocalMatrix * transform.localToWorldMatrix;
    }

    Bounds Box => car.Rig ? car.Rig.bounds : new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.7f, 1.4f, 4.4f));

    // ------------------------------------------------------------------ hits
    public void Hit(CarImpact hit)
    {
        if (hit.other && hit.other.gameObject.layer == Layers.Debris) return;                         // a bumper on the road
        float mass = Mathf.Max(1f, car.Body.mass), lost = hit.impulse / mass;
        bool ground = hit.other && hit.other.gameObject.layer == Layers.Ground;
        var other = hit.other && hit.other.attachedRigidbody ? hit.other.attachedRigidbody.GetComponent<CarController>() : null;
        // A car that traffic code moves counts as endlessly heavy for the physics engine; the harm is that of two real cars.
        lost = Mathf.Min(lost, hit.speed * (other ? CarController.CrashShare(mass, other.Body.mass) * 1.15f : 1.2f));
        if (ground) lost = lost * 0.6f - 2f;           // landing after a jump: the wheels take most of it
        // One crash is many contacts in a row: together they do the harm of the hardest one, not of all added up.
        if (Time.time - hitAt > OneCrash || Time.time < hitAt) { hitWorst = 0f; fresh = Bags.None; }
        hitAt = Time.time;
        float harm = Harm(lost) - Harm(hitWorst);
        if (harm <= 0f) return;
        float was = hitWorst;
        hitWorst = lost;
        Vector3 at = transform.InverseTransformPoint(hit.point), into = transform.InverseTransformDirection(hit.normal);
        if (Vector3.Dot(into, Box.center - at) < 0f) into = -into;                                   // always into the car
        if (!ground)
        {
            var edge = EdgeOf(hit.other, other, at, into);
            AddDent(at, into, was, lost, edge);
            Break(at, into, was, lost, edge);
            Inflate(CrashHarm.Opens(car.Spec ? car.Spec.airbags : 0, bags, into, lost, edge == PieceRules.Edge.Pole));
        }
        CrashEffects.Crash(hit.point, hit.normal, lost);
        if (ReferenceEquals(Game.PlayerCar, car)) HurtDriver(into, was, lost);
        // A single hit leaves some life in the car, so there is time to get out; only a terrible one sets it on fire at once.
        if (lost < 25f && Health - harm < 15f && Health > 30f) harm = Health - 15f;
        Damage(harm, harm * (into.z < -0.6f ? 1.3f : into.z > 0.6f ? 0.12f : 0.4f));
    }

    void Inflate(Bags which)
    {
        if (which == Bags.None) return;
        bags |= which; fresh |= which;
        if (car.Driver != null) car.Signal.Warn(true);                                            // a real car does that too
        if (ReferenceEquals(Game.PlayerCar, car) || !Game.Focus || (Game.Focus.position - transform.position).sqrMagnitude < 3600f) Airbags.Open(car, which);
    }

    /// The player at the wheel. Without an airbag he may leave the car through the windscreen.
    void HurtDriver(Vector3 into, float was, float lost)
    {
        float harm = CrashHarm.Of(lost, into, fresh) - CrashHarm.Of(was, into, fresh), before = CrashHarm.Flies(was, into, fresh), chance = CrashHarm.Flies(lost, into, fresh);
        // Asked once per crash, not once per contact: only what this contact adds to the chance counts.
        bool flies = chance > before && Random.value * (1f - before) < chance - before && transform.up.y > 0.5f && PlayerOnFoot.Instance && ReferenceEquals(PlayerOnFoot.Instance.Car, car);
        if (flies)
        {
            harm = global::Health.Now - CrashHarm.AfterFlight(global::Health.Now - harm, lost);
            if (Pieces) Pieces.BreakScreen();
            PlayerOnFoot.Instance.ThrowOut(transform.forward * Mathf.Min(14f, lost * 0.6f) + Vector3.up * Mathf.Min(4.2f, 1.6f + lost * 0.075f));
        }
        global::Health.Hurt(harm);
        if (flies) Toast.Say(car.Spec && car.Spec.airbags > 0 ? "Oynadan uchib chiqdingiz! Airbag avval ochilib bo‘lgan edi" : "Oynadan uchib chiqdingiz! Bu mashinada airbag yo‘q");
        if (lost > 14f && was <= 14f) Sfx.Play2D("ears", Mathf.Lerp(0.12f, 0.4f, Mathf.InverseLerp(14f, 28f, lost)));      // the ears ring for a moment
        SlowTime.Crash(lost, flies ? 0.42f : 0.13f);
    }

    /// Health a car loses when a crash takes this much speed (m/s) from it: 50 km/h into a wall about a third.
    public static float Harm(float lost) => lost <= FirstHarm ? 0f : Mathf.Pow(lost - FirstHarm, 1.5f) * 0.75f;

    static PieceRules.Edge EdgeOf(Collider c, CarController other, Vector3 at, Vector3 into)
    {
        if (c && !other)
        {
            Vector3 s = c.bounds.size;
            if (Mathf.Min(s.x, s.z) < 0.6f && Mathf.Max(s.x, s.z) < 1.2f) return PieceRules.Edge.Pole;
        }
        return Mathf.Abs(into.z) > 0.6f && Mathf.Abs(at.x) > 0.34f ? PieceRules.Edge.Corner : PieceRules.Edge.Wide;
    }

    /// Everything one hit does besides the dent. was, lost: hardest hit of this crash before and with this one.
    void Break(Vector3 at, Vector3 into, float was, float lost, PieceRules.Edge edge)
    {
        var rig = car.Rig;
        if (!rig) return;
        BreakLamps(l => LampRules.Breaks(l, at, lost, edge));
        if (into.z < -0.6f)
        {
            if (lost > SteamFrom && was <= SteamFrom) Steam = Mathf.Max(Steam, SteamFor);
            fold = Mathf.Max(fold, Mathf.Clamp01((lost - 5.5f) / 10f));
            if (Mathf.Abs(at.x) > 0.3f && lost > 7f) pull = Mathf.Clamp(pull + Mathf.Sign(at.x) * Mathf.Min(0.35f, (lost - 5f) * 0.05f), -0.7f, 0.7f);
        }
        var screen = Pieces ? Pieces.Piece(CarPart.WindF) : null;
        if (screen != null && (into.z < -0.6f || into.y < -0.7f) && lost > 7.5f)
        {
            float far = Mathf.Lerp(0.55f, 1.3f, (lost - 7.5f) / 9f);
            crack = far > crack.w ? new Vector4(Mathf.Clamp(at.x * 0.8f, -screen.size.x * 0.32f, screen.size.x * 0.32f), screen.center.y, screen.center.z, far) : crack;
        }
        int wheel = car.TearsOff(at, into, was, lost, Random.value);
        car.Bend(at, into, lost);
        if (wheel >= 0) LoseWheel(wheel, 1f);
        if (Pieces) Pieces.Hit(at, into, was, lost);
        car.Pull = pull;
    }

    /// A wheel flies off and rolls away. It keeps more of the speed than the car, which the crash has just stopped.
    void LoseWheel(int i, float high)
    {
        if ((car.WheelsOff & 1 << i) != 0 || !car.Rig || !car.Rig.wheels[i]) return;
        Vector3 rest = car.Rig.WheelRest(i), v = car.Simulated ? Vector3.Lerp(car.Body.linearVelocity, car.SpeedBefore, 0.65f) : transform.forward * car.ForwardSpeed;
        v = Vector3.ClampMagnitude(v, 22f) + transform.right * (Mathf.Sign(rest.x) * Random.Range(1f, 2.4f)) + Vector3.up * (Random.Range(0.8f, 1.8f) * high);
        Vector3 at = car.Rig.wheels[i].position;
        CarDebris.ThrowWheel(car, i, v);
        car.LoseWheel(i);
        CrashEffects.Sparks(at, v * 0.5f, 10); Sfx.Play("crash_light", at, 0.8f, 0.72f);
        if (ReferenceEquals(Game.PlayerCar, car) && !Exploded) Toast.Say("G‘ildirak chiqib ketdi! Mashinani ta’mirlash kerak");
    }

    /// Every lamp this happens to goes dark for good, with a crack and some shards. The turn light of a corner sits in the same glass.
    bool BreakLamps(System.Predicate<Vector3> hit)
    {
        var rig = car.Rig; if (!rig) return false;
        bool broke = Broke(rig.headLamps, hit) | Broke(rig.tailLamps, hit) | Broke(rig.turnLamps, hit);
        if (broke) Show();
        return broke;
    }

    bool Broke(Vector3[] lamps, System.Predicate<Vector3> hit)
    {
        bool broke = false;
        for (int i = 0; lamps != null && i < lamps.Length; i++)
        {
            int corner = LampRules.Corner(lamps[i]);
            if (dead[corner] > 0f || !hit(lamps[i])) continue;
            dead[corner] = 1f; broke = true;
            if (!Application.isPlaying) continue;
            Vector3 at = transform.TransformPoint(lamps[i]), speed = car.Simulated ? car.Body.linearVelocity : transform.forward * car.ForwardSpeed;
            CrashEffects.Glass(at, transform.rotation, new Vector3(0.34f, 0.15f, 0.08f), speed, transform.forward * (lamps[i].z > 0f ? 1f : -1f));
            Sfx.Play("glass", at, 0.4f, Random.Range(1.2f, 1.4f));
        }
        return broke;
    }

    /// A bullet or a blow: health of the car, and of the engine when it is hit there.
    public void Damage(float amount) => Damage(amount, amount);

    void Damage(float amount, float engine)
    {
        if (Exploded || amount <= 0f) return;
        bool burnt = Burning;
        Health -= amount; Engine = Mathf.Max(0f, Engine - engine);
        if (!burnt && Health <= FireAt)
        {
            Health = Mathf.Max(Health, FireAt * 0.6f);                 // always some seconds to jump out
            if (ReferenceEquals(Game.PlayerCar, car)) Toast.Say("Mashina yonyapti! Tez chiqing!");
        }
        Changed();
    }

    /// A bullet hit the car here (world space), or a foot: that is wider than a bullet, m.
    public void Shot(Vector3 at, float amount, float wide = 0f)
    {
        Vector3 p = transform.InverseTransformPoint(at);
        if (!Exploded && BreakLamps(l => LampRules.Struck(l, p, wide))) amount *= 0.3f;              // it only broke a lamp
        else if (Pieces && Pieces.Shoot(p)) amount *= 0.3f;                                          // ... or a window
        Damage(amount, p.z > Box.max.z - 1.3f ? amount * 1.4f : amount * 0.3f);
        CarAlarm.Shake(car);
    }

    /// A fist breaks this window on purpose. false = there is none any more.
    public bool Smash(CarPart window)
    {
        if (!Pieces || !Pieces.Smash(window)) return false;
        Changed(); return true;
    }

    /// Goes up with everything that happens to the car: tells the garage that there is something new to save.
    public int Changes { get; private set; }

    void Changed()
    {
        Changes++;
        car.Weak = Mathf.Clamp01((SmokeAt - Mathf.Min(Engine, Burning ? 0f : 100f)) / (SmokeAt - FireAt));
        bool on = Exploded || Burning || Engine < SmokeAt || Steam > 0f;
        if (on && isActiveAndEnabled) { if (!Active.Contains(this)) Active.Add(this); CrashEffects.Wake(); }
        else if (!on) Active.Remove(this);
    }

    /// As new: another car from the pool, or a visit to the repair shop.
    public void Repair()
    {
        if (!listening) return;
        hitAt = -9f; hitWorst = 0f;
        if (bags != Bags.None) Airbags.Fold(car);
        bags = fresh = Bags.None;
        Health = Engine = 100f; Steam = 0f; Exploded = false; Since = 0f; used = 0; char_ = 0f; smokeDue = fireDue = soundDue = 0f;
        dead = crack = Vector4.zero; fold = pull = 0f; growing = false;
        car.Wrecked = false; car.Pull = 0f; car.AirDrag = 1f; car.Straighten();
        if (Pieces) Pieces.Repair();
        Changed();
        Show();
    }

    void Update()
    {
        if (growing) GrowDents(Time.deltaTime);
        if (Steam > 0f && (Steam -= Time.deltaTime) <= 0f) { Steam = 0f; Changed(); }
        if (Exploded) { Since += Time.deltaTime; if (Since > 45f) Active.Remove(this); return; }
        if (!Burning) return;
        Health -= BurnRate * Time.deltaTime;
        float c = Mathf.Clamp01(1f - Health / FireAt) * 0.6f;           // the paint turns black in the heat
        if (c > char_ + 0.04f) { char_ = c; Show(); }
        if (Health <= 0f) Explode();
    }

    // ------------------------------------------------------------------ dents
    void AddDent(Vector3 at, Vector3 into, float was, float lost, PieceRules.Edge edge)
    {
        var b = Box;
        // The colliders are simple boxes: the dent belongs on the outline of the real body.
        at = new Vector3(Mathf.Clamp(at.x, b.min.x, b.max.x), Mathf.Clamp(at.y, b.min.y + 0.35f, b.max.y), Mathf.Clamp(at.z, b.min.z, b.max.z));
        PieceRules.Dent(lost, edge, into, out float depth, out float radius);
        AddLocal(at, into, radius, depth, was > 0f);
        Show();
    }

    void AddLocal(Vector3 at, Vector3 dir, float radius, float depth, bool sameCrash = false)
    {
        int pick = -1;
        for (int i = 0; i < used; i++)
            if ((dents[i].at - at).sqrMagnitude < 0.3f && Vector3.Dot(dents[i].dir, dir) > 0.5f) pick = i;
        growing = Application.isPlaying;
        if (pick >= 0)
        {
            ref var d = ref dents[pick];                                                            // the same corner again: deeper
            if (!sameCrash) d.had = d.depth;
            d.depth = Mathf.Min(0.5f, Mathf.Max(d.depth, PieceRules.Deeper(d.had, depth))); d.radius = Mathf.Min(1.35f, Mathf.Max(d.radius, radius));
            if (!growing) d.seen = d.depth;
            return;
        }
        if (used < Dents) pick = used++;
        else { pick = 0; for (int i = 1; i < Dents; i++) if (dents[i].depth < dents[pick].depth) pick = i; if (dents[pick].depth > depth) return; }
        dents[pick] = new Dent { at = at, dir = dir.normalized, radius = radius, depth = depth, seen = growing ? 0f : depth };
    }

    void GrowDents(float dt)
    {
        growing = false;
        for (int i = 0; i < used; i++)
        {
            ref var d = ref dents[i];
            if (d.seen >= d.depth) continue;
            d.seen = Mathf.MoveTowards(d.seen, d.depth, Mathf.Max(0.15f, d.depth) / Grow * dt); growing |= d.seen < d.depth;
        }
        Show();
    }

    /// The dents of the paint, for a renderer that uses another picture (the lining of a loose door).
    internal static void CopyDents(MaterialPropertyBlock from, MaterialPropertyBlock to)
    {
        for (int i = 0; i < Dents; i++) { to.SetVector(DentId[i], from.GetVector(DentId[i])); to.SetVector(PushId[i], from.GetVector(PushId[i])); }
    }

    /// Hands everything to the shaders.
    internal void Show()
    {
        bool clean = used == 0 && char_ == 0f && dead == Vector4.zero && !(Pieces && (Pieces.Any || Pieces.Open));
        if (car.Rig) car.Rig.Broken = dead;                                                        // the glow at night and the light on the road go out with the lamp
        if (skins == null || clean && !shown) return;
        shown = !clean;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        var hood = Pieces ? Pieces.Piece(CarPart.Hood) : null;
        Vector4 bonnet = hood != null && fold > 0.02f ? new Vector4(0.03f + 0.13f * fold, hood.hinge.z, 1f / Mathf.Max(0.3f, hood.size.z), 0.10f * fold) : Vector4.zero;
        for (int s = 0; s < skins.Length; s++)
        {
            if (!skins[s]) continue;
            bool window = s >= painted && s < glazed;
            if (clean && window) { skins[s].SetPropertyBlock(null); continue; }                    // healthy glass is drawn in one batch
            skins[s].GetPropertyBlock(mpb);                                                         // keeps paint, lamps and plate
            bool inside = s == glazed;                                                              // of the inside only the edge gives way, and only to a hit from the side
            int n = 0;
            for (int i = 0; i < used; i++)
            {
                if (inside && Mathf.Abs(dents[i].dir.x) < 0.6f) continue;
                Vector3 at = toSkin[s].MultiplyPoint3x4(dents[i].at), push = toSkin[s].MultiplyVector(dents[i].dir) * dents[i].seen;
                mpb.SetVector(DentId[n], new Vector4(at.x, at.y, at.z, 1f / dents[i].radius)); mpb.SetVector(PushId[n++], new Vector4(push.x, push.y, push.z, inside ? 1f : 0f));
            }
            for (; n < Dents; n++) { mpb.SetVector(DentId[n], Vector4.zero); mpb.SetVector(PushId[n], Vector4.zero); }      // the first empty one ends the list
            if (s >= glazed) { if (inside) mpb.SetFloat(GoneId, Pieces ? Pieces.CabinMask : 16384f); skins[s].SetPropertyBlock(mpb); continue; }
            mpb.SetFloat(CharId, char_);
            if (Pieces)
            {
                // The driver's window sits on his door: it is the only thing in its mesh.
                bool his = window && s > painted;
                mpb.SetFloat(GoneId, !window ? Pieces.BodyMask : his ? (Pieces.DriverWindow ? 16384f : 16384f + 32f) : Pieces.GlassMask);
                if (window) mpb.SetVector(CrackId, his ? Vector4.zero : crack);
            }
            if (!window) { mpb.SetVector(DeadId, dead); mpb.SetVector(FoldId, bonnet); }
            skins[s].SetPropertyBlock(mpb);
        }
        if (glazed > painted && skins[painted]) skins[painted].sharedMaterial = CarRig.Variant(skins[painted].sharedMaterial, crack.w > 0f ? 2 : 0);      // the driver sees the cracks too
        if (Pieces) Pieces.Copy();
    }

    // ------------------------------------------------------------------ saved with the garage
    public DamageSheet Save()
    {
        var s = new DamageSheet { health = Health, engine = Engine, pull = pull, fold = fold, dead = dead, crack = crack, stress = Pieces ? Pieces.Stresses() : null, glass = Pieces ? Pieces.BurstWindows : 0, bags = (int)bags, wheels = car.WheelsOff, bent = car.Leaning, dents = new Vector4[used], pushes = new Vector3[used] };
        for (int i = 0; i < used; i++) { s.dents[i] = new Vector4(dents[i].at.x, dents[i].at.y, dents[i].at.z, dents[i].radius); s.pushes[i] = dents[i].dir * dents[i].depth; }
        return s;
    }

    public void Load(DamageSheet s)
    {
        Repair();
        if (s == null || !listening) return;
        Health = Mathf.Clamp(s.health, FireAt + 1f, 100f); Engine = Mathf.Clamp(s.engine, 0f, 100f);        // nobody parks a burning car
        pull = s.pull; fold = s.fold; dead = s.dead; crack = s.crack; car.Pull = pull;
        int n = s.dents == null || s.pushes == null ? 0 : Mathf.Min(Dents, Mathf.Min(s.dents.Length, s.pushes.Length));
        for (int i = 0; i < n; i++)
        {
            float depth = s.pushes[i].magnitude; if (depth < 0.01f || s.dents[i].w < 0.05f) continue;
            dents[used++] = new Dent { at = s.dents[i], radius = s.dents[i].w, dir = s.pushes[i] / depth, depth = depth, seen = depth };
        }
        if (Pieces) Pieces.Load(s.stress, s.glass);
        bags = (Bags)s.bags; Airbags.Open(car, bags, true);
        for (int i = 0; i < 4; i++) if ((s.wheels & 1 << i) != 0) car.LoseWheel(i);
        car.Leaning = s.bent;
        Changed(); Show();
    }

    // ------------------------------------------------------------------ the end
    static readonly List<ICar> around = new List<ICar>(16);

    public void Explode()
    {
        if (Exploded) return;
        bool player = ReferenceEquals(Game.PlayerCar, car);
        Exploded = true; Health = Engine = 0f; Steam = 0f; Since = 0f; char_ = 1f; dead = Vector4.one;
        var b = Box;
        if (!(Pieces && Pieces.Piece(CarPart.Hood) != null)) AddLocal(new Vector3(0f, b.max.y * 0.75f, b.max.z - 0.7f), Vector3.up, 1.1f, 0.22f);        // the bonnet flies open
        AddLocal(new Vector3(0.25f, b.max.y, b.center.z - 0.2f), new Vector3(0.1f, -1f, 0f), 0.9f, 0.16f);
        if (!car.Simulated) car.Simulated = true;
        car.Driver = null; car.Wrecked = true;
        car.Signal.Off(); CarController.Light(car, Lamps.None);
        if (Pieces) Pieces.Blow();
        if (Application.isPlaying) for (int i = Random.Range(0, 4), n = Random.Range(0, 3); n > 0; n--, i = (i + 1) % 4) LoseWheel(i, 4f);        // none, one or two wheels fly off
        Airbags.Fold(car);
        Show();
        if (Application.isPlaying && TrafficManager.Instance && !CarRegistry.Kept.Contains(car)) TrafficManager.Instance.Adopt(car);
        Changed();

        Vector3 centre = transform.TransformPoint(b.center);
        var rb = car.Body;
        rb.AddForce(Vector3.up * (rb.mass * Random.Range(4.2f, 5.4f)), ForceMode.Impulse);
        rb.AddTorque((transform.right * Random.Range(-1f, 1f) + transform.forward * Random.Range(-1f, 1f)) * (rb.mass * 1.3f), ForceMode.Impulse);
        float big = Fuels.Blast(car.Spec, CarFuel.Of(car).sheet);              // gas bottles burst with a much larger ball of fire
        CrashEffects.Explosion(centre, big);
        Blast(centre, big);
        if (player) global::Health.Hurt(1000f);
    }

    /// Cars are thrown away and hurt (they may burn too), the player falls over, people run.
    void Blast(Vector3 centre, float big)
    {
        float far = 8.5f * big;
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
            if (d)
            {
                Vector3 at = c.transform.InverseTransformPoint(c.Body.worldCenterOfMass - to.normalized * 1.2f), into = c.transform.InverseTransformDirection(to.normalized);
                d.AddDent(at, into, 0f, 9f * k, PieceRules.Edge.Wide); d.Break(at, into, 0f, 14f * k, PieceRules.Edge.Wide); d.Damage(85f * k);
            }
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
