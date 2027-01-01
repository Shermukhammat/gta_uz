using UnityEngine;

/// A bonnet, a boot lid or a door that is opened and shut by hand: how far open it is and how it moves. Plain numbers, no scene.
public class Lid
{
    /// 0 = shut, 1 = as far as it goes.
    public float Open { get; private set; }
    /// Where it goes or stays: true = open.
    public bool Goal { get; private set; }
    public bool Moves { get; private set; }

    float from, t, seconds;

    /// seconds = for the whole way. Turned back in the middle it needs less.
    public void Move(bool open, float seconds)
    {
        if (open == Goal) return;
        Goal = open; from = Open; t = 0f; Moves = true;
        this.seconds = Mathf.Max(0.1f, seconds * Mathf.Lerp(0.35f, 1f, Mathf.Abs((open ? 1f : 0f) - Open)));
    }

    /// Returns true in the moment it falls shut.
    public bool Step(float dt)
    {
        if (!Moves) return false;
        t = Mathf.Min(1f, t + dt / seconds);
        // Up: the lock lets go, then it slows down towards its stop. Down: it gets faster and claps.
        float k = Goal ? 1f - (1f - t) * (1f - t) * (1f - 0.4f * t) : t * t * (1.6f - 0.6f * t);
        Open = Mathf.Lerp(from, Goal ? 1f : 0f, k);
        if (t < 1f) return false;
        Moves = false; Open = Goal ? 1f : 0f; return !Goal;
    }

    /// Nobody holds it any more: the part came loose, or the car is as new.
    public void Drop() { Goal = Moves = false; Open = 0f; }
}
