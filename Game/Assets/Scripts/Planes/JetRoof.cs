using System;
using UnityEngine;

/// The glass roof of a fighter, and how one gets up there. The F-35 has a ladder of its own behind a door in its left side; at the others the hero climbs up by himself.
/// Cut and measured by Blender/planes/roof.py, put together by PlaneBuilder. Only the near shape of a plane has them: from further away roof and door are part of the body and
/// shut.
public class JetRoof : MonoBehaviour
{
    /// The roof turns about the hinge (degrees about x), lifts first and slides back. seat = the hips of who sits there. side = so far ahead stands the ladder, sill = so
    /// high is the edge there.
    [Serializable] public class Roof { public Vector3 hinge, seat; public float angle, lift, slide, side, sill; }
    /// edge = the sill beside the seat, foot = below it on the ground, floor = height of the cockpit's floor, stick and lever = where his hands rest.
    /// With a ladder: top = its upper end, sections one behind the other when it is pushed together (slides = metres each goes up along it then), and the door before it turns
    /// about its hinge (degrees about y). Without one (rungs = 0): ledge = the edge of the hull that he takes hold of first and stands on in the end, step = a higher one for
    /// one foot (zero = none), hull = the outline of the plane there, x and y from below (x = 0: there is nothing).
    [Serializable] public class Ladder
    {
        public Vector3 top, foot, edge, stick, lever, hinge, ledge, step; public float[] slides = new float[0]; public Vector2[] hull = new Vector2[0];
        public float rung = 0.3f, floor, fall = 0.8f, turn; public int rungs;
        public bool There => rungs > 0;

        /// How far to the left the hull goes at this height. 0 = nothing is there.
        public float Hull(float y)
        {
            if (hull.Length == 0 || y < hull[0].y) return 0f;
            for (int i = 1; i < hull.Length; i++) if (y <= hull[i].y) return Mathf.Lerp(hull[i - 1].x, hull[i].x, (y - hull[i - 1].y) / (hull[i].y - hull[i - 1].y));
            return hull[hull.Length - 1].x;
        }
    }

    public Roof roof = new Roof();
    public Ladder ladder = new Ladder();
    public Transform lid;
    public Transform[] steps = new Transform[0];
    public Transform door;
    public float time = 1.5f;                               // s the roof takes (the ladder: Ladder.fall)

    const float Inside = 0.13f;                             // m the ladder is pushed into the hull

    /// 0 shut, 1 open. 0 in the hull, 1 on the ground (always 0 when it has no ladder).
    public float Open { get; private set; }
    public float Down { get; private set; }
    /// Where they are going.
    public bool Opens { get; private set; }
    public bool Falls { get; private set; }
    public bool Shut => Open <= 0f && Down <= 0f;
    /// He can climb: the ladder stands, or there is none.
    public bool Stands => !ladder.There || Down >= 1f;

    void Awake() { enabled = false; }
    void Update() { if (!Game.Paused) Step(Time.deltaTime); }

    public void Want(bool open, bool down) { Opens = open; Falls = down && ladder.There; enabled = true; }
    /// At once.
    public void Put(bool open, bool down) { Opens = open; Falls = down && ladder.There; Open = open ? 1f : 0f; Down = Falls ? 1f : 0f; Show(); enabled = false; }

    public void Step(float dt)
    {
        float open = Opens ? 1f : 0f, down = Falls ? 1f : 0f;
        if (Open == open && Down == down) { enabled = false; return; }
        Open = Mathf.MoveTowards(Open, open, dt / time); Down = Mathf.MoveTowards(Down, down, dt / ladder.fall); Show();
    }

    static float S(float a, float b, float t) { float x = Mathf.Clamp01((t - a) / (b - a)); return x * x * (3f - 2f * x); }

    /// Where the roof is when it is so far open, in the space of the plane.
    public void Lid(float open, out Vector3 at, out Quaternion turn)
    {
        float k = S(0f, 1f, open);
        at = roof.hinge + new Vector3(0f, roof.lift * Mathf.Min(1f, k / 0.25f), roof.slide * Mathf.Max(0f, (k - 0.1f) / 0.9f));
        turn = Quaternion.AngleAxis(roof.angle * k, Vector3.right);
    }

    /// First the door turns away, then the whole packet comes out of the hull, then the sections slide down, the lowest one first.
    public Vector3 Section(int i, float down)
    {
        Vector3 up = (ladder.top - ladder.foot).normalized; float later = 0.05f * (ladder.slides.Length - 1 - i);
        return ladder.top + Vector3.right * (Inside * (1f - S(0.24f, 0.44f, down))) + up * (ladder.slides[i] * (1f - S(0.42f + later, 0.8f + later, down)));
    }

    public Quaternion Door(float down) => Quaternion.AngleAxis(ladder.turn * S(0f, 0.3f, down), Vector3.up);

    void Show()
    {
        if (lid) { Lid(Open, out var at, out var turn); lid.localPosition = at; lid.localRotation = turn; }
        if (door) { door.localPosition = ladder.hinge; door.localRotation = Door(Down); }
        bool seen = Down > 0f;
        for (int i = 0; i < steps.Length; i++)
        {
            if (!steps[i]) continue;
            if (steps[i].gameObject.activeSelf != seen) steps[i].gameObject.SetActive(seen);
            if (seen) steps[i].localPosition = Section(i, Down);
        }
    }
}
