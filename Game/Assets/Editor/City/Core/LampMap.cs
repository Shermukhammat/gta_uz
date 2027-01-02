using System.Collections.Generic;
using UnityEngine;

/// The lamps of the city: from the list of everything that stands in it come the light on the ground (one picture from above) and the glowing heads.
/// Only calculations, so that the preview tool can use it without Unity (Tools/sim/Look.cs). NightBuilder.cs makes the files for the game.
public sealed class LampMap
{
    public const int Size = 2048; public const float From = -1700f, Width = 3400f;      // the city with the hangar in the west and the airport in the east
    const float Full = 1.6f;                            // light that is white in the picture

    public readonly float[] light = new float[Size * Size * 3];
    /// A glowing lamp: linear colour, half width in metres. apart: it lights no street, so cars do not mirror it (runways, warning lights of towers).
    public struct Head { public Vector3 at; public Color color; public float size; public bool apart; }
    public readonly List<Head> heads = new List<Head>();

    public static readonly Color Amber = new Color(1f, 0.56f, 0.20f), Warm = new Color(1f, 0.74f, 0.42f), White = new Color(0.92f, 0.95f, 1f), Shop = new Color(1f, 0.90f, 0.72f), Red = new Color(1f, 0.035f, 0.02f);

    /// One thing of the city. Everything that has no lamp is ignored.
    public void Add(string model, Vector3 p, float yaw)
    {
        float a = yaw * Mathf.Deg2Rad; var fwd = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); var side = new Vector2(fwd.y, -fwd.x);
        Vector2 At(float x, float z) => new Vector2(p.x, p.z) + side * x + fwd * z;
        void Lamp(float x, float y, float z, Color c, float size, bool apart = false) { var q = At(x, z); heads.Add(new Head { at = new Vector3(q.x, p.y + y, q.y), color = c, size = size, apart = apart }); }
        void Ring(float y, float r, float size) { foreach (var (x, z) in new[] { (1f, 1f), (-1f, 1f), (1f, -1f), (-1f, -1f) }) Lamp(x * r, y, z * r, Red, size, true); }
        void Front(float half, float z, Color c, float much) { for (float x = -half + 1.5f; x <= half - 1.4f; x += 3f) Spot(At(x, z), 4.6f, c * much); }

        if (model == "lamp_single") { Lamp(0f, 8.93f, 2.06f, Amber, 0.55f); Street(At(0f, 2.06f), side, fwd, 9f, Amber); }
        else if (model == "lamp_double") foreach (int s in new[] { 1, -1 }) { Lamp(0f, 9.53f, 2.06f * s, Warm, 0.6f); Street(At(0f, 2.06f * s), side, fwd * s, 9.6f, Warm); }
        else if (model == "utility_pole") { Lamp(0f, 6.88f, 1.28f, Amber, 0.42f); Street(At(0f, 1.28f), side, fwd, 7f, Amber * 0.72f); }
        else if (model.StartsWith("shop_a")) Front(5f, 5.2f, Shop, 0.42f);
        else if (model.StartsWith("shop_b")) Front(7f, 5.9f, Shop, 0.42f);
        else if (model.StartsWith("shop_c")) Front(6f, 6.4f, Shop, 0.42f);
        else if (model.StartsWith("shop_d")) Front(11f, 5.9f, Shop, 0.42f);
        else if (model.StartsWith("supermarket")) Front(16f, 13.5f, White, 0.75f);
        else if (model == "mall") Front(34f, 27f, White, 0.7f);
        else if (model.StartsWith("kiosk")) Spot(At(0f, 2.6f), 3.6f, Shop * 0.55f);
        else if (model.StartsWith("choyxona")) { Spot(At(0f, 3f), 9f, Warm * 0.5f); Spot(At(0f, 8f), 7f, Warm * 0.35f); }
        else if (model.StartsWith("market_stall")) Spot(At(0f, 1.6f), 3.4f, Shop * 0.35f);
        else if (model == "metro_entrance") { Spot(At(0f, 5f), 6.5f, White * 0.8f); Spot(At(0f, 0f), 4f, White * 0.5f); }
        else if (model == "bus_stop") Spot(At(0f, 0.6f), 4.2f, White * 0.55f);
        else if (model.StartsWith("billboard")) Spot(At(0f, 3f), 5f, White * 0.28f);
        else if (model == "fuel_station") { foreach (float x in new[] { -10f, -5f, 0f, 5f, 10f }) foreach (float z in new[] { 0.6f, 3.6f, 6.6f }) Lamp(x, 5.28f, z, White, 0.3f); for (float x = -10f; x < 11f; x += 5f) for (float z = -1f; z < 9f; z += 4.5f) Spot(At(x, z), 7f, White * 0.42f); Front(8f, -2.6f, White, 0.35f); }
        else if (model == "home_garage") { foreach (float x in new[] { -8.1f, -4.375f }) { Lamp(x, 2.55f, -1.66f, Warm, 0.13f, true); Spot(At(x, 0.9f), 7.5f, Warm * 0.7f); } Lamp(3.1f, 2.72f, 1.1f, Warm, 0.12f, true); Spot(At(3.1f, 1.7f), 5.5f, Warm * 0.9f); }
        // the thieves' garage (Blender/kit/thieves.py): one lamp burns inside, where the corners of the model say how much of it arrives, one on an arm
        else if (model == "thieves") { Lamp(0.1f, 2.19f, -4.1f, Warm, 0.10f, true); Spot(At(0.1f, -3.6f), 5f, Warm * 0.25f); Lamp(-1.8f, 2.78f, 0.70f, Warm, 0.17f, true); Spot(At(-1.8f, 3.4f), 5.6f, Warm * 0.8f); }
        // planes must see them
        else if (model == "tv_tower") { Lamp(0f, 229.8f, 0f, Red, 0.9f, true); Lamp(0f, 187f, 1.2f, Red, 0.7f, true); Lamp(0f, 187f, -1.2f, Red, 0.7f, true); Ring(137.4f, 5.1f, 0.7f); Ring(82.6f, 5.9f, 0.7f); }
        else if (model == "nest_one") { Lamp(0f, 168f, 0f, Red, 0.8f, true); Ring(149.6f, 6.9f, 0.55f); Ring(110.6f, 13.6f, 0.55f); }
        else if (model == "hotel_uzbekistan") foreach (float x in new[] { -48f, 48f }) Lamp(x, 63f, 0f, Red, 0.5f, true);
        else if (model == "hospital" || model == "school" || model.StartsWith("office") || model.StartsWith("city_tower")) for (float x = -8f; x < 9f; x += 8f) Spot(At(x, model == "city_tower_a_b" ? 18f : model == "city_tower_b" ? 15f : 12f), 6.5f, White * 0.4f);
    }

    /// A street lamp throws a long oval along the street and looks a little to the middle of the road.
    void Street(Vector2 head, Vector2 along, Vector2 ahead, float high, Color c)
    {
        float reach = high * 3.1f;
        Each(head, reach, (i, d) =>
        {
            float u = Vector2.Dot(d, along) / high, v = (Vector2.Dot(d, ahead) - high * 0.28f) / high, w = v > 0f ? v / 1.15f : v / 0.85f;
            // light falls with the distance, but the glass of the lamp sends more of it far along the street
            float far = 1f / Mathf.Pow(1f + (u * u * 0.34f + v * v) * 0.9f, 1.5f), edge = Mathf.Clamp01(1.25f - (u * u / (2.15f * 2.15f) + w * w / (1.9f * 1.9f)) * 1.25f);
            Put(i, c, far * edge * edge);
        });
    }

    public void Spot(Vector2 at, float radius, Color c) => Each(at, radius, (i, d) => { float k = 1f - d.sqrMagnitude / (radius * radius); if (k > 0f) Put(i, c, k * k); });

    void Put(int i, Color c, float k) { light[3 * i] += c.r * k; light[3 * i + 1] += c.g * k; light[3 * i + 2] += c.b * k; }

    void Each(Vector2 at, float reach, System.Action<int, Vector2> put)
    {
        float cell = Width / Size; int x0 = Cell(at.x - reach), x1 = Cell(at.x + reach), z0 = Cell(at.y - reach), z1 = Cell(at.y + reach);
        for (int z = z0; z <= z1; z++) for (int x = x0; x <= x1; x++) put(z * Size + x, new Vector2(From + (x + 0.5f) * cell - at.x, From + (z + 0.5f) * cell - at.y));
    }
    static int Cell(float v) => Mathf.Clamp((int)((v - From) / Width * Size), 0, Size - 1);

    public const int NearSize = 512; public const float NearStep = 6.5f, NearFrom = -1664f;        // the same numbers stand in UZLight.hlsl

    /// For mirrors: the nearest lamp of every dot, rg = quarter metres from its corner + 128, ba = green and blue of its light. 0 = none near.
    public Color32[] Nearest()
    {
        var p = new Color32[NearSize * NearSize]; var best = new float[p.Length];
        foreach (var h in heads)
        {
            if (h.apart) continue;
            float hx = h.at.x - NearFrom, hz = h.at.z - NearFrom; int x0 = (int)(hx / NearStep), z0 = (int)(hz / NearStep);
            for (int z = Mathf.Max(0, z0 - 4); z <= Mathf.Min(NearSize - 1, z0 + 4); z++)
                for (int x = Mathf.Max(0, x0 - 4); x <= Mathf.Min(NearSize - 1, x0 + 4); x++)
                {
                    float dx = hx - (x + 0.5f) * NearStep, dz = hz - (z + 0.5f) * NearStep, d = 1f / (1f + dx * dx + dz * dz); int i = z * NearSize + x;
                    if (d <= best[i]) continue;
                    // all dots must mean the same place, so it is rounded before the corner is taken off: a dot is 26 quarters wide
                    int qx = Mathf.RoundToInt(hx * 4f) - x * 26 + 128, qz = Mathf.RoundToInt(hz * 4f) - z * 26 + 128;
                    if (qx < 1 || qz < 1 || qx > 255 || qz > 255) continue;
                    best[i] = d; p[i] = new Color32((byte)qx, (byte)qz, (byte)Mathf.RoundToInt(h.color.g * 255f), (byte)Mathf.RoundToInt(h.color.b * 255f));
                }
        }
        return p;
    }

    /// rgb = root of the light, a = height of the ground (-8 to 8 m), as UZLight.hlsl reads it. First row = south.
    public Color32[] Picture(System.Func<float, float, float> height)
    {
        var p = new Color32[Size * Size]; float cell = Width / Size;
        for (int z = 0; z < Size; z++)
            for (int x = 0; x < Size; x++)
            {
                int i = z * Size + x;
                byte B(float v) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Sqrt(v / Full) * 255f), 0, 255);
                p[i] = new Color32(B(light[3 * i]), B(light[3 * i + 1]), B(light[3 * i + 2]), (byte)Mathf.Clamp(Mathf.RoundToInt((height(From + (x + 0.5f) * cell, From + (z + 0.5f) * cell) + 8f) / 16f * 255f), 0, 255));
            }
        return p;
    }
}
