using UnityEngine;
using UnityEngine.UI;

/// The police look for the number of the car he sits in (HotPlates): his plate hangs under the small map as long as nobody is after him.
/// While a patrol reads it, a light runs over the plate and a line grows under it: time to turn away or to get behind something.
/// A tap shows the way to the thieves' garage, where he gets another number.
public class HotPlateChip : MonoBehaviour
{
    const float Wide = 256f, High = 104f, PlateWide = 240f, PlateHigh = 54f, Side = 8f;
    static readonly Color Dark = new Color(0.02f, 0.035f, 0.055f, 0.94f), Beam = new Color(0.20f, 0.52f, 1f, 0.55f), Blue = new Color(0.45f, 0.70f, 1f);

    RectTransform box, beam, line; Image edge; Text words; PlateView plate; CanvasGroup group; string shown; bool reads; float alpha;

    /// info: what is on the screen in the car and on foot.
    public static HotPlateChip Create(Transform info) { var h = Ui.Fill(info, "Hot").gameObject.AddComponent<HotPlateChip>(); h.Build(); return h; }

    void Build()
    {
        box = Ui.Box(Ui.Layer(transform, "Layer", true).transform, "HotPlate", Ui.TopLeft, new Vector2(172, -452), new Vector2(Wide, High)); group = box.gameObject.AddComponent<CanvasGroup>();
        edge = Ui.Pic(Ui.Fill(box, "Edge", -3, -3, -3, -3), "panel", Ui.Red); Ui.Pic(Ui.Fill(box, "Back"), "panel", Dark, true); box.gameObject.AddComponent<TapButton>().Tapped = ShowWay;
        var p = Ui.Box(box, "Plate", Ui.Top, new Vector2(0, -Side), new Vector2(PlateWide, PlateHigh), Ui.Top); plate = new PlateView(p);
        var cut = Ui.Fill(p, "Cut", 3, 3, 3, 3); cut.gameObject.AddComponent<RectMask2D>();
        beam = Ui.Box(cut, "Beam", Ui.Left, Vector2.zero, new Vector2(34, PlateHigh)); Ui.Pic(beam, "white", Beam);
        words = Ui.Label(Ui.Box(box, "HotWords", Ui.Bottom, new Vector2(0, 21), new Vector2(PlateWide, 38)), "", 32, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.bold);
        Ui.Icon(Ui.Box(box, "Way", Ui.BottomRight, new Vector2(-28, 21), new Vector2(34, 34)), "pin", Vector2.zero, 32, Ui.Dim);
        line = Ui.Box(box, "Line", Ui.BottomLeft, new Vector2(Side, 40), new Vector2(PlateWide, 4), new Vector2(0, 0.5f)); Ui.Pic(line, "white", Blue);
        box.gameObject.SetActive(false);
    }

    static void ShowWay()
    {
        if (StreetRace.Busy) { Toast.Say("Avval poygani tugating"); return; }
        if (!Game.Focus) return;
        Radar.Gps.SetTarget(Thieves.Nearest(Game.Focus.position)); Toast.Say(Thieves.Name + "ga yo‘l");
    }

    void LateUpdate()
    {
        string now = Wanted.Stars == 0 ? HotPlates.Here : null; bool on = now != null;
        alpha = Mathf.MoveTowards(alpha, on ? 1f : 0f, Time.unscaledDeltaTime * 5f);
        if (box.gameObject.activeSelf != alpha > 0f) box.gameObject.SetActive(alpha > 0f);
        if (alpha <= 0f) return;
        group.alpha = alpha;
        if (!on) return;
        if (now != shown) { plate.Show(shown = now); words.text = null; }
        float look = HotPlates.Look; bool read = look > 0.02f;
        if (read != reads || string.IsNullOrEmpty(words.text)) { reads = read; words.text = read ? "O‘QILYAPTI" : "QIDIRUVDA"; words.color = read ? Blue : Ui.White; beam.gameObject.SetActive(read); line.gameObject.SetActive(read); }
        float t = Time.unscaledTime;
        edge.color = read ? Color.Lerp(Ui.Red, Blue, 0.5f + 0.5f * Mathf.Sin(t * 12f)) : new Color(Ui.Red.r, Ui.Red.g, Ui.Red.b, 0.75f + 0.25f * Mathf.Sin(t * 3f));
        if (!read) return;
        beam.anchoredPosition = new Vector2(Mathf.PingPong(t * 420f, PlateWide), 0f); line.sizeDelta = new Vector2(PlateWide * look, 4f);
    }
}
