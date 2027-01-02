using UnityEngine;

/// Bumpers, bonnet, boot, doors, mirrors and windows of one car: they come loose in a crash, hang, swing, fall off and stay on the
/// road (CarDebris). How much each one takes and how it swings: PieceRules. The meshes of the car never change: its shader leaves
/// out what is loose (Mask), and a loose part is drawn by a PieceLook that turns around the hinge.
/// Added by CarDamage, sleeps as long as nothing swings.
[DisallowMultipleComponent]
[DefaultExecutionOrder(40)]
public class CarPieces : MonoBehaviour
{
    class Part
    {
        public CarPiece of; public PieceState state; public PieceLook look;
        public float stress, angle, speed, widest, length, lay, drags;
        public float had, now;                        // stress before this crash, and what this crash alone has done until now
        public float turn = 1f;                       // sign of the angle around the axis
        public bool sideways;                         // the lid at the back is a door with upright hinges
        public readonly Lid lid = new Lid();          // opened by hand, only as long as nothing is broken
        public Vector3 hinge, axis;
        public CarPart Name => of.part;
        public bool Swings => state == PieceState.Loose || state == PieceState.Hanging;
    }

    /// The left rear window is one part with its door where that one opens.
    public bool RearDoor { get; private set; }
    /// Linings that are never drawn, bits of CarPart: somebody has built something else in (the police car).
    public int Stripped { get => stripped; set { stripped = value; CabinMask |= value; if (damage) damage.Show(); } }
    int stripped;

    const int Hidden = 1 << (int)CarPart.Inner, Rear = 1 << (int)CarPart.WindL, Covers = 1 << (int)CarPart.Rest, DriverDoor = 1 << (int)CarPart.DoorL;

    CarController car;
    CarRig rig;
    CarDamage damage;
    Part[] parts = new Part[0];
    Transform door;                                   // the driver's door is an object of its own: it swings and falls without a PieceLook until then
    Renderer[] doorSkins;
    DoorMover mover;
    int glass;                                        // windows that burst, bits of CarPart, bit 5 = the driver's
    int swinging;
    bool doorByHand;                                  // he opened the driver's door with the button
    Vector3 last, felt, noisy;
    bool known;
    float bang, scrape;

    // ------------------------------------------------------------------ what the shaders are told
    /// _Gone of the painted body: 14 keeps the engine bay out of the picture as long as nothing in front of it is missing.
    public int BodyMask { get; private set; } = Hidden;
    /// _Gone of the inside: the linings of the right door and of a tailgate leave with them.
    public int CabinMask { get; private set; } = Hidden;
    /// _Gone of the windows of the body.
    public int GlassMask { get; private set; } = Hidden;
    public bool DriverWindow => (glass & DriverDoor) == 0;
    /// Is a part off or loose?
    public bool Broken { get; private set; }
    public bool Any => Broken || glass != 0;
    /// Is a bonnet, a boot or the right door open, and nothing wrong with it?
    public bool Open { get; private set; }
    public PieceState State(CarPart p) { var x = Find(p); return x == null ? PieceState.Fixed : x.state; }
    public float Stress(CarPart p) { var x = Find(p); return x == null ? 0f : x.stress; }
    public float Angle(CarPart p) { var x = Find(p); return x == null ? 0f : x.angle; }
    public bool Burst(CarPart window) => (glass & 1 << (int)window) != 0;
    public CarPiece Piece(CarPart p) => Find(p)?.of;

    Part Find(CarPart p) { foreach (var x in parts) if (x.Name == p) return x; return null; }

    // ------------------------------------------------------------------ setup
    public void Init(CarController c, CarDamage d)
    {
        if (car) return;
        car = c; rig = c.Rig; damage = d; enabled = false;
        if (!rig || rig.pieces == null) return;
        parts = new Part[rig.pieces.Length];
        door = rig.door;
        if (door) doorSkins = door.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < parts.Length; i++)
        {
            var p = rig.pieces[i]; var x = parts[i] = new Part { of = p, hinge = p.hinge, axis = p.axis };
            x.widest = PieceRules.Widest(p.part);
            switch (p.part)
            {
                case CarPart.Hood: x.length = p.size.z; x.turn = -1f; x.lay = Lay(p); break;
                case CarPart.Boot when PieceRules.Sideways(p.axis): x.sideways = true; x.length = p.size.x; x.turn = PieceRules.SideTurn(p.hinge, p.center); break;
                case CarPart.Boot: x.length = Mathf.Max(p.size.z, p.size.y * 0.9f); x.lay = Lay(p); x.widest = Mathf.Min(x.widest, 62f - x.lay); break;
                case CarPart.DoorL: x.length = p.size.z; if (door) x.hinge = door.localPosition; x.widest = Mathf.Min(x.widest, rig.doorAngle); break;
                case CarPart.DoorR: x.length = p.size.z; x.turn = -1f; if (door) x.hinge = new Vector3(-door.localPosition.x, door.localPosition.y, door.localPosition.z); break;
                case CarPart.WindL when p.mesh: RearDoor = true; x.length = p.size.z; break;
                case CarPart.BumperF: case CarPart.BumperR:
                    x.length = p.size.x * 0.96f;
                    x.widest = Mathf.Clamp(Mathf.Asin(Mathf.Clamp01((p.center.y - p.size.y * 0.5f - 0.02f) / Mathf.Max(0.5f, x.length))) * Mathf.Rad2Deg, 3f, 15f);
                    break;
                default: x.length = 0.3f; break;
            }
        }
    }

    /// Degrees a closed lid points up from its hinge.
    static float Lay(CarPiece p) => Mathf.Atan2(p.center.y - p.hinge.y, Mathf.Max(0.02f, Mathf.Abs(p.center.z - p.hinge.z))) * Mathf.Rad2Deg;

    void OnDestroy() { foreach (var p in parts) if (p != null && p.look != null) CarDebris.Back(p.look); }

    static bool IsWindow(CarPart p) => p >= CarPart.WindB && p <= CarPart.WindDR;
    static bool Side(CarPart p) => p == CarPart.DoorR || p == CarPart.WindL;
    /// The glass of a window: the upper half of a door that is one part with it.
    static Bounds Pane(Part p) { var b = p.of.Box; return p.Name == CarPart.WindL && p.of.mesh ? new Bounds(b.center + Vector3.up * b.size.y * 0.3f, new Vector3(b.size.x, b.size.y * 0.4f, b.size.z)) : b; }
    static bool IsMirror(CarPart p) => p == CarPart.MirrorL || p == CarPart.MirrorR;

    // ------------------------------------------------------------------ opened by hand
    const float DriveOff = 2.5f;                      // m/s: now everything falls shut

    /// A broken or missing part cannot be opened, and a bus has no door of its own.
    public bool CanOpen(CarPart p)
    {
        if (p == CarPart.DoorL) return door && rig.door && State(p) == PieceState.Fixed;
        var x = Find(p); return x != null && x.state == PieceState.Fixed && x.of.mesh;
    }

    /// Open, or on its way there.
    public bool Opened(CarPart p) { if (p == CarPart.DoorL) return door && rig.door && DoorMover.Of(car).Opens; var x = Find(p); return x != null && x.lid.Goal; }
    /// 0 = shut, 1 = as far as it goes.
    public float HowFar(CarPart p) { if (p == CarPart.DoorL) return door && rig.door ? rig.DoorOpen : 0f; var x = Find(p); return x == null ? 0f : x.lid.Open; }

    public void OpenByHand(CarPart p, bool on)
    {
        if (!CanOpen(p) || Opened(p) == on) return;
        if (p == CarPart.DoorL) { doorByHand = on; DoorMover.Of(car).Move(on ? 1f : 0f, on ? 0.55f : 0.36f); if (on) Wake(); return; }
        var x = Find(p); x.lid.Move(on, !on ? 0.45f : Side(p) ? 0.55f : 0.95f);
        if (on)
        {
            Sfx.Play(Side(p) ? "door_open" : p == CarPart.Hood ? "hood_open" : "boot_open", transform.TransformPoint(x.of.center), 0.9f);
            if (x.look == null) { x.look = CarDebris.Look(); x.look.Wear(x.of, rig, Missing(x)); x.look.t.SetParent(rig.body ? rig.body : transform, false); if (!HasGlass(x)) x.look.NoGlass(); if ((stripped & 1 << (int)p) != 0) x.look.NoLining(); }
            x.angle = x.speed = 0f; Pose(x);
        }
        Refresh(); Wake();
    }

    /// Moves what he opened or shut, and shuts all of it when the car drives off.
    void Hands(float dt)
    {
        bool drives = Mathf.Abs(car.ForwardSpeed) > DriveOff, shut = false;
        if (doorByHand && !Opened(CarPart.DoorL)) doorByHand = false;
        if (doorByHand && drives) OpenByHand(CarPart.DoorL, false);
        foreach (var p in parts)
        {
            if (!p.lid.Moves && p.lid.Open <= 0f) continue;
            if (drives && p.lid.Goal) p.lid.Move(false, 0.45f);
            bool clap = p.lid.Step(dt); p.angle = p.lid.Open * PieceRules.ByHand(p.Name, p.widest); Pose(p);
            if (!clap) continue;
            Sfx.Play(Side(p.Name) ? "door_close" : p.Name == CarPart.Hood ? "hood_close" : "boot_close", transform.TransformPoint(p.of.center), 0.95f);
            if (p.look != null) { CarDebris.Back(p.look); p.look = null; }
            p.angle = p.speed = 0f; shut = true;
        }
        if (shut) Refresh();
    }

    // ------------------------------------------------------------------ hits
    /// at, into: place and direction of the push in the space of the car. before, lost: see PieceRules.Stress.
    public void Hit(Vector3 at, Vector3 into, float before, float lost)
    {
        if (parts.Length == 0) return;
        bool changed = false;
        foreach (var p in parts)
        {
            if (before <= 0f) { p.had = p.stress; p.now = 0f; }                                          // a new crash
            var box = Pane(p); float away = Mathf.Sqrt(box.SqrDistance(PieceRules.At(p.Name, box, at))); bool faces = PieceRules.Faces(p.Name, into);
            if (IsWindow(p.Name))
            {
                // Side and rear windows are tempered: they burst at once, and all of them when the whole car is crushed.
                if (lost * Mathf.Clamp01(1f - away / PieceRules.Reach) * (faces ? 1f : 0.55f) >= PieceRules.Of(p.Name).off || lost > 19f) changed |= Shatter(p.Name, false);
                continue;
            }
            float more = PieceRules.Stress(before, lost, away, faces);
            if (more <= 0f) continue;
            p.now += more; p.stress = Mathf.Max(p.stress, PieceRules.Worn(p.had, p.now));
            changed |= Follow(p, at, into, lost);
        }
        if (lost * Mathf.Clamp01(1f - WindowGap(at) / PieceRules.Reach) * (into.x > 0.6f ? 1f : 0.55f) >= 5f || lost > 19f) changed |= Shatter(CarPart.DoorL, false);
        if (changed) Refresh();
    }

    /// How far a point is from the driver's window: the upper half of his door.
    float WindowGap(Vector3 at)
    {
        var d = Find(CarPart.DoorL); if (d == null) return 9f;
        var b = d.of.Box; Vector3 c = b.center, s = b.size;
        return Mathf.Sqrt(new Bounds(c + Vector3.up * s.y * 0.27f, new Vector3(s.x, s.y * 0.46f, s.z)).SqrDistance(at));
    }

    /// Stress changed: is the part looser than before?
    bool Follow(Part p, Vector3 at, Vector3 into, float lost)
    {
        var want = PieceRules.State(p.Name, p.stress);
        if (want <= p.state) return false;
        if (p.Name == CarPart.DoorL && Held(p)) return false;                                             // never out of the hand of somebody who gets in
        if (p.state == PieceState.Fixed) Hinge(p, at);
        p.state = want; p.lid.Drop();                                              // it was open: from where it is it swings on by itself
        if (want == PieceState.Off) { Fall(p, into, Mathf.Clamp(lost * 0.16f, 1.5f, 3.5f)); return true; }
        if (IsDoor(p.Name) && want == PieceState.Hanging) DropMirror(p, into);
        Loosen(p);
        p.speed += Mathf.Min(260f, lost * 14f);                                    // the jolt throws it open
        return true;
    }

    static bool IsDoor(CarPart p) => p == CarPart.DoorL || p == CarPart.DoorR;

    /// A bumper stays fixed at the end that is away from the hit.
    void Hinge(Part p, Vector3 at)
    {
        if (p.Name != CarPart.BumperF && p.Name != CarPart.BumperR) return;
        float side = Mathf.Abs(at.x) < 0.12f ? (Random.value < 0.5f ? -1f : 1f) : Mathf.Sign(at.x);
        p.hinge = new Vector3(-side * Mathf.Abs(p.of.hinge.x), p.of.hinge.y, p.of.hinge.z);
        p.turn = side < 0f ? 1f : -1f;                                             // the free end goes down
    }

    /// Somebody has the driver's door open, or is opening or shutting it.
    bool Held(Part p) => Busy || door && p.state == PieceState.Fixed && rig.DoorOpen > 0.2f;

    void DropMirror(Part doorPart, Vector3 into)
    {
        var m = Find(doorPart.Name == CarPart.DoorL ? CarPart.MirrorL : CarPart.MirrorR);
        if (m == null || m.state == PieceState.Off) return;
        m.state = PieceState.Off; m.stress = Mathf.Max(m.stress, PieceRules.Of(m.Name).off);
        Fall(m, into, 1.5f);
    }

    void Loosen(Part p)
    {
        if (p.Name == CarPart.DoorL && door) { Wake(); return; }                 // SetDoor moves it
        if (p.look == null && p.of.mesh)
        {
            p.look = CarDebris.Look();
            p.look.Wear(p.of, rig, Missing(p));
            p.look.t.SetParent(rig.body ? rig.body : transform, false);
        }
        Pose(p); Wake();
    }

    void Wake() { known = false; if (Application.isPlaying) enabled = true; }

    /// What has already gone from a loose part: bits of CarPart.
    int Missing(Part p)
    {
        int bits = 0;
        if (p.Name == CarPart.DoorL && State(CarPart.MirrorL) == PieceState.Off) bits |= 1 << (int)CarPart.MirrorL;
        if (p.Name == CarPart.DoorR && State(CarPart.MirrorR) == PieceState.Off) bits |= 1 << (int)CarPart.MirrorR;
        return bits;
    }

    bool HasGlass(Part p) => p.Name == CarPart.DoorL ? DriverWindow : p.Name == CarPart.DoorR ? !Burst(CarPart.WindDR) : p.Name == CarPart.Boot ? !Burst(CarPart.WindB) : p.Name == CarPart.WindL ? !Burst(CarPart.WindL) : true;

    void Pose(Part p)
    {
        if (p.Name == CarPart.DoorL) { if (door && !Busy) rig.SetDoor(p.angle / Mathf.Max(1f, rig.doorAngle)); return; }
        if (p.look == null) return;
        Quaternion r = Turn(p);
        p.look.t.localRotation = r; p.look.t.localPosition = p.hinge - r * p.hinge;
    }

    static Quaternion Turn(Part p) => Quaternion.AngleAxis(p.angle * p.turn, p.axis);

    /// Somebody opens or shuts the driver's door by hand.
    bool Busy { get { if (!mover) TryGetComponent(out mover); return mover && mover.Busy; } }

    /// Off the car and onto the road. away = m/s it is thrown off with.
    void Fall(Part p, Vector3 into, float away)
    {
        if (IsDoor(p.Name)) { DropMirror(p, into); if (p.look != null) p.look.Copy(Missing(p)); }
        bool own = p.Name == CarPart.DoorL && door;
        if (p.look == null && (p.of.mesh || p.of.glass))
        {
            p.look = CarDebris.Look();
            p.look.Wear(p.of, rig, Missing(p));
            p.look.t.SetParent(rig.body ? rig.body : transform, false);
            if (own) { p.angle = rig.DoorOpen * rig.doorAngle; p.turn = 1f; }
            Quaternion r = Turn(p);
            p.look.t.localRotation = r; p.look.t.localPosition = p.hinge - r * p.hinge;
        }
        if (own)
        {
            foreach (var r in doorSkins) if (r) r.forceRenderingOff = true;
            rig.SetDoor(0f); rig.door = null;                                      // nobody can open it any more: he just gets in
        }
        if (p.look == null) return;
        if (!HasGlass(p)) p.look.NoGlass();
        var rb = car.Body;
        Vector3 at = p.look.t.TransformPoint(p.of.center), outward = transform.TransformDirection((p.of.center - rig.bounds.center).normalized), speed = car.Simulated ? rb.GetPointVelocity(at) : transform.forward * car.ForwardSpeed;
        // Thrown off where it sits, and a little up; the crash has already taken the speed of the car, a loose part keeps more of it.
        speed += (outward * 0.8f + Vector3.up * 0.7f - transform.TransformDirection(into) * 0.35f + Random.insideUnitSphere * 0.3f) * away;
        CarDebris.Throw(p.look, PieceRules.Of(p.Name).mass, speed, Random.onUnitSphere * Random.Range(2f, 5.5f), car);
        p.look = null; p.angle = p.speed = 0f;
        if (p.Name == CarPart.Hood || p.Name == CarPart.Boot || p.Name == CarPart.BumperF || p.Name == CarPart.BumperR) car.AirDrag += 0.05f;      // an open engine bay is a bag in the wind
    }

    /// A window bursts into small cubes. quiet = without the noise (a saved car).
    public bool Shatter(CarPart window, bool quiet)
    {
        int bit = 1 << (int)window;
        if ((glass & bit) != 0) return false;
        var p = Find(window);
        if (window != CarPart.DoorL && p == null) return false;
        var on = Find(window == CarPart.DoorL ? CarPart.DoorL : window == CarPart.WindDR ? CarPart.DoorR : window == CarPart.WindB ? CarPart.Boot : CarPart.Rest);
        if (on != null && on.state == PieceState.Off && on.of.glass) return false;                       // it lies on the road with its door
        glass |= bit;
        foreach (var x in parts)
            if (x.look != null && !HasGlass(x)) x.look.NoGlass();
        if (quiet) return true;
        Vector3 at = window == CarPart.DoorL && door ? door.TransformPoint(new Vector3(0f, 0.45f, -0.5f)) : transform.TransformPoint(Pane(p).center), size = p != null ? Pane(p).size : Vector3.one * 0.5f;
        if (window == CarPart.DoorL) size = new Vector3(0.1f, 0.4f, 0.8f);
        CrashEffects.Glass(at, transform.rotation, size, car.Simulated ? car.Body.linearVelocity : transform.forward * car.ForwardSpeed, transform.right * (window == CarPart.DoorL || window == CarPart.WindL ? -1f : window == CarPart.WindB ? 0f : 1f));
        if (Time.time - burstAt > 0.06f || Time.time < burstAt) { burstAt = Time.time; Sfx.Play("glass", at, 0.65f); }
        return true;
    }
    static float burstAt = -9f;

    /// Somebody breaks it on purpose.
    public bool Smash(CarPart window) { if (!Shatter(window, false)) return false; Refresh(); return true; }

    /// Somebody goes through the windscreen: it does not come off in one piece, it flies in shards.
    public void BreakScreen()
    {
        var p = Find(CarPart.WindF);
        if (p == null || p.state == PieceState.Off) return;
        p.state = PieceState.Off; p.stress = Mathf.Max(p.stress, PieceRules.Of(CarPart.WindF).off);
        if (p.look != null) { CarDebris.Back(p.look); p.look = null; }
        Vector3 at = transform.TransformPoint(p.of.center), speed = transform.forward * 7f;
        for (int i = 0; i < 2; i++) CrashEffects.Glass(at, transform.rotation, p.of.size, speed, transform.forward * 1.5f + Vector3.up);
        Sfx.Play("glass", at, 0.9f, 0.85f);
        Refresh();
    }

    /// The window nearest to a bullet hole: false when none is near.
    public bool Shoot(Vector3 at)
    {
        Part best = null; float d = 0.20f;
        foreach (var p in parts)
        {
            if (!IsWindow(p.Name) || Burst(p.Name)) continue;
            float x = Mathf.Sqrt(Pane(p).SqrDistance(at));
            if (x < d) { d = x; best = p; }
        }
        bool hit = WindowGap(at) < d ? Shatter(CarPart.DoorL, false) : best != null && Shatter(best.Name, false);
        if (hit) Refresh();
        return hit;
    }

    /// Everything flies off: the explosion.
    public void Blow()
    {
        foreach (var p in parts)
            if (IsWindow(p.Name)) Shatter(p.Name, false);
        Shatter(CarPart.DoorL, false);
        foreach (var p in parts)
        {
            if (IsWindow(p.Name) || IsMirror(p.Name) || p.state == PieceState.Off) continue;
            if (p.Name == CarPart.DoorL && Held(p)) continue;
            p.state = PieceState.Off; p.stress = Mathf.Max(p.stress, PieceRules.Of(p.Name).off); p.lid.Drop();
            Fall(p, Vector3.zero, p.Name == CarPart.Hood ? 8f : Random.Range(4f, 7f));
        }
        Refresh();
    }

    // ------------------------------------------------------------------ the picture
    void Refresh()
    {
        int gone = 0; swinging = 0; Broken = Open = false;
        foreach (var p in parts)
        {
            bool byHand = p.state == PieceState.Fixed && (p.lid.Moves || p.lid.Open > 0f);
            if (p.state == PieceState.Fixed && !byHand) continue;
            if (byHand) Open = true; else Broken = true;
            if (p.Swings) swinging++;
            if (p.Name == CarPart.DoorL && p.Swings && door) continue;                    // still drawn by the door itself
            gone |= 1 << (int)p.Name;
            if (p.Name == CarPart.DoorL) gone |= 1 << (int)CarPart.MirrorL;
            if (p.Name == CarPart.DoorR) gone |= 1 << (int)CarPart.MirrorR | 1 << (int)CarPart.WindDR;
            if (p.Name == CarPart.Boot && p.of.glass) gone |= 1 << (int)CarPart.WindB;
        }
        int window = gone | glass & ~DriverDoor, body = RearDoor ? gone | glass & ~DriverDoor & ~Rear : window;          // a burst window leaves its door where it is
        BodyMask = Broken || Open ? body | Covers : body | Hidden;
        GlassMask = window | Hidden;
        CabinMask = Hidden | stripped | gone & (1 << (int)CarPart.DoorR | 1 << (int)CarPart.Boot | (RearDoor ? Rear : 0));
        rig.SetTorn(Broken || Open);
        damage.Show();
        if (swinging == 0 && !Open && !doorByHand) enabled = false;
    }

    /// The dents or the soot changed: loose parts have them too.
    internal void Copy() { foreach (var p in parts) if (p.look != null) { p.look.Copy(Missing(p)); if (!HasGlass(p)) p.look.NoGlass(); } }

    /// As new. Parts on the road stay where they are.
    public void Repair()
    {
        if (!car) return;
        foreach (var p in parts)
        {
            if (p.look != null) { CarDebris.Back(p.look); p.look = null; }
            p.state = PieceState.Fixed; p.stress = p.angle = p.speed = p.drags = 0f; p.lid.Drop();
        }
        if (door)
        {
            if (!rig.door || rig.DoorOpen > 0f && !Busy) { rig.door = door; rig.SetDoor(0f); }
            foreach (var r in doorSkins) if (r) r.forceRenderingOff = false;
        }
        glass = 0; swinging = 0; Broken = Open = doorByHand = false; enabled = false;
        BodyMask = GlassMask = Hidden; CabinMask = Hidden | stripped;
        if (rig) rig.SetTorn(false);
    }

    // ------------------------------------------------------------------ saved with the garage
    public float[] Stresses() { var s = new float[parts.Length]; for (int i = 0; i < s.Length; i++) s[i] = parts[i].stress; return s; }
    public int BurstWindows => glass;

    /// The state a car was left in: what had fallen off is gone, what hung hangs.
    public void Load(float[] stress, int windows)
    {
        Repair();
        if (stress != null && stress.Length == parts.Length)
            for (int i = 0; i < parts.Length; i++)
            {
                var p = parts[i]; p.stress = stress[i];
                var want = IsWindow(p.Name) ? PieceState.Fixed : PieceRules.State(p.Name, p.stress);
                if (want == PieceState.Fixed) continue;
                Hinge(p, new Vector3((i & 1) * 2f - 1f, 0f, 0f));
                p.state = want;
                if (want == PieceState.Off) Vanish(p); else { p.angle = want == PieceState.Hanging && p.Name != CarPart.Hood ? p.widest * 0.6f : PieceRules.Ajar(p.Name); Loosen(p); }
            }
        for (int i = (int)CarPart.WindB; i <= (int)CarPart.WindDR; i++) if ((windows & 1 << i) != 0) Shatter((CarPart)i, true);
        if ((windows & DriverDoor) != 0) Shatter(CarPart.DoorL, true);
        bool any = glass != 0;
        foreach (var p in parts) any |= p.state != PieceState.Fixed;
        if (any) Refresh();
    }

    void Vanish(Part p)
    {
        if (p.Name == CarPart.DoorL && door) { foreach (var r in doorSkins) if (r) r.forceRenderingOff = true; rig.SetDoor(0f); rig.door = null; }
        if (IsDoor(p.Name)) { var m = Find(p.Name == CarPart.DoorL ? CarPart.MirrorL : CarPart.MirrorR); if (m != null) { m.state = PieceState.Off; m.stress = Mathf.Max(m.stress, 9f); } }
    }

    // ------------------------------------------------------------------ swinging
    void FixedUpdate()
    {
        if (!car || !car.Simulated) { felt = transform.InverseTransformDirection(Physics.gravity); known = false; return; }
        Vector3 v = car.Body.linearVelocity, a = known ? (v - last) / Time.fixedDeltaTime : Vector3.zero;
        last = v; known = true;
        if (a.sqrMagnitude > 60f * 60f) a = a.normalized * 60f;                            // the crash itself gives its own push
        noisy = Vector3.Lerp(noisy, a, 0.35f);
        felt = transform.InverseTransformDirection(Physics.gravity - noisy);
    }

    void Update() => Step(Mathf.Min(0.05f, Time.deltaTime));

    /// Moves everything that swings. Tests and pictures call it themselves.
    public void Step(float dt)
    {
        if (dt <= 0f || !car) return;
        if (Open || doorByHand) Hands(dt); else if (swinging == 0) { enabled = false; return; }
        if (swinging == 0) return;
        if (felt == Vector3.zero) felt = transform.InverseTransformDirection(Physics.gravity);
        float speed = car.ForwardSpeed, time = Time.time; bool changed = false;
        bang -= dt; scrape -= dt;
        for (int i = 0; i < parts.Length; i++)
        {
            var p = parts[i];
            if (!p.Swings) continue;
            bool hangs = p.state == PieceState.Hanging;
            if (p.Name == CarPart.DoorL && door && Busy) { p.angle = rig.DoorOpen * rig.doorAngle; p.speed = 0f; continue; }
            float noise = Mathf.PerlinNoise(time * 7f, i * 3.7f) * 2f - 1f; bool hit = false;
            for (float left = dt; left > 1e-4f; left -= 0.01f) hit |= PieceRules.Swing(p.sideways ? CarPart.DoorL : p.Name, hangs, p.length, p.lay, p.sideways ? PieceRules.LikeADoor(felt, p.turn) : felt, p.sideways ? 0f : speed, noise, p.widest, Mathf.Min(left, 0.01f), ref p.angle, ref p.speed);
            Pose(p);
            if (hit && bang <= 0f)
            {
                bang = 0.16f;
                Sfx.Play(IsDoor(p.Name) ? "door_close" : "crash_light", transform.TransformPoint(p.of.center), IsDoor(p.Name) ? 0.4f : 0.16f, 1.3f);
                if (hangs) p.stress += 0.35f;                                             // every bang tears at the last hinge
            }
            changed |= Wear(p, hangs, speed, dt);
        }
        if (changed) Refresh();
    }

    /// Wind, road and banging finish what the crash began. True when it fell.
    bool Wear(Part p, bool hangs, float speed, float dt)
    {
        if (!hangs) return false;
        bool off = p.stress >= PieceRules.Of(p.Name).off;
        if (p.Name == CarPart.Hood) off |= speed > PieceRules.HoodFlies && p.angle > 25f;
        else if (p.Name == CarPart.BumperF || p.Name == CarPart.BumperR)
        {
            if (p.angle > p.widest - 1.2f && Mathf.Abs(speed) > 4f && car.Simulated)
            {
                p.drags += dt * Mathf.Abs(speed);
                if (scrape <= 0f)
                {
                    scrape = 0.09f;
                    Vector3 low = p.look != null ? p.look.t.TransformPoint(new Vector3(-Mathf.Sign(p.hinge.x) * p.of.size.x * 0.46f, p.of.center.y - p.of.size.y * 0.5f, p.of.center.z)) : transform.position;
                    CrashEffects.Sparks(low, car.Body.linearVelocity * 0.45f, 2);
                    if (Random.value < 0.35f) Sfx.Play("rub", low, Mathf.Clamp01(0.10f + Mathf.Abs(speed) * 0.012f), 1.2f);
                }
            }
            off |= Mathf.Abs(speed) > PieceRules.BumperFlies || p.drags > 90f;                 // rubs through after a while
        }
        if (!off || p.Name == CarPart.DoorL && Busy) return false;
        p.state = PieceState.Off; p.stress = Mathf.Max(p.stress, PieceRules.Of(p.Name).off);
        Fall(p, Vector3.zero, p.Name == CarPart.Hood ? 3f : 1.2f);
        return true;
    }
}
