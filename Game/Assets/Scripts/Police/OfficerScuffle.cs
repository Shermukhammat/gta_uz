using System.Collections.Generic;
using UnityEngine;

/// The officer at close quarters: runs the last metres faster, gets hit, falls and gets up again, and what Custody asks of him.
public partial class Officer
{
    /// Below so many stars they never shoot: they only try to catch him.
    public const int ShootsFrom = 3;
    const float LungeFrom = 3.1f, LungeTime = 0.55f, LungeSpeed = 7f;

    bool acts, rises, onBack, taken; float wakes, reels, nextGrab, lungeUntil, nextLunge, voiced; Vector3 pushed; int nature;
    readonly List<Vector3> round = new List<Vector3>(4); HandReach hands; Transform reachAt;

    void Fresh() { acts = rises = taken = false; wakes = reels = lungeUntil = 0f; nextGrab = Time.time + 0.6f; nextLunge = 0f; nature = Random.Range(0, 1000); }

    public bool Lunging => Time.time < lungeUntil;
    /// Free hands, on his feet, and not just thrown off.
    public bool CanGrab => !IsDown && !acts && reels <= 0f && Time.time >= nextGrab;

    public void Shout(Say what)
    {
        if (Time.time < voiced) return;
        float s = Speech.Shout(what, nature % 2 == 0 ? Voice.X : Voice.Y, transform.position + Vector3.up * 1.6f, 0.97f + nature % 7 * 0.01f); if (s > 0f) voiced = Time.time + s + 0.2f;
    }

    // ------------------------------------------------------------------ to him
    /// Where he has to stand to get hold of him: beside him, or at the driver's door of his car.
    Vector3 Goal(Vector3 chest, out float stopAt)
    {
        stopAt = 0.7f; var car = Game.PlayerCar; if (Game.Mode != PlayerMode.Driving || !car.Alive()) return chest;
        if (Mathf.Abs(car.ForwardSpeed) > 3f || !DoorMover.Has(car)) { stopAt = 1.6f; return Door(car, transform.position); }
        stopAt = 0.25f; Vector3 at = CarEntry.HandlePlace(car); CarDoorway.RouteAround(car, transform.position, at, round, 0.7f);
        return round.Count > 1 && (round[0] - transform.position).sqrMagnitude < 0.3f ? round[1] : round[0];
    }

    public bool AtHisDoor => Game.PlayerCar.Alive() && DoorMover.Has(Game.PlayerCar) && (CarEntry.HandlePlace(Game.PlayerCar) - transform.position).sqrMagnitude < 0.55f * 0.55f;

    /// A few quick steps to catch somebody who runs away.
    float Lunge(Vector3 to, float d, bool not, float pace)
    {
        if (Lunging) return LungeSpeed;
        if (not || Game.Mode != PlayerMode.OnFoot || d > LungeFrom || d < 1.2f || !CanGrab || Time.time < nextLunge || Game.FocusVelocity.magnitude < 1.8f) return pace;
        if (Vector3.Dot(transform.forward, to) < 0.7f * d) return pace;
        lungeUntil = Time.time + LungeTime; nextLunge = Time.time + 5f; Shout(Say.Police);
        return LungeSpeed;
    }

    // ------------------------------------------------------------------ blows
    void Reel(Vector3 dir) { reels = 0.75f; speed = 0f; pushed = new Vector3(dir.x, 0f, dir.z).normalized * 1.6f; lungeUntil = 0f; nextGrab = Mathf.Max(nextGrab, Time.time + 1.1f); hold.Raised = false; person.Do(PersonAction.Dodge, 0.06f); }

    bool Reels(float dt)
    {
        if (reels <= 0f) return false;
        reels -= dt; pushed = Vector3.MoveTowards(pushed, Vector3.zero, 3.5f * dt); if (body.enabled) body.Move((pushed + Vector3.down * 2f) * dt);
        if (reels <= 0f) person.Do(PersonAction.Idle, 0.2f);
        return true;
    }

    /// later = s until he gets up again, 0 = he stays there.
    void Fall(bool front, float later)
    {
        IsDown = true; downAt = Time.time; Sees = rises = false; speed = reels = 0f; onBack = !front; wakes = later > 0f ? Time.time + later : 0f;
        hold.Drop(); body.enabled = false;
        person.Do(front ? PersonAction.Fall : PersonAction.FallBack, 0.06f);
    }

    Vector3 flies;                // what is left of the way he is thrown back while he falls

    void Lie(float dt)
    {
        if (flies != Vector3.zero) { Vector3 step = Vector3.MoveTowards(flies, Vector3.zero, 2.3f * dt); transform.position += flies - step; flies = step; }
        if (wakes <= 0f || Time.time < wakes) return;
        if (!rises) { rises = true; wakes = Time.time + 2.2f; person.Do(onBack ? PersonAction.GetUpBack : PersonAction.GetUp, 0.15f); return; }
        rises = IsDown = false; wakes = 0f; health = Mathf.Max(health, 60f); body.enabled = true; nextGrab = Time.time + 1.2f; nextShot = Time.time + 1f; person.Do(PersonAction.Idle, 0.15f);
    }

    /// The player has torn himself free. lies = s on his back, 0 = he only lost his hold.
    public void Loses(float lies)
    {
        Acts(false); nextGrab = Time.time + lies + 3f; nextLunge = Time.time + lies + 4f;
        if (lies <= 0f) { Reel(-transform.forward); return; }
        Vector3 back = -transform.forward; float free = Physics.SphereCast(transform.position + Vector3.up * 0.8f, 0.2f, back, out var hit, 2.4f, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Car), QueryTriggerInteraction.Ignore) ? Mathf.Max(0f, hit.distance - 1.3f) : 1.1f;
        Fall(false, lies); flies = back * free;
    }

    // ------------------------------------------------------------------ the gun of somebody who lies there
    public WeaponSpec Loot => IsDown && !acts && !rises && !taken ? gun : null;
    public WeaponSpec TakeGun() { var g = Loot; if (g) { taken = true; gun = null; } return g; }

    // ------------------------------------------------------------------ in the play
    public void Acts(bool on)
    {
        if (acts == on) return;
        acts = on; speed = fall = 0f; lungeUntil = reels = 0f; if (on) hold.Take(null);
        if (on) { body.enabled = false; person.Halt(); person.Do(PersonAction.Idle, 0.15f); return; }
        if (hands) hands.LetAll(0.1f); if (!IsDown) body.enabled = true;
    }

    /// Exactly there, with walking legs when that is a way.
    public void Put(Vector3 at, float yaw, float dt)
    {
        Vector3 was = transform.position, step = at - was; step.y = 0f;
        transform.SetPositionAndRotation(StationMan.OnGround(at, was.y, dt, out _), Quaternion.Euler(0f, yaw, 0f));
        float v = step.magnitude / Mathf.Max(dt, 1e-4f); person.Walk(Vector3.Dot(step, transform.forward) < -0.3f * step.magnitude ? -v : v, dt);
    }

    public void Face(Vector3 p, float dt) { Vector3 to = p - transform.position; to.y = 0f; if (to.sqrMagnitude > 0.01f) transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(to), 500f * dt); }

    /// This hand to that place, for a handle. -1 = both let go.
    public void Reach(int hand, Vector3 at)
    {
        if (!hands) hands = HandReach.Of(person);
        if (hand < 0) { hands.LetAll(0.2f); return; }
        if (!reachAt) reachAt = new GameObject("Reach").transform;
        reachAt.position = at; hands.Hold(hand, reachAt, Vector3.zero, 0.15f);
    }

    void OnDestroy() { if (reachAt) Destroy(reachAt.gameObject); }
}
