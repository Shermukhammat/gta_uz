using UnityEngine;

/// What a bullet can meet, for sounds, dust and marks.
public enum HitKind : byte { Stone, Earth, Metal, Wood, Person, Car, Tyre, Glass, Water }

/// One bullet or pellet: a ray, the damage and everything that is seen and heard where it ends.
/// GunHold.Shoot calls Fire once per pellet; dir already contains the spread.
public static class Bullets
{
    public const int Mask = Layers.StaticMask | (1 << Layers.Car) | (1 << Layers.Ped) | (1 << Layers.Player) | 1;
    public const int WorldMask = Layers.StaticMask | (1 << Layers.Car) | 1;

    /// Everybody who wants to know where shots go (people who get frightened, tests): from, where it ended, by the player.
    public static event System.Action<Vector3, Vector3, bool> Flew;

    static readonly RaycastHit[] hits = new RaycastHit[24];
    static int count;
    static float whizz;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Flew = null; count = 0; whizz = 0f; }

    public static void Fire(Vector3 from, Vector3 dir, WeaponSpec w, GameObject shooter, bool byPlayer)
    {
        if (!w || dir.sqrMagnitude < 1e-6f) return;
        dir = dir.normalized;
        // Dust and marks also show a little behind the range, but nothing is hurt there.
        float reach = Mathf.Max(w.range * 1.5f, 60f);
        bool met = First(from, dir, reach, shooter, out RaycastHit hit);
        Vector3 end = met ? hit.point : from + dir * reach;

        count++;
        if (byPlayer || count % 3 == 0) GunEffects.Tracer(from, end);
        if (!byPlayer) PassBy(from, end);
        if (met) Strike(hit, from, dir, w, shooter, byPlayer);
        Flew?.Invoke(from, end, byPlayer);
    }

    /// The first thing in the way. Bullets go past children and past the shooter himself.
    public static bool First(Vector3 from, Vector3 dir, float reach, GameObject shooter, out RaycastHit hit, int mask = Mask)
    {
        int n = Physics.RaycastNonAlloc(from, dir, hits, reach, mask, QueryTriggerInteraction.Ignore), best = -1;
        for (int i = 0; i < n; i++)
        {
            if (best >= 0 && hits[i].distance >= hits[best].distance) continue;
            var c = hits[i].collider;
            if (shooter && Belongs(c.transform, shooter.transform)) continue;
            if (IsChild(c)) continue;
            best = i;
        }
        hit = best >= 0 ? hits[best] : default;
        return best >= 0;
    }

    static bool Belongs(Transform part, Transform whole) => part == whole || part.IsChildOf(whole) || whole.IsChildOf(part);

    /// Children are never hurt.
    public static bool IsChild(Collider c)
    {
        if (c.gameObject.layer != Layers.Ped) return false;
        var p = c.GetComponentInParent<Person>();
        return p && p.child;
    }

    static void Strike(in RaycastHit hit, Vector3 from, Vector3 dir, WeaponSpec w, GameObject shooter, bool byPlayer)
    {
        var c = hit.collider; var body = c.attachedRigidbody;
        float damage = Ballistics.Damage(w, hit.distance);

        var who = c.GetComponentInParent<IHittable>();
        if (who != null)
        {
            if (damage > 0f)
            {
                bool wasDown = who.IsDown;
                who.TakeHit(new Shot { from = from, point = hit.point, normal = hit.normal, dir = dir, damage = damage, push = w.push, shooter = shooter, byPlayer = byPlayer });
                if (byPlayer && !wasDown) Sight.HitTime = Time.time;
            }
            GunEffects.Hit(HitKind.Person, SurfaceType.Asphalt, hit.point, hit.normal, dir, null);
            return;
        }

        if (c.gameObject.layer == Layers.Car && body && body.TryGetComponent<ICar>(out var car))
        {
            if (!body.isKinematic) body.AddForceAtPosition(dir * w.push, hit.point, ForceMode.Impulse);
            CarDamage.Of(car)?.Shot(hit.point, damage * 0.06f);
            if (!byPlayer && car == Game.PlayerCar) Health.Hurt(damage * 0.08f);       // the metal keeps most of it
            HitKind part = CarSkin.Touch(car, hit.point, dir, hit.normal, out Vector3 at, out Vector3 normal);
            GunEffects.Hit(part, SurfaceType.Metal, at, normal, dir, part == HitKind.Car ? car.Rig && car.Rig.body ? car.Rig.body : car.transform : null);
            return;
        }

        if (body && !body.isKinematic) body.AddForceAtPosition(dir * w.push, hit.point, ForceMode.Impulse);
        SurfaceType ground = Surfaces.Of(c);
        GunEffects.Hit(KindOf(c, ground), ground, hit.point, hit.normal, dir, body ? c.transform : null);
    }

    static HitKind KindOf(Collider c, SurfaceType s)
    {
        if (s == SurfaceType.Water) return HitKind.Water;
        if (s == SurfaceType.Metal) return HitKind.Metal;
        return Surfaces.IsLoose(s) ? HitKind.Earth : HitKind.Stone;
    }

    /// A bullet that misses the player closely is heard.
    static void PassBy(Vector3 from, Vector3 to)
    {
        if (Game.Mode != PlayerMode.OnFoot || !Game.Focus || Time.time < whizz) return;
        Vector3 ear = Game.Focus.position + Vector3.up * 1.6f, line = to - from;
        float t = Mathf.Clamp01(Vector3.Dot(ear - from, line) / Mathf.Max(1e-4f, line.sqrMagnitude));
        Vector3 near = from + line * t;
        if (t < 0.02f || (near - ear).sqrMagnitude > 2.2f * 2.2f) return;
        whizz = Time.time + 0.16f;
        Sfx.Play("bullet_by", near, 0.8f);
    }
}
