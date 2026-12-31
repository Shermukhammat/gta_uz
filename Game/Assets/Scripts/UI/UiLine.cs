using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Thick line through a list of points (the GPS route), with a dark edge so it stands out on every ground.
[RequireComponent(typeof(CanvasRenderer))]
public class UiLine : MaskableGraphic
{
    public float width = 6f;
    public Color edge = new Color(0.09f, 0.02f, 0.26f, 1f);
    public float edgeShare = 0.28f;                  // width of the edge on each side, as part of the line. 0 = none
    readonly List<Vector2> pts = new List<Vector2>();

    public void SetPoints(List<Vector2> p) { pts.Clear(); pts.AddRange(p); SetVerticesDirty(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (pts.Count < 2) return;
        if (edgeShare > 0f) Strip(vh, width * (0.5f + edgeShare), edge);
        Strip(vh, width * 0.5f, color);
    }

    void Strip(VertexHelper vh, float h, Color c)
    {
        int first = vh.currentVertCount;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 a = i > 0 ? (pts[i] - pts[i - 1]).normalized : Vector2.zero, b = i < pts.Count - 1 ? (pts[i + 1] - pts[i]).normalized : Vector2.zero;
            Vector2 d = (a + b).sqrMagnitude > 1e-4f ? (a + b).normalized : b != Vector2.zero ? b : a;
            Vector2 n = new Vector2(-d.y, d.x);
            Vector2 seg = b != Vector2.zero ? b : a;
            float miter = Mathf.Min(1.8f, 1f / Mathf.Max(0.3f, Mathf.Abs(Vector2.Dot(n, new Vector2(-seg.y, seg.x)))));
            vh.AddVert(pts[i] + n * h * miter, c, Vector2.zero);
            vh.AddVert(pts[i] - n * h * miter, c, Vector2.zero);
            if (i == 0) continue;
            int k = first + i * 2;
            vh.AddTriangle(k - 2, k, k - 1);
            vh.AddTriangle(k - 1, k, k + 1);
        }
    }
}
