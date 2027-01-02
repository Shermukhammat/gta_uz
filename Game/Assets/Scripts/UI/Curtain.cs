using System;
using UnityEngine;
using UnityEngine.UI;

/// The way that is not shown: the screen goes dark, a small picture rolls along a line, and behind it the thing happens.
public class Curtain : MonoBehaviour
{
    public const float Dark = 0.35f, Rolls = 2.0f, Light = 0.55f;
    const float Way = 330f;                                     // half of the line, screen units
    CanvasGroup group;
    RectTransform roller, trail;
    Image picture;
    Text words;
    Action act;
    float t = -1f;

    public bool Down => t >= 0f;

    public static Curtain Create(Transform parent)
    {
        var canvas = Ui.RootCanvas("CurtainCanvas", 55); canvas.transform.SetParent(parent, false);
        var c = canvas.gameObject.AddComponent<Curtain>();
        c.Build(canvas.transform);
        return c;
    }

    void Build(Transform root)
    {
        var all = Ui.Fill(root, "Curtain");
        group = all.gameObject.AddComponent<CanvasGroup>();
        Ui.Pic(Ui.Fill(all, "Black"), "white", new Color(0.012f, 0.016f, 0.022f, 1f), true);        // takes every touch
        var line = Ui.Box(all, "Line", Ui.Center, new Vector2(0, -8), new Vector2(Way * 2f, 4));
        Ui.Pic(line, "white", new Color(1, 1, 1, 0.14f));
        trail = Ui.Box(line, "Trail", Ui.Left, Vector2.zero, new Vector2(Way * 2f, 4), new Vector2(0, 0.5f));
        Ui.Pic(trail, "white", Ui.Warm);
        roller = Ui.Box(all, "Roller", Ui.Center, new Vector2(-Way, 48), new Vector2(118, 118));
        picture = Ui.Pic(roller, "tow", Ui.White); picture.preserveAspect = true;
        words = Ui.Label(Ui.Box(all, "Words", Ui.Center, new Vector2(0, -72), new Vector2(1200, 64)), "", 46, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        gameObject.SetActive(false);
    }

    /// behind: runs once, when nothing can be seen.
    public void Fall(string icon, string text, Action behind)
    {
        if (Down) return;
        picture.sprite = Ui.Skin.Get(icon); words.text = text; act = behind; t = 0f;
        gameObject.SetActive(true); Place();
        GameInput.Touch.Release();
    }

    void Update()
    {
        if (!Down) return;
        float before = t; t += Mathf.Min(Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime, 0.05f);          // films and tests run on their own clock
        if (before < Dark + 0.1f && t >= Dark + 0.1f) { var a = act; act = null; a?.Invoke(); }
        if (t > Dark + Rolls + Light) { t = -1f; gameObject.SetActive(false); return; }
        Place();
    }

    void Place()
    {
        float roll = Mathf.Clamp01((t - 0.15f) / (Dark + Rolls - 0.15f)), k = roll * roll * (3f - 2f * roll);
        group.alpha = t < Dark ? t / Dark : 1f - Mathf.Clamp01((t - Dark - Rolls) / Light);
        roller.anchoredPosition = new Vector2(Mathf.Lerp(-Way, Way, k), 48f + Mathf.Abs(Mathf.Sin(roll * 31f)) * 2.2f * (1f - Mathf.Abs(2f * roll - 1f)));
        trail.localScale = new Vector3(k, 1f, 1f);
    }
}
