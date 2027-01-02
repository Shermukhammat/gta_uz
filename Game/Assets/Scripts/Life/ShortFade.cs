using System;
using UnityEngine;
using UnityEngine.UI;

/// The screen gets dark for a moment, something is moved in the dark, and it gets bright again.
/// Used when a person cannot use the door (bus, wall next to the car).
public class ShortFade : MonoBehaviour
{
    static ShortFade one;
    Image veil;
    Action middle;
    float t;
    const float Down = 0.16f, Hold = 0.06f, Up = 0.24f;

    public static bool Running => one && one.enabled;

    public static void Run(Action inTheDark)
    {
        if (!one) one = Make();
        if (one.enabled && one.middle != null) one.middle();        // finish the one before
        one.middle = inTheDark; one.t = 0f; one.enabled = true; one.veil.enabled = true;
    }

    static ShortFade Make()
    {
        var go = new GameObject("ShortFade", typeof(Canvas));
        DontDestroyOnLoad(go);
        var c = go.GetComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 30000;
        var im = new GameObject("Veil", typeof(RectTransform)).AddComponent<Image>();
        im.transform.SetParent(go.transform, false); im.raycastTarget = false; im.color = Color.clear;
        var r = im.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
        var f = go.AddComponent<ShortFade>(); f.veil = im; f.enabled = false;
        return f;
    }

    void Update()
    {
        t += Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;      // films and tests run on their own clock
        if (t >= Down && middle != null) { var m = middle; middle = null; m(); }
        float a = t < Down ? t / Down : t < Down + Hold ? 1f : 1f - (t - Down - Hold) / Up;
        veil.color = new Color(0f, 0f, 0f, Mathf.Clamp01(a));
        if (t > Down + Hold + Up) { veil.enabled = false; enabled = false; }
    }
}
