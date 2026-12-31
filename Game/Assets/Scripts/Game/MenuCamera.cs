using UnityEngine;

/// Walks slowly around the chosen car in the start menu. The player can turn it with a finger.
/// Before a post, a tree or a wall would come between the two it turns back. A finger may bring it there: then it goes in front of the thing.
public class MenuCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 6.4f, height = 1.25f, lookHeight = 0.62f, fov = 36f;
    public float half = 2f;                   // half the length of what stands there
    public float speed = 3.2f;                // degrees per second
    public float angle = 215f;                // around the car, 180 = looking at its nose
    public float aside = 1.6f;                // metres the car moves to the right of the picture
    const int InTheWay = 1 << Layers.Building | 1 << Layers.Prop;
    const float Ahead = 9f, Nearest = 2.6f, Thin = 0.15f;      // degrees it looks ahead, metres from the car, no pole slips between two rays
    float shownAside, shownDistance, pace;    // pace = degrees per second now: it slows down before it turns back
    int way = 1;
    Transform seen; Vector3 seenAt;
    Camera cam;

    void OnEnable() { cam = GetComponent<Camera>(); shownAside = aside; shownDistance = distance; seen = null; }

    public void Turn(float degrees) => angle += degrees;

    void LateUpdate() => Step(Time.unscaledDeltaTime);

    public void Step(float dt)
    {
        if (!target) return;
        if (target != seen || (target.position - seenAt).sqrMagnitude > 0.5f) LookAround();
        if (speed != 0f && !Free(angle + way * Ahead) && Free(angle - way * Ahead)) way = -way;
        pace = Mathf.MoveTowards(pace, way * speed, 4f * dt);
        angle += pace * dt;
        float k = 1f - Mathf.Exp(-6f * dt), room = Room(angle);
        shownAside = Mathf.Lerp(shownAside, aside, k);
        shownDistance = shownDistance <= 0f ? room : Mathf.Lerp(shownDistance, room, room < shownDistance ? 1f - Mathf.Exp(-14f * dt) : k);
        var around = Quaternion.Euler(0f, target.eulerAngles.y + angle, 0f);
        Vector3 from = target.position + around * new Vector3(0f, height, -shownDistance);
        if (Physics.Raycast(from + Vector3.up * 2f, Vector3.down, out var hit, 4f, 1 << Layers.Ground)) from.y = Mathf.Max(from.y, hit.point.y + 0.5f);
        Vector3 at = target.position + Vector3.up * lookHeight;
        Vector3 right = Vector3.Cross(Vector3.up, at - from).normalized;
        transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - right * shownAside - from));
        if (cam) cam.fieldOfView = fov;
    }

    /// A new car or a new place: the free side nearest to where it stands now, else the one with the most room.
    void LookAround()
    {
        seen = target; seenAt = target.position;
        float best = angle, most = 0f;
        for (int i = 0; i <= 72; i++)
        {
            float a = angle + (i + 1) / 2 * (i % 2 == 0 ? -5f : 5f), room = Room(a);
            if (room > most + 0.05f) { most = room; best = a; }
            if (Free(a) && Free(a - Ahead) && Free(a + Ahead)) { best = a; break; }
        }
        angle = best;
    }

    bool Free(float a) => Room(a) > distance - 0.05f;

    /// How far from the car it can stand at this angle with nothing between them.
    float Room(float a)
    {
        Vector3 from = target.position + Quaternion.Euler(0f, target.eulerAngles.y + a, 0f) * new Vector3(0f, height, -distance), along = target.forward; float room = distance;
        for (int i = -2; i <= 2; i++)
        {
            Vector3 p = target.position + along * (half * 0.5f * i) + Vector3.up * 0.8f, d = from - p; float l = d.magnitude;
            if (Physics.SphereCast(p, Thin, d, out var hit, l, InTheWay, QueryTriggerInteraction.Ignore)) room = Mathf.Min(room, distance * hit.distance / l - 0.35f);
        }
        return Mathf.Max(room, Nearest);
    }
}
