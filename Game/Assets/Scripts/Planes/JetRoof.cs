using System;
using UnityEngine;

/// The glass roof of a fighter and the ladder that comes out of its left side. Cut and measured by Blender/planes/roof.py, put together by PlaneBuilder.
/// Only the near shape of a plane has them: from further away its roof is part of the body and shut.
public class JetRoof : MonoBehaviour
{
    /// The roof turns about the hinge (degrees about x), lifts first and slides back. seat = the hips of who sits there. side = so far ahead stands the ladder, sill = so
    /// high is the edge there.
    [Serializable] public class Roof { public Vector3 hinge, seat; public float angle, lift, slide, side, sill; }
    /// Three sections, one behind the other when it is pushed together: slides = metres each goes up along it then. edge = the sill above it, floor = height
    /// of the cockpit's floor, stick and lever = where his hands rest.
    [Serializable] public class Ladder { public Vector3 top, foot, edge, stick, lever; public float[] slides = new float[0]; public float rung = 0.3f, floor; public int rungs; }

    public Roof roof = new Roof();
    public Ladder ladder = new Ladder();
    public Transform lid;
    public Transform[] steps = new Transform[0];
    public float time = 1.5f, fall = 0.8f;                  // s the roof takes, and the ladder

    const float Inside = 0.28f;                             // m the ladder is pushed into the hull

    /// 0 shut, 1 open. 0 in the hull, 1 on the ground.
    public float Open { get; private set; }
    public float Down { get; private set; }
    /// Where they are going.
    public bool Opens { get; private set; }
    public bool Falls { get; private set; }
    public bool Shut => Open <= 0f && Down <= 0f;

    void Awake() { enabled = false; }
    void Update() { if (!Game.Paused) Step(Time.deltaTime); }

    public void Want(bool open, bool down) { Opens = open; Falls = down; enabled = true; }
    /// At once.
    public void Put(bool open, bool down) { Opens = open; Falls = down; Open = open ? 1f : 0f; Down = down ? 1f : 0f; Show(); enabled = false; }

    public void Step(float dt)
    {
        float open = Opens ? 1f : 0f, down = Falls ? 1f : 0f;
        if (Open == open && Down == down) { enabled = false; return; }
        Open = Mathf.MoveTowards(Open, open, dt / time); Down = Mathf.MoveTowards(Down, down, dt / fall); Show();
    }

    static float S(float a, float b, float t) { float x = Mathf.Clamp01((t - a) / (b - a)); return x * x * (3f - 2f * x); }

    /// Where the roof is when it is so far open, in the space of the plane.
    public void Lid(float open, out Vector3 at, out Quaternion turn)
    {
        float k = S(0f, 1f, open);
        at = roof.hinge + new Vector3(0f, roof.lift * Mathf.Min(1f, k / 0.25f), roof.slide * Mathf.Max(0f, (k - 0.1f) / 0.9f));
        turn = Quaternion.AngleAxis(roof.angle * k, Vector3.right);
    }

    /// First the whole packet comes out of the hull, then the sections slide down.
    public Vector3 Section(int i, float down)
    {
        Vector3 up = (ladder.top - ladder.foot).normalized;
        return ladder.top + Vector3.right * (Inside * (1f - S(0f, 0.35f, down))) + up * (ladder.slides[i] * (1f - S(0.28f, 1f, down)));
    }

    void Show()
    {
        if (lid) { Lid(Open, out var at, out var turn); lid.localPosition = at; lid.localRotation = turn; }
        bool seen = Down > 0f;
        for (int i = 0; i < steps.Length; i++)
        {
            if (!steps[i]) continue;
            if (steps[i].gameObject.activeSelf != seen) steps[i].gameObject.SetActive(seen);
            if (seen) steps[i].localPosition = Section(i, Down);
        }
    }
}
