using System.Collections.Generic;
using UnityEngine;

/// Where a person gets into a car and where there is room to step out again.
public static class CarDoorway
{
    /// Is there still a car? Also right when its object was destroyed (garage, scene change).
    public static bool Alive(this ICar car) => car != null && !(car is Object o && !o) && car.transform;

    const float Radius = 0.27f, Height = 1.75f;
    const int Blocks = Layers.StaticMask | (1 << Layers.Car) | 1;
    static readonly Vector2[] around = { new Vector2(-1f, 0.1f), new Vector2(1f, 0.1f), new Vector2(-1f, -0.45f), new Vector2(1f, -0.45f), new Vector2(0f, -1f), new Vector2(0f, 1f) };

    /// The closest car whose body is within reach of a person at pos, or null. Fast and overturned cars do not count.
    public static ICar FindNearest(Vector3 pos, float reach, out bool rightSide)
    {
        ICar best = null; float bestD = reach; rightSide = false;
        var all = CarRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i];
            var t = c.transform;
            if (!t || !c.Rig || Mathf.Abs(t.position.y - pos.y) > 2f || (t.position - pos).sqrMagnitude > 100f) continue;
            if (t.up.y < 0.6f || (c is CarController w && w.Wrecked) || SpeedOf(c) > 6f || (DoorLife.Instance && DoorLife.Instance.AtTheDoor(c))) continue;
            Vector3 l = t.InverseTransformPoint(pos);
            var b = c.Rig.bounds;
            float x = Mathf.Max(0f, Mathf.Abs(l.x - b.center.x) - b.extents.x), z = Mathf.Max(0f, Mathf.Abs(l.z - b.center.z) - b.extents.z);
            float d = Mathf.Sqrt(x * x + z * z);
            // Prefer the car whose door is close, not only its bumper.
            d += 0.1f * Mathf.Abs(l.z - c.Rig.driverDoor.z);
            if (d >= bestD || PoliceForce.Manned(c)) continue;
            bestD = d; best = c; rightSide = l.x > 0.25f;
        }
        return best;
    }

    /// m/s, also for traffic cars that are moved without physics.
    public static float SpeedOf(ICar c)
    {
        var t = TrafficManager.Instance ? TrafficManager.Instance.Find(c) : null;
        return t != null && t.agent != null ? t.agent.v : c.SpeedKmh / 3.6f;
    }

    /// The spot on the ground next to the front door, on the driver's side or the other one.
    public static Vector3 DoorPoint(ICar car, bool rightSide)
    {
        Vector3 d = car.Rig.driverDoor;
        if (rightSide) d.x = 2f * car.Rig.bounds.center.x - d.x;
        Vector3 p = car.transform.TransformPoint(d);
        return Floor(p, 1.4f, out var y) ? new Vector3(p.x, y, p.z) : p;
    }

    /// Can the driver's door swing open, and is there room to stand next to it?
    public static bool DoorCanOpen(ICar car)
    {
        if (!DoorMover.Has(car) || car.transform.up.y < 0.85f || !DoorIsFree(car, false)) return false;
        var d = DoorMover.Of(car);
        float deep = 0.78f, z0 = d.EdgeZ - 0.45f, z1 = d.HingeZ - 0.15f;
        Vector3 mid = car.transform.TransformPoint(new Vector3(d.SideX - 0.06f - deep * 0.5f, 0.85f, (z0 + z1) * 0.5f));
        int n = Physics.OverlapBoxNonAlloc(mid, new Vector3(deep * 0.5f, 0.35f, (z1 - z0) * 0.5f), found, car.transform.rotation, Blocks & ~(1 << Layers.Ground), QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (!found[i].transform.IsChildOf(car.transform)) return false;
        return true;
    }
    static readonly Collider[] found = new Collider[8];

    // ------------------------------------------------------------------------ walking around a car
    static readonly Vector2[] corner = new Vector2[4];
    static readonly List<Vector2> turns = new List<Vector2>(4);

    /// The way on foot from one place next to a car to another, around its corners. World space, without the starting point.
    public static void RouteAround(ICar car, Vector3 from, Vector3 to, List<Vector3> path, float room = 0.45f)
    {
        path.Clear();
        var t = car.transform; var b = car.Rig.bounds;
        Vector3 a3 = t.InverseTransformPoint(from), b3 = t.InverseTransformPoint(to);
        Vector2 c = new Vector2(b.center.x, b.center.z), half = new Vector2(b.extents.x, b.extents.z), a = new Vector2(a3.x, a3.z) - c, e = new Vector2(b3.x, b3.z) - c;
        for (int i = 0; i < 4; i++) corner[i] = new Vector2((i == 0 || i == 3 ? -1f : 1f) * (half.x + room), (i < 2 ? 1f : -1f) * (half.y + room));
        half += Vector2.one * 0.12f;
        turns.Clear();
        if (Cuts(a, e, half))
        {
            float shortest = 1e9f;
            for (int i = 0; i < 4; i++)
            {
                Vector2 p = corner[i];
                if (Cuts(a, p, half)) continue;
                if (!Cuts(p, e, half)) Try((p - a).magnitude + (e - p).magnitude, ref shortest, p);
                for (int way = 1; way <= 3; way += 2)
                {
                    Vector2 q = corner[(i + way) & 3];
                    if (!Cuts(q, e, half)) Try((p - a).magnitude + (q - p).magnitude + (e - q).magnitude, ref shortest, p, q);
                }
            }
        }
        foreach (var p in turns) { Vector3 w = t.TransformPoint(new Vector3(p.x + c.x, 0f, p.y + c.y)); path.Add(w); }
        path.Add(to);
    }

    static void Try(float length, ref float shortest, Vector2 p, Vector2? q = null)
    {
        if (length >= shortest) return;
        shortest = length; turns.Clear(); turns.Add(p);
        if (q.HasValue) turns.Add(q.Value);
    }

    /// Does the line a-b go through a box around the origin?
    static bool Cuts(Vector2 a, Vector2 b, Vector2 half)
    {
        Vector2 d = b - a; float t0 = 0f, t1 = 1f;
        for (int i = 0; i < 2; i++)
        {
            if (Mathf.Abs(d[i]) < 1e-5f) { if (Mathf.Abs(a[i]) >= half[i]) return false; continue; }
            float u = (-half[i] - a[i]) / d[i], v = (half[i] - a[i]) / d[i];
            if (u > v) (u, v) = (v, u);
            t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, v);
            if (t0 >= t1) return false;
        }
        return true;
    }

    /// Is there room for a person next to this door?
    public static bool DoorIsFree(ICar car, bool rightSide) => Fits(car, DoorPoint(car, rightSide), true, out _);

    /// A valid place to stand next to the car. Never fails: in the worst case it is the nearest pavement.
    public static Vector3 ExitPlace(ICar car, bool preferRight = false)
    {
        var t = car.transform; var b = car.Rig.bounds;
        // A car on its side or roof still has a left and a right, seen from above.
        Vector3 f = Vector3.ProjectOnPlane(t.forward, Vector3.up);
        if (f.sqrMagnitude < 0.05f) f = Vector3.ProjectOnPlane(t.up, Vector3.up);
        f.Normalize();
        Vector3 r = new Vector3(f.z, 0f, -f.x), mid = t.TransformPoint(b.center);
        float side = b.extents.x + 0.52f, end = b.extents.z + 0.6f;
        if (t.up.y < 0.7f) side = Mathf.Max(b.extents.x, b.extents.y) + 0.6f;
        for (int i = 0; i < around.Length; i++)
        {
            Vector2 a = around[i];
            if (preferRight) a.x = -a.x;
            Vector3 p = i == 0 && t.up.y > 0.7f ? DoorPoint(car, preferRight) : mid + r * (a.x * side) + f * (a.y * end);
            if (Fits(car, p, true, out var spot)) return spot;
        }
        for (float ring = 2.8f; ring < 9f; ring += 1.6f)
            for (int i = 0; i < 10; i++)
            {
                float w = i * Mathf.PI * 0.2f;
                if (Fits(car, mid + (r * Mathf.Cos(w) + f * Mathf.Sin(w)) * (ring + b.extents.x), ring < 4.5f, out var spot)) return spot;
            }
        return NearestPavement(mid);
    }

    public static Vector3 NearestPavement(Vector3 p)
    {
        var net = Game.Roads;
        if (!net) return p + Vector3.up * 1.5f;
        float best = 1e12f; Vector3 at = p + Vector3.up * 1.5f;
        foreach (var n in net.walk)
        {
            float d = (n.pos - p).sqrMagnitude;
            if (d < best) { best = d; at = n.pos; }
        }
        return Floor(at, 1.2f, out float y) ? new Vector3(at.x, y, at.z) : at;
    }

    static bool Floor(Vector3 p, float up, out float y)
    {
        bool ok = Physics.Raycast(p + Vector3.up * up, Vector3.down, out var hit, up + 2.4f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore);
        y = hit.point.y;
        return ok && hit.normal.y > 0.6f && Surfaces.Of(hit.collider) != SurfaceType.Water;
    }

    static bool Fits(ICar car, Vector3 p, bool direct, out Vector3 spot)
    {
        spot = p;
        float baseY = car.transform.position.y;
        if (!Floor(new Vector3(p.x, baseY, p.z), 1.6f, out float y) || Mathf.Abs(y - baseY) > 1.9f) return false;
        spot.y = y;
        Vector3 low = new Vector3(p.x, y + Radius + 0.12f, p.z), high = new Vector3(p.x, y + Height - Radius, p.z);
        if (Physics.CheckCapsule(low, high, Radius, Blocks, QueryTriggerInteraction.Ignore)) return false;
        // Not through a wall.
        Vector3 seat = car.transform.TransformPoint(car.Rig.driverSeat) + Vector3.up * 0.25f;
        return !direct || !Physics.Linecast(seat, new Vector3(p.x, y + 1f, p.z), Layers.StaticMask & ~(1 << Layers.Ground), QueryTriggerInteraction.Ignore);
    }
}
