using UnityEngine;

/// Fighting with empty hands: left and right fist, a kick with its own button or as every fourth blow. Moves the bones
/// after the animation of the frame, so no clips are needed. Sits on the Player object next to PlayerGuns.
[RequireComponent(typeof(PlayerOnFoot))]
[DefaultExecutionOrder(205)]
public class PlayerFists : MonoBehaviour
{
    public float punch = 24f, kick = 36f;                   // 100 = a healthy person goes down
    public float reach = 1.15f;                             // metres from the middle of the body to the other one's skin

    // Hand in the rest pose: to the knuckles, out of the palm (right hand, the left one is the mirror picture).
    static readonly Vector3 Along = new Vector3(0.453f, -0.531f, 0.716f), Palm = new Vector3(-0.760f, -0.651f, -0.002f);
    static readonly Collider[] around = new Collider[24];

    enum Blow : byte { None, Left, Right, Kick }

    PlayerOnFoot player; Person who;
    Limb armL, armR, legR; Transform chest, spine, fingersL, fingersR;
    readonly Quaternion[] palm = new Quaternion[2]; readonly Vector3[] curl = new Vector3[2];
    Blow now; float t, length, ready, guard, wait; bool struck, before; int combo;
    Transform aim; Collider aimAt;
    Vector3 spot; System.Action lands;                       // a blow that somebody else asked for, at this place

    /// A blow is on its way.
    public bool Busy => now != Blow.None;
    public int Landed { get; private set; }

    void Awake() => player = GetComponent<PlayerOnFoot>();
    void Start() => Wallet.Welcome();

    void OnDisable() { now = Blow.None; guard = ready = 0f; lands = null; }

    /// One blow at this place, the window of a car. lands = what happens when the fist is there.
    public void At(Vector3 point, System.Action lands) { Begin(Blow.Right); length = 0.5f; aim = null; aimAt = null; spot = point; this.lands = lands; }

    void Bones()
    {
        who = player.person;
        armL = new Limb(who.armL[0], who.armL[1], who.armL[2]); armR = new Limb(who.armR[0], who.armR[1], who.armR[2]);
        chest = who.head.parent.parent; spine = chest.parent;
        Transform hips = spine.parent, thigh = hips.Find("ThighR"), shin = thigh ? thigh.Find("ShinR") : null, foot = shin ? shin.Find("FootR") : null;
        legR = foot ? new Limb(thigh, shin, foot) : null;
        fingersL = who.armL[2].childCount > 0 ? who.armL[2].GetChild(0) : null; fingersR = who.armR[2].childCount > 0 ? who.armR[2].GetChild(0) : null;
        for (int i = 0; i < 2; i++)
        {
            float m = i == 0 ? -1f : 1f;
            Vector3 a = new Vector3(Along.x * m, Along.y, Along.z).normalized, p = new Vector3(Palm.x * m, Palm.y, Palm.z).normalized;
            palm[i] = Quaternion.Inverse(Quaternion.LookRotation(a, p)); curl[i] = Vector3.Cross(a, p);
        }
    }

    void LateUpdate()
    {
        if (Game.Paused) return;
        float dt = Time.deltaTime;
        bool window = lands != null && player.Now == PlayerOnFoot.State.Breaking;
        bool can = Game.Mode == PlayerMode.OnFoot && player.person && (window || player.Now == PlayerOnFoot.State.Walking && !Arsenal.Now);
        bool hit = GameInput.Fire && !before, foot = GameInput.KickDown; before = GameInput.Fire;
        if (!can) { now = Blow.None; guard = ready = wait = 0f; lands = null; return; }
        if (window) hit = foot = false; else lands = null;
        if (who != player.person) Bones();
        // A tap during a blow counts for the next one, holding the button goes on.
        if (hit) wait = 0.35f; else wait -= dt;
        if (now == Blow.None && foot) Begin(Blow.Kick);
        else if (now == Blow.None && !window && (wait > 0f || GameInput.Fire)) { combo++; Begin(combo % 4 == 0 && legR != null ? Blow.Kick : combo % 2 == 1 ? Blow.Left : Blow.Right); wait = 0f; }

        ready = Mathf.Max(0f, ready - dt);
        guard = Mathf.MoveTowards(guard, ready > 0f && player.Speed < 3f ? 1f : 0f, dt * 6f);
        float out01 = 0f;
        if (now != Blow.None)
        {
            t += dt / length;
            out01 = Curve(t);
            if (aim) Face(aim.position, dt);
            if (!struck && t >= 0.36f) { struck = true; if (window) lands(); else Strike(); }
            if (t >= 1f) { now = Blow.None; lands = null; }
        }
        else if (ready <= 0f) combo = 0;
        if (guard > 0.01f || now != Blow.None) Pose(out01);
    }

    /// Fast out, a short stop, slower back.
    static float Curve(float t) => t < 0.36f ? Mathf.SmoothStep(0f, 1f, t / 0.36f) : t < 0.46f ? 1f : Mathf.SmoothStep(1f, 0f, (t - 0.46f) / 0.54f);

    void Begin(Blow b)
    {
        if (b == Blow.Kick && legR == null) b = Blow.Right;
        now = b; t = 0f; struck = false; length = b == Blow.Kick ? 0.62f : 0.42f; ready = 2.5f;
        Find();
        Sfx.Play("swing", transform.position + Vector3.up * 1.3f, 0.5f, Random.Range(0.92f, 1.08f));
    }

    /// The closest one in front, up to a step away: the hero turns to him.
    void Find()
    {
        aim = null; aimAt = null;
        int n = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, reach + 1.1f, around, 1 << Layers.Ped, QueryTriggerInteraction.Ignore);
        float best = float.MaxValue;
        for (int i = 0; i < n; i++)
        {
            var h = around[i].GetComponentInParent<IHittable>();
            if (h == null || h.IsDown || Bullets.IsChild(around[i])) continue;
            Vector3 to = around[i].bounds.center - transform.position; to.y = 0f;
            float d = to.magnitude, off = Vector3.Angle(transform.forward, to), cost = d + off * 0.012f;
            if (off > 110f || cost >= best) continue;
            best = cost; aim = around[i].transform; aimAt = around[i];
        }
    }

    void Face(Vector3 p, float dt)
    {
        Vector3 to = p - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.01f || player.FirstPerson) return;
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 700f * dt);
        // A short step closer.
        float gap = to.magnitude - 0.95f;
        if (gap > 0f && t < 0.36f && TryGetComponent<CharacterController>(out var body) && body.enabled) body.Move(to.normalized * Mathf.Min(gap, 3.2f * dt));
    }

    void Strike() { if (!HitsPerson()) HitsCar(); }

    /// Nobody there, but perhaps a car: a kick breaks its lamp, a fist its window.
    void HitsCar()
    {
        bool leg = now == Blow.Kick; Vector3 dir = player.visual ? player.visual.forward : transform.forward; dir.y = 0f; dir.Normalize();
        if (!Physics.SphereCast(transform.position + Vector3.up * (leg ? 0.8f : 1.22f), 0.14f, dir, out var hit, reach, 1 << Layers.Car, QueryTriggerInteraction.Ignore)) return;
        if (!hit.rigidbody || !hit.rigidbody.TryGetComponent<ICar>(out var car)) return;
        CarDamage.Of(car)?.Shot(hit.point, leg ? 1.5f : 0.6f, 0.13f);
        Sfx.Play("hit_metal", hit.point, leg ? 0.7f : 0.4f, Random.Range(0.78f, 0.92f));
        if (player.chaseCamera) player.chaseCamera.Kick(leg ? 0.8f : 0.45f, Random.Range(-0.3f, 0.3f));
    }

    bool HitsPerson()
    {
        if (!aimAt || !aimAt.enabled) return false;
        var h = aimAt.GetComponentInParent<IHittable>();
        Vector3 from = transform.position + Vector3.up * 1.3f, at = aimAt.ClosestPoint(from), to = at - from; to.y = 0f;
        if (h == null || h.IsDown || to.magnitude > reach) return false;
        bool leg = now == Blow.Kick;
        Vector3 dir = to.sqrMagnitude > 1e-4f ? to.normalized : transform.forward;
        Landed++;
        h.TakeHit(new Shot { from = from, point = at, normal = -dir, dir = dir, damage = leg ? kick : punch, push = leg ? 60f : 30f, shooter = gameObject, byPlayer = true, byHand = true });
        Sfx.Play("punch", at, leg ? 0.95f : 0.8f, Random.Range(0.93f, 1.07f));
        if (player.chaseCamera) player.chaseCamera.Kick(leg ? 0.8f : 0.45f, Random.Range(-0.3f, 0.3f));
        return true;
    }

    // ======================================================================== the bones
    void Pose(float k)
    {
        float size = who.scale;
        Quaternion face = Quaternion.Euler(0f, player.visual ? player.visual.eulerAngles.y : transform.eulerAngles.y, 0f);
        Vector3 f = face * Vector3.forward, r = face * Vector3.right, up = Vector3.up;
        float twist = now == Blow.Left ? 24f : now == Blow.Right ? -30f : 0f, lean = now == Blow.Kick ? -14f : 6f * guard;
        spine.rotation = Quaternion.AngleAxis(twist * 0.4f * k, up) * Quaternion.AngleAxis(lean * (now == Blow.Kick ? k : 1f), r) * spine.rotation;
        chest.rotation = Quaternion.AngleAxis(twist * 0.6f * k, up) * chest.rotation;

        Vector3 mid = chest.position;
        float high = lands != null ? Mathf.Clamp(spot.y - mid.y, -0.25f, 0.35f) : aimAt ? Mathf.Clamp(aimAt.bounds.center.y + 0.48f - mid.y, -0.15f, 0.35f) : 0.14f;
        Arm(0, armL, fingersL, mid, f, r, up, now == Blow.Left ? k : 0f, high, size);
        Arm(1, armR, fingersR, mid, f, r, up, now == Blow.Right ? k : 0f, high, size);

        if (now != Blow.Kick || legR == null) return;
        Vector3 hip = spine.parent.position, foot = hip + (f * 0.80f + r * 0.03f - up * 0.02f) * size;
        legR.Solve(foot, Quaternion.AngleAxis(-38f, r) * face, f * 0.6f + up, k, size, 0f);
    }

    void Arm(int side, Limb arm, Transform fingers, Vector3 mid, Vector3 f, Vector3 r, Vector3 up, float k, float high, float size)
    {
        float s = side == 0 ? -1f : 1f, w = Mathf.Max(guard * 0.92f, k);
        if (w <= 0.01f) return;
        // Fists before the chin, or stretched out to the target.
        Vector3 rest = mid + (f * 0.30f + r * (0.15f * s) + up * 0.20f) * size, hit = mid + (f * 0.68f + r * (0.03f * s)) * size + up * high;
        Vector3 along = Vector3.Slerp((f * 0.55f + up).normalized, f, k), inside = Vector3.Slerp(-r * s, -up, k);
        arm.Solve(Vector3.Lerp(rest, hit, k), Quaternion.LookRotation(along, inside) * palm[side], -up + r * (0.35f * s), w, size);
        if (fingers) fingers.localRotation = Quaternion.Slerp(fingers.localRotation, Quaternion.AngleAxis(82f, curl[side]), w);
    }
}
