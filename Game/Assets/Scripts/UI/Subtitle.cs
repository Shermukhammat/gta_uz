using UnityEngine;
using UnityEngine.UI;

/// The words somebody calls out, at the lower edge for as long as he speaks. Only what one could hear; the newest wins, but the police radio is not talked down.
public class Subtitle : MonoBehaviour
{
    const float Hear = 32f, Stay = 0.7f, Widest = 860f;
    static readonly Color People = new Color(1f, 0.93f, 0.80f), Police = new Color(0.66f, 0.84f, 1f), Machine = new Color(0.45f, 0.95f, 0.88f), Ground = new Color(0.01f, 0.02f, 0.035f, 0.62f);

    CanvasGroup group; Text words; RectTransform back; float until, shown; bool radio;

    public static Subtitle Create(Transform safe) { var s = Ui.Box(safe, "Subtitle", Ui.Bottom, new Vector2(0, 267), new Vector2(Widest, 50)).gameObject.AddComponent<Subtitle>(); s.Build(); return s; }

    void Build()
    {
        group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false;
        back = Ui.Box(transform, "Back", Ui.Center, Vector2.zero, new Vector2(Widest, 56)); Ui.Pic(back, "fade_mid", Ground);       // dark behind the words, soft at both ends
        words = Ui.Label(Ui.Fill(transform, "Said"), "", 40, People);
        Speech.Said += Show;
    }

    void OnDestroy() => Speech.Said -= Show;

    void Show(Speech.Line line, Vector3 at)
    {
        bool far = Game.Focus && (at - Game.Focus.position).sqrMagnitude > Hear * Hear, now = Time.time < until;
        if (far || now && radio && line.say != Say.Radio) return;
        radio = line.say == Say.Radio;
        words.text = line.words; words.color = line.say == Say.Tesla ? Machine : line.say >= Say.Police ? Police : People;
        back.sizeDelta = new Vector2(Mathf.Min(Widest, words.preferredWidth) + 260f, 56f);
        until = Time.time + line.seconds + Stay;
    }

    void Update()
    {
        float want = Time.time < until ? 1f : 0f; if (shown == want) return;
        group.alpha = shown = Mathf.MoveTowards(shown, want, Time.unscaledDeltaTime * (want > 0f ? 9f : 4f));
    }
}
