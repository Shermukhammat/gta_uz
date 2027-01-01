using UnityEngine;

/// Gives a person the pose of JetClimb, after the animation of the picture: hips, back, head, both legs and both arms.
public class ClimbBody
{
    readonly Person person; readonly float size;
    readonly Transform hips, spine, chest, neck, head, fingersL, fingersR;
    readonly Limb armL, armR, legL, legR;
    readonly Quaternion palmL, palmR; readonly Vector3 inL, inR, curlL, curlR;

    /// Metres that they stay away from where they should be, for tests: left and right foot, left and right hand, and the worst of the four.
    public readonly float[] off = new float[4];
    public float Off => Mathf.Max(Mathf.Max(off[0], off[1]), Mathf.Max(off[2], off[3]));

    public ClimbBody(Person p)
    {
        person = p; size = p.scale; head = p.head; neck = head.parent; chest = neck.parent; spine = chest.parent; hips = spine.parent;
        armL = new Limb(p.armL[0], p.armL[1], p.armL[2]); armR = new Limb(p.armR[0], p.armR[1], p.armR[2]);
        fingersL = p.armL[2].childCount > 0 ? p.armL[2].GetChild(0) : null; fingersR = p.armR[2].childCount > 0 ? p.armR[2].GetChild(0) : null;
        legL = LegOf("L"); legR = LegOf("R");
        GunBody.Palm(true, out palmL, out inL, out curlL); GunBody.Palm(false, out palmR, out inR, out curlR);
    }

    Limb LegOf(string side) { Transform thigh = hips.Find("Thigh" + side), shin = thigh.Find("Shin" + side); return new Limb(thigh, shin, shin.Find("Foot" + side)); }

    /// plane = whose space the pose is in. The person itself has to stand at root already.
    public void Show(Transform plane, in JetClimb.Pose a)
    {
        for (int i = 0; i < 4; i++) off[i] = 0f;
        armL.Unstretch(); armR.Unstretch();
        Quaternion facing = plane.rotation * Quaternion.Euler(0f, a.yaw, 0f); Vector3 right = facing * Vector3.right, up = facing * Vector3.up, ahead = facing * Vector3.forward;
        if (a.held > 0f) hips.position = Vector3.Lerp(hips.position, plane.TransformPoint(a.hips), a.held);
        if (Mathf.Abs(a.bend) > 0.01f)
        {
            hips.rotation = Quaternion.AngleAxis(a.bend * 0.35f, right) * hips.rotation;
            spine.rotation = Quaternion.AngleAxis(a.bend * 0.40f, right) * spine.rotation; chest.rotation = Quaternion.AngleAxis(a.bend * 0.25f, right) * chest.rotation;
        }
        if (a.held > 0f)
        {
            Quaternion look = facing * Quaternion.Euler(a.look, 0f, 0f); float w = a.held * 0.8f;
            neck.rotation = Quaternion.Slerp(neck.rotation, Quaternion.Slerp(chest.rotation, look, 0.5f), w); head.rotation = Quaternion.Slerp(head.rotation, look, w);
        }
        if (a.legs > 0f)
        {
            // His knees go out to the sides of the ladder.
            Leg(0, legL, plane.TransformPoint(a.footL), facing, ahead * 0.78f - right * 0.5f + up * 0.2f, a.legs);
            Leg(1, legR, plane.TransformPoint(a.footR), facing, ahead * 0.78f + right * 0.5f + up * 0.2f, a.legs);
        }
        if (a.arms > 0f)
        {
            Arm(2, armL, plane.TransformPoint(a.handL), plane.rotation * a.turnL, palmL, inL, facing * new Vector3(-0.6f, -0.75f, -0.25f), a.arms);
            Arm(3, armR, plane.TransformPoint(a.handR), plane.rotation * a.turnR, palmR, inR, facing * new Vector3(0.6f, -0.75f, -0.25f), a.arms);
            if (fingersL) fingersL.localRotation = Quaternion.Slerp(fingersL.localRotation, Quaternion.AngleAxis(38f, curlL), a.arms);
            if (fingersR) fingersR.localRotation = Quaternion.Slerp(fingersR.localRotation, Quaternion.AngleAxis(38f, curlR), a.arms);
        }
    }

    void Leg(int i, Limb leg, Vector3 ankle, Quaternion turn, Vector3 knee, float weight)
    {
        leg.Solve(ankle, turn, knee, weight, size, 0f);
        if (weight >= 1f) off[i] = Vector3.Distance(leg.End.position, ankle);
    }

    void Arm(int i, Limb arm, Vector3 palm, Quaternion turn, Quaternion palmTurn, Vector3 inPalm, Vector3 elbow, float weight)
    {
        // What is far away he only gets with a straight hand: it goes into the line of the arm then.
        Vector3 to = palm - arm.Shoulder; float length = arm.Length * size, line = Mathf.Clamp01((to.magnitude - 0.95f * length) / (0.16f * length));
        if (line > 0f) turn = Quaternion.Slerp(turn, Quaternion.LookRotation(to, turn * Vector3.up), line);
        Quaternion hand = turn * Quaternion.Inverse(palmTurn); Vector3 wrist = palm - hand * inPalm * size;
        arm.Lean(wrist, size, 16f); arm.Solve(wrist, hand, elbow, weight, size);
        if (weight >= 1f) off[i] = Vector3.Distance(arm.End.position, wrist);
    }
}
