using UnityEngine;
using UnityEngine.UI;

/// The big button for pulling against somebody, where the right thumb is anyway: on foot in the corner, in a car above the pedals, which he still needs. It jumps
/// with every tap.
public class StruggleKey
{
    GameObject canvas; TapButton button; Text label;

    public void Show(bool on, string word = "")
    {
        if (!canvas)
        {
            if (!on) return;
            var c = Ui.RootCanvas("StruggleCanvas", 12); canvas = c.gameObject;
            button = Ui.Round(c.transform, "kick", Ui.BottomRight, new Vector2(-232f, 232f), 300f, () => GameInput.Touch.resist = true, 0.5f);
            button.sound = null; button.on = true;
            label = Ui.Label(Ui.Box(button.transform, "Name", Ui.Bottom, new Vector2(0f, -30f), new Vector2(520f, 48f)), word, 40, Ui.White);
        }
        if (canvas.activeSelf != on) canvas.SetActive(on);
        if (on)
        {
            if (label) label.text = word;
            bool sits = Game.Mode == PlayerMode.Driving; var r = (RectTransform)button.transform; r.anchoredPosition = sits ? new Vector2(-640f, 640f) : new Vector2(-232f, 232f); r.sizeDelta = Vector2.one * (sits ? 250f : 300f);
        }
        if (button) button.transform.localScale = Vector3.one;
    }

    public void Hit() { if (button) button.transform.localScale = Vector3.one * (button.transform.localScale.x > 1.04f ? 1f : 1.08f); }
}
