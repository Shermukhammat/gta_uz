using UnityEngine;

/// How one kind of gun is held by a person of scale 1. Metres and degrees, x right, y up, z to the front.
/// Turns are (down, right, roll to the left) like Quaternion.Euler.
public class GunPose
{
    // ---- right hand on the grip
    public float gripDown = 15f, gripIn = 4f;           // knuckles below the barrel line, knuckles turned to the left
    public Vector3 gripShift;                           // palm against the origin of the gun
    public float curl = 52f, leftCurl = 46f;            // fingers closed, on top of the relaxed hand

    // ---- lowered. From the neck joint, in the direction of the chest
    public bool both = true;                            // carried with both hands
    public Vector3 low, lowTurn, run, runTurn;

    // ---- raised
    public bool stock = true;                           // the stock rests in the shoulder
    public Vector3 shoulder = new Vector3(-0.055f, 0.03f, 0.045f);     // end of the stock from the right shoulder joint, along the aim: pressed into the jacket
    public float arm = 0.44f;                           // no stock: rear sight this far in front of the eye
    public float chestYaw = 44f, lean = 7f, follow = 0.82f;            // chest against the aim, bent forward, part of the up and down it takes
    public float hips = 16f;                            // standing: hips against the aim, the left foot is in front
    public float leftBack;                              // the left hand may hold the gun so much further back, for short arms
    public float headRoll = 14f, headDown = 4f;
    public Vector3 elbowR = new Vector3(0.75f, -1f, -0.1f), elbowL = new Vector3(-0.35f, -1f, 0f);
    public float raise = 0.28f;                         // seconds

    // ---- both hands busy: reload. From the neck joint in the direction of the body
    public Vector3 work, workTurn;

    // ---- through the eyes. From the camera
    public Vector3 hip, hipTurn, hipRun, hipRunTurn, eyeWork, eyeWorkTurn;
    public float relief = 0.30f;                        // raised: rear sight from the camera

    // ---- shot
    public float kickUp = 5f, kickBack = 0.03f, kickTime = 0.12f;

    public static readonly GunPose Pistol = new GunPose
    {
        both = false, stock = false, arm = 0.46f, chestYaw = 9f, hips = 6f, lean = 6f, follow = 0.7f, headRoll = 2f, headDown = 3f, raise = 0.22f,
        elbowR = new Vector3(0.55f, -1f, 0f), elbowL = new Vector3(-0.6f, -1f, 0f),
        work = new Vector3(0.05f, -0.20f, 0.33f), workTurn = new Vector3(-22f, -14f, -16f),
        hip = new Vector3(0.105f, -0.135f, 0.40f), hipTurn = new Vector3(-1f, -4f, 0f), hipRun = new Vector3(0.10f, -0.20f, 0.36f), hipRunTurn = new Vector3(28f, -24f, 8f),
        eyeWork = new Vector3(0.06f, -0.11f, 0.36f), eyeWorkTurn = new Vector3(-24f, -16f, -20f), relief = 0.36f,
        kickUp = 9f, kickBack = 0.028f, kickTime = 0.13f
    };

    public static readonly GunPose Smg = new GunPose
    {
        low = new Vector3(0.13f, -0.31f, 0.21f), lowTurn = new Vector3(38f, -34f, 0f), run = new Vector3(0.12f, -0.27f, 0.22f), runTurn = new Vector3(20f, -52f, 0f),
        chestYaw = 28f, hips = 10f, headRoll = 9f, raise = 0.24f, leftBack = 0.015f,
        work = new Vector3(0.10f, -0.23f, 0.27f), workTurn = new Vector3(-16f, -16f, -18f),
        hip = new Vector3(0.115f, -0.155f, 0.33f), hipTurn = new Vector3(-1f, -4f, 0f), hipRun = new Vector3(0.08f, -0.21f, 0.30f), hipRunTurn = new Vector3(18f, -46f, 10f),
        eyeWork = new Vector3(0.08f, -0.14f, 0.32f), eyeWorkTurn = new Vector3(-16f, -14f, -22f), relief = 0.24f,
        kickUp = 2.2f, kickBack = 0.014f, kickTime = 0.07f
    };

    public static readonly GunPose Shotgun = new GunPose
    {
        gripDown = 40f, gripIn = 8f, gripShift = new Vector3(0f, 0f, -0.012f),
        low = new Vector3(0.14f, -0.33f, 0.18f), lowTurn = new Vector3(36f, -36f, 0f), run = new Vector3(0.13f, -0.29f, 0.19f), runTurn = new Vector3(16f, -56f, 0f),
        work = new Vector3(0.12f, -0.25f, 0.20f), workTurn = new Vector3(-10f, -20f, 24f),
        hip = new Vector3(0.12f, -0.165f, 0.30f), hipTurn = new Vector3(-1f, -3.5f, 0f), hipRun = new Vector3(0.07f, -0.23f, 0.27f), hipRunTurn = new Vector3(14f, -48f, 10f),
        eyeWork = new Vector3(0.10f, -0.14f, 0.28f), eyeWorkTurn = new Vector3(-14f, -16f, 26f), relief = 0.22f, raise = 0.32f, leftBack = 0.08f,
        kickUp = 8f, kickBack = 0.055f, kickTime = 0.2f
    };

    public static readonly GunPose Rifle = new GunPose
    {
        gripDown = 40f, gripIn = 8f, gripShift = new Vector3(0f, 0f, -0.012f),
        low = new Vector3(0.14f, -0.33f, 0.18f), lowTurn = new Vector3(36f, -36f, 0f), run = new Vector3(0.13f, -0.29f, 0.19f), runTurn = new Vector3(16f, -56f, 0f),
        work = new Vector3(0.12f, -0.25f, 0.20f), workTurn = new Vector3(-12f, -18f, -16f),
        hip = new Vector3(0.12f, -0.165f, 0.30f), hipTurn = new Vector3(-1f, -3.5f, 0f), hipRun = new Vector3(0.07f, -0.23f, 0.27f), hipRunTurn = new Vector3(14f, -48f, 10f),
        eyeWork = new Vector3(0.09f, -0.14f, 0.29f), eyeWorkTurn = new Vector3(-14f, -14f, -20f), relief = 0.22f, raise = 0.34f, leftBack = 0.09f,
        kickUp = 5.5f, kickBack = 0.05f, kickTime = 0.17f
    };

    public static GunPose Of(GunKind k) => k == GunKind.Pistol ? Pistol : k == GunKind.Smg ? Smg : k == GunKind.Shotgun ? Shotgun : Rifle;
}
