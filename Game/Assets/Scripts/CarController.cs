using UnityEngine;

/// Arcade-leaning but physical car: WheelCollider suspension, front-wheel drive,
/// speed-sensitive steering, anti-roll bars, downforce, simple traction control.
[RequireComponent(typeof(Rigidbody))]
public class CarController : MonoBehaviour
{
    [System.Serializable]
    public class Axle
    {
        public WheelCollider left, right;
        public Transform leftVisual, rightVisual;
        public bool motor, steering;
        [Range(0f, 1f)] public float brakeShare = 0.5f;
        public float antiRoll = 6000f;
    }

    [Header("Wheels")]
    public Axle front = new Axle { motor = true, steering = true, brakeShare = 0.62f };
    public Axle rear = new Axle { brakeShare = 0.38f };

    [Header("Engine (Nexia 1.5, ~85 hp)")]
    public float maxMotorTorque = 1700f;     // total at the driven wheels, low speed
    public float topSpeedKmh = 170f;
    public float reverseTopKmh = 30f;
    public float engineBrakeTorque = 90f;

    [Header("Brakes")]
    public float brakeTorque = 3400f;

    [Header("Steering")]
    public float maxSteerLow = 34f;
    public float maxSteerHigh = 7f;
    public float steerFadeKmh = 120f;
    public float steerSpeed = 2.6f;           // input units per second (buttons are digital)
    public float steerReturn = 4.5f;

    [Header("Body")]
    public Vector3 centerOfMass = new Vector3(0f, 0.38f, 0.12f);
    public float downforce = 1.2f;            // N per (m/s)^2

    [Header("Handbrake (drift)")]
    public float handbrakeTorque = 5000f;
    [Range(0.2f, 1f)] public float handbrakeRearGrip = 0.45f;   // rear sideways grip while pulled

    [Header("Touch input (set by PrototypeBuilder / HudStyle)")]
    public TouchButton gasButton, brakeButton, leftButton, rightButton, handbrakeButton;

    public float SpeedKmh { get; private set; }
    public float ForwardSpeed { get; private set; }
    public bool HandbrakeOn { get; private set; }
    float rearSideStiffness = -1f;

    Rigidbody rb;
    float steer;
    float flippedTime;
    Quaternion offFL, offFR, offRL, offRR;
    Vector3 startPos;
    Quaternion startRot;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMass;
        if (!GetComponent<CarContactShadow>()) gameObject.AddComponent<CarContactShadow>();
        startPos = transform.position;
        startRot = transform.rotation;

        foreach (var wc in GetComponentsInChildren<WheelCollider>())
            wc.ConfigureVehicleSubsteps(5f, 12, 15);

        offFL = VisualOffset(front.left, front.leftVisual);
        offFR = VisualOffset(front.right, front.rightVisual);
        offRL = VisualOffset(rear.left, rear.leftVisual);
        offRR = VisualOffset(rear.right, rear.rightVisual);
    }

    static Quaternion VisualOffset(WheelCollider wc, Transform vis)
    {
        if (!wc || !vis) return Quaternion.identity;
        wc.GetWorldPose(out _, out var q);
        return Quaternion.Inverse(q) * vis.rotation;
    }

    void ReadInput(out float gas, out float brake, out float steerTarget)
    {
        HandbrakeOn = handbrakeButton && handbrakeButton.IsPressed;
#if ENABLE_INPUT_SYSTEM
        var kb = UnityEngine.InputSystem.Keyboard.current;
        if (kb != null && kb.spaceKey.isPressed) HandbrakeOn = true;
#endif
        gas = gasButton && gasButton.IsPressed ? 1f : 0f;
        brake = brakeButton && brakeButton.IsPressed ? 1f : 0f;
        steerTarget = 0f;
        if (leftButton && leftButton.IsPressed) steerTarget -= 1f;
        if (rightButton && rightButton.IsPressed) steerTarget += 1f;

#if ENABLE_INPUT_SYSTEM
        var k = UnityEngine.InputSystem.Keyboard.current;
        if (k != null)
        {
            if (k.wKey.isPressed || k.upArrowKey.isPressed) gas = 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) brake = 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) steerTarget -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) steerTarget += 1f;
            if (k.rKey.wasPressedThisFrame) ResetCar();
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        gas = Mathf.Max(gas, Input.GetAxisRaw("Vertical") > 0.1f ? 1f : 0f);
        brake = Mathf.Max(brake, Input.GetAxisRaw("Vertical") < -0.1f ? 1f : 0f);
        steerTarget += Input.GetAxisRaw("Horizontal");
#endif
        steerTarget = Mathf.Clamp(steerTarget, -1f, 1f);
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        ForwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward);
        SpeedKmh = rb.linearVelocity.magnitude * 3.6f;
        float fwdKmh = ForwardSpeed * 3.6f;

        ReadInput(out float gasIn, out float brakeIn, out float steerTarget);

        // Gas / brake / reverse logic like a simple automatic.
        float drive = 0f, brake = 0f;
        if (gasIn > 0f && brakeIn > 0f) brake = 1f;
        else if (gasIn > 0f) { if (ForwardSpeed < -0.6f) brake = 1f; else drive = 1f; }
        else if (brakeIn > 0f) { if (ForwardSpeed > 0.6f) brake = 1f; else drive = -1f; }

        float torque = 0f;
        if (drive > 0f)
            torque = maxMotorTorque * Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, fwdKmh) / topSpeedKmh, 1.7f));
        else if (drive < 0f)
            torque = -maxMotorTorque * 0.55f * Mathf.Clamp01(1f - Mathf.Abs(fwdKmh) / reverseTopKmh);

        // Simple traction control on the driven (front) wheels.
        float slip = Mathf.Max(ForwardSlip(front.left), ForwardSlip(front.right));
        if (slip > 0.45f) torque *= Mathf.Clamp01(1f - (slip - 0.45f) * 2.5f);

        // Steering: smooth the digital buttons, and reduce lock at speed.
        float rate = (steerTarget == 0f || Mathf.Sign(steerTarget) != Mathf.Sign(steer)) ? steerReturn : steerSpeed;
        steer = Mathf.MoveTowards(steer, steerTarget, rate * dt);
        float maxSteer = Mathf.Lerp(maxSteerLow, maxSteerHigh, Mathf.Clamp01(SpeedKmh / steerFadeKmh));
        float steerAngle = steer * maxSteer;

        ApplyAxle(front, torque, brake, steerAngle, drive == 0f && brake == 0f);
        ApplyAxle(rear, torque, brake, steerAngle, drive == 0f && brake == 0f);
        ApplyHandbrake();

        AntiRoll(front);
        AntiRoll(rear);

        rb.AddForce(-transform.up * downforce * rb.linearVelocity.sqrMagnitude);

        // Auto-reset if the car stays on its roof / side.
        if (Vector3.Dot(transform.up, Vector3.up) < 0.3f && SpeedKmh < 5f)
        {
            flippedTime += dt;
            if (flippedTime > 2.5f) ResetCar();
        }
        else flippedTime = 0f;
    }

    static float ForwardSlip(WheelCollider wc) =>
        wc && wc.GetGroundHit(out var hit) ? Mathf.Abs(hit.forwardSlip) : 0f;

    void ApplyAxle(Axle a, float torque, float brake, float steerAngle, bool coasting)
    {
        foreach (var wc in new[] { a.left, a.right })
        {
            if (!wc) continue;
            wc.motorTorque = a.motor ? torque * 0.5f : 0f;
            float bt = brake * brakeTorque * a.brakeShare;
            if (coasting && a.motor) bt += engineBrakeTorque;
            wc.brakeTorque = bt;
            if (a.steering) wc.steerAngle = steerAngle;
        }
    }

    /// Locks the rear wheels and lowers their side grip so the tail slides out.
    void ApplyHandbrake()
    {
        if (!rear.left || !rear.right) return;
        if (rearSideStiffness < 0f) rearSideStiffness = rear.left.sidewaysFriction.stiffness;
        float target = HandbrakeOn ? rearSideStiffness * handbrakeRearGrip : rearSideStiffness;
        foreach (var wc in new[] { rear.left, rear.right })
        {
            var f = wc.sidewaysFriction;
            f.stiffness = Mathf.MoveTowards(f.stiffness, target, Time.fixedDeltaTime * 4f);
            wc.sidewaysFriction = f;
            if (HandbrakeOn) wc.brakeTorque += handbrakeTorque;
        }
    }

    void AntiRoll(Axle a)
    {
        if (!a.left || !a.right) return;
        float travelL = 1f, travelR = 1f;
        bool gl = a.left.GetGroundHit(out var hl);
        bool gr = a.right.GetGroundHit(out var hr);
        if (gl) travelL = (-a.left.transform.InverseTransformPoint(hl.point).y - a.left.radius) / a.left.suspensionDistance;
        if (gr) travelR = (-a.right.transform.InverseTransformPoint(hr.point).y - a.right.radius) / a.right.suspensionDistance;
        float force = (travelL - travelR) * a.antiRoll;
        if (gl) rb.AddForceAtPosition(a.left.transform.up * -force, a.left.transform.position);
        if (gr) rb.AddForceAtPosition(a.right.transform.up * force, a.right.transform.position);
    }

    void LateUpdate()
    {
        SyncVisual(front.left, front.leftVisual, offFL);
        SyncVisual(front.right, front.rightVisual, offFR);
        SyncVisual(rear.left, rear.leftVisual, offRL);
        SyncVisual(rear.right, rear.rightVisual, offRR);
    }

    static void SyncVisual(WheelCollider wc, Transform vis, Quaternion offset)
    {
        if (!wc || !vis) return;
        wc.GetWorldPose(out var p, out var q);
        vis.SetPositionAndRotation(p, q * offset);
    }

    public void ResetCar()
    {
        Vector3 pos = transform.position;
        if (pos.y < -20f || (pos - startPos).sqrMagnitude > 480f * 480f) pos = startPos;
        Vector3 fwd = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (fwd.sqrMagnitude < 0.01f) fwd = startRot * Vector3.forward;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        transform.SetPositionAndRotation(new Vector3(pos.x, Mathf.Max(pos.y, 0f) + 1.2f, pos.z),
                                         Quaternion.LookRotation(fwd, Vector3.up));
        steer = 0f;
        flippedTime = 0f;
    }
}
