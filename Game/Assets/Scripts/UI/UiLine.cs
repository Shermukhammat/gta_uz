using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// Thick line through a list of points (the GPS route).
[RequireComponent(typeof(CanvasRenderer))]
public class UiLine : MaskableGraphic
{
    public float width = 6f;
    readonly List<Vector2> pts = new List<Vector2>();

    public void SetPoints(List<Vector2> p) { pts.Clear(); pts.AddRange(p); SetVerticesDirty(); }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (pts.Count < 2) return;
        float h = width * 0.5f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector2 a = i > 0 ? (pts[i] - pts[i - 1]).normalized : Vector2.zero, b = i < pts.Count - 1 ? (pts[i + 1] - pts[i]).normalized : Vector2.zero;
            Vector2 d = (a + b).sqrMagnitude > 1e-4f ? (a + b).normalized : b != Vector2.zero ? b : a;
            Vector2 n = new Vector2(-d.y, d.x);
            Vector2 seg = b != Vector2.zero ? b : a;
            float miter = Mathf.Min(1.8f, 1f / Mathf.Max(0.3f, Mathf.Abs(Vector2.Dot(n, new Vector2(-seg.y, seg.x)))));
            vh.AddVert(pts[i] + n * h * miter, color, Vector2.zero);
            vh.AddVert(pts[i] - n * h * miter, color, Vector2.zero);
            if (i == 0) continue;
            int k = i * 2;
            vh.AddTriangle(k - 2, k, k - 1);
            vh.AddTriangle(k - 1, k, k + 1);
        }
    }
}
