using System.Collections.Generic;
using UnityEngine;

/// A gun in the hands of a person: carried, raised, fired, reloaded and changed. Used by the player and by officers.
///   var hold = GunHold.On(person); hold.Take(spec);
///   hold.Raised = true; hold.Target = point;  if (hold.Shoot(gameObject, false, 2f)) ...one shot went off
/// It never counts rounds. The person's root should roughly face the target, the upper body does the rest (80 degrees each way).
[DefaultExecutionOrder(110)]
public class GunHold : MonoBehaviour
{
    const float AwayTime = 0.20f, DrawTime = 0.26f, PumpAfter = 0.17f, PumpTime = 0.42f, Reachable = 80f;

    /// The gun is up and follows Target.
    public bool Raised { get; set; }
    /// World point the gun is aimed at, only read while Raised.
    public Vector3 Target { get; set; }
    /// Where bullets leave the gun. null = empty hands.
    public Transform Muzzle => model ? model.muzzle : null;
    /// The gun in the hands, or the one on its way into them. null = empty hands.
    public WeaponSpec Spec => wanted;
    public GunModel Model => model;
    /// Changing, reloading or pumping: cannot shoot.
    public bool Busy => changing || reloading || pumpAt >= 0f;
    public bool Reloading => reloading;
    /// 0..1, how far the gun is up.
    public float Height => raise;
    /// Up, on the target and ready for the next round.
    public bool Ready => model && !Busy && raise > 0.96f && clock >= next && onTarget;

    /// Somebody else calls Step after his own work (the player: after the camera).
    public bool Manual;
    /// Through the person's eyes: the gun belongs to this camera.
    [System.NonSerialized] public Transform eyes;
    /// First person: how the steps move the gun, metres from the camera.
    public Vector3 Bob { get; set; }

    Person person;
    GunBody body;
    WeaponSpec wanted, held;
    GunModel model;
    readonly List<WeaponSpec> owned = new List<WeaponSpec>(4); readonly List<GunModel> models = new List<GunModel>(4);
    bool changing, reloading, onTarget;
    float clock, next, raise, draw, run, slide, punch, shownPunch, side, reloadTime, reloadFor = 1f, pumpAt = -1f, yaw, pitch;
    int shells, shellsHeard; bool shellOut;
    Vector3 lastAt, going; float speed;

    public static GunHold On(Person p)
    {
        if (!p) return null;
        if (!p.TryGetComponent<GunHold>(out var h)) h = p.gameObject.AddComponent<GunHold>();
        h.Wake(p);
        return h;
    }

    void Awake() { if (!person) Wake(GetComponent<Person>()); }

    void Wake(Person p)
    {
        if (body != null || !p || !p.head || !p.armR[2]) { person = p ? p : person; return; }
        person = p;
        body = new GunBody(p.transform, p.head, p.armL, p.armR, p.scale);
        lastAt = p.transform.position;
    }

    void OnDisable() { reloading = false; pumpAt = -1f; }

    // ======================================================================== for others
    /// Takes this gun into the hands, null = hands empty. The old one is put away first.
    public void Take(WeaponSpec w)
    {
        if (w == wanted) return;
        wanted = w; reloading = false; pumpAt = -1f;
        changing = true;
        if (!model) Swap();
        enabled = true;
    }

    /// Hands empty at once: getting into a car, falling, out of sight.
    public void Drop()
    {
        wanted = null; Swap(); changing = false; draw = raise = 0f; Raised = false; reloading = false; pumpAt = -1f;
    }

    /// The hands change the magazine or fill in shells, with sound. Whoever counts the rounds waits the same time.
    public void PlayReload(float seconds)
    {
        if (!model || changing) return;
        reloading = true; reloadTime = 0f; reloadFor = Mathf.Max(0.3f, seconds); pumpAt = -1f;
        shells = Mathf.Clamp(Mathf.RoundToInt(reloadFor * 0.68f / 0.40f), 1, 8); shellsHeard = 0;
        if (model.kind != GunKind.Shotgun) Sfx.Play(held.reloadSound, transform.position + Vector3.up * 1.2f, 0.7f, Mathf.Clamp((model.kind == GunKind.Pistol ? 1.3f : 1.8f) / reloadFor, 0.7f, 1.5f));
    }

    public void StopReload() => reloading = false;

    /// One shot now, with sound, flash, bullets, recoil and shell. false = not ready yet. extraSpread in degrees is added to the gun's own.
    public bool Shoot(GameObject shooter, bool byPlayer, float extraSpread = 0f)
    {
        if (!Ready) return false;
        next = clock + 1f / Mathf.Max(0.1f, held.perSecond);
        Vector3 from = Muzzle.position, ahead = Muzzle.forward, to = Target - from;
        // Right in front of the muzzle the target point is no use: the bullet follows the barrel.
        Vector3 dir = to.sqrMagnitude > 0.5f * 0.5f && Vector3.Dot(to, ahead) > 0f ? to.normalized : ahead;
        // A wall between the body and the muzzle stops the bullet too.
        Vector3 chest = person.head ? person.head.parent.position : transform.position + Vector3.up * 1.4f;
        if (Bullets.First(chest, (from - chest).normalized, Vector3.Distance(chest, from), shooter ? shooter : gameObject, out _, Bullets.WorldMask)) { from = chest; dir = (Target - chest).normalized; }
        float spread = held.spread + Mathf.Max(0f, extraSpread);
        for (int i = 0; i < Mathf.Max(1, held.pellets); i++) Bullets.Fire(from, Ballistics.Scatter(dir, spread), held, shooter ? shooter : gameObject, byPlayer);

        Sfx.Play(held.shotSound, Muzzle.position, byPlayer ? 0.85f : 1f);
        GunEffects.Flash(Muzzle, model.kind == GunKind.Pistol ? 0.8f : model.kind == GunKind.Smg ? 0.7f : 1.15f);
        punch = Mathf.Min(1.5f, punch + 1f); side = Random.Range(-1f, 1f);
        slide = 1f;
        if (model.kind == GunKind.Shotgun) { pumpAt = 0f; shellOut = false; } else ThrowShell();
        return true;
    }

    void ThrowShell() { if (model.eject) GunEffects.Shell(model.eject, model.kind, (transform.position - lastAt) / Mathf.Max(0.005f, Time.deltaTime)); }

    // ======================================================================== the gun object
    void Swap()
    {
        if (model) model.gameObject.SetActive(false);
        model = null; held = wanted; draw = 0f;
        if (!held || body == null) return;
        int i = owned.IndexOf(held);
        if (i < 0 || !models[i])
        {
            if (i >= 0) { owned.RemoveAt(i); models.RemoveAt(i); }
            i = owned.Count; owned.Add(held); models.Add(Make(held));
        }
        model = models[i];
        if (!model) return;
        model.gameObject.SetActive(true);
        model.SetMagazine(0f, true); model.SetSlide(0f);
        body.gun = model; body.pose = GunPose.Of(model.kind);
    }

    GunModel Make(WeaponSpec w)
    {
        if (!w.prefab) { Debug.LogWarning("[Guns] no prefab for " + w.id); return null; }
        var g = Instantiate(w.prefab, person.armR[2]);
        g.name = w.id;
        g.transform.localScale = Vector3.one / Mathf.Max(0.1f, person.armR[2].lossyScale.x);       // the gun keeps its size in small hands
        foreach (var r in g.GetComponentsInChildren<Renderer>(true)) r.gameObject.layer = gameObject.layer;
        return g.TryGetComponent<GunModel>(out var m) ? m : null;
    }

    // ======================================================================== every frame
    void LateUpdate() { if (!Manual) Step(Time.deltaTime); }

    /// Moves everything on and puts body, gun and hands in place. After the animation of the frame.
    public void Step(float dt)
    {
        clock += dt;
        Vector3 at = transform.position;
        if (dt > 0f)
        {
            Vector3 v = Vector3.ClampMagnitude(new Vector3(at.x - lastAt.x, 0f, at.z - lastAt.z) / dt, 8f);
            going = Vector3.Lerp(going, v, 1f - Mathf.Exp(-9f * dt)); speed = going.magnitude;
        }
        Change(dt);
        if (!model || body == null) { lastAt = at; if (!changing && !wanted) enabled = Manual; return; }
        Reload(dt); Recoil(dt); PumpStroke(dt);
        var pose = body.pose;
        raise = Mathf.MoveTowards(raise, Raised && !changing ? 1f : 0f, dt / pose.raise);
        run = Mathf.MoveTowards(run, Mathf.InverseLerp(2.2f, 3.4f, speed), dt * 4f);
        Point(dt);

        body.yaw = yaw; body.pitch = pitch;
        body.raise = raise; body.draw = draw; body.run = run; body.sway += dt;
        Way();
        body.kick = new Vector3(pose.kickBack * shownPunch, pose.kickUp * shownPunch, side * pose.kickUp * 0.18f * shownPunch);
        body.reloading = reloading;
        if (reloading) body.reload = model.kind == GunKind.Shotgun ? ReloadMoves.Shells(reloadTime / reloadFor, shells) : ReloadMoves.Magazine(reloadTime / reloadFor);
        body.pump = model.kind == GunKind.Shotgun ? pumpAt < 0f ? 0f : ReloadMoves.Pump((pumpAt - PumpAfter) / PumpTime) : slide;
        body.eyes = eyes;
        if (eyes) { body.camera = eyes.position; body.cameraTurn = eyes.rotation; body.bob = Bob; }
        body.Step(dt);
        lastAt = at;
    }

    /// The legs step where he really goes. Backwards the clip runs backwards, so the way is counted from behind.
    void Way()
    {
        body.moving = Mathf.InverseLerp(0.15f, 0.7f, speed);
        if (speed < 0.1f) return;
        float turn = Mathf.DeltaAngle(transform.eulerAngles.y, Mathf.Atan2(going.x, going.z) * Mathf.Rad2Deg);
        if (Mathf.Abs(turn) > 100f) turn = Mathf.DeltaAngle(180f, turn);
        body.way = Mathf.MoveTowardsAngle(body.way, Mathf.Clamp(turn, -80f, 80f), 12f);
    }

    void Change(float dt)
    {
        if (!changing) return;
        if (held != wanted)
        {
            draw = Mathf.MoveTowards(draw, 0f, dt / AwayTime);
            if (draw <= 0f || !model) Swap();
        }
        else if (!model) changing = false;
        else { draw = Mathf.MoveTowards(draw, 1f, dt / DrawTime); if (draw >= 1f) changing = false; }
    }

    void Reload(float dt)
    {
        if (!reloading) return;
        reloadTime += dt;
        if (model.kind == GunKind.Shotgun)
        {
            // Each shell clicks in with the hand, then one stroke of the pump.
            if (shellsHeard < shells && reloadTime / reloadFor >= ReloadMoves.ShellIn(shellsHeard, shells) - 0.10f / reloadFor) { shellsHeard++; Sfx.Play(held.reloadSound, model.transform.position, 0.6f); }
            else if (shellsHeard == shells && reloadTime / reloadFor > 0.87f) { shellsHeard++; Sfx.Play("gun_pump", model.transform.position, 0.7f); }
        }
        if (reloadTime >= reloadFor) reloading = false;
    }

    void Recoil(float dt)
    {
        punch *= Mathf.Exp(-dt / body.pose.kickTime);
        if (punch < 0.002f) punch = 0f;
        shownPunch = Mathf.Lerp(shownPunch, punch, 1f - Mathf.Exp(-70f * dt));
        slide = Mathf.MoveTowards(slide, 0f, dt / 0.075f);
    }

    void PumpStroke(float dt)
    {
        if (pumpAt < 0f) return;
        float before = pumpAt; pumpAt += dt;
        if (before < PumpAfter && pumpAt >= PumpAfter) Sfx.Play("gun_pump", model.transform.position, 0.75f);
        if (!shellOut && pumpAt > PumpAfter + PumpTime * 0.28f) { shellOut = true; ThrowShell(); }
        if (pumpAt > PumpAfter + PumpTime) pumpAt = -1f;
    }

    /// Turns the aim to the target. Officers need a moment, the player's gun follows the camera at once.
    void Point(float dt)
    {
        float facing = transform.eulerAngles.y;
        if (eyes) { Vector3 e = eyes.eulerAngles; yaw = e.y; pitch = Mathf.DeltaAngle(0f, e.x); onTarget = true; return; }
        if (!Raised) { yaw = Mathf.MoveTowardsAngle(yaw, facing, 540f * dt); pitch = Mathf.MoveTowards(pitch, 0f, 240f * dt); onTarget = false; return; }
        Vector3 to = Target - (person.head.parent.position + Vector3.up * (0.08f * person.scale));
        float flat = Mathf.Sqrt(to.x * to.x + to.z * to.z);
        float wantYaw = flat > 0.05f ? Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg : yaw, wantPitch = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Max(0.05f, flat)) * Mathf.Rad2Deg, -70f, 65f);
        float off = Mathf.DeltaAngle(facing, wantYaw);
        wantYaw = facing + Mathf.Clamp(off, -Reachable, Reachable);
        if (raise < 0.02f || Manual) { yaw = wantYaw; pitch = wantPitch; }
        else { yaw = Mathf.MoveTowardsAngle(yaw, wantYaw, 420f * dt); pitch = Mathf.MoveTowards(pitch, wantPitch, 260f * dt); }
        onTarget = Mathf.Abs(off) < Reachable + 5f && Mathf.Abs(Mathf.DeltaAngle(yaw, wantYaw)) < 6f && Mathf.Abs(pitch - wantPitch) < 6f;
    }
}
