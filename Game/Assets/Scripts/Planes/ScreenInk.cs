using System.Collections.Generic;
using UnityEngine;

/// Draws on the screens of a cockpit: lines, areas, numbers and words as one mesh of coloured quads. A page is measured in millimetres from its left
/// lower corner. Nothing is allocated once the lists have grown; what a picture does not need any more is pressed flat.
public class ScreenInk
{
    readonly List<Vector3> at = new List<Vector3>(4096); readonly List<Color32> ink = new List<Color32>(4096); readonly List<int> tris = new List<int>(8192);
    Vector3 o, x, y; Rect clip; bool cut; int most;

    public int Quads => at.Count / 4;
    public IReadOnlyList<Vector3> Points => at;
    public IReadOnlyList<Color32> Inks => ink;
    public float W { get; private set; }
    public float H { get; private set; }

    public void Clear() { at.Clear(); ink.Clear(); cut = false; }

    /// The next page: its left lower corner and its two sides, in the space of the mesh.
    public void Page(Vector3 corner, Vector3 right, Vector3 up)
    {
        o = corner; W = right.magnitude * 1000f; H = up.magnitude * 1000f; x = right / Mathf.Max(W, 0.001f); y = up / Mathf.Max(H, 0.001f); Whole();
    }

    /// Only a part of the page: a window of its own, with its own corner.
    public void Part(Vector3 corner, Vector3 right, Vector3 up, float l, float b, float w, float h)
    {
        Page(corner, right, up); o += x * l + y * b; W = w; H = h; Whole();
    }

    /// Lines end at this frame.
    public void Clip(float l, float b, float w, float h) { clip = new Rect(l, b, w, h); cut = true; }
    public void Whole() { clip = new Rect(0f, 0f, W, H); cut = true; }

    Vector3 P(float a, float b) => o + x * a + y * b;

    void Put(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color32 k) { at.Add(a); at.Add(b); at.Add(c); at.Add(d); ink.Add(k); ink.Add(k); ink.Add(k); ink.Add(k); }

    public void Box(float l, float b, float w, float h, Color32 k)
    {
        float r = Mathf.Min(l + w, clip.xMax), t = Mathf.Min(b + h, clip.yMax); l = Mathf.Max(l, clip.xMin); b = Mathf.Max(b, clip.yMin); if (r <= l || t <= b) return;
        Put(P(l, b), P(l, t), P(r, t), P(r, b), k);
    }

    public void Frame(float l, float b, float w, float h, float thick, Color32 k)
    {
        Box(l, b, w, thick, k); Box(l, b + h - thick, w, thick, k); Box(l, b + thick, thick, h - 2f * thick, k); Box(l + w - thick, b + thick, thick, h - 2f * thick, k);
    }

    public void Line(float ax, float ay, float bx, float by, float thick, Color32 k)
    {
        if (cut && !Inside(ref ax, ref ay, ref bx, ref by)) return;
        float dx = bx - ax, dy = by - ay, l = Mathf.Sqrt(dx * dx + dy * dy); if (l < 1e-4f) return; float nx = -dy / l * thick * 0.5f, ny = dx / l * thick * 0.5f;
        Put(P(ax + nx, ay + ny), P(bx + nx, by + ny), P(bx - nx, by - ny), P(ax - nx, ay - ny), k);
    }

    /// Cuts a line at the frame (Liang and Barsky). false = nothing of it is inside.
    bool Inside(ref float ax, ref float ay, ref float bx, ref float by)
    {
        float dx = bx - ax, dy = by - ay, from = 0f, to = 1f;
        if (!Edge(-dx, ax - clip.xMin, ref from, ref to) || !Edge(dx, clip.xMax - ax, ref from, ref to) || !Edge(-dy, ay - clip.yMin, ref from, ref to) || !Edge(dy, clip.yMax - ay, ref from, ref to)) return false;
        bx = ax + dx * to; by = ay + dy * to; ax += dx * from; ay += dy * from; return true;
    }
    static bool Edge(float p, float q, ref float from, ref float to)
    {
        if (Mathf.Abs(p) < 1e-6f) return q >= 0f;
        float r = q / p; if (p < 0f) { if (r > to) return false; if (r > from) from = r; } else { if (r < from) return false; if (r < to) to = r; }
        return true;
    }

    public void Ring(float cx, float cy, float r, float thick, Color32 k, int parts = 20, float from = 0f, float to = 360f)
    {
        float a = from * Mathf.Deg2Rad, step = (to - from) * Mathf.Deg2Rad / parts, px = cx + Mathf.Sin(a) * r, py = cy + Mathf.Cos(a) * r;
        for (int i = 1; i <= parts; i++) { float qx = cx + Mathf.Sin(a + step * i) * r, qy = cy + Mathf.Cos(a + step * i) * r; Line(px, py, qx, qy, thick, k); px = qx; py = qy; }
    }

    public void Disc(float cx, float cy, float r, Color32 k, int parts = 12)
    {
        Vector3 m = P(cx, cy);
        for (int i = 0; i < parts; i += 2)
        {
            float a = i * Mathf.PI * 2f / parts, b = (i + 1) * Mathf.PI * 2f / parts, c = (i + 2) * Mathf.PI * 2f / parts;
            Put(m, P(cx + Mathf.Sin(a) * r, cy + Mathf.Cos(a) * r), P(cx + Mathf.Sin(b) * r, cy + Mathf.Cos(b) * r), P(cx + Mathf.Sin(c) * r, cy + Mathf.Cos(c) * r), k);
        }
    }

    public void Tri(float ax, float ay, float bx, float by, float cx, float cy, Color32 k) { Vector3 a = P(ax, ay); Put(a, P(bx, by), P(cx, cy), a, k); }

    readonly Vector2[] poly = new Vector2[8];
    /// What of a rectangle lies on the side of a line to which (nx, ny) looks: the sky over a leaning horizon.
    public void Half(float l, float b, float w, float h, float px, float py, float nx, float ny, Color32 k)
    {
        int n = 0; Vector2 p = new Vector2(l, b); float dp = (p.x - px) * nx + (p.y - py) * ny;
        for (int i = 1; i <= 4; i++)
        {
            Vector2 q = i == 1 ? new Vector2(l, b + h) : i == 2 ? new Vector2(l + w, b + h) : i == 3 ? new Vector2(l + w, b) : new Vector2(l, b); float dq = (q.x - px) * nx + (q.y - py) * ny;
            if (dp >= 0f) poly[n++] = p; if (dp >= 0f != dq >= 0f) poly[n++] = p + (q - p) * (dp / (dp - dq)); p = q; dp = dq;
        }
        for (int i = 1; i + 1 < n; i += 2) { Vector2 c = poly[i + 1], d = i + 2 < n ? poly[i + 2] : poly[0]; Put(P(poly[0].x, poly[0].y), P(poly[i].x, poly[i].y), P(c.x, c.y), P(d.x, d.y), k); }
    }

    // ------------------------------------------------------------------ letters: strokes on a grid four wide and six high
    static readonly string[] Font = new string[128];
    static ScreenInk()
    {
        void F(char c, string s) => Font[c] = s;
        F('0', "01 05 16 36 45 41 30 10 01"); F('1', "15 26 20"); F('2', "05 16 36 45 44 00 40"); F('3', "06 46 24 34 43 41 30 10 01"); F('4', "36 02 42|34 30"); F('5', "46 06 03 33 42 41 30 10 01"); F('6', "36 16 05 01 10 30 41 42 33 03");
        F('7', "06 46 10"); F('8', "13 04 05 16 36 45 44 33 13 02 01 10 30 41 42 33"); F('9', "10 30 41 45 36 16 05 04 13 43"); F('A', "00 04 26 44 40|02 42"); F('B', "00 06 36 45 44 33 03|33 42 41 30 00"); F('C', "45 36 16 05 01 10 30 41");
        F('D', "00 06 26 44 42 20 00"); F('E', "46 06 00 40|03 33"); F('F', "46 06 00|03 33"); F('G', "45 36 16 05 01 10 30 41 43 23"); F('H', "06 00|46 40|03 43"); F('I', "26 20"); F('J', "46 41 30 10 01"); F('K', "06 00|46 03 40"); F('L', "06 00 40");
        F('M', "00 06 23 46 40"); F('N', "00 06 40 46"); F('O', "01 05 16 36 45 41 30 10 01"); F('P', "00 06 36 45 44 33 03"); F('Q', "01 05 16 36 45 41 30 10 01|22 40"); F('R', "00 06 36 45 44 33 03|23 40"); F('S', "45 36 16 05 04 13 33 42 41 30 10 01");
        F('T', "06 46|26 20"); F('U', "06 01 10 30 41 46"); F('V', "06 20 46"); F('W', "06 10 24 30 46"); F('X', "06 40|00 46"); F('Y', "06 23 46|23 20"); F('Z', "06 46 00 40"); F('-', "13 33"); F('.', "20 21"); F(':', "21 22|24 25"); F('/', "00 46"); F('+', "13 33|22 24");
        F('%', "05 06|00 46|40 41"); F('\'', "26 25");
    }

    public static bool Knows(char c) => c == ' ' || c < 128 && Font[c] != null;
    /// How wide a word is.
    public static float Wide(int letters, float high) => letters <= 0 ? 0f : (letters * 5.8f - 1.8f) * high / 6f;

    /// A letter of this height with its left lower corner here.
    public void Letter(char c, float l, float b, float high, Color32 k)
    {
        string s = c < 128 ? Font[c] : null; if (s == null) return; float u = high / 6f, thick = Mathf.Max(0.9f, high * 0.115f), px = 0f, py = 0f; bool pen = false;
        for (int i = 0; i < s.Length; i++)
        {
            if (s[i] == ' ') continue; if (s[i] == '|') { pen = false; continue; }
            float qx = l + (s[i] - '0') * u, qy = b + (s[i + 1] - '0') * u; i++; if (pen) Line(px, py, qx, qy, thick, k); px = qx; py = qy; pen = true;
        }
    }

    /// side: 0 = begins here, 0.5 = its middle is here, 1 = ends here.
    public void Word(string s, float l, float b, float high, Color32 k, float side = 0f)
    {
        l -= Wide(s.Length, high) * side; for (int i = 0; i < s.Length; i++) Letter(s[i], l + i * 5.8f * high / 6f, b, high, k);
    }

    /// A number without making a string. least = so many digits, zeros in front.
    public void Number(int n, float l, float b, float high, Color32 k, float side = 0f, int least = 1)
    {
        bool minus = n < 0; if (minus) n = -n; int d = 1; for (int q = n; q >= 10; q /= 10) d++; if (d < least) d = least; int all = d + (minus ? 1 : 0); l -= Wide(all, high) * side; float step = 5.8f * high / 6f;
        if (minus) { Letter('-', l, b, high, k); l += step; }
        for (int i = d - 1; i >= 0; i--) { Letter((char)('0' + n % 10), l + i * step, b, high, k); n /= 10; }
    }

    /// With one digit behind the point.
    public void Tenths(float v, float l, float b, float high, Color32 k, float side = 0f)
    {
        int n = Mathf.RoundToInt(Mathf.Abs(v) * 10f), d = 1; for (int q = n / 10; q >= 10; q /= 10) d++; bool minus = v < 0f && n > 0; float step = 5.8f * high / 6f, dot = step * 0.55f, wide = Wide(d + (minus ? 1 : 0), high) + dot + 4f * high / 6f + 1.8f * high / 6f; l -= wide * side;
        if (minus) { Letter('-', l, b, high, k); l += step; }
        Number(n / 10, l, b, high, k); l += d * step; Letter('.', l - 2f * high / 6f, b, high, k); Number(n % 10, l + dot, b, high, k);
    }

    /// Into the mesh. Its triangles are only made anew when it grows.
    public void Into(Mesh m)
    {
        int n = at.Count; while (at.Count < most) { at.Add(Vector3.zero); ink.Add(default); }
        if (n > most) { most = (n / 4 + 64) * 4; while (at.Count < most) { at.Add(Vector3.zero); ink.Add(default); } for (int i = tris.Count / 6 * 4; i < most; i += 4) { tris.Add(i); tris.Add(i + 1); tris.Add(i + 2); tris.Add(i); tris.Add(i + 2); tris.Add(i + 3); } m.SetVertices(at); m.SetColors(ink); m.SetTriangles(tris, 0); }
        else { m.SetVertices(at); m.SetColors(ink); }
    }
}
