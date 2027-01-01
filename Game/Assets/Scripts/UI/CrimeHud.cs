using UnityEngine;
using UnityEngine.UI;

/// Somebody has seen what he did: a sign over that person's head. An eye while he still stares, a phone with a ring that fills while he tells it
/// to the police. Who stops him in time is not looked for (Witness). The same person is the red dot on the radar.
[DefaultExecutionOrder(250)]                 // after the cameras, so that the sign does not tremble
public class CrimeHud : MonoBehaviour
{
    static readonly Color Dark = new Color(0.03f, 0.04f, 0.06f, 0.92f), Rest = new Color(1f, 1f, 1f, 0.28f);
    const float Size = 84f, Edge = 9f;

    RectTransform all, mark; Image ring, icon; CanvasGroup group; Camera cam;
    float shown, pop;

    /// in: what is on the screen in the car and on foot.
    public static CrimeHud Create(Transform info) { var h = Ui.Fill(info, "Crime").gameObject.AddComponent<CrimeHud>(); h.Build(); return h; }

    void Build()
    {
        all = (RectTransform)Ui.Layer(transform, "Layer", false).transform;                  // its own layer: it moves in every picture
        mark = Ui.Box(all, "Caller", Ui.Center, Vector2.zero, new Vector2(Size, Size)); group = mark.gameObject.AddComponent<CanvasGroup>(); group.blocksRaycasts = false;
        Ui.Pic(mark, "disc", Rest);
        ring = Ui.Pic(Ui.Fill(mark, "Ring"), "disc", Ui.Red);
        ring.type = Image.Type.Filled; ring.fillMethod = Image.FillMethod.Radial360; ring.fillOrigin = (int)Image.Origin360.Top; ring.fillClockwise = true; ring.fillAmount = 0f;
        Ui.Pic(Ui.Fill(mark, "Back", Edge, Edge, Edge, Edge), "disc", Dark);
        icon = Ui.Icon(mark, "eye", Vector2.zero, 48, Color.white);
        mark.gameObject.SetActive(false);
        Witness.Changed += News; News();
    }

    void OnDestroy() => Witness.Changed -= News;

    void News() { if (!Witness.On) return; icon.sprite = Ui.Skin.Get(Witness.Phones ? "phone" : "eye"); pop = 1f; }

    void LateUpdate()
    {
        bool on = Witness.On; Vector3 v = Vector3.zero;
        if (on) { if (!cam || !cam.isActiveAndEnabled) cam = Camera.main; if (cam) v = cam.WorldToViewportPoint(Witness.Head + Vector3.up * 0.35f); on = v.z > 0.5f && v.z < 90f && v.x > 0f && v.x < 1f && v.y > 0f && v.y < 1f; }
        shown = Mathf.MoveTowards(shown, on ? 1f : 0f, Time.unscaledDeltaTime * 6f);
        if (mark.gameObject.activeSelf != shown > 0f) mark.gameObject.SetActive(shown > 0f);
        if (shown <= 0f) return;
        group.alpha = shown;
        if (!on) return;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(all, new Vector2(v.x * Screen.width, v.y * Screen.height), null, out var at)) mark.anchoredPosition = at - all.rect.center;
        ring.fillAmount = Witness.Phones ? Witness.Progress : 0f;
        pop = Mathf.MoveTowards(pop, 0f, Time.unscaledDeltaTime * 3f);
        float hurry = Witness.Phones && Witness.Progress > 0.6f ? 0.06f * Mathf.Sin(Time.unscaledTime * 14f) : 0f;
        mark.localScale = Vector3.one * (Mathf.Lerp(1f, 0.62f, Mathf.InverseLerp(8f, 60f, v.z)) * (1f + 0.35f * pop + hurry));
    }
}
