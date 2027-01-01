using UnityEngine;
using UnityEngine.UI;

/// The parking brake on the screen as this car has it: the lever between the seats, which goes up and stays up, or the key with the P and its
/// red light. PedalControl reads the thumb on it.
public class BrakeHandle : MonoBehaviour
{
    const float Down = -3f, Up = -25f;               // degrees of the lever
    static readonly Vector2 Plate = new Vector2(276, 150), Key = new Vector2(150, 150);
    static readonly Color Dark = new Color(1f, 1f, 1f, 0.30f), Lit = new Color(1f, 0.20f, 0.12f, 1f);

    public RectTransform Box { get; private set; }
    GameObject lever, key;
    RectTransform grip;
    Image lamp, glow, light;
    bool electric, built, was;
    float pull, warned;

    public static BrakeHandle Create(Transform parent, Vector2 pos)
    {
        var rt = Ui.Box(parent, "ParkingBrake", Ui.BottomRight, pos, Plate);
        var h = rt.gameObject.AddComponent<BrakeHandle>(); h.Box = rt; h.Build(); return h;
    }

    void Build()
    {
        lever = Ui.Fill(Box, "Lever").gameObject;
        Ui.Pic((RectTransform)lever.transform, "panel", new Color(0.02f, 0.03f, 0.04f, 0.42f));
        glow = Ui.Pic(Ui.Fill(lever.transform, "Glow"), "panel", new Color(Lit.r, Lit.g, Lit.b, 0f));
        Ui.Pic(Ui.Fill(lever.transform, "Edge"), "panel_line", new Color(1f, 1f, 1f, 0.20f));
        lamp = Ui.Icon(lever.transform, "handbrake", new Vector2(98, 41), 46, Dark);
        grip = Ui.Box(lever.transform, "Grip", Ui.Center, new Vector2(86, -33), new Vector2(238, 66), new Vector2(0.915f, 0.5f));
        Ui.Pic(grip, "lever_grip", Color.white);
        Ui.Pic(Ui.Box(lever.transform, "Boot", Ui.Center, new Vector2(87, -38), new Vector2(86, 63)), "lever_boot", Color.white);
        key = Ui.Fill(Box, "Key").gameObject;
        Ui.Pic((RectTransform)key.transform, "epb", Color.white);
        light = Ui.Pic(Ui.Fill(key.transform, "Light"), "epb_on", new Color(1f, 1f, 1f, 0f));
        Dress(false); built = true;
    }

    void Dress(bool button) { electric = button; lever.SetActive(!button); key.SetActive(button); Box.sizeDelta = button ? Key : Plate; }

    /// Every picture. held: his thumb is on it, fights: seconds he has been giving gas against it.
    public void Show(bool button, bool pulls, bool held, float fights)
    {
        if (button != electric || !built) { Dress(button); pull = pulls ? 1f : 0f; was = pulls; }
        if (pulls != was) { was = pulls; Sfx.Play2D(electric ? pulls ? "epb_on" : "epb_off" : pulls ? "lever_up" : "lever_down", 0.8f); }
        float dt = Time.unscaledDeltaTime, k = 1f - Mathf.Exp(-22f * dt);
        pull = Mathf.MoveTowards(pull, pulls ? 1f : 0f, dt * (pulls ? 5f : 8f));
        float beat = fights > 0.25f ? 0.5f + 0.5f * Mathf.Cos(fights * 16f) : 1f;
        if (electric)
        {
            light.color = new Color(1f, 1f, 1f, Mathf.Lerp(light.color.a, pulls ? 1f : 0f, k));
            Box.localScale = Vector3.one * Mathf.Lerp(Box.localScale.x, held ? 0.94f : 1f, k);
            return;
        }
        Box.localScale = Vector3.one;
        grip.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(Down, Up, pull * pull * (3f - 2f * pull)));
        lamp.color = pulls ? new Color(Lit.r, Lit.g, Lit.b, beat) : Dark;
        glow.color = new Color(Lit.r, Lit.g, Lit.b, fights > 0.25f ? 0.38f * beat : held ? 0.14f : 0f);
        if (fights < 0.1f) warned = 0f;
        else if (warned == 0f && fights > 0.7f) { warned = 1f; Toast.Say("Qo‘l tormozi tortilgan. Tushirish: richagni bosing"); }
    }
}
