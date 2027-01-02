using UnityEngine;

/// One police officer on foot: runs to the player and gets hold of him (Custody), shoots only at somebody dangerous (three stars or more), goes back to the
/// car when it is over. Blows make him reel and in the end fall; then he gets up again after a while, but not after bullets.
[RequireComponent(typeof(CharacterController))]
public partial class Officer : MonoBehaviour, IHittable
{
    public Person person;
    public PoliceCar home;
    public float run = 4.3f, shootFrom = 24f;

    public bool IsDown { get; private set; }
    public float DownFor => IsDown ? Time.time - downAt : 0f;
    /// He can see the player right now.
    public bool Sees { get; private set; }
    public bool Armed => hold && hold.Spec;
    public bool Back { get; private set; }                // stands at his car and wants to get in

    CharacterController body; GunHold hold; WeaponSpec gun;
    float health, downAt, nextSee, speed, fall, aimed, nextShot, nextTurn, detour; int burst, mag;

    static readonly float[] ways = { 0f, 32f, -32f, 65f, -65f, 100f, -100f, 140f, -140f };

    public void Begin(PoliceCar from, WeaponSpec with, Vector3 at, Vector3 facing)
    {
        body = GetComponent<CharacterController>();
        home = from; gun = with; health = 100f; IsDown = Back = Sees = false; speed = fall = aimed = detour = 0f; nextSee = 0f; mag = with ? with.magazine : 0; burst = 0;
        facing.y = 0f;
        body.enabled = false;
        transform.SetPositionAndRotation(at, Quaternion.LookRotation(facing.sqrMagnitude > 0.01f ? facing : Vector3.forward));
        gameObject.SetActive(true);
        body.enabled = true;
        person.SetLook(0); person.SetVisible(true); person.Do(PersonAction.Idle, 0f);
        hold = GunHold.On(person);
        nextShot = Time.time + 1.2f;
        Fresh();
    }

    void OnDisable() { if (hold) hold.Drop(); }

    static Vector3 PlayerChest => Game.PlayerCar.Alive() ? Game.PlayerCar.transform.position + Vector3.up * 0.95f : Game.Focus.position + Vector3.up * 1.25f;

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        if (dt <= 0f || acts || !Game.Focus) return;
        if (IsDown) { Lie(dt); return; }
        if (Reels(dt)) return;
        Vector3 me = transform.position, chest = PlayerChest, to = chest - me; to.y = 0f;
        float d = to.magnitude;
        bool hunting = Wanted.Stars > 0 && Game.Mode != PlayerMode.Menu && !Health.Down, waiting = !hunting && home && home.waits;      // he is brought to them
        if (Time.time >= nextSee)
        {
            nextSee = Time.time + 0.2f;
            Sees = hunting && d < 70f && !Physics.Linecast(me + Vector3.up * 1.6f, chest, (1 << Layers.Building) | (1 << Layers.Ground), QueryTriggerInteraction.Ignore);
        }

        bool held = Arrest.Held, armed = hunting && Wanted.Stars >= ShootsFrom && gun && !held;
        hold.Take(armed ? gun : null);
        bool shoot = armed && Sees && d < shootFrom && d > 1.4f;
        Back = false;
        Vector3 goal; float stopAt, pace = run;
        if (hunting) { goal = Goal(chest, out stopAt); if (shoot) stopAt = 1000f; else if (held) stopAt = 1.9f; if (d > 60f && home) goal = home.transform.position; pace = Lunge(to, d, held || shoot, pace); }
        else if (waiting) { goal = me; stopAt = 1000f; }
        else if (home) { goal = Door(home.car, transform.position); stopAt = 0.9f; pace = 1.9f; }
        else { goal = me; stopAt = 1000f; }

        Vector3 way = goal - me; way.y = 0f; float left = way.magnitude;
        if (!hunting && !waiting && home && left < 1.1f) Back = true;
        float want = left > stopAt ? pace : 0f;
        Vector3 dir = want > 0f ? Free(way / Mathf.Max(0.01f, left)) : shoot || hunting || waiting && d > 1f ? to / Mathf.Max(0.01f, d) : transform.forward;
        speed = Mathf.MoveTowards(speed, want, (Lunging ? 30f : 9f) * dt);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), 480f * dt);
        fall = body.isGrounded ? -2f : fall - 14f * dt;
        body.Move((transform.forward * speed + Vector3.up * fall) * dt);
        person.Walk(speed, dt);

        // ---- the gun
        hold.Raised = shoot && speed < 1.2f;
        if (!hold.Raised) { aimed = 0f; return; }
        aimed += dt;
        hold.Target = chest;
        if (aimed < 0.7f || Time.time < nextShot || !hold.Ready) return;
        if (mag <= 0) { mag = gun.magazine; hold.PlayReload(gun.reload * 1.3f); nextShot = Time.time + gun.reload * 1.3f + 0.4f; return; }
        // Harder to hit from far away and when he runs or drives.
        float extra = 1.6f + d * 0.07f + Mathf.Min(8f, Game.FocusVelocity.magnitude * 0.55f);
        if (!hold.Shoot(gameObject, false, extra)) return;
        mag--;
        if (++burst >= (gun.automatic ? 5 : 2)) { burst = 0; nextShot = Time.time + Random.Range(0.9f, 1.9f); }
        else nextShot = Time.time + (gun.automatic ? 0.13f : Random.Range(0.35f, 0.6f));
    }

    public static Vector3 Door(ICar c, Vector3 near)
    {
        Vector3 l = c.Rig ? c.Rig.driverDoor : new Vector3(-1.4f, 0f, 0.2f), a = c.transform.TransformPoint(l), b = c.transform.TransformPoint(new Vector3(-l.x, l.y, l.z));
        return (a - near).sqrMagnitude < (b - near).sqrMagnitude ? a : b;
    }

    /// The direction closest to the wanted one that is not blocked. Keeps to a way around for a moment, so he does not dither.
    Vector3 Free(Vector3 want)
    {
        if (Time.time < nextTurn) return Quaternion.Euler(0f, detour, 0f) * want;
        nextTurn = Time.time + 0.25f;
        float side = detour < 0f ? -1f : 1f;
        foreach (float w in ways)
        {
            Vector3 d = Quaternion.Euler(0f, w * side, 0f) * want;
            if (Physics.SphereCast(transform.position + Vector3.up * 0.85f, 0.28f, d, out _, 1.7f, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Car), QueryTriggerInteraction.Ignore)) continue;
            detour = w * side; if (w != 0f) nextTurn = Time.time + 0.6f;
            return d;
        }
        detour = 0f;
        return want;
    }

    public void TakeHit(in Shot shot)
    {
        if (IsDown || acts || !shot.byPlayer) return;     // they do not hurt each other
        health -= shot.damage * (shot.byHand ? 1f : 0.75f);                    // the vest is for bullets
        Crime.Report(CrimeKind.HurtOfficer, transform.position);
        bool front = Vector3.Dot(shot.dir, transform.forward) >= 0f;
        if (health > 0f) { nextShot = Mathf.Max(nextShot, Time.time + 0.5f); if (shot.byHand) Reel(shot.dir); return; }
        Fall(front, shot.byHand ? 9f : 0f);
    }
}
