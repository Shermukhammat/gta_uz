using System;
using System.Collections.Generic;
using UnityEngine;

/// What fingers on the big map mean: one moves it, two pinch it, and a short touch taps, also when the thumb rolls a little while it presses.
/// All lengths in points of a 1080 high screen.
public class MapTouch
{
    public Action<Vector2> Moved;                     // by so much
    public Action<float, Vector2> Zoomed;             // so many times as large, around this point
    public Action<Vector2> Tapped, Twice;
    public Func<Vector2, bool> OnMark;                // a mark answers at once; anywhere else a second tap is waited for

    const float Slack = 34f;                          // a finger that stays within 2 mm taps
    const float Again = 0.28f, Beside = 90f;          // the second of two quick taps
    const float Flick = 300f, Rest = 4.5f;            // points a second from which on the map glides, and how soon it rests

    readonly Dictionary<int, Vector2> fingers = new Dictionary<int, Vector2>();
    readonly List<int> order = new List<int>();
    Vector2 from, sum, speed, glide, waits;
    float pinch, until = -1f;
    bool pulls, many;

    /// The page was opened or closed: no finger is on it.
    public void Clear() { fingers.Clear(); order.Clear(); sum = speed = glide = Vector2.zero; until = -1f; pulls = many = false; }

    public void Down(int id, Vector2 p, float now)
    {
        if (!fingers.ContainsKey(id)) order.Add(id);
        fingers[id] = p; glide = speed = sum = Vector2.zero;
        if (order.Count == 1) { from = p; pulls = many = false; }
        else { many = true; pinch = Apart(); until = -1f; }
    }

    public void Drag(int id, Vector2 p)
    {
        if (!fingers.TryGetValue(id, out var old)) return;
        if (order.Count >= 2)
        {
            Vector2 before = Middle(); fingers[id] = p; Vector2 after = Middle(); float d = Apart();
            if (after != before) Moved?.Invoke(after - before);
            if (pinch > 20f && d > 20f && d != pinch) Zoomed?.Invoke(d / pinch, after);
            pinch = d; return;
        }
        fingers[id] = p;
        if (!pulls && !many && (p - from).magnitude < Slack) return;
        pulls = true; sum += p - old; Moved?.Invoke(p - old);
    }

    public void Up(int id, float now)
    {
        if (!fingers.Remove(id)) return;
        order.Remove(id);
        if (order.Count > 0) { pinch = Apart(); return; }
        if (!pulls && !many) Tap(from, now);
        else if (!many && speed.magnitude > Flick) glide = speed;
    }

    void Tap(Vector2 p, float now)
    {
        bool second = until >= now && (p - waits).magnitude < Beside; until = -1f;
        if (second) Twice?.Invoke(p);
        else if (OnMark == null || OnMark(p)) Tapped?.Invoke(p);
        else { waits = p; until = now + Again; }
    }

    /// Every picture.
    public void Step(float now, float dt)
    {
        if (until >= 0f && now > until && order.Count == 0) { until = -1f; Tapped?.Invoke(waits); }
        if (dt <= 0f) return;
        if (order.Count > 0) { speed = Vector2.Lerp(speed, sum / dt, 0.45f); sum = Vector2.zero; return; }
        if (glide.magnitude < 20f) { glide = Vector2.zero; return; }
        Moved?.Invoke(glide * dt); glide *= Mathf.Exp(-Rest * dt);
    }

    float Apart() => order.Count < 2 ? 0f : (fingers[order[0]] - fingers[order[1]]).magnitude;
    Vector2 Middle() => (fingers[order[0]] + fingers[order[1]]) * 0.5f;
}
