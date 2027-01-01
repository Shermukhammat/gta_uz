using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// A list on the screen of the hero's phone. However long it is, only the lines that can be seen exist.
public class PhoneList : MonoBehaviour
{
    public class Row { public RectTransform rt; public TapButton tap; public Image back, icon; public Text name, note, value; public int index = -1; }

    public Action<Row> Fill;                 // puts the words of row.index in
    public Action<int> Tapped;
    RectTransform view, body;
    ScrollRect scroll;
    readonly List<Row> rows = new List<Row>();
    float high, width; int count, first = -1;

    /// Takes the whole width of its parent, and its height without these margins.
    public static PhoneList Create(RectTransform parent, float width, float bottom, float top, float high, Action<Row> fill, Action<int> tapped)
    {
        var view = Ui.Fill(parent, "List", 0, bottom, 0, top);
        Ui.Pic(view, "white", Color.clear, true);                                      // the finger can pull it between the lines too
        view.gameObject.AddComponent<RectMask2D>();
        var l = view.gameObject.AddComponent<PhoneList>();
        l.view = view; l.high = high; l.width = width; l.Fill = fill; l.Tapped = tapped;
        l.body = Ui.Box(view, "Body", Ui.Top, Vector2.zero, new Vector2(width, 0), new Vector2(0.5f, 1f));
        var s = l.scroll = view.gameObject.AddComponent<ScrollRect>();
        s.content = l.body; s.viewport = view; s.horizontal = false; s.decelerationRate = 0.1f; s.elasticity = 0.07f; s.scrollSensitivity = 40f;
        s.onValueChanged.AddListener(_ => l.Place(false));
        return l;
    }

    /// So many lines now; every one that can be seen is filled again.
    public void Show(int n, bool top = false)
    {
        count = n; body.sizeDelta = new Vector2(width, n * high + 14f);
        if (top) { scroll.velocity = Vector2.zero; body.anchoredPosition = Vector2.zero; }
        int need = Mathf.CeilToInt(view.rect.height / high) + 1;
        while (rows.Count < need) rows.Add(Make());
        Place(true);
    }

    /// Scrolls so far that this line can be seen.
    public void Reach(int i)
    {
        float most = Mathf.Max(0f, body.sizeDelta.y - view.rect.height), y = body.anchoredPosition.y, line = i * high;
        if (line < y || line + high > y + view.rect.height) { scroll.velocity = Vector2.zero; body.anchoredPosition = new Vector2(0, Mathf.Clamp(line - high, 0f, most)); }
        Place(true);
    }

    void Place(bool again)
    {
        int f = Mathf.Max(0, Mathf.FloorToInt(body.anchoredPosition.y / high));
        if (f == first && !again) return;
        first = f;
        for (int i = f; i < f + rows.Count; i++)
        {
            var r = rows[i % rows.Count];                                              // a line keeps its row while the list moves
            bool on = i < count;
            if (r.rt.gameObject.activeSelf != on) r.rt.gameObject.SetActive(on);
            if (!on) { r.index = -1; continue; }
            if (r.index == i && !again) continue;
            r.index = i; r.rt.anchoredPosition = new Vector2(0, -i * high);
            Fill(r);
        }
    }

    Row Make()
    {
        var r = new Row { rt = Ui.Box(body, "Line", Ui.Top, Vector2.zero, new Vector2(width, high), new Vector2(0.5f, 1f)) };
        r.back = Ui.Pic(r.rt, "white", Color.clear, true);
        r.tap = r.rt.gameObject.AddComponent<TapButton>(); r.tap.Tapped = () => { if (r.index >= 0) Tapped?.Invoke(r.index); };
        var edge = Ui.Box(r.rt, "Edge", Ui.Bottom, Vector2.zero, new Vector2(width - 56, 1.5f)); Ui.Pic(edge, "white", new Color(1, 1, 1, 0.09f));
        r.icon = Ui.Pic(Ui.Box(r.rt, "Icon", Ui.Left, new Vector2(52, 0), new Vector2(44, 44)), "music", Ui.White);
        r.name = Ui.Label(Ui.Box(r.rt, "Name", Ui.Left, new Vector2(92, 15), new Vector2(width - 120, 40), new Vector2(0, 0.5f)), "", 32, Ui.White, TextAnchor.MiddleLeft, null, false);
        r.note = Ui.Label(Ui.Box(r.rt, "Note", Ui.Left, new Vector2(92, -19), new Vector2(width - 120, 34), new Vector2(0, 0.5f)), "", 26, Ui.Dim, TextAnchor.MiddleLeft, Ui.Skin.text, false);
        r.value = Ui.Label(Ui.Box(r.rt, "Value", Ui.Right, new Vector2(-28, 0), new Vector2(200, 40), new Vector2(1, 0.5f)), "", 28, Ui.White, TextAnchor.MiddleRight, null, false);
        return r;
    }
}
