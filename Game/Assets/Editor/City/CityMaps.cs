using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Clipper2Lib;
using UnityEditor;
using UnityEngine;

/// Two pictures of the city from above, computed on the processor:
///   World/Textures/WorldMap.png   light on the ground: r = sun past the buildings, g = sun past the trees, b = open sky, a = tone
///   World/radar.png               the map for the radar, north up, with Data/City/Radar.json
public static partial class CityBuilder
{
    const int MapSize = 2048;                 // pixels; 1 pixel = 1 metre
    const float MapHalf = 1024f;

    static void BakeWorldMap()
    {
        int n = MapSize; float px = 2f * MapHalf / n;
        var roof = new float[n * n]; var crownTop = new float[n * n]; var crownLow = new float[n * n];
        for (int i = 0; i < roof.Length; i++) { roof[i] = -1000f; crownTop[i] = -1000f; crownLow[i] = 1000f; }

        // ---- heights
        foreach (var q in layout.pieces)
        {
            var k = Prefab(q.kit); if (k == null) continue;
            string c = k.item.category;
            if (c == "tree")
            {
                float r = k.item.w * q.scale * 0.46f, h = k.item.h * q.scale, low = q.y + h * (q.kit == "poplar" || q.kit == "pine" ? 0.14f : 0.27f), top = q.y + h;
                int x0 = Mathf.FloorToInt((q.p.x - r + MapHalf) / px), x1 = Mathf.CeilToInt((q.p.x + r + MapHalf) / px), y0 = Mathf.FloorToInt((q.p.y - r + MapHalf) / px), y1 = Mathf.CeilToInt((q.p.y + r + MapHalf) / px);
                for (int y = Mathf.Max(0, y0); y <= Mathf.Min(n - 1, y1); y++)
                    for (int x = Mathf.Max(0, x0); x <= Mathf.Min(n - 1, x1); x++)
                    {
                        float dx = (x + 0.5f) * px - MapHalf - q.p.x, dy = (y + 0.5f) * px - MapHalf - q.p.y, d2 = (dx * dx + dy * dy) / (r * r);
                        if (d2 >= 1f) continue;
                        float s = Mathf.Sqrt(1f - d2), mid = (low + top) * 0.5f, half = (top - low) * 0.5f * s; int i = y * n + x;
                        crownTop[i] = Mathf.Max(crownTop[i], mid + half); crownLow[i] = Mathf.Min(crownLow[i], mid - half);
                    }
                continue;
            }
            if (k.solidLayer != Layers.Building || c == "fence" || c == "fountain" || k.item.h < 1.9f || q.kit == "fuel_station" || q.kit == "market_stall") continue;
            var m = Place(q);
            foreach (var part in k.far)
            {
                var raw = Read(part.Key);
                for (int t = 0; t < raw.t.Length; t += 3) Raster(roof, n, px, m.MultiplyPoint3x4(raw.v[raw.t[t]]), m.MultiplyPoint3x4(raw.v[raw.t[t + 1]]), m.MultiplyPoint3x4(raw.v[raw.t[t + 2]]));
            }
        }
        // the overpass throws a shadow too
        foreach (var e in graph.edges)
            if (e.Deck)
                for (float s = e.CutA; s < e.L - e.CutB - 4f; s += 4f)
                {
                    Vector3 a = e.On(s, -e.c.Half - 0.4f), b = e.On(s, e.c.Half + 0.4f), c = e.On(s + 4f, e.c.Half + 0.4f), d = e.On(s + 4f, -e.c.Half - 0.4f);
                    if (e.Rise(s) > 0.6f) { Raster(roof, n, px, a, b, c); Raster(roof, n, px, a, c, d); }
                }

        // ---- light
        var land_ = new float[n * n];
        Parallel.For(0, n, y => { for (int x = 0; x < n; x++) land_[y * n + x] = CityHeight.At((x + 0.5f) * px - MapHalf, (y + 0.5f) * px - MapHalf) + 0.15f; });
        float yaw = SunYaw * Mathf.Deg2Rad, tan = Mathf.Tan(SunHeight * Mathf.Deg2Rad); float sx = -Mathf.Sin(yaw), sy = -Mathf.Cos(yaw);     // towards the sun
        var sun = new float[n * n]; var leaf = new float[n * n]; var sky = new float[n * n];
        float highest = 0f; foreach (float h in roof) highest = Mathf.Max(highest, h);
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x; float g = land_[i];
                float block = 0f, through = 1f;
                for (float t = 1.2f; ; t += t < 40f ? 0.8f : 1.5f)
                {
                    float ray = g + t * tan;
                    if (ray > highest + 2f || t > 420f) break;
                    int X = (int)(x + 0.5f + sx * t / px), Y = (int)(y + 0.5f + sy * t / px);
                    if (X < 0 || Y < 0 || X >= n || Y >= n) break;
                    int j = Y * n + X;
                    float over = roof[j] - ray;
                    if (over > -2f) block = Mathf.Max(block, Mathf.Clamp01(over / (0.35f + t * 0.028f) + 0.5f));
                    if (ray < crownTop[j] && ray > crownLow[j]) through *= t < 40f ? 0.80f : 0.66f;
                    if (block >= 1f) break;
                }
                sun[i] = 1f - block; leaf[i] = 0.16f + 0.84f * through;
                // open sky: horizon in twelve directions
                float open = 0f;
                for (int a = 0; a < 12; a++)
                {
                    float c = Mathf.Cos(a * 0.5236f), s = Mathf.Sin(a * 0.5236f), up = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        float r = Reach[k]; int X = (int)(x + 0.5f + c * r / px), Y = (int)(y + 0.5f + s * r / px);
                        if (X < 0 || Y < 0 || X >= n || Y >= n) break;
                        up = Mathf.Max(up, (roof[Y * n + X] - g) / r);
                    }
                    up = Mathf.Max(0f, up); open += 1f / Mathf.Sqrt(1f + up * up);
                }
                open /= 12f; open *= open;
                float shade = crownTop[i] > -900f ? 0.72f : 1f;
                sky[i] = Mathf.Clamp01(0.12f + 0.88f * open) * shade;
            }
        });
        // light values grow into the footprints, so no dark seams show along sunny walls
        for (int pass = 0; pass < 3; pass++) { Grow(sun, roof, land_, n); Grow(leaf, roof, land_, n); Grow(sky, roof, land_, n, 0.72f); }
        Soften(leaf, n); Soften(sky, n);

        var col = new Color32[n * n];
        Parallel.For(0, n, y =>
        {
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x; float wx = (x + 0.5f) * px, wy = (y + 0.5f) * px;
                float tone = 0.5f + 0.30f * (Fbm(wx / 46f, wy / 46f) - 0.5f) + 0.34f * (Fbm(wx / 9f + 50f, wy / 9f) - 0.5f) + 0.22f * (Fbm(wx / 230f, wy / 230f + 90f) - 0.5f);
                col[i] = new Color32(B8(sun[i]), B8(leaf[i]), B8(sky[i]), B8(tone));
            }
        });
        SavePng(col, n, TexDir + "/WorldMap.png");
        Texture(TexDir + "/WorldMap.png", ti => { ti.sRGBTexture = false; ti.wrapMode = TextureWrapMode.Clamp; ti.anisoLevel = 1; }, 2048, TextureImporterFormat.ASTC_6x6, true);
    }
    static readonly float[] Reach = { 1.2f, 2.4f, 4f, 7f, 12f, 20f, 32f, 50f };
    static byte B8(float f) => (byte)Mathf.Clamp(Mathf.RoundToInt(f * 255f), 0, 255);
    static float Fbm(float x, float y) => Mathf.PerlinNoise(x + 100f, y + 100f) * 0.55f + Mathf.PerlinNoise(x * 2.1f + 300f, y * 2.1f + 300f) * 0.29f + Mathf.PerlinNoise(x * 4.3f + 500f, y * 4.3f + 500f) * 0.16f;

    static void Raster(float[] top, int n, float px, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector2 A = new Vector2((a.x + MapHalf) / px, (a.z + MapHalf) / px), B = new Vector2((b.x + MapHalf) / px, (b.z + MapHalf) / px), C = new Vector2((c.x + MapHalf) / px, (c.z + MapHalf) / px);
        float area = Plan2.Cross(B - A, C - A);
        if (Mathf.Abs(area) < 1e-4f) return;
        int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, B.x, C.x))), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(A.x, B.x, C.x))), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, B.y, C.y))), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(A.y, B.y, C.y)));
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++)
            {
                Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                float u = Plan2.Cross(B - p, C - p) / area, v = Plan2.Cross(C - p, A - p) / area, w = 1f - u - v;
                if (u < -0.02f || v < -0.02f || w < -0.02f) continue;
                int i = y * n + x; top[i] = Mathf.Max(top[i], a.y * u + b.y * v + c.y * w);
            }
    }

    static void Grow(float[] v, float[] roof, float[] land_, int n, float keep = 1f)
    {
        var src = (float[])v.Clone();
        Parallel.For(1, n - 1, y =>
        {
            for (int x = 1; x < n - 1; x++)
            {
                int i = y * n + x; if (roof[i] < land_[i] + 0.4f) continue;
                float s = 0f, w = 0f;
                for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++) { int j = i + dy * n + dx; if (roof[j] < land_[j] + 0.4f || src[j] < 0f) { s += Mathf.Abs(src[j]); w++; } }
                if (w > 0f) { v[i] = s / w * keep; roof[i] = -1000f; }
            }
        });
    }
    static void Soften(float[] v, int n)
    {
        var s = (float[])v.Clone();
        Parallel.For(1, n - 1, y => { for (int x = 1; x < n - 1; x++) { int i = y * n + x; v[i] = s[i] * 0.36f + (s[i - 1] + s[i + 1] + s[i - n] + s[i + n]) * 0.11f + (s[i - n - 1] + s[i - n + 1] + s[i + n - 1] + s[i + n + 1]) * 0.05f; } });
    }

    static void SavePng(Color32[] c, int n, string path)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false); t.SetPixels32(c); t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
    }

    // ---------------------------------------------------------------- radar picture
    [Serializable] class RadarInfo { public float x0, z0, width, depth; public int pixels; public string picture = WorldDir + "/radar.png"; }

    static void DrawRadar()
    {
        const int n = 4096, half = 1024; float k = n / (2f * half);
        var c = new Color32[n * n];
        for (int i = 0; i < c.Length; i++) c[i] = new Color32(196, 206, 176, 255);
        void Fill(Paths64 a, Color32 col)
        {
            if (a == null || a.Count == 0) return;
            var bb = Clipper.GetBounds(a); var xs = new List<KeyValuePair<double, int>>();
            for (int y = Mathf.Max(0, (int)((bb.top / 1000f + half) * k)); y <= Mathf.Min(n - 1, (int)((bb.bottom / 1000f + half) * k)); y++)
            {
                double wy = ((y + 0.5) / k - half) * 1000.0; xs.Clear();
                foreach (var p in a) for (int i = 0, j = p.Count - 1; i < p.Count; j = i++) { var q = p[j]; var r = p[i]; if ((q.Y > wy) != (r.Y > wy)) xs.Add(new KeyValuePair<double, int>(q.X + (wy - q.Y) / (double)(r.Y - q.Y) * (r.X - q.X), r.Y > q.Y ? 1 : -1)); }
                xs.Sort((u, v) => u.Key.CompareTo(v.Key)); int w = 0;
                for (int i = 0; i + 1 < xs.Count; i++) { w += xs[i].Value; if (w == 0) continue; int x0 = Mathf.Max(0, Mathf.CeilToInt((float)(xs[i].Key / 1000.0 + half) * k - 0.5f)), x1 = Mathf.Min(n - 1, Mathf.FloorToInt((float)(xs[i + 1].Key / 1000.0 + half) * k - 0.5f)); for (int x = x0; x <= x1; x++) c[y * n + x] = col; }
            }
        }
        Fill(land.outside, new Color32(206, 208, 172, 255));
        foreach (var b in land.blocks) Fill(b.area, b.name == "mahalla" || b.name == "chorsu" || b.name == "home" || b.name == "northwest" ? new Color32(226, 214, 190, 255) : b.name == "square" || b.name == "majlis" || b.name == "maydon" || b.name == "minor" || b.name == "tv_tower" ? new Color32(176, 204, 146, 255) : new Color32(222, 222, 204, 255));
        foreach (var kv in layout.areas) foreach (var a in kv.Value) Fill(a.area, a.water ? new Color32(120, 176, 214, 255) : a.layer == GroundLayer.Grass ? new Color32(176, 204, 146, 255) : a.layer == GroundLayer.Granite || a.layer == GroundLayer.Paving ? new Color32(236, 230, 214, 255) : a.kerb ? new Color32(238, 238, 234, 255) : new Color32(214, 208, 184, 255));
        Fill(land.canal, new Color32(110, 170, 212, 255));
        foreach (var q in layout.pieces) { var it = kit[q.kit]; if (it == null || !(q.building || q.own) || it.h < 2.5f) continue; Fill(Poly.Many(new[] { Plan2.Box(q.p, it.w * q.scale * 0.5f, it.d * q.scale * 0.5f, q.yaw) }), q.own ? new Color32(222, 150, 92, 255) : it.category == "mahalla" ? new Color32(200, 176, 146, 255) : new Color32(188, 184, 176, 255)); }
        // streets: rim, then surface
        foreach (float grow in new[] { 2.2f, 0f })
        {
            foreach (var e in graph.edges)
            {
                if (e.Deck) continue;
                var line = new List<Vector2>(); foreach (float s in RoadMesher.Rows(e, e.CutA - 0.5f, e.L - e.CutB + 0.5f, 10f)) line.Add(e.At(s, 0f));
                Fill(Poly.Band(line, 2f * (e.c.Half + grow)), grow > 0f ? new Color32(150, 146, 136, 255) : e.c.rank >= 4 ? new Color32(255, 214, 120, 255) : e.c.rank >= 2 ? new Color32(255, 255, 255, 255) : new Color32(250, 248, 240, 255));
            }
            foreach (var j in graph.nodes) Fill(grow > 0f ? Poly.Grow(Poly.Many(new[] { j.outline }), grow) : Poly.Many(new[] { j.outline }), grow > 0f ? new Color32(150, 146, 136, 255) : j.Rank >= 4 ? new Color32(255, 214, 120, 255) : new Color32(255, 255, 255, 255));
        }
        foreach (var e in graph.edges) if (e.Deck) foreach (float grow in new[] { 2.2f, 0f }) Fill(Poly.Band(new List<Vector2> { e.At(e.CutA - 1f, 0f), e.At(e.L * 0.5f, 0f), e.At(e.L - e.CutB + 1f, 0f) }, 2f * (e.c.Half + grow)), grow > 0f ? new Color32(120, 116, 108, 255) : new Color32(255, 204, 100, 255));

        // half size with smooth edges
        const int m = n / 2; var o = new Color32[m * m];
        Parallel.For(0, m, y => { for (int x = 0; x < m; x++) { int i = y * 2 * n + x * 2; Color32 a = c[i], b = c[i + 1], d = c[i + n], e = c[i + n + 1]; o[y * m + x] = new Color32((byte)((a.r + b.r + d.r + e.r) / 4), (byte)((a.g + b.g + d.g + e.g) / 4), (byte)((a.b + b.b + d.b + e.b) / 4), 255); } });
        SavePng(o, m, WorldDir + "/radar.png");
        Texture(WorldDir + "/radar.png", ti => { ti.wrapMode = TextureWrapMode.Clamp; ti.sRGBTexture = true; ti.alphaSource = TextureImporterAlphaSource.None; }, 2048, TextureImporterFormat.ASTC_6x6, true);
        File.WriteAllText(DataDir + "/Radar.json", JsonUtility.ToJson(new RadarInfo { x0 = -half, z0 = -half, width = 2f * half, depth = 2f * half, pixels = m }, true));
        AssetDatabase.ImportAsset(DataDir + "/Radar.json");
    }
}
