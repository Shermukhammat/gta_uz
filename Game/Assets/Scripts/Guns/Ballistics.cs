using UnityEngine;

/// The plain numbers of a shot: where in the cone it goes and what is left of it far away.
public static class Ballistics
{
    /// Part of the damage that is left at the end of the range.
    public const float AtRange = 0.4f;

    public static float Damage(WeaponSpec w, float metres)
    {
        if (metres > w.range) return 0f;
        return w.damage * Mathf.Lerp(1f, AtRange, metres / Mathf.Max(1f, w.range));
    }

    /// Degrees from the middle a bullet may go: standing, walking, or in between.
    public static float Spread(WeaponSpec w, float moving) => Mathf.Lerp(w.spread, Mathf.Max(w.spread, w.spreadMoving), moving);

    /// A direction somewhere in the cone, evenly spread over the disc.
    public static Vector3 Scatter(Vector3 dir, float degrees)
    {
        if (degrees <= 0f) return dir;
        Vector2 p = Random.insideUnitCircle * Mathf.Tan(degrees * Mathf.Deg2Rad);
        Vector3 side = Vector3.Cross(Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up, dir).normalized;
        return (dir + side * p.x + Vector3.Cross(dir, side) * p.y).normalized;
    }
}
