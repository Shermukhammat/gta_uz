using UnityEngine;

/// Draws HUD sprites in code (anti-aliased signed-distance shapes), so the UI needs no image files.
/// Every sprite is generated once at startup.
public static class HudArt
{
    public delegate Color Shader2D(float x, float y);

    public static Sprite Make(int w, int h, Shader2D shade, Vector2? pivot = null)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            name = "HudArt"
        };
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        for (int x = 0; x < w; x++)
            px[y * w + x] = shade(x + 0.5f, y + 0.5f);
        t.SetPixels32(px);
        t.Apply(false, true);
        return Sprite.Create(t, new Rect(0, 0, w, h), pivot ?? new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // ---- distance functions (negative = inside) -------------------------------------------
    public static float Coverage(float sdf) => Mathf.Clamp01(0.5f - sdf);

    public static float RoundRect(float x, float y, float cx, float cy, float halfW, float halfH, float r)
    {
        float qx = Mathf.Abs(x - cx) - halfW + r, qy = Mathf.Abs(y - cy) - halfH + r;
        float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
    }

    public static float Circle(float x, float y, float cx, float cy, float r)
    {
        float dx = x - cx, dy = y - cy;
        return Mathf.Sqrt(dx * dx + dy * dy) - r;
    }

    public static float Triangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
    {
        Vector2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
        Vector2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
        Vector2 pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
        Vector2 pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
        Vector2 pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
        float s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
        float dx = Mathf.Min(Mathf.Min(Vector2.Dot(pq0, pq0), Vector2.Dot(pq1, pq1)), Vector2.Dot(pq2, pq2));
        float dy = Mathf.Min(Mathf.Min(s * (v0.x * e0.y - v0.y * e0.x), s * (v1.x * e1.y - v1.y * e1.x)), s * (v2.x * e2.y - v2.y * e2.x));
        return -Mathf.Sqrt(dx) * Mathf.Sign(dy);
    }

    /// Paint src over dst with extra coverage a (straight alpha).
    public static Color Over(Color dst, Color src, float a)
    {
        a *= src.a;
        float oa = a + dst.a * (1f - a);
        if (oa < 1e-5f) return new Color(0, 0, 0, 0);
        Color o = (src * a + dst * (dst.a * (1f - a))) / oa;
        o.a = oa;
        return o;
    }

    // ---- ready-made shapes ------------------------------------------------------------------
    static readonly Color Clear = new Color(0, 0, 0, 0);

    /// Metal pedal with grip ridges and a coloured top cap.
    public static Sprite Pedal(int w, int h, Color accent)
    {
        float r = Mathf.Min(w, h) * 0.16f;
        return Make(w, h, (x, y) =>
        {
            float d = RoundRect(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 3f, h * 0.5f - 3f, r);
            if (d > 1f) return Clear;
            float t = y / h;
            Color c = Color.Lerp(new Color(0.13f, 0.14f, 0.16f), new Color(0.30f, 0.31f, 0.34f), t);
            // soft vertical sheen
            float sheen = 1f - Mathf.Abs(x / w - 0.35f) * 2.2f;
            c += new Color(0.07f, 0.07f, 0.08f) * Mathf.Clamp01(sheen);
            // grip ridges inside an inset area
            float inset = 18f;
            if (RoundRect(x, y, w * 0.5f, h * 0.5f - 6f, w * 0.5f - inset, h * 0.5f - inset - 10f, r * 0.5f) < 0f)
            {
                float ry = Mathf.Repeat(y, 20f);
                if (ry < 5f) c *= 0.5f;
                else if (ry < 7f) c += new Color(0.10f, 0.10f, 0.11f);
            }
            // coloured top cap
            if (y > h - 16f) c = Color.Lerp(c, accent, 0.85f);
            // rim
            if (d > -3.5f) c = Color.Lerp(c, new Color(0.78f, 0.80f, 0.84f), 0.85f);
            c.a = 0.95f * Coverage(d);
            return c;
        });
    }

    /// Plain shape for the press glow, same outline as Pedal.
    public static Sprite PedalGlow(int w, int h)
    {
        float r = Mathf.Min(w, h) * 0.16f;
        return Make(w, h, (x, y) =>
        {
            float d = RoundRect(x, y, w * 0.5f, h * 0.5f, w * 0.5f - 3f, h * 0.5f - 3f, r);
            return new Color(1, 1, 1, Coverage(d));
        });
    }

    /// Dark glass disc with a light rim.
    public static Sprite GlassCircle(int size)
    {
        float c0 = size * 0.5f, R = size * 0.5f - 2f;
        return Make(size, size, (x, y) =>
        {
            float d = Circle(x, y, c0, c0, R);
            if (d > 1f) return Clear;
            float k = Mathf.Clamp01(Mathf.Sqrt((x - c0) * (x - c0) + (y - c0) * (y - c0)) / R);
            Color c = Color.Lerp(new Color(0.16f, 0.18f, 0.22f, 0.62f), new Color(0.05f, 0.06f, 0.08f, 0.62f), k);
            if (y > c0) c += new Color(0.05f, 0.05f, 0.06f, 0f) * ((y - c0) / R);     // top highlight
            if (d > -4f) c = new Color(0.85f, 0.9f, 1f, 0.55f);                          // rim
            else if (d > -7f) c = Color.Lerp(c, new Color(0, 0, 0, 0.7f), 0.6f);          // inner shadow
            c.a *= Coverage(d);
            return c;
        });
    }

    public static Sprite Disc(int size)
    {
        float c0 = size * 0.5f;
        return Make(size, size, (x, y) => new Color(1, 1, 1, Coverage(Circle(x, y, c0, c0, c0 - 2f))));
    }

    /// Rounded solid arrow pointing right (dir = 1) or left (dir = -1).
    public static Sprite Arrow(int size, int dir)
    {
        float s = size;
        var a = new Vector2(s * 0.30f, s * 0.18f);
        var b = new Vector2(s * 0.30f, s * 0.82f);
        var c = new Vector2(s * 0.80f, s * 0.50f);
        return Make(size, size, (x, y) =>
        {
            float px = dir > 0 ? x : s - x;
            float d = Triangle(new Vector2(px, y), a, b, c) - s * 0.05f;
            return new Color(1, 1, 1, Coverage(d));
        });
    }

    /// Circular "reset" arrow.
    public static Sprite ResetIcon(int size)
    {
        float c0 = size * 0.5f, R = size * 0.30f, th = size * 0.07f;
        // arrow head at the end of the arc (angle 60 deg)
        float ang = 60f * Mathf.Deg2Rad;
        Vector2 tip = new Vector2(c0 + Mathf.Cos(ang) * R, c0 + Mathf.Sin(ang) * R);
        Vector2 tangent = new Vector2(-Mathf.Sin(ang), Mathf.Cos(ang));      // counter-clockwise
        Vector2 normal = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang));
        Vector2 p0 = tip + tangent * (size * 0.16f);
        Vector2 p1 = tip + normal * (size * 0.15f);
        Vector2 p2 = tip - normal * (size * 0.15f);
        return Make(size, size, (x, y) =>
        {
            float dx = x - c0, dy = y - c0;
            float a = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
            float ring = Mathf.Abs(Mathf.Sqrt(dx * dx + dy * dy) - R) - th * 0.5f;
            bool gap = a > 60f && a < 115f;
            float d = gap ? 99f : ring;
            d = Mathf.Min(d, Triangle(new Vector2(x, y), p0, p1, p2));
            return new Color(1, 1, 1, Coverage(d));
        });
    }

    /// Thin full ring (used as a radial-filled Image for the speed arc).
    public static Sprite Ring(int size, float outer, float thickness)
    {
        float c0 = size * 0.5f;
        return Make(size, size, (x, y) =>
        {
            float r = Mathf.Sqrt((x - c0) * (x - c0) + (y - c0) * (y - c0));
            float d = Mathf.Abs(r - (outer - thickness * 0.5f)) - thickness * 0.5f;
            return new Color(1, 1, 1, Coverage(d));
        });
    }

    /// Speedometer dial: dark disc, rim and tick marks along a 270 deg sweep (225 deg -> -45 deg).
    public static Sprite GaugeDial(int size, int maxKmh, int minorStep, int majorStep, float redFrom)
    {
        float c0 = size * 0.5f, R = size * 0.5f - 2f;
        float tickOuter = R - 22f, minorLen = 10f, majorLen = 20f;
        return Make(size, size, (x, y) =>
        {
            float dx = x - c0, dy = y - c0;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float d = r - R;
            if (d > 1f) return Clear;
            float k = Mathf.Clamp01(r / R);
            Color c = Color.Lerp(new Color(0.10f, 0.11f, 0.14f, 0.80f), new Color(0.02f, 0.02f, 0.03f, 0.85f), k * k);
            if (d > -3f) c = new Color(0.7f, 0.75f, 0.82f, 0.9f);                       // outer rim
            else if (d > -6f) c = new Color(0f, 0f, 0f, 0.9f);

            // ticks
            float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;                            // -180..180
            float fromStart = Mathf.Repeat(225f - ang, 360f);                           // 0 at start, grows clockwise
            if (fromStart <= 272f && r > tickOuter - majorLen - 1f && r < tickOuter + 1f)
            {
                float kmh = fromStart / 270f * maxKmh;
                float nearest = Mathf.Round(kmh / minorStep) * minorStep;
                if (nearest >= 0f && nearest <= maxKmh)
                {
                    bool major = Mathf.Abs(Mathf.Repeat(nearest, majorStep)) < 0.01f;
                    float len = major ? majorLen : minorLen;
                    float tickAngleDist = Mathf.Abs(kmh - nearest) / maxKmh * 270f * Mathf.Deg2Rad * r;
                    float halfW = major ? 2.2f : 1.3f;
                    float across = tickAngleDist - halfW;
                    float along = Mathf.Max(r - tickOuter, (tickOuter - len) - r);
                    float td = Mathf.Max(across, along);
                    Color tc = nearest >= redFrom ? new Color(1f, 0.25f, 0.2f, 1f) : new Color(0.92f, 0.95f, 1f, 1f);
                    c = Over(c, tc, Coverage(td));
                }
            }
            c.a *= Coverage(d);
            return c;
        });
    }

    /// Needle pointing up, pivot near its base.
    public static Sprite Needle(int w, int h, int tail)
    {
        return Make(w, h, (x, y) =>
        {
            float t = Mathf.Clamp01((y - tail) / (h - tail));
            float half = Mathf.Lerp(w * 0.42f, 1.2f, t);
            float d = Mathf.Max(Mathf.Abs(x - w * 0.5f) - half, Mathf.Max(-y + 1f, y - (h - 1f)));
            Color c = Color.Lerp(new Color(1f, 0.35f, 0.2f), new Color(1f, 0.15f, 0.1f), t);
            c.a = Coverage(d);
            return c;
        }, new Vector2(0.5f, (float)tail / h));
    }
}
