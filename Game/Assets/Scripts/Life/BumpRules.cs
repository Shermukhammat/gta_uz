using UnityEngine;

/// The cars of the traffic are moved without physics until something touches them. This says when that is, and what the driver
/// does after a bump. Only numbers: BumpRulesTests tries them without a city.
public static class BumpRules
{
    /// The outline of a car seen from above. length and width are halves, metres.
    public struct Shape
    {
        public Vector2 mid, ahead;
        public float length, width;
        public Vector2 Right => new Vector2(ahead.y, -ahead.x);
        public float Reach => length + width;

        public static Shape Of(Transform t, CarRig rig)
        {
            var b = rig ? rig.bounds : new Bounds(Vector3.up * 0.7f, new Vector3(1.7f, 1.4f, 4.4f));
            Vector3 at = t.position, f = t.forward;
            var a = new Vector2(f.x, f.z); a = a.sqrMagnitude > 1e-4f ? a.normalized : Vector2.up;
            return new Shape { ahead = a, mid = new Vector2(at.x, at.z) + a * b.center.z + new Vector2(a.y, -a.x) * b.center.x, length = b.extents.z, width = b.extents.x };
        }
    }

    const float Ahead = 0.16f;      // s: enough for the woken car to settle on its springs before the hit
    const float Touch = 0.06f;      // m of free space that counts as touching
    const float Push = 0.1f;        // m that a car with full gas would go on if nothing stood in its way
    const float Still = 0.008f;     // m: less than this and nobody moves

    /// Free space between two cars, m, once the first one has gone on by 'moved'. 0 = they touch.
    public static float Gap(in Shape a, in Shape b, Vector2 moved)
    {
        float best = 1e6f;
        for (int i = 0; i < 4; i++)
        {
            float x = i % 2 == 0 ? -1f : 1f, z = i < 2 ? -1f : 1f;
            best = Mathf.Min(best, Outside(a, b.mid + b.ahead * (b.length * z) + b.Right * (b.width * x) - moved));
            best = Mathf.Min(best, Outside(b, a.mid + a.ahead * (a.length * z) + a.Right * (a.width * x) + moved));
        }
        return best;
    }

    static float Outside(in Shape s, Vector2 p)
    {
        p -= s.mid;
        float x = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(p, s.Right)) - s.width), z = Mathf.Max(0f, Mathf.Abs(Vector2.Dot(p, s.ahead)) - s.length);
        return Mathf.Sqrt(x * x + z * z);
    }

    /// Does the first car touch the second one, or is it about to? speed = how it moves against the other one, m/s.
    /// press = where its wheels push it, length 0..1: a car with its nose against another one stands still and pushes all the same.
    /// Passing close by is no touch, and two cars that just stand side by side leave each other alone.
    public static bool Meets(in Shape a, in Shape b, Vector2 speed, Vector2 press)
    {
        Vector2 way = speed * Ahead + press * Push;
        float far = way.magnitude;
        if (far < Still || (b.mid - a.mid).magnitude > a.Reach + b.Reach + far) return false;
        int steps = 1 + (int)(far / 1.2f);
        for (int i = 1; i <= steps; i++) if (Gap(a, b, way * ((float)i / steps)) < Touch) return true;
        return false;
    }

    // ---------------------------------------------------------------- the driver
    /// Seconds he stands on the brake after a bump. hit = m/s between the two, nerve 0..1: 1 = nothing upsets him.
    public static float StandsFor(float hit, float nerve)
    {
        if (hit < 0.6f) return 0f;
        float s = hit < 2.5f ? Mathf.Lerp(0.6f, 1.6f, (hit - 0.6f) / 1.9f) : hit < 7f ? Mathf.Lerp(1.6f, 6f, (hit - 2.5f) / 4.5f) : Mathf.Lerp(6f, 18f, (hit - 7f) / 8f);
        return s * (1.3f - 0.6f * nerve);
    }

    /// Hazard lights on?
    public static bool Warns(float hit) => hit > 4f;
    /// The horn: not for a touch that he hardly feels, and not when the crash took his breath away.
    public static bool Honks(float hit, float nerve) => hit > 0.6f && hit < 10f && nerve > 0.35f;
    /// Somebody keeps pushing his car: after this many seconds he honks, and then again and again.
    public static float Patience(float nerve) => 0.7f + nerve;
}
