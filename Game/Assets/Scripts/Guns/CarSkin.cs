using UnityEngine;

/// Finds the real bodywork behind the simple box colliders of a car, so that dents sit on the paint and not in the air.
public static class CarSkin
{
    /// What part of the car a bullet meets, and where.
    public static HitKind Touch(ICar car, Vector3 point, Vector3 dir, Vector3 normal, out Vector3 at, out Vector3 up)
    {
        at = point; up = normal;
        var rig = car.Rig;
        if (!rig) return HitKind.Car;
        Transform t = car.transform;
        Vector3 p = t.InverseTransformPoint(point), n = t.InverseTransformDirection(normal);
        for (int i = 0; i < rig.wheels.Length; i++)
        {
            if (!rig.wheels[i]) continue;
            Vector3 w = p - rig.WheelRest(i);
            if (w.y * w.y + w.z * w.z < rig.wheelRadius * rig.wheelRadius && Mathf.Abs(n.x) > 0.5f) return HitKind.Tyre;
        }
        float h = p.y / Mathf.Max(0.5f, rig.bounds.size.y);
        return h > 0.64f && h < 0.93f && Mathf.Abs(n.y) < 0.6f ? HitKind.Glass : HitKind.Car;
    }
}
