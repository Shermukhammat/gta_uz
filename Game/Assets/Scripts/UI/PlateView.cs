using UnityEngine;
using UnityEngine.UI;

/// The number as it looks on the car.
public class PlateView
{
    readonly Text region, rest;
    public PlateView(RectTransform on)
    {
        Ui.Pic(on, "chip", new Color(0.07f, 0.08f, 0.10f), true);
        float h = on.sizeDelta.y, w = on.sizeDelta.x;
        Ui.Pic(Ui.Fill(on, "White", 4, 4, 4, 4), "chip", new Color(0.96f, 0.96f, 0.95f));
        Ui.Pic(Ui.Box(on, "Line", Ui.Left, new Vector2(w * 0.205f, 0), new Vector2(4, h - 10)), "white", new Color(0.07f, 0.08f, 0.10f));
        var ink = new Color(0.06f, 0.07f, 0.09f);
        region = Ui.Label(Ui.Box(on, "Region", Ui.Left, new Vector2(w * 0.108f, 0), new Vector2(w * 0.2f, h)), "", Mathf.RoundToInt(h * 0.62f), ink, TextAnchor.MiddleCenter, Ui.Skin.title, false);
        rest = Ui.Label(Ui.Box(on, "Number", Ui.Left, new Vector2(w * 0.54f, 0), new Vector2(w * 0.66f, h)), "", Mathf.RoundToInt(h * 0.74f), ink, TextAnchor.MiddleCenter, Ui.Skin.title, false);
        // the flag at the right end
        var flag = Ui.Box(on, "Flag", Ui.Right, new Vector2(-h * 0.40f, h * 0.11f), new Vector2(h * 0.42f, h * 0.27f));
        Ui.Pic(flag, "white", Color.white);
        Ui.Pic(Ui.Box(flag, "Blue", Ui.Top, Vector2.zero, new Vector2(h * 0.42f, h * 0.09f), Ui.Top), "white", new Color(0f, 0.6f, 0.82f));
        Ui.Pic(Ui.Box(flag, "Green", Ui.Bottom, Vector2.zero, new Vector2(h * 0.42f, h * 0.09f), Ui.Bottom), "white", new Color(0.12f, 0.65f, 0.25f));
        Ui.Label(Ui.Box(on, "UZ", Ui.Right, new Vector2(-h * 0.40f, -h * 0.20f), new Vector2(h * 0.6f, h * 0.3f)), "UZ", Mathf.RoundToInt(h * 0.27f), new Color(0f, 0.45f, 0.65f), TextAnchor.MiddleCenter, Ui.Skin.title, false);
    }
    public void Show(string n)
    {
        string s = Plates.Pretty(n);
        region.text = s.Length > 2 ? s.Substring(0, 2) : s;
        rest.text = s.Length > 3 ? s.Substring(3) : "";
    }
}
