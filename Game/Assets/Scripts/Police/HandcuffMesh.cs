using System.Collections.Generic;
using UnityEngine;

/// Handcuffs: a flat ring around the Z axis, and the bar between two of them (1 m long, to be scaled).
public static class HandcuffMesh
{
    static Mesh ring, link;
    public static Mesh Ring => ring ? ring : ring = Make("cuff", 0.036f, 0.0045f, 0.009f, 14);
    public static Mesh Link => link ? link : link = Make("link", 0f, 0.006f, 0.5f, 6);

    /// A band of this radius, as thick and half as wide as said. Radius 0 = a round bar.
    static Mesh Make(string name, float radius, float thick, float half, int n)
    {
        var v = new List<Vector3>(); var t = new List<int>();
        Vector2[] edge = radius > 0f ? new[] { new Vector2(radius, -half), new Vector2(radius + thick, -half), new Vector2(radius + thick, half), new Vector2(radius, half) }
                                     : new[] { new Vector2(0f, -half), new Vector2(thick, -half), new Vector2(thick, half), new Vector2(0f, half) };
        for (int e = 0; e < 4; e++)
        {
            Vector2 a = edge[e], b = edge[(e + 1) % 4]; if (a.x <= 0f && b.x <= 0f) continue;
            int s = v.Count;
            for (int i = 0; i <= n; i++) { float w = i * Mathf.PI * 2f / n; var d = new Vector3(Mathf.Cos(w), Mathf.Sin(w), 0f); v.Add(d * a.x + Vector3.forward * a.y); v.Add(d * b.x + Vector3.forward * b.y); }
            for (int i = 0; i < n; i++) { int k = s + i * 2; t.Add(k); t.Add(k + 2); t.Add(k + 1); t.Add(k + 1); t.Add(k + 2); t.Add(k + 3); }
        }
        var m = new Mesh { name = name }; m.SetVertices(v); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds();
        return m;
    }
}
