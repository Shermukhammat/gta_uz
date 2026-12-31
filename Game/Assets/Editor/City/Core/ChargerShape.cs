using System.Collections.Generic;
using UnityEngine;

/// The charging posts of a charging place and the totem beside them, in one mesh with one picture (World/Signs/charger.png, made by Tools/ui/charger.py).
/// Seen from its foot a post looks along +z, at the car.
public class ChargerShape
{
    public readonly List<Vector3> v = new List<Vector3>(), n = new List<Vector3>();
    public readonly List<Vector2> uv = new List<Vector2>();
    public readonly List<int> tri = new List<int>();

    // the picture: 1024 x 1024
    static Rect Part(float x, float y, float w, float h) => new Rect(x / 1024f, 1f - (y + h) / 1024f, w / 1024f, h / 1024f);
    static readonly Rect Front = Part(0, 0, 320, 1000), Sign = Part(336, 0, 333, 1000);
    static Rect Plain(int i) => Part(800, i * 110 + 40, 20, 20);
    static readonly Rect White = Plain(0), Dark = Plain(1), Light = Plain(2), Iron = Plain(3), Grey = Plain(4);

    public const float PlugHeight = 0.76f, PlugOut = 0.20f;                      // where the cable leaves a post: height, and in front of its middle

    Vector3 at; Quaternion look = Quaternion.identity;

    public void Post(Vector3 foot, Quaternion q)
    {
        at = foot; look = q;
        const float W = 0.28f, D = 0.17f, C = 0.045f, Lo = 0.10f, Hi = 1.85f;     // half sizes, cut corners, height of the body
        Box(-0.31f, -0.12f, -0.22f, 0.31f, Lo, 0.22f, Dark);
        // body: eight sides, the picture goes round the front corners
        var p = new[] { new Vector2(-W, D - C), new Vector2(-W + C, D), new Vector2(W - C, D), new Vector2(W, D - C), new Vector2(W, C - D), new Vector2(W - C, -D), new Vector2(C - W, -D), new Vector2(-W, C - D) };
        for (int i = 0; i < 8; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % 8]; bool front = i < 3;
            // seen from the front the picture's left is +x
            float U(float x) => front ? Mathf.Lerp(Front.xMax, Front.xMin, (x + W) / (2f * W)) : (i == 3 || i == 7 ? White : Grey).center.x;
            float lo = front ? Front.yMin : (i == 3 || i == 7 ? White : Grey).center.y, hi = front ? Front.yMax : lo;
            Vector2 d = b - a; var out_ = new Vector3(-d.y, 0f, d.x).normalized;
            Quad(new Vector3(a.x, Lo, a.y), new Vector3(b.x, Lo, b.y), new Vector3(b.x, Hi, b.y), new Vector3(a.x, Hi, a.y), out_,
                 new Vector2(U(a.x), lo), new Vector2(U(b.x), lo), new Vector2(U(b.x), hi), new Vector2(U(a.x), hi));
        }
        Box(-0.285f, Hi, -0.175f, 0.285f, Hi + 0.025f, 0.175f, Light);
        Box(-0.30f, Hi + 0.025f, -0.20f, 0.30f, Hi + 0.075f, 0.20f, Dark);
        Box(-0.055f, PlugHeight - 0.09f, D, 0.055f, PlugHeight + 0.09f, D + 0.07f, Iron);        // the plug in its holder
        // its cable: from the holder down and up again to the corner
        var line = new List<Vector3>();
        for (int i = 0; i <= 14; i++)
        {
            float t = i / 14f, k = 1f - t;
            line.Add(k * k * k * new Vector3(0f, PlugHeight - 0.08f, D + 0.05f) + 3f * k * k * t * new Vector3(0f, 0.02f, D + 0.16f) + 3f * k * t * t * new Vector3(0.42f, 0.05f, D + 0.06f) + t * t * t * new Vector3(W + 0.01f, 1.42f, 0.05f));
        }
        Tube(line, 0.016f, Iron);
    }

    public void Totem(Vector3 foot, Quaternion q)
    {
        at = foot; look = q;
        const float W = 0.55f, D = 0.09f, Lo = 0.05f, Hi = 3.35f;
        Box(-0.66f, -0.15f, -0.21f, 0.66f, Lo, 0.21f, Grey);
        for (int s = 1; s >= -1; s -= 2)
            Quad(new Vector3(-W * s, Lo, D * s), new Vector3(W * s, Lo, D * s), new Vector3(W * s, Hi, D * s), new Vector3(-W * s, Hi, D * s), new Vector3(0, 0, s),
                 new Vector2(Sign.xMax, Sign.yMin), new Vector2(Sign.xMin, Sign.yMin), new Vector2(Sign.xMin, Sign.yMax), new Vector2(Sign.xMax, Sign.yMax));
        for (int s = 1; s >= -1; s -= 2) Side(new Vector3(W * s, Lo, -D), new Vector3(W * s, Lo, D), new Vector3(W * s, Hi, D), new Vector3(W * s, Hi, -D), new Vector3(s, 0, 0), Dark);
        Side(new Vector3(-W, Hi, -D), new Vector3(W, Hi, -D), new Vector3(W, Hi, D), new Vector3(-W, Hi, D), Vector3.up, Light);
    }

    // ------------------------------------------------------------------ pieces
    void Box(float x0, float y0, float z0, float x1, float y1, float z1, Rect c)
    {
        Side(new Vector3(x0, y0, z1), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.forward, c);
        Side(new Vector3(x0, y0, z0), new Vector3(x1, y0, z0), new Vector3(x1, y1, z0), new Vector3(x0, y1, z0), Vector3.back, c);
        Side(new Vector3(x1, y0, z0), new Vector3(x1, y0, z1), new Vector3(x1, y1, z1), new Vector3(x1, y1, z0), Vector3.right, c);
        Side(new Vector3(x0, y0, z0), new Vector3(x0, y0, z1), new Vector3(x0, y1, z1), new Vector3(x0, y1, z0), Vector3.left, c);
        Side(new Vector3(x0, y1, z0), new Vector3(x1, y1, z0), new Vector3(x1, y1, z1), new Vector3(x0, y1, z1), Vector3.up, c);
    }

    void Side(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 out_, Rect colour) => Quad(a, b, c, d, out_, colour.center, colour.center, colour.center, colour.center);

    void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 out_, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int i = v.Count; bool right = Vector3.Dot(Vector3.Cross(b - a, c - a), out_) >= 0f;
        foreach (var p in new[] { a, b, c, d }) { v.Add(at + look * p); n.Add(look * out_); }
        uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
        tri.AddRange(right ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
    }

    void Tube(List<Vector3> line, float r, Rect c)
    {
        const int Round = 5; int first = v.Count;
        for (int i = 0; i < line.Count; i++)
        {
            Vector3 dir = (line[Mathf.Min(i + 1, line.Count - 1)] - line[Mathf.Max(i - 1, 0)]).normalized, x = Vector3.Cross(dir, Mathf.Abs(dir.z) > 0.9f ? Vector3.right : Vector3.forward).normalized, y = Vector3.Cross(x, dir);
            for (int k = 0; k < Round; k++)
            {
                float w = k * Mathf.PI * 2f / Round; var o = x * Mathf.Cos(w) + y * Mathf.Sin(w);
                v.Add(at + look * (line[i] + o * r)); n.Add(look * o); uv.Add(c.center);
                if (i + 1 == line.Count) continue;
                int p0 = first + i * Round + k, p1 = first + i * Round + (k + 1) % Round, p2 = p0 + Round, p3 = p1 + Round;
                tri.AddRange(new[] { p0, p2, p1, p1, p2, p3 });
            }
        }
    }
}
