using UnityEngine;

/// The body of one person in an arrest, after the animation of the picture: wrists on the back, a knee on somebody, a hand on his arm, pulling to and fro.
/// Lengths are for a person of size 1 and grow with him.
public class ArrestBody
{
    public readonly Person who; readonly Transform hips, spine, chest; readonly Limb armL, armR, legL, legR; readonly Quaternion palmL, palmR; readonly float size;

    /// null for somebody without bones.
    public static ArrestBody Of(Person p)
    {
        if (!p || !p.head || p.armL == null || p.armL.Length < 3 || !p.armL[2] || p.armR == null || p.armR.Length < 3 || !p.armR[2]) return null;
        Transform chest = p.head.parent ? p.head.parent.parent : null, hips = chest && chest.parent ? chest.parent.parent : null;
        return hips && hips.Find("ThighL") && hips.Find("ThighR") ? new ArrestBody(p, hips, chest) : null;
    }

    ArrestBody(Person p, Transform hips, Transform chest)
    {
        who = p; size = p.scale; this.hips = hips; this.chest = chest; spine = chest.parent;
        armL = new Limb(p.armL[0], p.armL[1], p.armL[2]); armR = new Limb(p.armR[0], p.armR[1], p.armR[2]); legL = Leg("L"); legR = Leg("R");
        GunBody.Palm(true, out palmL, out _, out _); GunBody.Palm(false, out palmR, out _, out _);
    }

    Transform Foot(string side) => hips.Find("Thigh" + side).Find("Shin" + side).Find("Foot" + side);

    /// A long step this way, without leaving the place: the left foot goes there, the right one stays behind.
    public void Step(Vector3 way)
    {
        if (way.sqrMagnitude < 1e-5f) return;
        Transform l = Foot("L"), r = Foot("R"); Vector3 a = l.position, b = r.position; Quaternion p = l.rotation, q = r.rotation; Vector3 f = who.transform.forward;
        hips.position += way * 0.8f - Vector3.up * (way.magnitude * 0.13f);
        legL.Solve(a + way * 1.15f, p, f, 1f, size, 0f); legR.Solve(b + way * 0.2f, q, f, 1f, size, 0f);
    }

    /// How far this place is from his shoulder.
    public float Far(bool left, Vector3 at) => Vector3.Distance((left ? armL : armR).Shoulder, at);
    public float Size => size;

    Limb Leg(string side) { Transform thigh = hips.Find("Thigh" + side), shin = thigh.Find("Shin" + side); return new Limb(thigh, shin, shin.Find("Foot" + side)); }

    public Transform Wrist(bool left) => left ? who.armL[2] : who.armR[2];
    public Transform Forearm(bool left) => left ? who.armL[1] : who.armR[1];
    public Vector3 UpperArm(bool left) { var a = left ? who.armL : who.armR; return Vector3.Lerp(a[0].position, a[1].position, 0.62f); }
    public Vector3 Crown => who.head.position + who.head.rotation * new Vector3(0f, 0.20f, -0.02f) * size;
    /// Between the shoulder blades.
    public Vector3 BackSkin => chest.position + chest.rotation * new Vector3(0f, 0.12f, -0.13f) * size;

    /// Metres up: who lies on the ground does not sink into it.
    public void Lift(float metres) { if (metres > 0f) hips.position += Vector3.up * metres; }

    /// Degrees: bent forward, turned to the right, leaning to the right.
    public void Bend(float forward, float turn, float lean)
    {
        if (forward == 0f && turn == 0f && lean == 0f) return;
        Transform t = who.transform; Quaternion half = Quaternion.AngleAxis(turn * 0.5f, t.up) * Quaternion.AngleAxis(forward * 0.5f, t.right) * Quaternion.AngleAxis(-lean * 0.5f, t.forward);
        spine.rotation = half * spine.rotation; chest.rotation = half * chest.rotation;
    }

    /// 0..1: this wrist lies on the small of his back.
    public void Behind(bool left, float weight)
    {
        if (weight <= 0f) return;
        float s = left ? -1f : 1f; Quaternion q = hips.rotation;
        Vector3 wrist = hips.position + q * new Vector3(0.055f * s, 0.13f, -0.185f) * size;
        Quaternion hand = q * Quaternion.LookRotation(new Vector3(-0.62f * s, -0.76f, -0.05f), new Vector3(0.1f * s, -0.15f, -1f)) * Quaternion.Inverse(left ? palmL : palmR);
        (left ? armL : armR).Solve(wrist, hand, q * new Vector3(0.85f * s, 0.1f, -0.7f), weight, size);
    }

    /// The palm of this hand on a place. down = which way the palm looks.
    public void Hand(bool left, Vector3 at, Vector3 down, float weight)
    {
        if (weight <= 0f) return;
        var arm = left ? armL : armR; Transform t = who.transform; Vector3 to = at - arm.Shoulder; float s = left ? -1f : 1f;
        Vector3 along = to - down * Vector3.Dot(to, down); if (along.sqrMagnitude < 1e-4f) along = t.forward;
        along = (along.normalized + t.forward * 0.4f).normalized;
        Quaternion hand = Quaternion.LookRotation(along, down) * Quaternion.Inverse(left ? palmL : palmR);
        arm.Solve(at - (along * 0.074f + down * 0.03f) * size, hand, t.rotation * new Vector3(0.3f * s, -0.95f, -0.25f), weight, size);
    }

    /// 0..1: on his right knee, the left one on whoever lies across before him.
    public void Kneel(float w)
    {
        if (w <= 0f) return;
        Transform t = who.transform; Quaternion q = t.rotation; Vector3 P(float x, float y, float z) => t.position + q * new Vector3(x, y, z) * size;
        float drop = Mathf.Lerp((hips.position - t.position).y, 0.50f * size, w); hips.position = new Vector3(hips.position.x, t.position.y + drop, hips.position.z) + q * new Vector3(0f, 0f, 0.02f * w);
        Bend(40f * w, 0f, 0f);
        legR.Solve(P(0.13f, 0.09f, -0.34f), q * Quaternion.Euler(78f, 0f, 0f), q * new Vector3(0.1f, -0.9f, 0.9f), w, size, 0f);
        legL.Solve(P(-0.10f, 0.12f, 0.08f), q * Quaternion.Euler(20f, 0f, 0f), q * new Vector3(-0.15f, 0.9f, 1f), w, size, 0f);
    }
}
