using UnityEngine;

/// Third-person follow camera: smooth yaw, no positional lag, FOV and distance grow with speed.
[RequireComponent(typeof(Camera))]
public class ChaseCamera : MonoBehaviour
{
    public CarController car;
    public float distance = 5.4f;
    public float height = 1.75f;
    public float lookHeight = 0.95f;
    public float yawSmooth = 5f;
    public float fovMin = 58f, fovMax = 72f, fovAtKmh = 150f;
    public float extraDistanceAtTop = 1.2f;

    Camera cam;
    Vector3 dir;

    void Awake()
    {
        cam = GetComponent<Camera>();
    }

    void Start()
    {
        if (car) dir = Flat(car.transform.forward);
    }

    static Vector3 Flat(Vector3 v)
    {
        v.y = 0f;
        return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward;
    }

    void LateUpdate()
    {
        if (!car) return;
        float dt = Time.deltaTime;
        Transform t = car.transform;

        Vector3 want = Flat(t.forward);
        // When reversing, keep looking the way the car faces (no spinning camera).
        dir = Vector3.Slerp(dir, want, 1f - Mathf.Exp(-yawSmooth * dt)).normalized;

        float k = Mathf.Clamp01(car.SpeedKmh / fovAtKmh);
        float d = distance + extraDistanceAtTop * k;
        Vector3 pos = t.position - dir * d + Vector3.up * height;
        transform.position = pos;
        transform.LookAt(t.position + Vector3.up * lookHeight);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, Mathf.Lerp(fovMin, fovMax, k), 1f - Mathf.Exp(-3f * dt));
    }
}
