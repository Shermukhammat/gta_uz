using UnityEngine;

/// How the city looks at an hour of the day: where sun and moon stand, the colours of light, sky and haze, how many lamps and windows are lit.
/// Only numbers: DayLight puts them into the scene, Tools/shade/city.js draws them without Unity. All colours are linear, light is colour times strength.
/// The sun takes the path that it has over Tashkent in spring (41.3 degrees north), on a clock with sunrise at 6, noon at 13 and sunset at 20.
public struct DayLook
{
    public Vector3 sun, moon;                           // directions to them, also when they are below the horizon
    public Vector3 light; public Color lightColor;      // the one light with shadows: the sun, at night the moon
    public Color above, around, below;                  // light from the sky, the houses and the ground
    public Color fog; public float haze;                // colour and density of the air
    public Color top, middle, sunSide, cloudLit, cloudDark;     // the sky
    public Color band; public float dusk;               // the burning band over the horizon at sunrise and sunset, 0..1
    public Color peaks;                                 // light on the mountains, 1 = the afternoon
    public Color mirrored;                              // what glass and paint mirror, 1 = the afternoon
    public float exposure, mirror;                      // of the camera; strength of everything that is mirrored
    public float night, lamps, stars, moonlit;          // 0 by day .. 1
    public float glow, homes, offices, shops;           // strength of windows and signs; how many windows are lit
    public float open;                                  // how much of the ground gets sun far away, where no shadows are drawn

    public const float Afternoon = 16.93f;              // the city was built for the light of this hour
    public const float Rise = 6f, Noon = 13f, Fall = 20f;
    const float Lat = 41.3f, Tilt = 3.75f, Half = 93.3f;        // latitude, height of the sun over the equator, half of its way over the sky, degrees

    struct Key { public float height; public Color light, above, around, below, fog, top, middle, sunSide, lit, dark, band; public float haze, exposure, mirror; }
    static Color C(float r, float g, float b) => new Color(r, g, b);
    const int Old = 8;                                  // the key of the old afternoon

    /// By the height of the sun in degrees. 30 is the old afternoon.
    static readonly Key[] keys =
    {
        new Key { height = -12f, light = C(0, 0, 0), above = C(0.0560f, 0.0760f, 0.1420f), around = C(0.0680f, 0.0730f, 0.1060f), below = C(0.0260f, 0.0240f, 0.0285f), fog = C(0.0300f, 0.0320f, 0.0620f), haze = 0.00125f,
                  top = C(0.0050f, 0.0095f, 0.0300f), middle = C(0.0140f, 0.0210f, 0.0520f), sunSide = C(0.010f, 0.012f, 0.026f), lit = C(0.030f, 0.036f, 0.060f), dark = C(0.008f, 0.011f, 0.024f), band = C(0, 0, 0), exposure = 0.60f, mirror = 0.055f },
        new Key { height = -7f, light = C(0, 0, 0), above = C(0.0680f, 0.0850f, 0.1780f), around = C(0.0760f, 0.0740f, 0.1120f), below = C(0.0270f, 0.0240f, 0.0290f), fog = C(0.0620f, 0.0560f, 0.1020f), haze = 0.00125f,
                  top = C(0.0100f, 0.0185f, 0.0650f), middle = C(0.0330f, 0.0420f, 0.1150f), sunSide = C(0.120f, 0.060f, 0.080f), lit = C(0.090f, 0.066f, 0.110f), dark = C(0.022f, 0.026f, 0.058f), band = C(0.20f, 0.065f, 0.060f), exposure = 0.57f, mirror = 0.11f },
        new Key { height = -3f, light = C(0, 0, 0), above = C(0.1000f, 0.1110f, 0.2350f), around = C(0.1020f, 0.0830f, 0.1180f), below = C(0.0300f, 0.0240f, 0.0275f), fog = C(0.1750f, 0.1180f, 0.1680f), haze = 0.00125f,
                  top = C(0.022f, 0.042f, 0.150f), middle = C(0.115f, 0.098f, 0.230f), sunSide = C(0.62f, 0.22f, 0.15f), lit = C(0.52f, 0.20f, 0.20f), dark = C(0.070f, 0.066f, 0.130f), band = C(0.85f, 0.23f, 0.115f), exposure = 0.56f, mirror = 0.28f },
        new Key { height = 0f, light = C(0, 0, 0), above = C(0.1330f, 0.1450f, 0.2850f), around = C(0.1400f, 0.1000f, 0.1180f), below = C(0.0390f, 0.0285f, 0.0270f), fog = C(0.3300f, 0.1900f, 0.1850f), haze = 0.00125f,
                  top = C(0.045f, 0.082f, 0.240f), middle = C(0.220f, 0.170f, 0.300f), sunSide = C(1.15f, 0.40f, 0.16f), lit = C(1.05f, 0.42f, 0.28f), dark = C(0.155f, 0.125f, 0.200f), band = C(1.35f, 0.42f, 0.14f), exposure = 0.55f, mirror = 0.48f },
        new Key { height = 1.2f, light = C(0.42f, 0.115f, 0.022f), above = C(0.1380f, 0.1530f, 0.2950f), around = C(0.1480f, 0.1070f, 0.1210f), below = C(0.0410f, 0.0295f, 0.0270f), fog = C(0.3950f, 0.2300f, 0.2000f), haze = 0.00125f,
                  top = C(0.053f, 0.098f, 0.270f), middle = C(0.245f, 0.200f, 0.330f), sunSide = C(1.25f, 0.48f, 0.18f), lit = C(1.15f, 0.50f, 0.31f), dark = C(0.185f, 0.150f, 0.225f), band = C(1.45f, 0.49f, 0.16f), exposure = 0.54f, mirror = 0.54f },
        new Key { height = 3.5f, light = C(1.15f, 0.420f, 0.105f), above = C(0.1480f, 0.1720f, 0.3250f), around = C(0.1580f, 0.1200f, 0.1260f), below = C(0.0450f, 0.0320f, 0.0270f), fog = C(0.4700f, 0.2950f, 0.2300f), haze = 0.00125f,
                  top = C(0.068f, 0.130f, 0.325f), middle = C(0.285f, 0.255f, 0.385f), sunSide = C(1.30f, 0.60f, 0.25f), lit = C(1.25f, 0.62f, 0.38f), dark = C(0.245f, 0.205f, 0.275f), band = C(1.35f, 0.56f, 0.20f), exposure = 0.52f, mirror = 0.64f },
        new Key { height = 8f, light = C(1.75f, 0.840f, 0.285f), above = C(0.1680f, 0.2120f, 0.3900f), around = C(0.1730f, 0.1440f, 0.1400f), below = C(0.0510f, 0.0375f, 0.0285f), fog = C(0.5050f, 0.3900f, 0.3250f), haze = 0.00125f,
                  top = C(0.093f, 0.195f, 0.425f), middle = C(0.335f, 0.370f, 0.515f), sunSide = C(1.22f, 0.74f, 0.42f), lit = C(1.25f, 0.80f, 0.55f), dark = C(0.370f, 0.330f, 0.395f), band = C(0.95f, 0.52f, 0.25f), exposure = 0.48f, mirror = 0.78f },
        new Key { height = 16f, light = C(2.02f, 1.230f, 0.580f), above = C(0.1900f, 0.2640f, 0.4800f), around = C(0.1830f, 0.1710f, 0.1710f), below = C(0.0550f, 0.0420f, 0.0300f), fog = C(0.4950f, 0.4800f, 0.4850f), haze = 0.00125f,
                  top = C(0.124f, 0.268f, 0.545f), middle = C(0.385f, 0.500f, 0.680f), sunSide = C(1.08f, 0.84f, 0.62f), lit = C(1.20f, 0.93f, 0.73f), dark = C(0.520f, 0.510f, 0.590f), band = C(0.55f, 0.50f, 0.42f), exposure = 0.41f, mirror = 0.90f },
        new Key { height = 30f, light = C(2.10f, 1.5315f, 0.9112f), above = C(0.2140f, 0.3185f, 0.5705f), around = C(0.1873f, 0.1873f, 0.1960f), below = C(0.0593f, 0.0470f, 0.0331f), fog = C(0.4770f, 0.5542f, 0.6559f), haze = 0.00125f,
                  top = C(0.150f, 0.330f, 0.640f), middle = C(0.420f, 0.600f, 0.820f), sunSide = C(1.00f, 0.90f, 0.76f), lit = C(1.15f, 1.02f, 0.88f), dark = C(0.620f, 0.660f, 0.760f), band = C(0.48f, 0.55f, 0.66f), exposure = 0.35f, mirror = 1f },
        new Key { height = 52.5f, light = C(2.20f, 1.860f, 1.360f), above = C(0.2350f, 0.3600f, 0.6450f), around = C(0.2150f, 0.2250f, 0.2400f), below = C(0.0760f, 0.0620f, 0.0450f), fog = C(0.5100f, 0.6250f, 0.7700f), haze = 0.00115f,
                  top = C(0.155f, 0.370f, 0.740f), middle = C(0.430f, 0.650f, 0.900f), sunSide = C(0.98f, 0.95f, 0.88f), lit = C(1.14f, 1.10f, 1.04f), dark = C(0.680f, 0.740f, 0.850f), band = C(0.51f, 0.62f, 0.77f), exposure = 0.33f, mirror = 1.05f }
    };

    // ------------------------------------------------------------------ where they stand

    /// The direction to the sun at this hour. y = north is z, east is x.
    public static Vector3 Sun(float hour)
    {
        float h = Mathf.Repeat(hour - Rise, 24f) + Rise;
        float turn = h <= Fall ? (h - Noon) / (Fall - Noon) * Half : Half + (h - Fall) / (24f - Fall + Rise) * (360f - 2f * Half);
        return Path(turn, Tilt);
    }

    /// The moon rises half an hour before the sun goes and is highest at one o'clock.
    public static Vector3 Moon(float hour) => Path(Mathf.DeltaAngle(0f, (Mathf.Repeat(hour - 1f + 12f, 24f) - 12f) * 15.8f), -3.7f);

    static Vector3 Path(float turn, float tilt)
    {
        float t = turn * Mathf.Deg2Rad, l = Lat * Mathf.Deg2Rad, d = tilt * Mathf.Deg2Rad;
        float up = Mathf.Sin(l) * Mathf.Sin(d) + Mathf.Cos(l) * Mathf.Cos(d) * Mathf.Cos(t);
        float north = Mathf.Cos(l) * Mathf.Sin(d) - Mathf.Sin(l) * Mathf.Cos(d) * Mathf.Cos(t);
        return new Vector3(-Mathf.Cos(d) * Mathf.Sin(t), up, north).normalized;
    }

    // ------------------------------------------------------------------ people and their lamps

    static readonly float[] homesAt = { 0f, 0.28f, 1f, 0.17f, 2f, 0.10f, 3f, 0.07f, 4f, 0.06f, 5f, 0.10f, 6f, 0.28f, 6.6f, 0.34f, 7.2f, 0.20f, 7.9f, 0f, 16.5f, 0f, 18f, 0.06f, 19f, 0.20f, 20f, 0.46f, 21f, 0.64f, 22f, 0.58f, 23f, 0.42f, 24f, 0.28f };
    static readonly float[] officesAt = { 0f, 0.07f, 5f, 0.05f, 7f, 0.20f, 8f, 0.45f, 17f, 0.55f, 18.5f, 0.50f, 20f, 0.34f, 21f, 0.22f, 22f, 0.13f, 24f, 0.07f };
    static readonly float[] shopsAt = { 0f, 0.40f, 1f, 0.30f, 6f, 0.30f, 8f, 1f, 22f, 1f, 23.2f, 0.55f, 24f, 0.40f };
    static float Table(float[] t, float h) { for (int i = 2; i < t.Length; i += 2) if (h <= t[i]) return Mathf.Lerp(t[i - 1], t[i + 1], (h - t[i - 2]) / (t[i] - t[i - 2])); return t[t.Length - 1]; }

    static float Smooth(float from, float to, float v) { float t = Mathf.Clamp01((v - from) / (to - from)); return t * t * (3f - 2f * t); }

    public static DayLook At(float hour)
    {
        hour = Mathf.Repeat(hour, 24f);
        var k = new DayLook { sun = Sun(hour), moon = Moon(hour) };
        float e = Mathf.Asin(Mathf.Clamp(k.sun.y, -1f, 1f)) * Mathf.Rad2Deg, m = Mathf.Asin(Mathf.Clamp(k.moon.y, -1f, 1f)) * Mathf.Rad2Deg;
        int i = 1; while (i < keys.Length - 1 && e > keys[i].height) i++;
        Key a = keys[i - 1], b = keys[i]; float t = Mathf.Clamp01((e - a.height) / (b.height - a.height));
        k.above = Color.Lerp(a.above, b.above, t); k.around = Color.Lerp(a.around, b.around, t); k.below = Color.Lerp(a.below, b.below, t);
        k.fog = Color.Lerp(a.fog, b.fog, t); k.haze = Mathf.Lerp(a.haze, b.haze, t);
        k.top = Color.Lerp(a.top, b.top, t); k.middle = Color.Lerp(a.middle, b.middle, t); k.sunSide = Color.Lerp(a.sunSide, b.sunSide, t); k.cloudLit = Color.Lerp(a.lit, b.lit, t); k.cloudDark = Color.Lerp(a.dark, b.dark, t);
        k.band = Color.Lerp(a.band, b.band, t); k.exposure = Mathf.Lerp(a.exposure, b.exposure, t); k.mirror = Mathf.Lerp(a.mirror, b.mirror, t);
        k.dusk = Smooth(15f, 5f, e) * Smooth(-11f, -4f, e);

        // one light: the sun as long as it is up, then the moon
        k.moonlit = Smooth(-5f, -10f, e) * Smooth(3f, 14f, m);
        if (e > 0f) { k.light = k.sun; k.lightColor = Color.Lerp(a.light, b.light, t); }
        else { k.light = k.moon.y > 0.01f ? k.moon : Vector3.up; float s = k.moonlit; k.lightColor = new Color(0.040f * s, 0.060f * s, 0.105f * s); }

        // mornings are cooler and more pink than evenings
        if (hour < Noon && k.dusk > 0f)
        {
            float c = k.dusk;
            k.lightColor = Cool(k.lightColor, c * 0.5f); k.fog = Cool(k.fog, c * 0.6f); k.band = Cool(k.band, c * 0.7f); k.sunSide = Cool(k.sunSide, c * 0.6f); k.middle = Cool(k.middle, c * 0.3f);
        }

        // the peaks still have sun when the city has none; what is mirrored is the sky
        Key n = keys[Old]; Color high = Color.Lerp(k.lightColor, k.band, k.dusk * (e > 0f ? 0.3f : 0.45f) * Mathf.Clamp01(1f + e / 6f));
        k.peaks = new Color((k.above.r * 0.9f + high.r * 0.35f) / (n.above.r * 0.9f + n.light.r * 0.35f), (k.above.g * 0.9f + high.g * 0.35f) / (n.above.g * 0.9f + n.light.g * 0.35f), (k.above.b * 0.9f + high.b * 0.35f) / (n.above.b * 0.9f + n.light.b * 0.35f));
        k.mirrored = new Color((k.middle.r + k.fog.r) / (n.middle.r + n.fog.r), (k.middle.g + k.fog.g) / (n.middle.g + n.fog.g), (k.middle.b + k.fog.b) / (n.middle.b + n.fog.b));

        k.night = Smooth(0f, -8f, e); k.stars = Smooth(-5f, -11f, e);
        k.lamps = Smooth(1.2f, -2.6f, e); k.glow = Smooth(6f, -3f, e);
        k.homes = Table(homesAt, hour); k.offices = Table(officesAt, hour); k.shops = Table(shopsAt, hour);
        k.open = e > 0f ? Smooth(2f, 30f, e) : 0.6f;
        return k;
    }

    static Color Cool(Color c, float much) { float bright = c.r * 0.35f + c.g * 0.5f + c.b * 0.15f; return new Color(Mathf.Lerp(c.r, c.r * 0.88f, much), Mathf.Lerp(c.g, c.g * 0.96f + bright * 0.05f, much), Mathf.Lerp(c.b, c.b * 1.15f + bright * 0.16f, much)); }
}
