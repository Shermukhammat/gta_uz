using UnityEngine;

/// Walks slowly around the chosen car in the start menu. The player can turn it with a finger.
public class MenuCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 6.4f, height = 1.25f, lookHeight = 0.62f, fov = 36f;
    public float speed = 3.2f;                // degrees per second
    public float angle = 215f;                // around the car, 180 = looking at its nose
    public float aside = 1.6f;                // metres the car moves to the right of the picture
    float shownAside, shownDistance;
    Camera cam;

    void OnEnable() { cam = GetComponent<Camera>(); shownAside = aside; shownDistance = distance; }

    public void Turn(float degrees) => angle += degrees;

    void LateUpdate()
    {
        if (!target) return;
        float dt = Time.unscaledDeltaTime, k = 1f - Mathf.Exp(-6f * dt);
        angle += speed * dt;
        shownAside = Mathf.Lerp(shownAside, aside, k);
        shownDistance = Mathf.Lerp(shownDistance, distance, k);
        var around = Quaternion.Euler(0f, target.eulerAngles.y + angle, 0f);
        Vector3 from = target.position + around * new Vector3(0f, height, -shownDistance);
        if (Physics.Raycast(from + Vector3.up * 2f, Vector3.down, out var hit, 4f, 1 << Layers.Ground)) from.y = Mathf.Max(from.y, hit.point.y + 0.5f);
        Vector3 at = target.position + Vector3.up * lookHeight;
        Vector3 right = Vector3.Cross(Vector3.up, at - from).normalized;
        transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - right * shownAside - from));
        if (cam) cam.fieldOfView = fov;
    }
}
