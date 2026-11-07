using UnityEngine;

/// Third-person follow camera.
/// - Follows behind the car with smooth yaw, no positional lag; FOV and distance grow with speed.
/// - Orbit: swipe on empty screen (CameraOrbitPad) or mouse-drag in the editor to look around the car.
///   After release it waits a moment, then glides back behind the car.
/// - Pinch (or mouse wheel) zooms between minDistance and maxDistance.
/// - A sphere cast keeps the camera out of the ground and walls.
[RequireComponent(typeof(Camera))]
public class ChaseCamera : MonoBehaviour
{
    public CarController car;

    [Header("Follow")]
    public float distance = 3.9f;
    public float height = 1.45f;
    public float lookHeight = 0.95f;
    [Tooltip("Aim this far in front of the car, so the car sits low in the frame (Forza-style).")]
    public float lookAhead = 3.5f;
    public float yawSmooth = 5f;
    public float fovMin = 56f, fovMax = 68f, fovAtKmh = 150f;
    public float extraDistanceAtTop = 1.2f;

    [Header("Orbit (swipe)")]
    public float degreesPerScreenHeight = 220f;   // swipe the full screen height = 220 degrees
    public float minPitch = -5f, maxPitch = 40f;  // total camera pitch limits
    public float returnDelay = 1.5f;              // at standstill
    public float returnDelayAtSpeed = 0.5f;       // at fovAtKmh and above
    public float returnSmooth = 2.5f;

    [Header("Zoom (pinch / wheel)")]
    public float minDistance = 3f, maxDistance = 9f;

    [Header("Collision")]
    public float collisionRadius = 0.25f;
    public LayerMask collisionMask = ~(1 << 2);   // everything except "Ignore Raycast" (the car lives there)
    public bool logCollisions = true;
    float nextLog;

    Camera cam;
    Rigidbody carBody;
    Vector3 dir;
    float orbitYaw, orbitPitch;
    float userDistance;
    float releaseTimer;
    int dragging;
    readonly RaycastHit[] hits = new RaycastHit[8];

    void Awake()
    {
        cam = GetComponent<Camera>();
        userDistance = distance;
    }

    void Start()
    {
        if (car)
        {
            dir = Flat(car.transform.forward);
            carBody = car.GetComponent<Rigidbody>();
            // Car on "Ignore Raycast" so the camera's collision check never hits the car itself.
            foreach (var tr in car.GetComponentsInChildren<Transform>(true)) tr.gameObject.layer = 2;
        }
        EnsureOrbitPad();
    }

    /// Adds the invisible swipe area behind the touch buttons if the scene doesn't have one yet,
    /// so the orbit camera works without re-running Prototype > Setup All.
    void EnsureOrbitPad()
    {
        var existing = FindAnyObjectByType<CameraOrbitPad>();
        if (existing) { if (!existing.chaseCamera) existing.chaseCamera = this; return; }

        var canvas = FindAnyObjectByType<Canvas>();
        if (!canvas) { Debug.LogWarning("[Camera] no Canvas found, swipe orbit disabled"); return; }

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
        Debug.Log("[Camera] swipe orbit pad added at runtime");
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }

    // ---- called by CameraOrbitPad -------------------------------------------------
    public void BeginOrbit() { dragging++; }
    public void EndOrbit() { dragging = Mathf.Max(0, dragging - 1); releaseTimer = 0f; }

    public void Orbit(Vector2 screenDelta)
    {
        float k = degreesPerScreenHeight / Mathf.Max(1f, Screen.height);
        orbitYaw = Mathf.Repeat(orbitYaw + screenDelta.x * k + 180f, 360f) - 180f;
        orbitPitch -= screenDelta.y * k;
        releaseTimer = 0f;
    }

    /// Positive = move camera further away (metres).
    public void Zoom(float metres)
    {
        userDistance = Mathf.Clamp(userDistance + metres, minDistance, maxDistance);
    }

    void EditorMouseInput()
    {
#if ENABLE_INPUT_SYSTEM
        var m = UnityEngine.InputSystem.Mouse.current;
        if (m == null) return;
        float wheel = m.scroll.ReadValue().y;
        if (Mathf.Abs(wheel) > 0.01f) Zoom(-Mathf.Sign(wheel) * 0.5f);
#endif
    }

    void LateUpdate()
    {
        if (!car) return;
        float dt = Time.deltaTime;
        Transform t = car.transform;
        EditorMouseInput();

        // Follow direction behind the car.
        dir = Vector3.Slerp(dir, Flat(t.forward), 1f - Mathf.Exp(-yawSmooth * dt)).normalized;

        float speedK = Mathf.Clamp01(car.SpeedKmh / fovAtKmh);

        // Return behind the car after the finger is released.
        if (dragging == 0)
        {
            releaseTimer += dt;
            if (releaseTimer > Mathf.Lerp(returnDelay, returnDelayAtSpeed, speedK))
            {
                float a = 1f - Mathf.Exp(-returnSmooth * dt);
                orbitYaw = Mathf.LerpAngle(orbitYaw, 0f, a);
                orbitPitch = Mathf.Lerp(orbitPitch, 0f, a);
            }
        }

        // Spherical placement around a pivot above the car.
        float d = userDistance + extraDistanceAtTop * speedK;
        float rise = height - lookHeight;
        float radius = Mathf.Sqrt(d * d + rise * rise);
        float basePitch = Mathf.Atan2(rise, d) * Mathf.Rad2Deg;
        float pitch = Mathf.Clamp(basePitch + orbitPitch, minPitch, maxPitch);
        orbitPitch = pitch - basePitch;   // don't let the offset wind up past the limits

        Vector3 pivot = t.position + Vector3.up * lookHeight;
        // Yaw around world up, then pitch around the camera's own right axis.
        Quaternion rot = Quaternion.AngleAxis(orbitYaw, Vector3.up) * Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f);
        Vector3 back = rot * Vector3.back;

        radius = CollisionDistance(pivot, back, radius);
        transform.position = pivot + back * radius;
        // Aim ahead of the car (along the view direction), fading out while orbiting so the car stays centred.
        float orbitAmount = Mathf.Clamp01(Mathf.Abs(orbitYaw) / 25f + Mathf.Abs(orbitPitch) / 15f);
        Vector3 viewFlat = Flat(pivot - transform.position);
        Vector3 aim = pivot + viewFlat * (lookAhead * (1f - orbitAmount));
        transform.rotation = Quaternion.LookRotation(aim - transform.position, Vector3.up);

        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Mathf.Lerp(fovMin, fovMax, speedK), 1f - Mathf.Exp(-3f * dt));
    }

    float CollisionDistance(Vector3 pivot, Vector3 dirOut, float maxDist)
    {
        int n = Physics.SphereCastNonAlloc(pivot, collisionRadius, dirOut, hits, maxDist, collisionMask, QueryTriggerInteraction.Ignore);
        float best = maxDist;
        for (int i = 0; i < n; i++)
        {
            var c = hits[i].collider;
            if (carBody && c.attachedRigidbody == carBody) continue;   // ignore the car itself
            if (hits[i].distance <= 0f) continue;                      // started inside: ignore
            if (hits[i].distance < best)
            {
                best = hits[i].distance;
                if (logCollisions && Time.unscaledTime > nextLog)
                {
                    nextLog = Time.unscaledTime + 1f;
                    Debug.Log($"[Camera] pulled in to {best:F2} m by '{c.name}' (layer {LayerMask.LayerToName(c.gameObject.layer)})");
                }
            }
        }
        return Mathf.Max(1.2f, best);
    }
}
