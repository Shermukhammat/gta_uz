using UnityEngine;

/// The player's guns. Reads the buttons and Arsenal, raises, shoots, reloads and changes, moves the camera and tells the
/// screen what the crosshair does (Sight). Sits on the Player object next to PlayerOnFoot and needs no links.
[RequireComponent(typeof(PlayerOnFoot))]
[DefaultExecutionOrder(210)]                                // after the camera
public class PlayerGuns : MonoBehaviour
{
    [Header("Raised")]
    public float walkRaised = 1.55f;                       // m/s
    [Tooltip("The gun comes down this long after the last shot when nobody holds the aim button.")]
    public float lowerAfter = 1.2f;
    [Tooltip("Hips may turn this far away from the target when he walks sideways: left, right.")]
    public float hipsLeft = 38f, hipsRight = 55f;

    [Header("Aim help for thumbs")]
    [Range(0f, 1f)] public float help = 1f;
    public float helpDegrees = 4f;

    public GunHold Hold => hold;
    public bool Raised { get; private set; }

    PlayerOnFoot player; ChaseCamera cam;
    GunHold hold; Person holder;
    readonly AimHelp finder = new AimHelp();
    WeaponSpec loading;                                     // the gun that is being reloaded
    float clock, upSince, lastShot = -9f, pending, heat, nextCrime, reloadLeft, emptyAt = -1f, shownYaw, stepBob;
    float walk, jog, sprint; bool fireBefore, facing, slow;

    void Awake()
    {
        player = GetComponent<PlayerOnFoot>();
        walk = player.walkSpeed; jog = player.jogSpeed; sprint = player.sprintSpeed;
    }

    void OnDisable()
    {
        Down(); StopLoading();
        if (hold) hold.Drop();
        Sight.On = Sight.OnTarget = false;
    }

    void LateUpdate() { if (!Game.Paused) Tick(Time.deltaTime); }

    /// One frame, after animation and camera. Tests call it themselves.
    public void Tick(float dt)
    {
        clock += dt;
        cam = player.chaseCamera;
        TakeHold();
        if (!hold) return;
        var gun = Arsenal.Now;
        bool stands = player.Now == PlayerOnFoot.State.Walking, inHand = stands || player.Now == PlayerOnFoot.State.Air;
        bool playing = Game.Mode == PlayerMode.OnFoot && player.Now != PlayerOnFoot.State.Posing && player.Now != PlayerOnFoot.State.Hidden;
        if (playing && GameInput.NextWeaponDown) { Arsenal.Next(); gun = Arsenal.Now; }

        if (!playing || !gun || !inHand)
        {
            Down(); StopLoading(); pending = 0f; fireBefore = GameInput.Fire;
            // On the way to a car door he puts it away, everywhere else it is simply gone.
            if (playing && (inHand || player.Now == PlayerOnFoot.State.ToDoor)) hold.Take(null); else if (hold.Spec || hold.Model) hold.Drop();
            hold.eyes = Eyes; hold.Step(dt); Show(null, dt);
            return;
        }

        hold.Take(gun);
        bool pressed = GameInput.Fire && !fireBefore; fireBefore = GameInput.Fire;
        if (pressed) pending = 0.4f;
        bool want = stands && (GameInput.Aim || GameInput.Fire || pending > 0f || clock - lastShot < lowerAfter);
        if (want) Up(); else Down();

        Reload(gun, stands, dt);
        hold.eyes = Eyes;
        hold.Raised = Raised;
        hold.Bob = Bob(dt);
        if (Raised) { Turn(dt); Help(gun, dt); hold.Target = Point(gun); }
        hold.Step(dt);
        if (Raised) Trigger(gun, pressed, dt);
        heat = Mathf.MoveTowards(heat, 0f, dt * 3.2f);
        Show(gun, dt);
    }

    Transform Eyes => cam && cam.FirstPerson && cam.OnFoot ? cam.transform : null;

    /// The hero may change while the game runs.
    void TakeHold()
    {
        if (holder == player.person && hold) return;
        if (hold) hold.Drop();
        holder = player.person;
        hold = GunHold.On(holder);
        if (hold) hold.Manual = true;
    }

    // ======================================================================== up and down
    void Up()
    {
        if (!Raised) { Raised = true; upSince = clock; shownYaw = player.visual ? player.visual.eulerAngles.y : transform.eulerAngles.y; }
        if (cam) cam.Aiming = true;
        if (!slow) { slow = true; player.walkSpeed = Mathf.Min(walk, walkRaised); player.jogSpeed = player.sprintSpeed = walkRaised; }
        // PlayerOnFoot already knows how to look where the camera looks and to step sideways: it does so in first person.
        if (!player.FirstPerson) { player.SendMessage("LookThroughEyes", true, SendMessageOptions.DontRequireReceiver); facing = true; }
        if (facing && holder) holder.ShowHead(!(cam && cam.FirstPerson));
    }

    void Down()
    {
        if (slow) { slow = false; player.walkSpeed = walk; player.jogSpeed = jog; player.sprintSpeed = sprint; }
        if (cam) cam.Aiming = false;
        if (facing)
        {
            facing = false;
            player.SendMessage("LookThroughEyes", cam && cam.FirstPerson, SendMessageOptions.DontRequireReceiver);
        }
        Raised = false;
        if (hold) hold.Raised = false;
    }

    /// The body turns to the target in a moment, not at once, and the hips follow the way he walks only a little: the steps do the rest.
    void Turn(float dt)
    {
        if (!player.visual || Eyes) return;
        float aim = transform.eulerAngles.y, legs = Mathf.DeltaAngle(aim, player.visual.eulerAngles.y);
        float want = aim + Mathf.Clamp(legs * 0.62f, -hipsLeft, hipsRight);
        shownYaw = Mathf.MoveTowardsAngle(shownYaw, want, (240f + 6f * Mathf.Abs(Mathf.DeltaAngle(shownYaw, want))) * dt);
        player.visual.rotation = Quaternion.Euler(0f, shownYaw, 0f);
    }

    // ======================================================================== where it points
    Vector3 Point(WeaponSpec gun)
    {
        if (!cam) return transform.position + transform.forward * 20f + Vector3.up * 1.4f;
        // The ray starts beside the player: what stands between him and the camera does not count.
        Vector3 eye = cam.transform.position, f = cam.transform.forward, chest = transform.position + Vector3.up * 1.4f;
        Vector3 from = eye + f * Mathf.Max(0f, Vector3.Dot(chest - eye, f) + 0.25f);
        float reach = Mathf.Max(gun.range * 1.5f, 60f);
        bool met = Bullets.First(from, f, reach, gameObject, out RaycastHit hit);
        Sight.OnTarget = met && hit.distance <= gun.range && Somebody(hit.collider);
        return from + f * Mathf.Max(met ? hit.distance : reach, 1f);
    }

    static bool Somebody(Collider c) { var h = c.GetComponentInParent<IHittable>(); return h != null && !h.IsDown; }

    /// Draws the view a little to somebody close to the crosshair: quickly while the gun goes up, softly after that.
    void Help(WeaponSpec gun, float dt)
    {
        if (!cam || help <= 0f || !finder.Find(cam.transform, gameObject, gun.range, helpDegrees, clock, out float right, out float down, out float off)) return;
        bool fresh = clock - upSince < 0.35f;
        if (off < 0.25f && !fresh) return;
        float pull = (fresh ? 7f : 2f) * help * (cam.Dragging && !fresh ? 0.35f : 1f) * Mathf.Clamp01((helpDegrees - off) / 1.2f + 0.25f);
        float k = 1f - Mathf.Exp(-pull * dt);
        cam.Turn(right * k, down * k);
    }

    // ======================================================================== shots
    float Moving => Mathf.Clamp01(player.Speed / walkRaised);

    void Trigger(WeaponSpec gun, bool pressed, float dt)
    {
        bool up = hold.Height > 0.96f;
        if (up && !hold.Busy) pending -= dt;
        bool shoot = gun.automatic ? GameInput.Fire || pending > 0f : pending > 0f;
        if (!shoot || !up) return;
        if (Arsenal.Mag <= 0)
        {
            if (reloadLeft > 0f) return;
            if (pressed || pending > 0f) { pending = 0f; lastShot = clock; Sfx.Play("gun_empty", hold.Muzzle ? hold.Muzzle.position : transform.position, 0.8f); }
            if (Arsenal.CanReload && !hold.Busy) StartLoading(gun);
            return;
        }
        if (!hold.Ready || !Arsenal.Fire()) return;
        float extra = Ballistics.Spread(gun, Moving) - gun.spread + heat * gun.spread * 0.9f;
        hold.Shoot(gameObject, true, extra);
        pending = 0f; lastShot = clock; heat = Mathf.Min(1f, heat + (gun.automatic ? 0.16f : 0.35f));
        if (Arsenal.Mag <= 0 && Arsenal.CanReload) emptyAt = clock + 0.45f + (gun.pellets > 1 ? 0.35f : 0f);
        if (cam) cam.Kick(gun.recoil * Random.Range(0.85f, 1.15f), gun.recoil * Random.Range(-0.3f, 0.3f));
        if (clock >= nextCrime) { nextCrime = clock + 0.5f; Crime.Report(CrimeKind.ShotsFired, transform.position); }
    }

    // ======================================================================== reload
    void Reload(WeaponSpec gun, bool stands, float dt)
    {
        if (reloadLeft > 0f)
        {
            if (gun != loading) { StopLoading(); return; }
            reloadLeft -= dt;
            Sight.Reloading = Mathf.Clamp(1f - reloadLeft / gun.reload, 0.001f, 1f);
            if (reloadLeft <= 0f) { reloadLeft = 0f; loading = null; Sight.Reloading = 0f; Arsenal.Refill(); }
            return;
        }
        bool empty = emptyAt >= 0f && clock >= emptyAt;
        if (empty || Arsenal.Mag > 0 && emptyAt >= 0f) emptyAt = -1f;
        if (stands && (GameInput.ReloadDown || empty) && Arsenal.CanReload && !hold.Busy) StartLoading(gun);
    }

    void StartLoading(WeaponSpec gun)
    {
        loading = gun; reloadLeft = gun.reload; emptyAt = -1f; pending = 0f;
        hold.PlayReload(gun.reload);
        Sight.Reloading = 0.001f;
    }

    void StopLoading()
    {
        emptyAt = -1f;
        if (reloadLeft <= 0f) return;
        reloadLeft = 0f; loading = null; Sight.Reloading = 0f;
        if (hold) hold.StopReload();
    }

    // ======================================================================== the screen and the steps
    void Show(WeaponSpec gun, float dt)
    {
        Sight.On = gun && Raised && hold.Height > 0.5f && reloadLeft <= 0f;
        if (!Raised) Sight.OnTarget = false;
        float want = !gun ? 0f : Ballistics.Spread(gun, Moving) + heat * gun.spread * 0.9f + (1f - hold.Height) * 3f;
        Sight.Spread = Mathf.Lerp(Sight.Spread, want, 1f - Mathf.Exp(-16f * dt));
    }

    /// Through the eyes the gun swings a little with the steps.
    Vector3 Bob(float dt)
    {
        if (!Eyes || !holder) return Vector3.zero;
        float amount = holder.Action == PersonAction.Move ? Mathf.Clamp01(player.Speed / 3.5f) : 0f, a = holder.StepPhase * Mathf.PI * 2f;
        stepBob = Mathf.Lerp(stepBob, amount, 1f - Mathf.Exp(-6f * dt));
        return new Vector3(Mathf.Sin(a) * 0.010f, -Mathf.Abs(Mathf.Cos(a)) * 0.010f, 0f) * stepBob + new Vector3(Mathf.Sin(clock * 1.1f) * 0.0012f, Mathf.Sin(clock * 1.9f) * 0.0016f, 0f);
    }
}
