using UnityEngine;

/// The legs of somebody who aims: they step the way he really moves while the hips keep looking to the target, and
/// stand a little apart when he stops. Turns the steps of the walking clip, so nothing slides. Two leg solves per frame.
public class GunLegs
{
    readonly Transform root, hips;
    readonly Transform[] foot = new Transform[2];
    readonly Limb[] leg = new Limb[2];
    readonly Vector3[] rest = new Vector3[2];               // ankles from the root in the rest pose, scale 1
    readonly float size;
    float stand, lift;

    public GunLegs(Transform root, Transform hips, float size)
    {
        this.root = root; this.hips = hips; this.size = size;
        for (int i = 0; i < 2; i++)
        {
            string s = i == 0 ? "L" : "R";
            Transform thigh = hips.Find("Thigh" + s), shin = thigh ? thigh.Find("Shin" + s) : null;
            foot[i] = shin ? shin.Find("Foot" + s) : null;
            if (!foot[i]) return;
            leg[i] = new Limb(thigh, shin, foot[i]);
            rest[i] = hips.localPosition + thigh.localPosition + shin.localPosition + foot[i].localPosition;
        }
    }

    /// weight = how far the gun is up, turn = degrees from the hips to the real way, moving 0..1, twist = degrees the hips turn while he stands.
    public void Step(float weight, float turn, float moving, float stance, float twist, float dt)
    {
        if (leg[1] == null || weight <= 0.01f) { stand = 0f; return; }
        float want = weight * (1f - moving) * stance;
        lift = Mathf.Abs(want - stand) > 0.05f ? Mathf.MoveTowards(lift, 1f, dt * 8f) : Mathf.MoveTowards(lift, 0f, dt * 6f);
        stand = Mathf.MoveTowards(stand, want, dt * 4.5f);
        turn *= weight * moving;
        if (Mathf.Abs(turn) < 1f && stand < 0.01f) return;

        Vector3 origin = root.position; Quaternion facing = Quaternion.Euler(0f, root.eulerAngles.y, 0f), back = Quaternion.Inverse(facing), way = Quaternion.Euler(0f, turn, 0f);
        Vector3 l = Ankle(0, origin, back, way), r = Ankle(1, origin, back, way);
        Quaternion lt = foot[0].rotation, rt = foot[1].rotation;
        Vector3 lp = leg[0].Pole() + facing * Vector3.forward * 0.05f, rp = leg[1].Pole() + facing * Vector3.forward * 0.05f;
        // Standing: left foot in front, right one back and turned out, knees a little soft.
        l += new Vector3(-0.015f, 0f, 0.13f) * (stand * size); r += new Vector3(0.035f, 0f, -0.15f) * (stand * size);
        l.y += Mathf.Sin(stand * Mathf.PI) * lift * 0.035f; r.y += Mathf.Sin(stand * Mathf.PI) * lift * 0.02f;
        rt = Quaternion.AngleAxis(26f * stand, Vector3.up) * rt;
        hips.position -= Vector3.up * (0.028f * stand * size); hips.rotation = Quaternion.AngleAxis(twist * stand, Vector3.up) * hips.rotation;
        leg[0].Solve(origin + facing * l, lt, lp, 1f, size, 0f);
        leg[1].Solve(origin + facing * r, rt, rp, 1f, size, 0f);
    }

    /// The ankle in the space of the person, its step turned into the real way around the place under the hip.
    Vector3 Ankle(int i, Vector3 origin, Quaternion back, Quaternion way)
    {
        Vector3 p = back * (foot[i].position - origin), under = new Vector3(rest[i].x * 0.75f * size, 0f, rest[i].z * size), step = p - under;
        step.y = 0f;
        step = way * step;
        return new Vector3(under.x + step.x, p.y, under.z + step.z);
    }
}
