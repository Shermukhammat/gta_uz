using UnityEngine;

/// Slow motion: a blink of it when the player crashes hard, so the eye can follow what breaks. The pause menu and the end of a life
/// set the clock themselves and always win.
public class SlowTime : MonoBehaviour
{
    const float From = 8f, Pace = 0.35f, Back = 0.22f, Rest = 3f;       // m/s, speed of the clock, real seconds
    static SlowTime instance;
    float start = -9f, hold;

    /// Somebody else rules the clock (Downfall).
    public static bool Locked { get; set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() { instance = null; Locked = false; }

    /// lost = speed the crash took from the player's car, m/s. hold = real seconds of slow motion before the clock speeds up again.
    public static void Crash(float lost, float hold = 0.13f)
    {
        if (lost < From || !Application.isPlaying || Locked || Game.Paused) return;
        if (!instance) instance = new GameObject("SlowTime").AddComponent<SlowTime>();
        if (Time.unscaledTime - instance.start < Rest) { instance.hold = Mathf.Max(instance.hold, hold); return; }
        instance.start = Time.unscaledTime; instance.hold = hold; instance.enabled = true;
        Time.timeScale = Pace;
    }

    void Update()
    {
        if (Locked) { enabled = false; return; }
        if (Game.Paused) return;
        float t = Time.unscaledTime - start - hold;
        Time.timeScale = Mathf.Lerp(Pace, 1f, Mathf.Clamp01(t / Back));
        if (t >= Back) enabled = false;
    }
}
