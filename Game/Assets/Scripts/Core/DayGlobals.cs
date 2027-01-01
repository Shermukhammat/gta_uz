using UnityEngine;

/// The look of an hour as the shaders want it: names and numbers, for DayLight.cs in the game and for the preview tool (Tools/sim/Look.cs).
public static class DayGlobals
{
    public struct Value { public string name; public int id; public bool one; public Vector4 value; }        // one: a single number

    static Value[] Names(string of)
    {
        var n = of.Split(' '); var v = new Value[n.Length];
        for (int i = 0; i < n.Length; i++) { string s = n[i].TrimEnd('1'); v[i] = new Value { name = s, id = Shader.PropertyToID(s), one = s != n[i] }; }
        return v;
    }
    static Vector4 V(Color c, float w = 1f) => new Vector4(c.r, c.g, c.b, w);

    // 1 behind a name: a single number
    static readonly Value[] all = Names("_UzNight _UzLampPower _UzLampShine1 _UzMirror _UzWindows"), sky = Names("_Top _Mid _SunSide _CloudLit _CloudDark _Band _RangeLight _SunDir _MoonDir _Stars1 _Disc1");

    /// For every shader (UZLight.hlsl). The same list is filled again at every call, so nothing is thrown away while playing.
    public static Value[] Of(DayLook k)
    {
        int i = 0;
        all[i++].value = new Vector4(k.night, k.lamps, k.glow);                                 // x > 0: the night parts of the shaders run
        all[i++].value = new Vector4(1.35f, 1.35f, 1.35f);                                      // street lamps
        all[i++].value = new Vector4(60f, 0f);                                                  // and how they look in the paint of cars
        all[i++].value = new Vector4(k.mirrored.r * k.mirror - 1f, k.mirrored.g * k.mirror - 1f, k.mirrored.b * k.mirror - 1f);
        all[i++].value = new Vector4(k.homes, k.offices, k.shops, Mathf.Min(1f, k.shops + 0.25f));      // how many homes, offices, shops and signs are lit, 0..1
        return all;
    }

    /// For the material of the sky.
    public static Value[] Sky(DayLook k)
    {
        int i = 0;
        sky[i++].value = V(k.top); sky[i++].value = V(k.middle); sky[i++].value = V(k.sunSide); sky[i++].value = V(k.cloudLit); sky[i++].value = V(k.cloudDark);
        sky[i++].value = V(k.band, k.dusk); sky[i++].value = V(k.peaks);
        sky[i++].value = k.sun; sky[i++].value = new Vector4(k.moon.x, k.moon.y, k.moon.z, k.moonlit);
        sky[i++].value = new Vector4(k.stars, 0f); sky[i++].value = new Vector4(k.sun.y > -0.02f ? 1f : 0f, 0f);
        return sky;
    }
}
