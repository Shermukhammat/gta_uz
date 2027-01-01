using System;
using UnityEngine;

/// The wheels of a plane. Standing on the ground they are one mesh. While they fold, every leg and every door turns about its own hinge above a dark
/// bay, and when they are in, nothing of them is drawn: the skin of the body is whole there. Made by PlaneBuilder from the numbers of Blender/planes/gear.py.
public class JetGear : MonoBehaviour
{
    /// One leg or door. k goes from 0 (standing) to 1 (in). First it turns from down to mid (and moves by shift), later from there to up: a door
    /// that opens, lets the leg through and shuts again. At k = 0 it is exactly where it was in the standing mesh.
    [Serializable]
    public class Part
    {
        public Transform pivot;
        public Vector3 hinge, axis = Vector3.up, shift;
        public float down, mid, up;                         // degrees about the axis
        public float t0, t1, t2 = 1f, t3 = 1f;              // the two turns, in parts of k

        public void At(float k, out Vector3 place, out Quaternion turn)
        {
            float a = Smooth(t0, t1, k, 1f), b = Smooth(t2, t3, k, 0f);
            place = hinge + shift * a;
            turn = Quaternion.AngleAxis(Mathf.Lerp(Mathf.Lerp(down, mid, a), up, b), axis);
        }

        static float Smooth(float from, float to, float k, float none) { if (to <= from) return none; k = Mathf.Clamp01((k - from) / (to - from)); return k * k * (3f - 2f * k); }
    }

    public Part[] parts = new Part[0];
    public GameObject standing, moving;
    public float time = 3.6f;                               // s from one end to the other

    /// 0 = standing, 1 = in.
    public float K { get; private set; }
    public bool Out => K <= 0f;
    public bool In => K >= 1f;

    /// Moves towards out or in.
    public void Step(float dt, bool down)
    {
        float to = down ? 0f : 1f; if (K == to) return;
        K = Mathf.MoveTowards(K, to, dt / time); Show();
    }

    /// At once.
    public void Put(bool down) { K = down ? 0f : 1f; Show(); }

    void Show()
    {
        bool on = K > 0f && K < 1f;
        if (standing && standing.activeSelf != Out) standing.SetActive(Out);
        if (moving && moving.activeSelf != on) moving.SetActive(on);
        if (!on) return;
        foreach (var p in parts) { if (!p.pivot) continue; p.At(K, out var at, out var turn); p.pivot.localPosition = at; p.pivot.localRotation = turn; }
    }
}
