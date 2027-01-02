using UnityEngine;

/// Puts the hands of a person on real things after the animation of the frame: door handle, steering wheel.
/// Two bone arms, solved directly. Costs nothing while no hand holds anything.
[DefaultExecutionOrder(120)]
public class HandReach : MonoBehaviour
{
    struct Arm
    {
        public Transform on; public Vector3 at;            // what it holds, point in that thing's space
        public float weight, goal, rate;                   // 0 = free, 1 = holds it
        public Vector3 last;                               // where the hand was when it changed its hold
        public float change, changeRate;                   // 0..1 from the last place to the new one
    }

    Person person;
    readonly Arm[] arms = new Arm[2];                      // left, right
    Transform wheel; Quaternion wheelRest; float wheelRadius, roll, lastRoll;

    public static HandReach Of(Person p)
    {
        var h = p.GetComponent<HandReach>();
        if (!h) h = p.gameObject.AddComponent<HandReach>();
        h.person = p;
        return h;
    }

    void Awake() { if (!person) person = GetComponent<Person>(); }

    /// The hand goes to this point and stays on it, also when the thing moves.
    public void Hold(int hand, Transform thing, Vector3 localPoint, float seconds = 0.14f)
    {
        ref var a = ref arms[hand];
        if (a.on == thing && a.at == localPoint && a.goal == 1f) return;
        if (a.weight > 0.02f && a.on) { a.last = Place(hand); a.change = 0f; a.changeRate = 1f / Mathf.Max(0.02f, seconds); }
        else a.change = 1f;
        a.on = thing; a.at = localPoint; a.goal = 1f; a.rate = 1f / Mathf.Max(0.02f, seconds);
        enabled = true;
    }

    /// Back to the animation.
    public void Let(int hand, float seconds = 0.18f)
    {
        ref var a = ref arms[hand];
        a.goal = 0f; a.rate = 1f / Mathf.Max(0.02f, seconds);
        if (hand == 0 && wheel) wheel = null;
    }

    public void LetAll(float seconds = 0.15f) { wheel = null; Let(0, seconds); Let(1, seconds); }

    /// Both hands on the steering wheel. They turn with it as far as arms can.
    public void Drive(Transform steeringWheel, float seconds = 0.2f)
    {
        if (!steeringWheel) return;
        wheel = steeringWheel; wheelRest = wheel.localRotation; roll = lastRoll = 0f;
        wheelRadius = 0.18f;
        var f = wheel.GetComponentInChildren<MeshFilter>(true);
        if (f && f.sharedMesh)
        {
            Vector3 e = f.sharedMesh.bounds.extents, s = f.transform.lossyScale;
            float r = Mathf.Max(e.x * Mathf.Abs(s.x), e.y * Mathf.Abs(s.y), e.z * Mathf.Abs(s.z));
            if (r > 0.12f && r < 0.3f) wheelRadius = r - 0.012f;
        }
        for (int i = 0; i < 2; i++) { Hold(i, wheel.parent, OnWheel(i), seconds); }
        enabled = true;
    }

    /// Point on the rim for a hand, in the space of the wheel's parent.
    Vector3 OnWheel(int hand)
    {
        float turn = Mathf.Clamp(roll, -78f, 78f) + (hand == 0 ? 172f : 8f);
        Vector3 rim = Quaternion.Euler(0f, 0f, turn) * Vector3.right * wheelRadius;
        return wheel.localPosition + wheelRest * rim;
    }

    Vector3 Place(int hand)
    {
        ref var a = ref arms[hand];
        Vector3 p = a.on ? a.on.TransformPoint(a.at) : a.last;
        return a.change < 1f ? Vector3.Lerp(a.last, p, a.change * a.change * (3f - 2f * a.change)) : p;
    }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (wheel)
        {
            Vector3 side = Quaternion.Inverse(wheelRest) * (wheel.localRotation * Vector3.right);
            float now = Mathf.Atan2(side.y, side.x) * Mathf.Rad2Deg;
            roll += Mathf.DeltaAngle(lastRoll, now); lastRoll = now;
            arms[0].at = OnWheel(0); arms[1].at = OnWheel(1);
        }
        bool busy = false;
        for (int i = 0; i < 2; i++)
        {
            ref var a = ref arms[i];
            a.weight = Mathf.MoveTowards(a.weight, a.goal, a.rate * dt);
            a.change = Mathf.MoveTowards(a.change, 1f, a.changeRate * dt);
            if (a.weight <= 0f || (!a.on && a.goal > 0f)) { a.weight = 0f; continue; }
            busy = true;
            Solve(i == 0 ? person.armL : person.armR, Place(i), a.weight * a.weight * (3f - 2f * a.weight), i == 0 ? -1f : 1f);
        }
        if (!busy && arms[0].goal == 0f && arms[1].goal == 0f) enabled = false;
    }

    void Solve(Transform[] arm, Vector3 target, float weight, float side)
    {
        if (arm == null || arm.Length < 3 || !arm[0] || !arm[2]) return;
        Vector3 s = arm[0].position, e = arm[1].position, h = arm[2].position;
        float upper = (e - s).magnitude, lower = (h - e).magnitude;
        if (upper < 1e-3f || lower < 1e-3f) return;
        Vector3 to = target - s;
        target -= to.normalized * (0.075f * person.scale);               // the wrist stays behind the palm
        target = Vector3.Lerp(h, target, weight);
        to = target - s;
        float d = Mathf.Clamp(to.magnitude, Mathf.Abs(upper - lower) + 0.01f, (upper + lower) * 0.998f);
        Vector3 dir = to.normalized;
        // The elbow stays on the side where the animation has it, a little down and outwards, seen from his body: in a plane he lies on his side or upside down.
        Vector3 pole = e - (s + h) * 0.5f + (transform.up * -0.12f + transform.right * (side * 0.04f));
        pole -= dir * Vector3.Dot(pole, dir);
        if (pole.sqrMagnitude < 1e-6f) pole = dir * Vector3.Dot(transform.up, dir) - transform.up;
        pole.Normalize();
        float cos = Mathf.Clamp((upper * upper + d * d - lower * lower) / (2f * upper * d), -1f, 1f);
        Vector3 elbow = s + dir * (upper * cos) + pole * (upper * Mathf.Sqrt(1f - cos * cos)), hand = s + dir * d;
        arm[0].rotation = Quaternion.FromToRotation(e - s, elbow - s) * arm[0].rotation;
        arm[1].rotation = Quaternion.FromToRotation(arm[2].position - arm[1].position, hand - arm[1].position) * arm[1].rotation;
    }
}
