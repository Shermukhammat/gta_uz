using System.Collections.Generic;
using UnityEngine;

/// Somebody walks to a place in a scene: he turns first and walks away then, rounds the corners, slows down before the end, and there he looks where he has to.
public class Stroll
{
    const float Turning = 430f;

    /// Metres a second where the way is free.
    public float most = 2.3f;
    /// Metres that are left.
    public float Left => whole - s;

    readonly List<Vector2> way = new List<Vector2>(10);
    Vector3 goal; float goalYaw, s, yaw, pace, whole;

    /// corners: where he turns, and the goal as the last one (WalkWay.Find). Who walks already goes on with the speed he has.
    public void Begin(Vector3 from, float yaw, List<Vector2> corners, Vector3 goal, float goalYaw)
    {
        way.Clear(); way.Add(new Vector2(from.x, from.z)); way.AddRange(corners); whole = s = 0f;
        for (int i = 1; i < way.Count; i++) whole += (way[i] - way[i - 1]).magnitude;
        this.yaw = yaw; this.goal = goal; this.goalYaw = goalYaw;
    }

    /// One picture. true = he is there. In a hurry (dt is many seconds) at once.
    public bool Step(IFiller who, float dt)
    {
        if (dt <= 1f)
        {
            float left = whole - s; Vector3 dir = Along(Mathf.Min(whole, s + 0.06f)) - Along(Mathf.Max(0f, s - 0.02f));
            float to = left > 0.42f && dir.sqrMagnitude > 1e-6f ? Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg : goalYaw, off = Mathf.DeltaAngle(yaw, to);
            yaw += Mathf.Clamp(off, -Turning * dt, Turning * dt);
            float slow = left > 0.42f ? Mathf.Clamp(1.35f - Mathf.Abs(off) / 80f, 0.12f, 1f) : 1f;                                  // first he turns, then he walks away
            pace = Mathf.MoveTowards(pace, left > 1e-4f ? Mathf.Min(most, 0.45f + 3.2f * left) * slow : 0f, 7f * dt);
            s = Mathf.Min(whole, s + pace * dt);
            if (s < whole - 1e-4f || Mathf.Abs(Mathf.DeltaAngle(yaw, goalYaw)) >= 0.3f) { who.Stand(Along(s), yaw, left > 1e-4f ? pace : 0f, dt); return false; }
        }
        pace = 0f; s = whole; who.Stand(goal, goalYaw, 0f, dt); who.Halt(); return true;
    }

    /// The place so many metres along the way. Corners are rounded: it is the middle of a piece of the way, and that piece ends where the way ends.
    Vector3 Along(float s)
    {
        float w = Mathf.Min(0.20f, Mathf.Min(s, whole - s)); Vector2 sum = Vector2.zero;
        for (int k = -2; k <= 2; k++) sum += Exact(s + w * 0.5f * k);
        sum *= 0.2f; return new Vector3(sum.x, goal.y, sum.y);
    }

    Vector2 Exact(float s)
    {
        for (int i = 1; i < way.Count; i++)
        {
            float d = (way[i] - way[i - 1]).magnitude;
            if (s <= d || i == way.Count - 1) return d < 1e-5f ? way[i] : Vector2.Lerp(way[i - 1], way[i], s / d);
            s -= d;
        }
        return way[way.Count - 1];
    }
}
