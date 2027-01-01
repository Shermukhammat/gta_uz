using System;
using UnityEngine;

/// Something the hero does with his hands that takes a while: the ring on the screen shows what it is and how far he is (WorkRing).
public static class Work
{
    public static bool On { get; private set; }
    public static string Icon { get; private set; }
    public static string Words { get; private set; }
    public static float Progress { get; private set; }          // 0..1
    public static event Action Changed;                          // something else now, or over

    public static void Show(string icon, string words, float progress)
    {
        bool news = !On || icon != Icon || words != Words;
        On = true; Icon = icon; Words = words; Progress = Mathf.Clamp01(progress);
        if (news) Changed?.Invoke();
    }

    public static void Hide() { if (!On) return; On = false; Progress = 0f; Changed?.Invoke(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { On = false; Progress = 0f; Changed = null; }
}
