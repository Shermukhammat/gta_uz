using UnityEngine;

/// The upper body of a person with a gun: turns chest and head to the aim, puts the gun in its place and both hands on it.
/// Plain math on the bones after the animation of the frame, no garbage. GunHold fills in the wishes and calls Step.
public class GunBody
{
    // Right hand in the rest pose: to the knuckles, out of the palm. The left hand is the mirror picture.
    static readonly Vector3 Along = new Vector3(0.453f, -0.531f, 0.716f), PalmOut = new Vector3(-0.760f, -0.651f, -0.002f);
    const float ToPalm = 0.074f, PalmDeep = 0.015f;         // from the wrist to the middle of the palm: along the hand, out of the palm

    readonly Transform root, hips, spine, chest, neck, head, handR, handL, fingersR, fingersL, upperR;
    readonly Limb armR, armL; readonly GunLegs legs;
    readonly Quaternion palmR, palmL;                       // palm in the space of the hand bone
    readonly Vector3 inPalmR, inPalmL, curlR, curlL;
    readonly float size;

    // ---- wishes, set before Step
    public GunPose pose = GunPose.Pistol;
    public GunModel gun;
    public float yaw, pitch;                                // where the gun points, degrees in the world
    public float raise, draw = 1f, run, sway;               // 0..1, 0..1 (0 = at the hip or on the back), 0..1, breathing time
    public Vector3 kick;                                    // back in metres, up and side in degrees
    public bool reloading; public ReloadMoves reload;
    public float pump;                                      // 0..1 the left hand has pulled the pump back
    public bool eyes; public Vector3 camera; public Quaternion cameraTurn = Quaternion.identity;    // through the person's eyes
    public Vector3 bob;                                     // first person: steps move the gun, metres
    public float way, moving;                               // degrees from the hips to where he really goes, 0..1

    public GunBody(Transform root, Transform head, Transform[] left, Transform[] right, float size)
    {
        this.root = root; this.head = head; this.size = size;
        neck = head.parent; chest = neck.parent; spine = chest.parent; hips = spine.parent;
        upperR = right[0]; handR = right[2]; handL = left[2];
        fingersR = handR.childCount > 0 ? handR.GetChild(0) : null; fingersL = handL.childCount > 0 ? handL.GetChild(0) : null;
        armR = new Limb(right[0], right[1], right[2]); armL = new Limb(left[0], left[1], left[2]); legs = new GunLegs(root, hips, size);
        Vector3 a = Along.normalized, p = PalmOut.normalized, al = new Vector3(-a.x, a.y, a.z), pl = new Vector3(-p.x, p.y, p.z);
        palmR = Quaternion.LookRotation(a, p); palmL = Quaternion.LookRotation(al, pl);
        inPalmR = a * ToPalm + p * PalmDeep; inPalmL = al * ToPalm + pl * PalmDeep;
        curlR = Vector3.Cross(a, p); curlL = Vector3.Cross(al, pl);
    }

    /// The right hand for others who hold something: the turn of the palm (+Z to the knuckles, +Y out of it) in the space of the hand bone, its middle, the axis the fingers curl round.
    public static void Palm(out Quaternion turn, out Vector3 middle, out Vector3 curl) => Palm(false, out turn, out middle, out curl);

    public static void Palm(bool left, out Quaternion turn, out Vector3 middle, out Vector3 curl)
    {
        Vector3 a = Along.normalized, p = PalmOut.normalized; if (left) { a.x = -a.x; p.x = -p.x; }
        turn = Quaternion.LookRotation(a, p); middle = a * ToPalm + p * PalmDeep; curl = Vector3.Cross(a, p);
    }

    /// Middle of a palm in the world, to check how well a hand holds something.
    public static Vector3 RightPalm(Person p) => p.armR[2].position + p.armR[2].rotation * (Along.normalized * ToPalm + PalmOut.normalized * PalmDeep) * p.scale;
    public static Vector3 LeftPalm(Person p)
    {
        Vector3 a = Along.normalized * ToPalm + PalmOut.normalized * PalmDeep;
        return p.armL[2].position + p.armL[2].rotation * new Vector3(-a.x, a.y, a.z) * p.scale;
    }

    /// How far the left palm is from the part of the gun it may hold: the marked place, or a little further back for short arms.
    public static float LeftOff(Person p, GunModel m)
    {
        Vector3 palm = LeftPalm(p), at = m.leftHand.position, back = -m.transform.forward;
        return Vector3.Distance(palm, at + back * Mathf.Clamp(Vector3.Dot(palm - at, back), 0f, GunPose.Of(m.kind).leftBack));
    }

    static float Yaw(Quaternion q) { Vector3 f = q * Vector3.forward; return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }
    static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
    static void Mix(ref Vector3 p, ref Quaternion q, Vector3 p1, Quaternion q1, float k) { if (k <= 0f) return; p = Vector3.Lerp(p, p1, k); q = Quaternion.Slerp(q, q1, k); }

    /// Right palm on the grip, in gun space: +Z to the knuckles, +Y out of the palm.
    Quaternion GripTurn()
    {
        float d = pose.gripDown * Mathf.Deg2Rad;
        Vector3 along = new Vector3(0f, -Mathf.Sin(d), Mathf.Cos(d)), up = new Vector3(0f, Mathf.Cos(d), Mathf.Sin(d));
        return Quaternion.AngleAxis(-pose.gripIn, up) * Quaternion.LookRotation(along, Vector3.left);
    }

    /// From the hand to the gun: where the gun is when the right hand is here.
    void GunFromHand(Vector3 wrist, Quaternion hand, Quaternion grip, out Vector3 at, out Quaternion turn)
    {
        turn = hand * palmR * Quaternion.Inverse(grip);
        at = wrist + hand * inPalmR * size - turn * pose.gripShift;
    }

    void HandFromGun(Vector3 at, Quaternion turn, Quaternion grip, out Vector3 wrist, out Quaternion hand)
    {
        hand = turn * grip * Quaternion.Inverse(palmR);
        wrist = at + turn * pose.gripShift - hand * inPalmR * size;
    }

    public void Step(float dt)
    {
        if (!gun) return;
        armR.Unstretch(); armL.Unstretch();
        float up = Ease(raise), work = reloading ? reload.work : 0f, s = size;
        float side = Mathf.DeltaAngle(root.eulerAngles.y, yaw);         // the aim against the way he stands
        if (!eyes) legs.Step(up, way, moving, pose.stock ? 1f : 0.7f, Mathf.Clamp(pose.hips + side * 0.4f, -35f, 40f), dt);
        Quaternion aimYaw = Quaternion.Euler(0f, yaw, 0f), aim = Quaternion.Euler(pitch, yaw, 0f), grip = GripTurn();

        // ---------------------------------------------------------------- chest and head
        float turned = Mathf.Max(up, eyes ? 1f : work * 0.6f) * Ease(draw);
        if (turned > 0f)
        {
            Quaternion now = chest.rotation, look = Quaternion.Euler(pitch + pose.headDown, yaw, -pose.headRoll * up);
            Quaternion c = Quaternion.Euler(0f, yaw + pose.chestYaw, 0f) * Quaternion.Euler(pose.lean + pitch * pose.follow - kick.y * 0.25f, 0f, 0f);
            // The little that stays of the animation turns along, so he holds the gun in the same way whether he aims ahead or to a side.
            c = Quaternion.Slerp(now, Quaternion.Slerp(c, Quaternion.Euler(0f, side, 0f) * now, 0.12f), turned);
            Quaternion headNow = head.rotation;
            spine.rotation = Quaternion.Slerp(spine.rotation, Quaternion.Slerp(hips.rotation, c, 0.5f), turned);
            chest.rotation = c;
            look = Quaternion.Slerp(headNow, look, turned);
            neck.rotation = Quaternion.Slerp(c, look, 0.5f); head.rotation = look;
        }

        // ---------------------------------------------------------------- where the gun should be
        Vector3 at; Quaternion turn; float right = 1f, left = 1f;
        if (eyes)
        {
            at = camera + cameraTurn * (Vector3.Lerp(pose.hip, pose.hipRun, run) + bob); turn = cameraTurn * Quaternion.Slerp(Quaternion.Euler(pose.hipTurn), Quaternion.Euler(pose.hipRunTurn), run);
            Mix(ref at, ref turn, camera + cameraTurn * (new Vector3(0f, 0f, pose.relief) - gun.sight + bob * 0.25f), cameraTurn, up);
            Mix(ref at, ref turn, camera + cameraTurn * (pose.eyeWork + bob), cameraTurn * Quaternion.Euler(pose.eyeWorkTurn), work);
        }
        else
        {
            Vector3 from = neck.position;
            Quaternion body = Quaternion.Slerp(Quaternion.Euler(0f, Yaw(chest.rotation), 0f), chest.rotation, 0.5f);
            if (pose.both)
            {
                at = from + body * Vector3.Lerp(pose.low, pose.run, run) * s;
                turn = body * Quaternion.Slerp(Quaternion.Euler(pose.lowTurn), Quaternion.Euler(pose.runTurn), run);
            }
            else { GunFromHand(handR.position, handR.rotation, grip, out at, out turn); right = Mathf.Max(up, Mathf.Max(work, 1f - Ease(draw))); left = Mathf.Max(up, reloading ? 1f : 0f); }
            if (up > 0f)
            {
                Vector3 high = pose.stock ? upperR.position + aim * pose.shoulder * s - aim * gun.butt
                    : head.position + head.rotation * new Vector3(0.03f, 0.04f, 0.115f) * s + aim * (new Vector3(0f, 0f, pose.arm * s) - gun.sight);
                Mix(ref at, ref turn, high, aim, up);
            }
            if (work > 0f) Mix(ref at, ref turn, from + aimYaw * pose.work * s, aimYaw * Quaternion.Euler(pose.workTurn), work);
        }
        if (reloading) { at += turn * new Vector3(0f, 0.012f, -0.004f) * reload.jolt; turn = turn * Quaternion.Euler(-3f * reload.jolt, 0f, 0f); }
        turn = turn * Quaternion.Euler(-kick.y, kick.z, 0f); at -= turn * Vector3.forward * kick.x;

        // Put away: the pistol at the right hip, long guns over the shoulder.
        float away = 1f - Ease(draw);
        if (away > 0f)
        {
            Quaternion b = Quaternion.Euler(0f, Yaw(hips.rotation), 0f);
            if (eyes) { at += cameraTurn * new Vector3(0.05f, -0.34f, -0.08f) * away; turn = turn * Quaternion.Euler(38f * away, -10f * away, 0f); }
            else if (pose.both) Mix(ref at, ref turn, neck.position + chest.rotation * new Vector3(0.20f, 0.02f, -0.06f) * s, chest.rotation * Quaternion.Euler(-78f, -30f, 0f), away);
            else Mix(ref at, ref turn, hips.position + b * new Vector3(0.20f, 0.03f, 0.0f) * s, b * Quaternion.Euler(72f, 0f, 0f), away);
        }

        // ---------------------------------------------------------------- right hand on the grip
        Quaternion yawOnly = eyes ? Quaternion.Euler(0f, Yaw(cameraTurn), 0f) : Quaternion.Slerp(Quaternion.Euler(0f, Yaw(chest.rotation), 0f), aimYaw, up);
        if (right > 0f)
        {
            HandFromGun(at, turn, grip, out Vector3 wrist, out Quaternion hand);
            Vector3 pole = Vector3.Lerp(armR.Pole().normalized, yawOnly * Vector3.Lerp(new Vector3(0.55f, -0.75f, -0.5f), pose.elbowR, eyes ? 1f : up).normalized, eyes || pose.both ? 1f : right);
            if (eyes) armR.Reach(wrist, s);
            armR.Solve(wrist, hand, pole, right, s);
        }
        if (fingersR) fingersR.localRotation = Quaternion.AngleAxis(pose.curl, curlR);

        // The gun follows the hand that really holds it.
        GunFromHand(handR.position, handR.rotation, grip, out at, out turn);
        gun.transform.SetPositionAndRotation(at, turn);

        // ---------------------------------------------------------------- left hand
        gun.SetSlide(Mathf.Max(pump, reloading ? reload.slide : 0f));
        if (eyes) left = 1f;
        left *= Ease((draw - 0.35f) / 0.65f);
        if (left <= 0f) { if (!reloading) gun.SetMagazine(0f, true); return; }
        Vector3 palm; Quaternion palmTurn;
        if (reloading) LeftWork(at, turn, out palm, out palmTurn); else Spot(ReloadMoves.Spot.Support, at, turn, out palm, out palmTurn);
        Quaternion lh = palmTurn * Quaternion.Inverse(palmL);
        Vector3 lw = palm - lh * inPalmL * s, lp = yawOnly * Vector3.Lerp(new Vector3(-0.6f, -0.9f, -0.25f), pose.elbowL, eyes ? 1f : up);
        if (eyes) armL.Reach(lw, s);
        else if (left > 0f) { armL.Lean(lw, s, 44f * left); if (!reloading && pose.leftBack > 0f) lw -= turn * Vector3.forward * armL.Short(lw, turn * Vector3.back, pose.leftBack, s); }
        armL.Solve(lw, lh, Vector3.Lerp(armL.Pole().normalized, lp.normalized, left), left, s);
        if (fingersL) fingersL.localRotation = Quaternion.Slerp(fingersL.localRotation, Quaternion.AngleAxis(reloading ? Mathf.Lerp(pose.leftCurl, 38f, reload.grip) : pose.leftCurl, curlL), left);
        if (!reloading) gun.SetMagazine(0f, true);
        else if (reload.inHand && gun.magazine) gun.CarryMagazine(handL.position + handL.rotation * inPalmL * s + turn * (gun.MagazinePlace - gun.magazineHold), turn);
        else gun.SetMagazine(0f, reload.inGun);
    }

    /// A place of the left palm: +Z to the knuckles, +Y out of the palm.
    void Spot(ReloadMoves.Spot spot, Vector3 at, Quaternion turn, out Vector3 palm, out Quaternion palmTurn)
    {
        switch (spot)
        {
            case ReloadMoves.Spot.Magazine: palm = at + turn * gun.magazineHold; palmTurn = turn * Cup; break;
            case ReloadMoves.Spot.Out: palm = at + turn * (gun.magazineHold + gun.magazineOut); palmTurn = turn * Cup; break;
            case ReloadMoves.Spot.Charge: palm = at + turn * (gun.chargeHold + gun.slideBack * (gun.kind == GunKind.Shotgun ? 0f : reload.slide)); palmTurn = turn * Over; break;
            case ReloadMoves.Spot.Belt:
                Quaternion b = Quaternion.Euler(0f, Yaw(hips.rotation), 0f);
                if (eyes) { palm = camera + cameraTurn * new Vector3(-0.16f, -0.42f, 0.16f); palmTurn = cameraTurn * Pocket; }
                else { palm = hips.position + b * new Vector3(-0.185f, 0.045f, 0.09f) * size; palmTurn = b * Pocket; }
                break;
            default:
                palm = gun.leftHand ? gun.leftHand.position : at + turn * new Vector3(-0.02f, -0.02f, 0.05f);
                palmTurn = gun.leftHand ? gun.leftHand.rotation : turn * Cup;
                break;
        }
    }

    static readonly Quaternion Cup = Quaternion.LookRotation(new Vector3(0.80f, 0.05f, 0.60f), new Vector3(0f, 1f, 0f));        // from below
    static readonly Quaternion Over = Quaternion.LookRotation(new Vector3(0.86f, 0.10f, 0.50f), new Vector3(0.1f, -1f, 0f));    // from above
    static readonly Quaternion Pocket = Quaternion.LookRotation(new Vector3(0.1f, -1f, 0.1f), new Vector3(1f, 0f, -0.2f));      // down into the pocket

    void LeftWork(Vector3 at, Quaternion turn, out Vector3 palm, out Quaternion palmTurn)
    {
        Spot(reload.from, at, turn, out palm, out palmTurn);
        if (reload.k <= 0f || reload.from == reload.to) return;
        Spot(reload.to, at, turn, out Vector3 p, out Quaternion q);
        palm = Vector3.Lerp(palm, p, reload.k); palmTurn = Quaternion.Slerp(palmTurn, q, reload.k);
    }
}
