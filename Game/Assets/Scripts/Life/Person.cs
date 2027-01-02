using UnityEngine;

public enum PersonAction : byte { Idle, Move, LookAround, WaitBus, Phone, Chat, Wave, Fall, FallBack, GetUp, GetUpBack, Dodge, Sit, GetIn, GetOut, Jump, Land }

/// The visible side of one person: model with LODs, animator, colours. Moved by PedestrianManager or PlayerOnFoot.
public class Person : MonoBehaviour
{
    public Animator animator;
    public LODGroup lod;
    public Renderer[] renderers;
    public Material[] looks;               // colour variants of the same model: [look * 2] close, [look * 2 + 1] far
    public Material headHidden;            // heroes only: the head keeps its shadow but is not drawn
    public CapsuleCollider capsule;        // only on while the player walks close by
    [Tooltip("How common this person is on the street.")]
    public float share = 1f;
    [Tooltip("Size compared with the shared skeleton.")]
    public float scale = 1f;
    public float height = 1.75f;
    public float pace = 1.3f;              // normal walking speed, m/s
    public bool female, child;

    [Header("Bones")]
    public Transform head;
    public Transform[] armL = new Transform[3], armR = new Transform[3];     // upper arm, forearm, hand
    public Vector3 eye = new Vector3(0f, 1.62f, 0.1f);                       // between the eyes when standing straight, metres from the feet

    [Header("Speeds the clips were made for (m/s at scale 1)")]
    public float walkSpeed = 1.35f;
    public float runSpeed = 3.6f;
    public float walkCycle = 1.05f, runCycle = 0.72f;     // seconds for two steps
    public float seatHip = 0.46f;                         // hip height in the sitting clips

    static readonly int RunId = Animator.StringToHash("Run"), RateId = Animator.StringToHash("Rate");
    static readonly int[] states = Hashes();
    PersonAction action = PersonAction.Idle;
    float shownSpeed;
    int look;
    bool headShown = true;
    public bool HeadShown => headShown;
    Vector3 eyeOnHead; bool eyeKnown;

    public PersonAction Action => action;
    public int Look => look;

    static int[] Hashes()
    {
        var names = System.Enum.GetNames(typeof(PersonAction));
        var h = new int[names.Length];
        for (int i = 0; i < h.Length; i++) h[i] = Animator.StringToHash(names[i]);
        return h;
    }

    /// A switched off animator forgets what it was playing and starts again in Idle. Without this a person from the pool
    /// still counted as walking, so nobody started the walk and he slid along the pavement on stiff legs.
    void OnDisable() { action = PersonAction.Idle; shownSpeed = 0f; }

    // ---- what it looks like ------------------------------------------------------------------
    /// Shows the person in one of its colour sets.
    public void SetLook(int i) { look = Mathf.Abs(i); Dress(); }

    /// First person: the camera sits in the head, so the player must not see it. The shadow stays.
    public void ShowHead(bool on)
    {
        if (on == headShown || !headHidden) return;
        headShown = on;
        Dress();
        if (lod) lod.ForceLOD(on ? -1 : 0);
    }

    void Dress()
    {
        if (looks == null || looks.Length < 2) return;
        int i = look % (looks.Length / 2) * 2;
        for (int r = 0; r < renderers.Length; r++)
        {
            if (!renderers[r]) continue;
            var m = looks[r == 0 ? i : i + 1];
            if (r == 0 && headHidden) renderers[r].sharedMaterials = new[] { m, headShown ? m : headHidden };       // body, head
            else renderers[r].sharedMaterial = m;
        }
    }

    public void SetVisible(bool on) { foreach (var r in renderers) if (r) r.enabled = on; }
    public bool Visible => renderers.Length > 0 && renderers[0] && renderers[0].enabled;

    /// Where the eyes are right now, following the animated head.
    public Vector3 EyeNow()
    {
        if (!head) return transform.TransformPoint(eye);
        // All bones are unrotated in the rest pose, so the way from the head joint to the eyes is a fixed offset.
        if (!eyeKnown) { eyeKnown = true; eyeOnHead = new Vector3(0f, 0.075f, 0.085f) * scale; }
        return head.position + head.rotation * eyeOnHead;
    }

    // ---- what it does ------------------------------------------------------------------------
    /// Plays an action from its start. Move and Idle are chosen by Walk().
    public void Do(PersonAction a, float fade = 0.2f, float startAt = 0f)
    {
        action = a;
        if (animator && animator.isActiveAndEnabled) animator.CrossFadeInFixedTime(states[(int)a], fade, 0, startAt);
    }

    /// Standing, walking or running at this real speed. The clip speed follows, so the feet do not slide. Negative = steps backwards.
    public void Walk(float metresPerSecond, float dt)
    {
        float v = metresPerSecond / Mathf.Max(0.3f, scale);
        shownSpeed = Mathf.Lerp(shownSpeed, v, 1f - Mathf.Exp(-12f * dt));
        float pace = Mathf.Abs(shownSpeed);
        bool moving = pace > (action == PersonAction.Move ? 0.12f : 0.25f);
        if (moving && action != PersonAction.Move) Do(PersonAction.Move, 0.18f, action == PersonAction.Idle ? 0f : 0.3f);
        else if (!moving && action != PersonAction.Idle) Do(PersonAction.Idle, 0.25f, Random.value * 4f);
        if (!moving || !animator) return;
        float run = shownSpeed < 0f ? 0f : Mathf.InverseLerp(walkSpeed * 1.25f, runSpeed * 0.92f, pace);
        // One blended cycle covers this much ground in this time.
        float metres = Mathf.Lerp(walkSpeed * walkCycle, runSpeed * runCycle, run), seconds = Mathf.Lerp(walkCycle, runCycle, run);
        animator.SetFloat(RunId, run);
        animator.SetFloat(RateId, Mathf.Clamp(pace / (metres / seconds), 0.45f, 1.7f) * Mathf.Sign(shownSpeed));
    }

    /// Stands at once. Walk slows down over several pictures; who calls it only once more at the end would walk on the spot for ever.
    public void Halt() { shownSpeed = 0f; if (action == PersonAction.Move) Do(PersonAction.Idle, 0.25f, Random.value * 4f); }

    /// Where the feet are in the step cycle, 0..1 (0 = left heel down, 0.5 = right heel down).
    public float StepPhase
    {
        get
        {
            if (!animator || action != PersonAction.Move) return 0f;
            float t = animator.GetCurrentAnimatorStateInfo(0).normalizedTime;
            return t - Mathf.Floor(t);
        }
    }
}
