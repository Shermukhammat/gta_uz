using System;
using UnityEngine;

/// The views in the car, in the order of the camera button.
public enum CameraView { Near, Far, Driver, Bonnet }

/// The player's camera, in the car and on foot.
/// - Near, the main view: so high behind the car that the whole car and the road in front of it are seen. It turns a little later than the car, looks into
///   a slide, leans on the road slope, moves back when the car pulls away, closer when it brakes, and back and up when it reverses. Distance and height fit
///   the size of the car. Far is the same from much further away.
/// - Driver: through the driver's eyes. The head leans in bends, nods under braking and over bumps, and looks a little into the bend.
/// - Bonnet: fixed to the car, so you feel roll and dive.
/// - On foot: free orbit around the person, or through the person's eyes. With a raised gun (Aiming) close over the right
///   shoulder, the crosshair is the middle of the picture. Kick() is the recoil, Turn() the help for the thumb. It rises over the roofs of parked cars.
/// - Getting into a car and out of it (Climb): from outside, where the door is seen. Only who looks through his own eyes on foot and at the wheel stays in
///   the head all the way.
/// - Swipe on empty screen (CameraOrbitPad) looks around, pinch or mouse wheel zooms, a sphere cast keeps it out of walls.
///   The view turns all the way round and from the ground to almost straight above. It stays as long as the finger is there and a moment longer, then it
///   swings back by itself while the car moves (LookBack). With the free view (a setting) it stays until a double tap (Behind). The camera button changes
///   the view at once, says its name, and the new view starts in its own normal place.
/// Follow() starts it, Release() leaves the camera to somebody else (menu). GameInput.CameraDown changes the view; the choice
/// is kept on the device, one for the car and one for walking.
[RequireComponent(typeof(Camera))]
[DefaultExecutionOrder(200)]
public class ChaseCamera : MonoBehaviour
{
    [Tooltip("Old prototype scene only. New code calls Follow().")]
    public CarController car;
    public CameraView view = CameraView.Near;

    [Header("Chase (numbers for a 4.5 m sedan, other sizes are worked out)")]
    public float distance = 6.2f;
    public float height = 2.45f;                         // a metre above the roof: lower, and the roof hides the road for a hundred metres
    public float lookHeight = 0.95f;
    [Tooltip("Aim this far in front of the car, so the car sits low in the frame.")]
    public float lookAhead = 4f;
    public float farDistance = 10.5f, farHeight = 4.6f;  // clearly another view than the near one
    public float backwardsDistance = 1.5f, backwardsHeight = 0.8f;       // more of both while reversing
    public float yawSmooth = 7f;
    public float fovMin = 56f, fovMax = 68f, fovAtKmh = 150f;
    public float extraDistanceAtTop = 1.1f;
    [Range(0f, 1f)] public float slideLook = 0.25f;    // how much the view follows the way the car slides

    [Header("Driver's eye (place: CarRig.driverEye)")]
    public float eyeFov = 62f;
    public float eyeTilt = 4f;                         // looks this much down, degrees
    public float eyeSide = 100f, eyeUp = 25f, eyeDown = 35f;      // how far a swipe turns the head
    [Range(0f, 2f)] public float headMove = 1f;        // lean, nod and look into the bend

    [Header("Bonnet")]
    public float bonnetFov = 62f;

    [Header("On foot")]
    public float walkDistance = 3.1f, walkHeight = 1.5f, walkFov = 58f;
    [Tooltip("Through the person's eyes: the eyes or the head bone. Empty = eyeHeight above the feet.")]
    public Transform eye;
    public float eyeHeight = 1.62f, eyeWalkFov = 66f, eyeWalkPitch = 75f;

    [Header("On foot with a raised gun")]
    public float aimDistance = 1.6f;
    public float aimSide = 0.44f;                      // over the right shoulder
    public float aimBelowEyes = 0.07f;
    public float aimFov = 48f, eyeAimFov = 50f;
    public float aimTime = 0.22f;                      // seconds to get there
    [Range(0.1f, 1f)] public float aimSwipe = 0.5f;    // swipes turn slower
    public float aimMinPitch = -50f, aimMaxPitch = 62f;
    public float kickBack = 7.5f;                      // how fast the recoil settles

    [Header("Orbit (swipe)")]
    public float degreesPerScreenHeight = 220f;        // swipe the full screen height = 220 degrees
    [Tooltip("The view stays where the player turned it. Off: it goes back behind the car by itself, see LookBack.")]
    public bool free;
    public float minPitch = -12f, maxPitch = 80f;
    public float walkMinPitch = -28f, walkMaxPitch = 60f;

    [Header("Zoom (pinch / wheel)")]
    public float minZoom = -2.2f, maxZoom = 4.5f;      // metres added to the distance

    [Header("Life")]
    [Range(0f, 2f)] public float shake = 1f;
    public float collisionRadius = 0.25f;
    [Tooltip("Keep the chosen views on the device. Off in test scenes.")]
    public bool remember = true;

    const string CarKey = "camera.car", WalkKey = "camera.walk";
    const float HeadClip = 0.06f, BonnetClip = 0.08f;       // near plane: the dashboard or the bonnet is only a hand away
    const float NeckToEye = 0.09f;

    Camera cam;
    Transform target;
    ICar ride;
    bool onFoot, following, placed, walkInHead;
    float carLength = 4.5f, carHeight = 1.39f, frontAxle = 1.2f;

    Vector3 dir = Vector3.forward, lastTarget;
    float orbitYaw, orbitPitch, zoom, releaseTimer, slope, pivotY, pull, lastSpeed, clear = 99f, knock, walkYaw, walkPitch = 12f;
    Vector3 lunge, lungeSpeed;                       // the head in a crash, m in the space of the car
    int dragging;
    readonly LookBack looked = new LookBack();             // in the car: on the way back behind it
    bool homing; float homeYaw;                            // on foot: on the way back behind the person
    float backwards;                                       // 0..1 while the car reverses
    bool presents; float aside;                            // shows the car from outside whatever view he drives with, this far beside the middle, m
    bool climbs, into, level; float swing, lift;           // gets into the car or out of it; the eyes go back to the horizon; over the roof of a parked car, m
    Transform climber; ICar vehicle;
    float aim; Vector2 kick, kickGoal;                     // 0..1 over the shoulder; recoil up and right, degrees
    float nearClip = 0.2f;
    Vector3 slowSpeed, head;                               // driver: pull on the head in car axes, m/s2. On foot: eyes from the feet, m
    float bend;                                            // degrees the driver looks into the bend
    readonly RaycastHit[] hits = new RaycastHit[8];

    // running blend from an older pose
    float blend = 1f, blendTime = 1f, fromFov;
    bool fromWorld, straight;
    Vector3 fromPos; Quaternion fromRot;

    struct Pose { public Vector3 pos; public Quaternion rot; public float fov; }

    public bool Following => following && target;
    public bool OnFoot => onFoot;
    public Transform Target => target;

    /// The camera sits in the head of the player, in the car or on foot: that head must not be drawn.
    public bool FirstPerson { get; private set; }
    public event Action<bool> FirstPersonChanged;

    /// On foot: through the person's eyes.
    public bool WalkInHead => walkInHead;

    /// On foot: the gun is raised. Set by PlayerGuns.
    public bool Aiming { get; set; }
    /// 0..1, how far the camera is on its way over the shoulder.
    public float AimBlend => aim;
    /// A finger turns the view right now.
    public bool Dragging => dragging > 0;
    /// In the car: the player has turned the view away from its normal place.
    public bool Turned => Following && !onFoot && !climbs && !looked.Homing && (Mathf.Abs(orbitYaw) > 12f || Mathf.Abs(orbitPitch) > 10f);
    /// He is getting into a car or out of it.
    public bool Climbing => Following && climbs;
    bool InHead => Following && !watches && (onFoot ? walkInHead : view == CameraView.Driver && !presents && !climbs);

    void Awake()
    {
        if (cam) return;
        cam = GetComponent<Camera>(); nearClip = cam.nearClipPlane;
        if (!GetComponent<CameraClear>()) gameObject.AddComponent<CameraClear>();
        if (!remember) return;
        view = (CameraView)Mathf.Clamp(PlayerPrefs.GetInt(CarKey, (int)view), 0, (int)CameraView.Bonnet);
        walkInHead = PlayerPrefs.GetInt(WalkKey, 0) == 1;
    }

    void Start()
    {
        if (car && !target) Follow(car.transform, false);
        EnsureOrbitPad();
    }

    void OnDestroy() { if (ride != null) ride.Impact -= Hit; }

    // ------------------------------------------------------------------ used by the game
    /// Follow a car (onFoot false) or a person (true). Glides from where the camera is now.
    public void Follow(Transform newTarget, bool walking)
    {
        if (!newTarget) return;
        if (following && target == newTarget && onFoot == walking) { if (climbs) Climbed(); return; }
        Awake();
        bool wasFree = !following, wasInHead = InHead, near = (transform.position - newTarget.position).sqrMagnitude < 200f * 200f, outOfCar = climbs;
        climbs = false; climber = null; vehicle = null;
        Take(newTarget, walking);
        walkYaw = placed && !(outOfCar && InHead && !wasInHead) ? transform.eulerAngles.y : newTarget.eulerAngles.y; walkPitch = walkInHead ? eyeTilt : 12f;
        Settle();
        // Into or out of a head the picture cuts: a glide would fly through the roof of the car or through a face.
        if (placed && near && InHead == wasInHead) StartBlend(arrive > 0f ? arrive : wasFree ? 1f : 0.65f, true); else blend = 1f;
        placed = true; arrive = 0f;
        Announce();
    }

    void Take(Transform newTarget, bool walking)
    {
        if (ride != null) ride.Impact -= Hit;
        target = newTarget; onFoot = walking; following = true; presents = false; aside = 0f; lift = 0f; level = false;
        if (!walking) { Aiming = false; aim = 0f; kick = kickGoal = Vector2.zero; }
        ride = walking ? null : newTarget.GetComponent<ICar>();
        if (ride != null)
        {
            ride.Impact += Hit;
            var spec = ride.Spec; var rig = ride.Rig;
            carLength = rig && rig.bounds.size.z > 1f ? rig.bounds.size.z : spec ? spec.size.z : 4.5f;
            carHeight = rig && rig.bounds.size.y > 0.5f ? rig.bounds.size.y : spec ? spec.size.y : 1.39f;
            frontAxle = spec ? spec.wheelbase * 0.5f : 1.2f;
        }
    }

    const float DoorFrom = 16f, DoorTo = 75f, DoorCut = 32f;       // degrees the camera stands to the left of the line behind the car: the driver's door is seen

    /// The player gets into this car or out of it; who = the object that carries his body. Who looks through his own eyes on foot and at the wheel keeps
    /// them all the way. In every other case the car is shown from outside, starting on the side where the camera is: so he is seen climbing, and the camera
    /// is never in the middle of the car. The next Follow() ends it.
    public void Climb(Transform who, ICar car, bool getsIn)
    {
        if (!who || !car.Alive()) return;
        Awake();
        bool was = FirstPerson, close = was || following && !onFoot && !climbs && view == CameraView.Bonnet, head = walkInHead && view == CameraView.Driver;
        float yaw = transform.eulerAngles.y, down = Mathf.DeltaAngle(0f, transform.eulerAngles.x); Transform to = head ? who : car.transform;
        climber = who; vehicle = car; into = getsIn; climbs = true;
        if (!following || target != to || onFoot != head) { Take(to, head); Settle(); }
        presents = false; aside = 0f; zoom = 0f; releaseTimer = 9f; homing = false; level = false; swing = 0f;
        if (head) { walkYaw = yaw; walkPitch = down; } else { orbitYaw = close || !placed ? DoorCut : Mathf.DeltaAngle(car.transform.eulerAngles.y, yaw); orbitPitch = 0f; }
        if (placed && head == close) StartBlend(head ? 0.35f : 0.8f, true); else blend = 1f;
        placed = true;
        Announce();
    }

    /// He sits, or he stands beside the car, and the camera is already with him.
    void Climbed()
    {
        bool outside = !onFoot; climbs = false; climber = null; vehicle = null; level = onFoot;
        if (outside && (view == CameraView.Near || view == CameraView.Far)) { StartBlend(view == CameraView.Far ? 1.1f : 0.7f, false); if (dragging == 0) looked.Home(true); }
        else if (outside) { blend = 1f; zoom = 0f; Settle(); }
        Announce();
    }

    bool watches; Vector3 watchAt; Quaternion watchTurn; float watchFov;

    /// A play is shown from a place beside it. To be called in every picture, before the camera moves. Nobody looks through his own eyes meanwhile.
    public void Watch(Vector3 pos, Quaternion rot, float fov)
    {
        watchAt = pos; watchTurn = rot; watchFov = fov;
        if (watches) return;
        watches = true; Announce();
    }

    /// Back to the player. glide: seconds for the way there, 0 = the picture cuts. fromHere: on foot he is seen from the same side as now.
    public void Unwatch(float glide = 0f, bool fromHere = false)
    {
        if (!watches) return;
        watches = false; if (fromHere && Following && onFoot && !InHead) walkYaw = transform.eulerAngles.y;
        if (Following) { zoom = 0f; Settle(); if (glide > 0f && !InHead) StartBlend(glide, true); else blend = 1f; }
        Announce();
    }

    /// The next Follow starts from this place and takes so long to get to the player: the way into a new place.
    public void Arrive(Vector3 pos, Quaternion rot, float seconds)
    {
        Release();
        transform.SetPositionAndRotation(pos, rot); arrive = seconds;
    }
    float arrive;

    /// Stop moving the camera, for a menu or a film. The next Follow glides back from wherever it is then.
    public void Release() { following = false; placed = true; Announce(); }

    /// The view in the car. Also valid while walking or in a menu: it counts from the next drive on.
    public void SetView(CameraView v)
    {
        if (v == view) return;
        bool wasInHead = InHead;
        view = v; Keep(CarKey, (int)v);
        if (Climbing) Climb(climber, vehicle, into); else if (Following && !onFoot) Switch(wasInHead);
    }

    /// The view on foot: true = through the person's eyes.
    public void SetWalkView(bool inHead)
    {
        if (inHead == walkInHead) return;
        bool wasInHead = InHead;
        walkInHead = inHead; Keep(WalkKey, inHead ? 1 : 0);
        if (Climbing) { Climb(climber, vehicle, into); return; }
        if (!Following || !onFoot) return;
        walkPitch = inHead ? eyeTilt : 12f;
        Switch(wasInHead);
    }

    /// The car from this side, 180 = from the front, while a page lies over the left half of the picture. beside: metres, for a screen of 2.25 to 1. Behind() ends it.
    public void Present(float yaw, float pitch, float beside)
    {
        if (!Following || onFoot || climbs) return;
        bool was = InHead; presents = true; if (InHead == was) StartBlend(1.3f, false); else blend = 1f;
        zoom = 0f; Settle(); Announce(); aside = beside * Mathf.Clamp(cam.aspect / 2.25f, 0.7f, 1.1f); orbitYaw = yaw; orbitPitch = pitch;
    }

    /// Turns the view back: behind the car, ahead from the driver's seat, behind the person.
    public void Behind()
    {
        if (!Following || climbs || dragging > 0) return;
        if (presents) { presents = false; aside = 0f; Switch(false); return; }
        if (!onFoot) { looked.Home(); return; }
        homing = true; homeYaw = target.eulerAngles.y;
    }

    static readonly string[] Names = { "asosiy", "uzoqdan", "salon ichidan", "kapotdan" };

    /// The camera button: every press changes the view, also a turned one, and the screen says which view it is.
    public void Button()
    {
        NextView();
        Toast.Say("Kamera: " + (Walks ? walkInHead ? "ko‘z bilan" : "orqadan" : Names[(int)view]));
    }

    /// Whose view the button changes: while he climbs it is the one that comes next.
    bool Walks => Climbing ? !into : onFoot;

    public void NextView()
    {
        if (Walks) SetWalkView(!walkInHead);
        else SetView((CameraView)(((int)view + 1) % 4));
    }

    void Switch(bool wasInHead)
    {
        if (InHead == wasInHead) StartBlend(0.16f, false); else blend = 1f;
        zoom = 0f; Settle();
        Announce();
    }

    void Keep(string key, int value)
    {
        if (!remember) return;
        PlayerPrefs.SetInt(key, value); PlayerPrefs.Save();
    }

    void Announce()
    {
        bool on = InHead;
        if (on == FirstPerson) return;
        FirstPerson = on;
        FirstPersonChanged?.Invoke(on);
    }

    /// Recoil: throws the view up and to the side, in degrees. It settles back by itself.
    public void Kick(float up, float right) { kickGoal += new Vector2(up, right); kickGoal.x = Mathf.Min(kickGoal.x, 9f); }

    /// Turns the view on foot by degrees, like a swipe but without its rules. Used by the aim help.
    public void Turn(float right, float down)
    {
        if (!onFoot) return;
        walkYaw = Mathf.Repeat(walkYaw + right, 360f); walkPitch = LimitPitch(walkPitch + down);
    }

    float LimitPitch(float p) => walkInHead ? Mathf.Clamp(p, -eyeWalkPitch, eyeWalkPitch)
        : Mathf.Clamp(p, Mathf.Lerp(walkMinPitch, aimMinPitch, aim), Mathf.Lerp(walkMaxPitch, aimMaxPitch, aim));

    // ---- called by CameraOrbitPad -------------------------------------------------
    public void BeginOrbit() { dragging++; }
    public void EndOrbit() { dragging = Mathf.Max(0, dragging - 1); releaseTimer = 0f; }

    public void Orbit(Vector2 screenDelta)
    {
        float k = degreesPerScreenHeight / Mathf.Max(1f, Screen.height);
        releaseTimer = 0f; homing = false; looked.Touch();
        if (onFoot)
        {
            k *= Mathf.Lerp(1f, aimSwipe, aim);
            walkYaw = Mathf.Repeat(walkYaw + screenDelta.x * k, 360f);
            walkPitch = LimitPitch(walkPitch - screenDelta.y * k);
            return;
        }
        orbitYaw += screenDelta.x * k; orbitPitch -= screenDelta.y * k;
        if (InHead) LimitHead(); else orbitYaw = Mathf.Repeat(orbitYaw + 180f, 360f) - 180f;
    }

    void LimitHead()
    {
        orbitYaw = Mathf.Clamp(orbitYaw, -eyeSide, eyeSide); orbitPitch = Mathf.Clamp(orbitPitch, -eyeUp, eyeDown);
    }

    /// Positive = move the camera further away (metres).
    public void Zoom(float metres) { if (!InHead) zoom = Mathf.Clamp(zoom + metres, minZoom, maxZoom); }

    // ------------------------------------------------------------------ every frame
    void LateUpdate() => Step(Time.deltaTime);

    /// One picture. Tests call it themselves.
    public void Step(float dt)
    {
        if (watches)
        {
            transform.SetPositionAndRotation(watchAt, watchTurn); cam.fieldOfView = watchFov; lastTarget = target ? target.position : lastTarget;
            if (cam.nearClipPlane != nearClip) cam.nearClipPlane = nearClip;
            See(null); return;
        }
        if (!following) { See(null); return; }
        if (!target) { following = false; See(null); Announce(); return; }
        MouseWheel();
        if (GameInput.CameraDown && !Game.Paused) Button();
        if ((target.position - lastTarget).sqrMagnitude > 15f * 15f) Settle();       // the target was moved to another place
        lastTarget = target.position;
        if (dragging == 0) releaseTimer += dt;

        aim = Mathf.MoveTowards(aim, onFoot && Aiming ? 1f : 0f, dt / Mathf.Max(0.02f, aimTime));
        kickGoal *= Mathf.Exp(-kickBack * dt); kick = Vector2.Lerp(kick, kickGoal, Ease(30f, dt));
        Pose p = onFoot ? (walkInHead ? climbs ? ClimbEyes(dt) : WalkEyes(dt) : Walk(dt)) : presents || climbs ? Chase(dt) : view == CameraView.Driver ? DriverEyes(dt) : view == CameraView.Bonnet ? Bonnet(dt) : Chase(dt);
        if (blend < 1f) p = Glide(p, dt);
        transform.SetPositionAndRotation(p.pos, p.rot);
        cam.fieldOfView = p.fov;
        float clip = Mathf.Min(nearClip, FirstPerson ? HeadClip : !onFoot && !presents && !climbs && view == CameraView.Bonnet ? BonnetClip : nearClip);
        if (cam.nearClipPlane != clip) cam.nearClipPlane = clip;
        See(!InHead ? null : climbs ? vehicle.Alive() ? vehicle.Rig : null : ride != null ? ride.Rig : null);
    }

    /// The car that is seen from inside.
    void See(CarRig rig)
    {
        if (seen == rig) return;
        if (seen) seen.SetInside(false);
        seen = rig;
        if (seen) seen.SetInside(true);
    }
    void OnDisable() => See(null);
    CarRig seen;

    /// From the old pose to the new one on an arc around the target, not through it, with the target in view on the way.
    Pose Glide(Pose to, float dt)
    {
        blend = Mathf.Min(1f, blend + dt / blendTime);
        float k = blend * blend * (3f - 2f * blend);
        Quaternion yaw = Quaternion.Euler(0f, target.eulerAngles.y, 0f);
        Vector3 centre = target.position, a = fromWorld ? fromPos - centre : yaw * fromPos, b = to.pos - centre;
        Quaternion r = fromWorld ? fromRot : yaw * fromRot;
        if (straight) return new Pose { pos = centre + Vector3.Lerp(a, b, k), rot = Quaternion.Slerp(r, to.rot, k), fov = Mathf.Lerp(fromFov, to.fov, k) };

        float angleA = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, turn = Mathf.DeltaAngle(angleA, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg);
        float reach = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, k), angle = (angleA + turn * k) * Mathf.Deg2Rad;
        Vector3 pos = Mathf.Abs(turn) < 25f ? centre + Vector3.Lerp(a, b, k)
            : centre + new Vector3(Mathf.Sin(angle) * reach, Mathf.Lerp(a.y, b.y, k), Mathf.Cos(angle) * reach);

        Quaternion rot = Quaternion.Slerp(r, to.rot, k);
        float watch = Mathf.Sin(k * Mathf.PI) * Mathf.Clamp01((Mathf.Abs(turn) - 25f) / 50f);
        if (watch > 0f) rot = Quaternion.Slerp(rot, Quaternion.LookRotation(centre + Vector3.up * lookHeight - pos, Vector3.up), watch);
        return new Pose { pos = pos, rot = rot, fov = Mathf.Lerp(fromFov, to.fov, k) };
    }

    static float Ease(float speed, float dt) => 1f - Mathf.Exp(-speed * dt);

    static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

    /// Forget all smoothing: used when the target is new or was moved.
    void Settle()
    {
        homing = false; looked.Reset(); backwards = 0f; dir = Flat(target.forward); slope = 0f; pivotY = target.position.y; pull = 0f; clear = 99f; knock = 0f; lunge = lungeSpeed = Vector3.zero;
        lastSpeed = ride != null ? ride.ForwardSpeed : 0f; lastTarget = target.position; orbitYaw = orbitPitch = 0f;
        bend = 0f; head = onFoot ? EyesFromFeet() : Vector3.zero;
        slowSpeed = ride != null ? ride.Body.GetPointVelocity(target.TransformPoint(DriverEye)) : Vector3.zero;
    }

    void StartBlend(float seconds, bool world)
    {
        blend = 0f; blendTime = Mathf.Max(0.05f, seconds); fromWorld = world; straight = InHead; fromFov = cam.fieldOfView;
        if (world) { fromPos = transform.position; fromRot = transform.rotation; return; }
        Quaternion back = Quaternion.Inverse(Quaternion.Euler(0f, target.eulerAngles.y, 0f));
        fromPos = back * (transform.position - target.position); fromRot = back * transform.rotation;
    }

    void ReturnOrbit(float dt)
    {
        if (presents) return;
        if (climbs) { ToTheDoor(dt); return; }
        Vector2 now = looked.Step(new Vector2(orbitYaw, orbitPitch), dragging > 0, ride != null ? ride.SpeedKmh : 0f, free, dt);
        orbitYaw = now.x; orbitPitch = now.y;
    }

    /// He climbs in or out: the camera comes round to the back left of the car, from where the driver's door and the road ahead are seen.
    void ToTheDoor(float dt)
    {
        orbitYaw = Mathf.Repeat(orbitYaw + 180f, 360f) - 180f;
        if (dragging > 0 || releaseTimer < 0.8f || orbitYaw >= DoorFrom && orbitYaw <= DoorTo) { swing = 0f; return; }
        float from = Mathf.DeltaAngle(DoorFrom, orbitYaw), to = Mathf.DeltaAngle(DoorTo, orbitYaw), goal = Mathf.Abs(from) < Mathf.Abs(to) ? DoorFrom : DoorTo;
        orbitYaw = goal + LookBack.Swing(Mathf.DeltaAngle(goal, orbitYaw), ref swing, 3.1f, dt);
    }

    Pose Chase(float dt)
    {
        float kmh = ride != null ? ride.SpeedKmh : 0f, speedK = Mathf.Clamp01(kmh / fovAtKmh), speed = kmh / 3.6f;
        Vector3 ahead = Flat(target.forward);

        // In a slide look partly where the car is going, not only where it points.
        Vector3 look = ahead;
        if (ride != null && ride.ForwardSpeed > 3f)
        {
            Vector3 way = Flat(ride.Body.linearVelocity);
            look = Vector3.Slerp(ahead, way, slideLook * Mathf.Clamp01((speed - 3f) / 6f) * Mathf.Clamp01(Vector3.Dot(ahead, way) * 2f));
        }
        dir = Vector3.Slerp(dir, look, Ease(yawSmooth, dt)).normalized;
        ReturnOrbit(dt);
        backwards = Mathf.Lerp(backwards, ride != null && ride.ForwardSpeed < -0.6f ? 1f : 0f, Ease(2.2f, dt));

        // Slope of the road, slowly: dive and squat of the body stay visible.
        slope = Mathf.Lerp(slope, Mathf.Asin(Mathf.Clamp(target.forward.y, -0.5f, 0.5f)) * Mathf.Rad2Deg, Ease(1.8f, dt));

        // The camera feels the pull: back when accelerating, closer when braking.
        if (dt > 0f && ride != null)
        {
            // Measured against a slow copy of the speed: the physics runs at 50 Hz, so a frame to frame difference would tremble.
            lastSpeed = Mathf.Lerp(lastSpeed, ride.ForwardSpeed, Ease(5f, dt));
            float a = Mathf.Clamp((ride.ForwardSpeed - lastSpeed) * 5f, -11f, 7f);
            pull = Mathf.Lerp(pull, a * 0.05f, Ease(4f, dt));
        }

        // Kerbs and bumps reach the camera softened.
        float y = target.position.y;
        pivotY = Mathf.Clamp(Mathf.Lerp(pivotY, y, Ease(13f, dt)), y - 0.3f, y + 0.3f);

        bool far = view == CameraView.Far && !climbs;
        float longer = (carLength - 4.5f) * 0.5f, taller = carHeight - 1.39f, huge = Mathf.Max(0f, taller - 0.6f);      // huge: a bus, look over its roof
        float back = (far ? farDistance : climbs ? distance * 0.84f : distance) + longer + taller * 0.9f + huge * 2.4f + zoom + extraDistanceAtTop * speedK + backwardsDistance * backwards + pull;
        float up = (far ? farHeight : height) + taller * 1.02f + huge * 1.1f + zoom * 0.25f + backwardsHeight * backwards, eye = lookHeight + taller * 0.7f;
        back = Mathf.Max(back, carLength * 0.5f + 1f);

        float rise = up - eye, radius = Mathf.Sqrt(back * back + rise * rise);
        float basePitch = Mathf.Atan2(rise, back) * Mathf.Rad2Deg;
        float pitch = Mathf.Clamp(basePitch + orbitPitch, minPitch, maxPitch);
        orbitPitch = pitch - basePitch;                       // the offset does not wind up past the limits

        Vector3 pivot = new Vector3(target.position.x, pivotY + eye, target.position.z);
        float orbit = Mathf.Clamp01(Mathf.Abs(orbitYaw) / 25f + Mathf.Abs(orbitPitch) / 15f);
        Quaternion rot = Quaternion.AngleAxis(orbitYaw, Vector3.up) * Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(pitch - slope * 0.75f * (1f - orbit), 0f, 0f);
        Vector3 outward = rot * Vector3.back;
        radius = KeepClear(pivot, outward, radius, dt);

        Vector3 pos = pivot + outward * radius;
        // Aim ahead of the car, fading out while looking around so the car stays in the middle.
        Vector3 flat = Flat(pivot - pos);
        Vector3 aim = pivot + (flat + Vector3.up * Mathf.Tan(slope * 0.75f * Mathf.Deg2Rad)) * (lookAhead * (1f - orbit));
        if (presents) aim += Vector3.Cross(flat, Vector3.up) * aside;
        return new Pose
        {
            pos = pos, rot = Quaternion.LookRotation(aim - pos, Vector3.up) * Shake(dt, kmh, 1f),
            fov = Mathf.Lerp(fovMin, fovMax, speedK * (0.6f + 0.4f * speedK))
        };
    }

    Vector3 DriverEye => ride != null && ride.Rig ? ride.Rig.driverEye : new Vector3(-0.36f, carHeight * 0.8f, 0f);

    /// A head keeps part of the roll of the car away. Not when the car lies on its side or roof.
    Quaternion Upright(float roll) => Quaternion.Slerp(Quaternion.LookRotation(target.forward, Vector3.up), target.rotation,
        Mathf.Lerp(roll, 1f, Mathf.InverseLerp(12f, 40f, Vector3.Angle(target.up, Vector3.up))));

    Pose DriverEyes(float dt)
    {
        float kmh = ride != null ? ride.SpeedKmh : 0f;
        ReturnOrbit(dt);                                     // eyes back on the road when driving
        LimitHead();

        Vector3 eyes = DriverEye;
        if (dt > 0f && ride != null)
        {
            // What pulls at the head, measured against a slow copy of the speed: the physics runs at 50 Hz, so the difference
            // from picture to picture would tremble.
            Vector3 v = ride.Body.GetPointVelocity(target.TransformPoint(eyes));
            slowSpeed = Vector3.Lerp(slowSpeed, v, Ease(7f, dt));
            Vector3 tug = Quaternion.Inverse(target.rotation) * (v - slowSpeed) * 7f;
            head = Vector3.Lerp(head, Vector3.ClampMagnitude(tug, 13f), Ease(9f, dt));
            bend = Mathf.Lerp(bend, ride.ForwardSpeed < -0.5f ? 0f : Mathf.Clamp(ride.SteerAngle * 0.3f, -9f, 9f), Ease(3.5f, dt));
        }
        float look = bend * headMove * (1f - Mathf.Clamp01(Mathf.Abs(orbitYaw) / 40f));
        Vector3 h = head * headMove;
        for (float left = Mathf.Min(dt, 0.1f); left > 0f; left -= 0.01f)
        {
            float d = Mathf.Min(left, 0.01f);
            lungeSpeed += (lunge * -190f - lungeSpeed * 14f) * d; lunge += lungeSpeed * d;
        }
        Quaternion turn = Quaternion.Euler(0f, orbitYaw + look, 0f);
        // The head turns on the neck, a hand behind the eyes, and lags behind the car like a weight on a spring.
        eyes += (turn * Vector3.forward - Vector3.forward) * NeckToEye - new Vector3(h.x * 0.0042f, h.y * 0.0030f, h.z * 0.0042f)
            + new Vector3(Mathf.Clamp(lunge.x, -0.10f, 0.10f), -0.35f * Mathf.Abs(lunge.z), Mathf.Clamp(lunge.z, -0.08f, 0.20f));
        Quaternion rot = Upright(0.6f) * turn * Quaternion.Euler(eyeTilt + orbitPitch - h.z * 0.10f + Mathf.Clamp(lunge.z, -0.05f, 0.2f) * 70f, 0f, -h.x * 0.14f - Mathf.Clamp(lunge.x, -0.1f, 0.1f) * 60f);
        return new Pose { pos = target.TransformPoint(eyes), rot = rot * Shake(dt, kmh, 0.45f), fov = eyeFov + 4f * Mathf.Clamp01(kmh / fovAtKmh) };
    }

    Pose Bonnet(float dt)
    {
        float kmh = ride != null ? ride.SpeedKmh : 0f;
        ReturnOrbit(dt);
        orbitPitch = Mathf.Clamp(orbitPitch, -25f, 30f); orbitYaw = Mathf.Clamp(orbitYaw, -130f, 130f);
        bool flatNose = carHeight > 1.8f;                     // van, bus: at the windscreen
        Vector3 local = flatNose ? new Vector3(0f, carHeight * 0.62f, carLength * 0.5f + 0.08f) : new Vector3(0f, carHeight * 0.80f, frontAxle + 0.05f);
        Quaternion rot = Upright(0.65f) * Quaternion.Euler(orbitPitch + 4.5f, orbitYaw, 0f);
        return new Pose { pos = target.TransformPoint(local), rot = rot * Shake(dt, kmh, 0.8f), fov = bonnetFov + 6f * Mathf.Clamp01(kmh / fovAtKmh) };
    }

    /// Where the eyes are, seen from the feet. Never far to the side, so they stay out of walls.
    Vector3 EyesFromFeet()
    {
        Vector3 d = eye ? eye.position - target.position : Vector3.up * eyeHeight;
        Vector2 side = Vector2.ClampMagnitude(new Vector2(d.x, d.z), 0.35f);
        return new Vector3(side.x, d.y, side.y);
    }

    /// The eyes exactly where his head is while he climbs in or out. Under the edge of the roof he ducks, or they would go through the metal. He looks where his
    /// body turns: down at the door from outside, ahead from the seat. A finger on the screen turns the head as always.
    Pose ClimbEyes(float dt)
    {
        Vector3 at = eye ? eye.position : target.position + Vector3.up * eyeHeight; float inside = 0f;
        if (dragging == 0 && releaseTimer > 0.8f) walkYaw = Mathf.LerpAngle(walkYaw, target.eulerAngles.y, Ease(8f, dt));
        Quaternion yaw = Quaternion.Euler(0f, walkYaw, 0f);
        if (vehicle.Alive() && vehicle.Rig)
        {
            var rig = vehicle.Rig; Vector3 l = vehicle.transform.InverseTransformPoint(at + yaw * Vector3.forward * NeckToEye);
            inside = Mathf.InverseLerp(rig.driverSeat.x - 0.60f, rig.driverSeat.x - 0.22f, l.x);
            at.y -= Mathf.Max(0f, l.y - Mathf.Lerp(Mathf.Max(1.72f, rig.bounds.max.y + 0.1f), rig.bounds.max.y - 0.18f, inside));
        }
        if (dragging == 0 && releaseTimer > 0.8f) walkPitch = Mathf.Lerp(walkPitch, Mathf.Lerp(26f, eyeTilt, inside), Ease(6f, dt));
        head = at - target.position;
        return new Pose { pos = at + yaw * Vector3.forward * NeckToEye, rot = yaw * Quaternion.Euler(walkPitch, 0f, 0f), fov = Mathf.Lerp(eyeWalkFov, eyeFov, inside) };
    }

    /// On foot with his own eyes: he looks over to this place as long as no finger turns the view. For the way to the door of a car.
    public void LookAt(Vector3 place, float dt)
    {
        if (!Following || !onFoot || !walkInHead || climbs || dragging > 0 || releaseTimer < 0.8f) return;
        Vector3 d = place - transform.position; float flat = new Vector2(d.x, d.z).magnitude;
        if (flat < 0.2f) return;
        walkYaw = Mathf.LerpAngle(walkYaw, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg, Ease(5f, dt));
        walkPitch = Mathf.Lerp(walkPitch, Mathf.Clamp(Mathf.Atan2(-d.y, flat) * Mathf.Rad2Deg, -15f, 28f), Ease(4f, dt));
    }

    Pose WalkEyes(float dt)
    {
        if (level)
        {
            walkPitch = Mathf.Lerp(walkPitch, eyeTilt, Ease(4f, dt));
            level = dragging == 0 && Mathf.Abs(walkPitch - eyeTilt) > 0.5f;
        }
        head = Vector3.Lerp(head, EyesFromFeet(), Ease(10f, dt));      // the steps of the walk, softened
        Quaternion yaw = Quaternion.Euler(0f, walkYaw, 0f);
        return new Pose { pos = target.position + head + yaw * Vector3.forward * NeckToEye, rot = yaw * Quaternion.Euler(walkPitch - kick.x, kick.y, 0f), fov = Mathf.Lerp(eyeWalkFov, eyeAimFov, Smooth(aim)) };
    }

    static float Smooth(float k) => k * k * (3f - 2f * k);

    Pose Walk(float dt)
    {
        float near = Smooth(aim);
        if (aim < 0.5f) walkPitch = Mathf.MoveTowards(walkPitch, Mathf.Clamp(walkPitch, walkMinPitch, walkMaxPitch), 90f * dt);     // the gun went down while looking far up
        if (homing) { walkYaw = Mathf.LerpAngle(walkYaw, homeYaw, Ease(8f, dt)); homing = Mathf.Abs(Mathf.DeltaAngle(walkYaw, homeYaw)) > 0.5f; }
        // When the view is not free it turns slowly the way the person walks, after a while without a swipe, but never when walking towards it.
        Vector2 stick = GameInput.Move;
        if (!free && dragging == 0 && releaseTimer > 1.2f && stick.sqrMagnitude > 0.1f && !Aiming)
            walkYaw = Mathf.Repeat(walkYaw + stick.x * 55f * Mathf.Clamp01(stick.y + 0.6f) * dt, 360f);

        float y = target.position.y;
        pivotY = Mathf.Clamp(Mathf.Lerp(pivotY, y, Ease(11f, dt)), y - 0.5f, y + 0.5f);
        Quaternion rot = Quaternion.Euler(walkPitch - kick.x, walkYaw + kick.y, 0f);
        float high = Mathf.Lerp(walkHeight, (eye ? EyesFromFeet().y : eyeHeight) - aimBelowEyes, near);
        Vector3 pivot = new Vector3(target.position.x, pivotY + high, target.position.z);
        pivot += rot * Vector3.right * (near > 0f ? SideClear(pivot, rot * Vector3.right, Mathf.Lerp(0.22f, aimSide, near)) : 0.22f);
        float want = Mathf.Max(1.2f, walkDistance + zoom * 0.6f) * (walkPitch < 0f ? Mathf.Lerp(1f, 0.55f, walkPitch / walkMinPitch) : 1f);
        want = Mathf.Lerp(want, aimDistance, near);
        Vector3 arm = rot * Vector3.back * want;
        lift = Mathf.Lerp(lift, near > 0f ? 0f : OverTheRoof(pivot + arm), Ease(9f, dt));
        if (lift > 0.005f) { arm += Vector3.up * lift; want = arm.magnitude; rot = Quaternion.LookRotation(-arm, Vector3.up); }
        float radius = KeepClear(pivot, arm / want, want, dt);
        return new Pose { pos = pivot + arm / want * radius, rot = rot, fov = Mathf.Lerp(walkFov, aimFov, near) };
    }

    /// Cars are no walls for the camera, and it must not go into them either: it rises over the roof of a car that stands or only rolls. Returns how far, m.
    /// It begins to rise a step before the car, so that nothing jumps. A bus is too high for that, and a car that drives past is gone in a moment (CameraClear).
    static float OverTheRoof(Vector3 at)
    {
        const float Around = 0.2f, Before = 0.8f, Above = 0.35f;
        float most = 0f; var all = CarRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; if (!c.Alive() || !c.Rig) continue;
            var t = c.transform; if ((t.position - at).sqrMagnitude > 49f || Mathf.Abs(c.ForwardSpeed) > 2f) continue;
            var b = c.Rig.bounds; Vector3 l = t.InverseTransformPoint(at) - b.center; float need = b.extents.y + Above - l.y;
            if (b.max.y > 2.5f || need <= 0f || l.y < -b.extents.y - 0.5f) continue;
            Vector2 off = new Vector2(Mathf.Max(0f, Mathf.Abs(l.x) - b.extents.x - Around), Mathf.Max(0f, Mathf.Abs(l.z) - b.extents.z - Around));
            most = Mathf.Max(most, need * Smooth(Mathf.Clamp01(1f - off.magnitude / Before)));
        }
        return most;
    }

    /// How far the camera may go over the shoulder when there is a wall on that side.
    float SideClear(Vector3 from, Vector3 side, float want)
    {
        const float round = 0.17f;
        int n = Physics.SphereCastNonAlloc(from, round, side, hits, want, Layers.CameraMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < n; i++) if (hits[i].distance > 0f && hits[i].distance < want) want = hits[i].distance;
        return want;
    }

    /// Distance at which the camera does not touch a wall or the ground: in at once, out slowly.
    float KeepClear(Vector3 pivot, Vector3 outward, float want, float dt)
    {
        int n = Physics.SphereCastNonAlloc(pivot, Mathf.Lerp(collisionRadius, 0.17f, onFoot ? aim : 0f), outward, hits, want, Layers.CameraMask, QueryTriggerInteraction.Ignore);
        float free = want;
        for (int i = 0; i < n; i++) if (hits[i].distance > 0f && hits[i].distance < free) free = hits[i].distance;
        clear = free < clear ? free : Mathf.Min(free, clear + dt * 5f);
        return Mathf.Max(onFoot ? Mathf.Lerp(0.6f, 0.12f, aim) : 1.2f, clear);
    }

    // ------------------------------------------------------------------ shake
    void Hit(CarImpact i)
    {
        knock = Mathf.Clamp(knock + (i.speed - 1f) * 0.12f, 0f, 1.5f);
        // The car stops, the head does not: towards what was hit, into the belt or the airbag, and back.
        if (i.speed < 3f || !target) return;
        Vector3 to = Quaternion.Inverse(target.rotation) * (Vector3.Dot(i.normal, target.position - i.point) < 0f ? i.normal : -i.normal);
        lungeSpeed = Vector3.ClampMagnitude(lungeSpeed + to * Mathf.Min(1.6f, (i.speed - 3f) * 0.16f), 3.6f);
    }

    /// Small and never in the way: a tremble at high speed, rough ground, and a jolt when the car hits something.
    Quaternion Shake(float dt, float kmh, float amount)
    {
        knock = Mathf.Lerp(knock, 0f, Ease(5.5f, dt));
        if (shake <= 0f || ride == null) return Quaternion.identity;
        float rough = 0f;
        for (int i = 0; i < ride.WheelCount; i++) { var w = ride.GetWheel(i); if (w.grounded) rough = Mathf.Max(rough, Surfaces.Bumps(w.surface)); }
        float fast = Mathf.Clamp01((kmh - 85f) / 90f);
        float a = fast * fast * 0.10f + Mathf.Max(0f, rough - 0.0025f) * 13f * Mathf.Clamp01(kmh / 45f) + knock * 1.3f;
        a *= shake * amount;
        if (a < 0.001f) return Quaternion.identity;
        float t = Time.time * (knock > 0.1f ? 17f : 10f);
        return Quaternion.Euler((Mathf.PerlinNoise(t, 0.3f) - 0.5f) * 2f * a, (Mathf.PerlinNoise(0.7f, t) - 0.5f) * 1.4f * a, (Mathf.PerlinNoise(t, t * 0.6f) - 0.5f) * 1.2f * a);
    }

    // ------------------------------------------------------------------ input helpers
    void MouseWheel()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        if (m == null) return;
        float wheel = m.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f) Zoom(-Mathf.Sign(wheel) * 0.5f);
#endif
    }

    /// Adds the invisible swipe area behind the touch buttons when the HUD does not bring its own.
    void EnsureOrbitPad()
    {
        var existing = FindAnyObjectByType<CameraOrbitPad>();
        if (existing) { if (!existing.chaseCamera) existing.chaseCamera = this; return; }
        var canvas = FindAnyObjectByType<Canvas>();
        if (!canvas) return;

        var go = new GameObject("CameraOrbitPad", typeof(RectTransform));
        var rt = (RectTransform)go.transform;
        rt.SetParent(canvas.transform, false);
        rt.SetAsFirstSibling();                       // behind every button
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.AddComponent<UnityEngine.UI.Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        img.raycastTarget = true;
        go.AddComponent<CameraOrbitPad>().chaseCamera = this;
    }
}
