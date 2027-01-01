using UnityEngine;
using UnityEngine.UI;

/// How far he is with something he does with his hands (Work): a ring that fills around a small picture, and the word for it below.
public class WorkRing : MonoBehaviour
{
    static readonly Color Dark = new Color(0.03f, 0.04f, 0.06f, 0.88f), Rest = new Color(1f, 1f, 1f, 0.24f);
    const float Size = 104f, Edge = 10f;

    CanvasGroup group; RectTransform disc, back; Image ring, icon; Text words; float shown, pop;

    /// in: the part of the screen without the camera hole.
    public static WorkRing Create(Transform safe) { var w = Ui.Box(safe, "Work", Ui.Bottom, new Vector2(0, 406), new Vector2(Size, Size)).gameObject.AddComponent<WorkRing>(); w.Build(); return w; }

    void Build()
    {
        group = gameObject.AddComponent<CanvasGroup>(); group.alpha = 0f; group.blocksRaycasts = false;
        var all = Ui.Layer(transform, "Layer", false).transform;                              // its own layer: it changes in every picture
        disc = Ui.Box(all, "WorkRing", Ui.Center, Vector2.zero, new Vector2(Size, Size)); Ui.Pic(disc, "disc", Rest);
        ring = Ui.Pic(Ui.Fill(disc, "Ring"), "disc", Ui.Accent);
        ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = (int)Image.Origin360.Top; ring.fillClockwise = true; ring.fillAmount = 0f;
        Ui.Pic(Ui.Fill(disc, "Back", Edge, Edge, Edge, Edge), "disc", Dark);
        icon = Ui.Icon(disc, "bolt", Vector2.zero, 56, Color.white);
        back = Ui.Box(all, "Ground", Ui.Center, new Vector2(0, -82), new Vector2(400, 42)); Ui.Pic(back, "fade_mid", new Color(0.01f, 0.02f, 0.035f, 0.62f));
        words = Ui.Label(Ui.Fill(back, "WorkWords", -200, 0, -200, 0), "", 32, Ui.White);
        Work.Changed += News; News(); gameObject.SetActive(Work.On);
    }

    void OnDestroy() => Work.Changed -= News;

    void News()
    {
        if (!Work.On) return;
        icon.sprite = Ui.Skin.Get(Work.Icon); words.text = Work.Words; back.sizeDelta = new Vector2(words.preferredWidth + 180f, 42f); pop = 1f;
        gameObject.SetActive(true);
    }

    void Update()
    {
        shown = Mathf.MoveTowards(shown, Work.On ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        group.alpha = shown; if (shown <= 0f && !Work.On) { gameObject.SetActive(false); return; }
        if (Work.On) ring.fillAmount = Work.Progress;
        pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 4f); disc.localScale = Vector3.one * (1f + 0.22f * pop);
    }
}
