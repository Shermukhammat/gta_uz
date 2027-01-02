using UnityEngine;

/// Somebody pulls a driver out of his seat with both hands: he leans in, grips arm and shoulder and throws his weight back, and the one in the seat is dragged
/// towards him and back again. Show(…) is called in every picture of it; a moment after the last call both are as their animation has them.
[DefaultExecutionOrder(207)]
public class TugPose : MonoBehaviour
{
    ArrestBody he, him; float weight, hard, t, step; Vector3 way; int seen = -9;

    /// hard: 0..1, how near he is to getting him out.
    public static void Show(Person puller, Person victim, float hard)
    {
        if (!puller || !victim) return;
        if (!puller.TryGetComponent(out TugPose p)) p = puller.gameObject.AddComponent<TugPose>();
        if (p.he == null || p.him == null || p.him.who != victim) { p.he = ArrestBody.Of(puller); p.him = ArrestBody.Of(victim); p.weight = 0f; }
        p.hard = Mathf.Clamp01(hard); p.seen = Time.frameCount; p.enabled = true;
    }

    void LateUpdate()
    {
        if (Game.Paused) return;
        bool on = Time.frameCount - seen <= 1 && he != null && him != null && him.who;
        weight = Mathf.MoveTowards(weight, on ? 1f : 0f, Time.deltaTime * (on ? 4f : 7f)); t += Time.deltaTime;
        if (weight <= 0f || he == null || him == null || !him.who || !him.who.isActiveAndEnabled) { weight = 0f; enabled = false; return; }
        float w = Mathf.SmoothStep(0f, 1f, weight), pull = 0.5f + 0.5f * Mathf.Sin(t * 7.4f), twist = Mathf.Sin(t * 3.1f + 1f);
        if (on)
        {
            Vector3 to = he.who.transform.position - him.who.transform.position; float side = Mathf.Sign(Vector3.Dot(to, him.who.transform.right));
            him.Bend((4f - 6f * pull) * w, 8f * twist * w, side * (5f + 11f * pull + 10f * hard) * w);
        }
        if (on) { way = him.who.transform.position - he.who.transform.position; way.y = 0f; float far = way.magnitude; way /= Mathf.Max(far, 0.01f); step = Mathf.Clamp(far - 0.62f * he.Size, 0f, 0.5f); }
        he.Step(way * ((step - 0.09f * pull) * w));
        he.Bend((38f - 17f * pull) * w, 7f * twist * w, 4f * twist * w);
        if (!on) return;
        Vector3 down = -he.who.transform.forward * 0.2f - Vector3.up; bool left = Vector3.Dot(he.who.transform.position - him.who.transform.position, him.who.transform.right) < 0f;
        he.Hand(true, Vector3.Lerp(him.UpperArm(left), him.Forearm(left).position, 0.7f), down, w); he.Hand(false, him.UpperArm(left) + Vector3.up * 0.05f, down, w);
    }
}
