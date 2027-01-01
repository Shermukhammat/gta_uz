using UnityEngine;

/// Two bones and an end (arm with hand, leg with foot), solved directly. The bones of our people are unrotated in the
/// rest pose, so the turn of a bone is the turn from its rest direction to the wanted one, with the joint as a hinge.
public class Limb
{
    readonly Transform upper, lower, end, root;             // root = collar bone of an arm, hips of a leg
    readonly Quaternion restUpper, restLower, restRoot;
    readonly Vector3 lowerAxis, upperRest;
    readonly float upperLength, lowerLength;

    public Transform End => end;
    /// The joint at the body: shoulder or hip.
    public Vector3 Shoulder => upper.position;

    public Limb(Transform upper, Transform lower, Transform end)
    {
        this.upper = upper; this.lower = lower; this.end = end; root = upper.parent; restRoot = root.localRotation;
        upperRest = upper.localPosition;
        Vector3 u = lower.localPosition, l = end.localPosition, hinge = Vector3.Cross(u, l);
        restUpper = Quaternion.Inverse(Quaternion.LookRotation(u, hinge));
        restLower = Quaternion.Inverse(Quaternion.LookRotation(l, hinge));
        lowerAxis = l.normalized; upperLength = u.magnitude; lowerLength = l.magnitude;
    }

    public float Length => upperLength + lowerLength;

    /// Back to where the body has it. Call before the pose of a frame when Reach or Lean was used.
    public void Unstretch() { upper.localPosition = upperRest; root.localRotation = restRoot; }

    /// The shoulder goes along with a far hand, like everybody's does: turns the collar bone towards the target until the arm is
    /// long enough, but at most so many degrees. Only for arms.
    public void Lean(Vector3 target, float size, float most)
    {
        Vector3 from = root.position, joint = upper.position - from, to = target - from; float arm = Length * size * 0.985f;
        if ((to - joint).sqrMagnitude <= arm * arm) return;
        Vector3 axis = Vector3.Cross(joint, to);
        if (axis.sqrMagnitude < 1e-10f) return;
        axis = axis.normalized; most = Mathf.Min(most, Vector3.Angle(joint, to));
        float low = 0f, high = most;
        if ((to - Quaternion.AngleAxis(most, axis) * joint).sqrMagnitude < arm * arm)
            for (int i = 0; i < 6; i++) { float mid = (low + high) * 0.5f; if ((to - Quaternion.AngleAxis(mid, axis) * joint).sqrMagnitude < arm * arm) high = mid; else low = mid; }
        root.rotation = Quaternion.AngleAxis(high, axis) * root.rotation;
    }

    /// How far a target must come along this direction (length 1) until the arm gets there, at most so many metres.
    public float Short(Vector3 target, Vector3 along, float most, float size)
    {
        Vector3 v = target - upper.position; float arm = Length * size * 0.985f, b = Vector3.Dot(v, along), c = v.sqrMagnitude - arm * arm;
        if (c <= 0f) return 0f;
        float d = b * b - c;                                // |v + along * x| = arm
        return Mathf.Clamp(d < 0f ? -b : -b - Mathf.Sqrt(d), 0f, most);
    }

    /// Moves the shoulder so far that the hand can get there. Only for views where nobody sees the shoulder.
    public void Reach(Vector3 target, float size)
    {
        Vector3 to = target - upper.position;
        float far = to.magnitude, arm = (upperLength + lowerLength) * size * 0.95f;
        if (far > arm) upper.position += to * ((far - arm) / far);
    }

    /// Which way the elbow or knee points now, seen from the line between both ends.
    public Vector3 Pole()
    {
        Vector3 s = upper.position, line = end.position - s, p = lower.position - s;
        float k = line.sqrMagnitude;
        return k < 1e-8f ? Vector3.down : p - line * (Vector3.Dot(p, line) / k);
    }

    /// The end goes to this point with this turn, the elbow towards the pole. twist = part of the hand's roll the forearm takes.
    public void Solve(Vector3 target, Quaternion turn, Vector3 pole, float weight, float size, float twist = 0.55f)
    {
        if (weight <= 0f) return;
        float a = upperLength * size, b = lowerLength * size;
        Vector3 s = upper.position, to = target - s;
        float far = to.magnitude, d = Mathf.Clamp(far, Mathf.Abs(a - b) + 0.01f, (a + b) * 0.9985f);
        Vector3 dir = far > 1e-5f ? to / far : Vector3.down;
        pole -= dir * Vector3.Dot(pole, dir);
        if (pole.sqrMagnitude < 1e-8f) { pole = Vector3.down; pole -= dir * Vector3.Dot(pole, dir); if (pole.sqrMagnitude < 1e-6f) pole = Vector3.Cross(dir, Vector3.right); }
        pole = pole.normalized;

        float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
        Vector3 joint = dir * (a * cos) + pole * (a * Mathf.Sqrt(1f - cos * cos)), hinge = Vector3.Cross(pole, dir);
        Quaternion u = Quaternion.LookRotation(joint, hinge) * restUpper, l = Quaternion.LookRotation(dir * d - joint, hinge) * restLower;
        l = l * Quaternion.AngleAxis(Twist(Quaternion.Inverse(l) * turn, lowerAxis) * twist, lowerAxis);
        if (weight < 1f)
        {
            Quaternion u0 = upper.rotation, l0 = lower.rotation, e0 = end.rotation;
            u = Quaternion.Slerp(u0, u, weight); l = Quaternion.Slerp(l0, l, weight); turn = Quaternion.Slerp(e0, turn, weight);
        }
        upper.rotation = u; lower.rotation = l; end.rotation = turn;
    }

    /// Degrees that a turn goes around an axis, -180 to 180.
    static float Twist(Quaternion q, Vector3 axis)
    {
        float t = 2f * Mathf.Atan2(q.x * axis.x + q.y * axis.y + q.z * axis.z, q.w) * Mathf.Rad2Deg;
        return t > 180f ? t - 360f : t < -180f ? t + 360f : t;
    }
}
