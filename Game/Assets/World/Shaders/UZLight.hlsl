// The light of the whole city, for all shaders of the game. Everything here is set by DayLight.cs and SunMap.cs while playing; without them
// (scene view, pictures of cars) the values are 0 and every function gives the old fixed afternoon.
//   sun map     the houses and trees around the player drawn from the sun (or the moon): shadows that turn and grow with the hour, at any distance
//   lamp map    light of all street lamps, shops and stations on the ground, made with the city (NightBuilder.cs), a = height of the ground
//   beam        the headlights of the player's car
#ifndef UZ_LIGHT_INCLUDED
#define UZ_LIGHT_INCLUDED

TEXTURE2D_SHADOW(_UzSunMap);
TEXTURE2D_SHADOW(_UzTreeMap);
TEXTURE2D(_UzLampMap); SAMPLER(sampler_UzLampMap);
TEXTURE2D(_UzLampNear);     // the nearest lamp of every place: rg = where it hangs, quarter metres from the corner of the dot + 128, ba = green and blue of its light
#define UZ_NEAR_STEP 6.5
#define UZ_NEAR_FROM (-1664.0)
float4x4 _UzSunVP;          // place in the city to 0..1 on the sun map
float4 _UzSunInfo;          // x = 1: there is a sun map, y = light on the ground beyond it
float4 _UzNight;            // x = 0..1 night (0: the night parts are skipped), y = street lamps, z = windows and signs
float4 _UzWindows;          // how many are lit: homes, offices, shops, signs, 0..1
half4 _UzMirror;            // colour of everything mirrored, minus 1
float4 _UzLampRect;         // of the lamp map: x0, z0, 1 / width, 1 / depth
half4 _UzLampPower;
half _UzLampShine;           // how bright the lamps are in a mirror
float4 _UzBeamAt, _UzBeamTo, _UzBeamSide, _UzBeamUp;   // between the two headlights, w = 1 high beam; where they look, w = how far; to the right, w = half the distance of the lamps; up from the road
half4 _UzBeamColor;         // a = 0: off

/// For every corner of a triangle. lift = metres along the normal: walls step out of their own simple model on the map.
float3 UzSunAt(float3 p) { return mul(_UzSunVP, float4(p, 1.0)).xyz; }

/// Sun between the houses, 1 = all of it. Only with a sun map.
half UzHouses(float3 at)
{
    float2 m = abs(at.xy - 0.5);
    half beyond = half(saturate((max(m.x, m.y) - 0.47) * 33.0));
    return lerp(half(SAMPLE_TEXTURE2D_SHADOW(_UzSunMap, sampler_LinearClampCompare, at)), half(_UzSunInfo.y), beyond);
}
half UzTrees(float3 at)
{
    float2 m = abs(at.xy - 0.5);
    half beyond = half(saturate((max(m.x, m.y) - 0.47) * 33.0));
    return lerp(half(SAMPLE_TEXTURE2D_SHADOW(_UzTreeMap, sampler_LinearClampCompare, at)), 1.0h, beyond);
}

/// What mirrors show by this hour.
half3 UzMirror(half3 c) { return c * (1.0h + _UzMirror.rgb); }

/// Street lamps. They hang nine metres high and shine down: walls are lit at the foot only.
half3 UzLamps(float3 p, half3 n)
{
    half4 m = SAMPLE_TEXTURE2D_LOD(_UzLampMap, sampler_UzLampMap, (p.xz + n.xz * 2.5 - _UzLampRect.xy) * _UzLampRect.zw, 0);
    half high = half(p.y) - (m.a * 16.0h - 8.0h);
    half h = saturate(1.18h - high * 0.095h);
    return m.rgb * m.rgb * _UzLampPower.rgb * (h * (0.42h + 0.58h * n.y * (n.y > 0.0h ? 1.0h : 0.6h)) * half(_UzNight.y));
}

/// The number of a house from the place where it stands. The same line stands in Blender/kit/windows.py.
float UzHouse(float2 foot) { return floor(frac(dot(foot, float2(0.1371, 0.2917))) * 64.0); }

/// Light behind a window, 0 when nobody is there. kind: 1 home, 2 office, 3 shop front or lobby, 4 sign, 5 lamp; id, house 0..63.
/// A house has people with warm lamps, a few cold ones and here and there a television.
half3 UzWindow(float kind, float id, float house)
{
    float one = frac((id + house) / 64.0), two = frac(id * 0.381 + house * 0.717);       // when it goes on, and what kind of lamp
    if (kind < 0.5) return 0.0h;
    if (kind < 1.5) return (one < _UzWindows.x ? 1.0h : 0.0h) * (two < 0.60 ? half3(1.30, 0.70, 0.235) : two < 0.84 ? half3(1.25, 0.88, 0.46) : two < 0.94 ? half3(0.86, 0.95, 1.05) : half3(0.30, 0.45, 0.88));
    if (kind < 2.5) return (one < _UzWindows.y ? 1.0h : 0.0h) * (two < 0.7 ? half3(1.02, 1.10, 1.08) : half3(1.25, 0.90, 0.50));
    if (kind < 3.5) return (house / 64.0 < _UzWindows.z ? 1.0h : 0.0h) * half3(1.85, 1.56, 1.12);
    if (kind < 4.5) return house / 64.0 < _UzWindows.w ? 1.45h : 0.0h;
    return half(_UzNight.y) * 4.0h;
}

/// Things that move and small things (cars, people, guns), once per corner. shadowFade = 1 where the sharp shadows near the player end.
half UzSunlit(float3 p, half shadowFade)
{
    if (_UzSunInfo.x < 0.5 || shadowFade <= 0.0h) return 1.0h;
    float3 at = UzSunAt(p);
    return lerp(1.0h, UzHouses(at) * UzTrees(at), shadowFade);
}

/// Street lamps in car paint and glass: where the mirrored ray reaches the height of the lamps a small map knows the nearest one (LampMap.Nearest).
/// So they glide over the bonnet and the windows while the car drives, for the price of one read.
half3 UzLampMirror(float3 p, float3 r, half rough)
{
    float way = 8.3 / max(r.y, 0.04);
    float2 q = p.xz + r.xz * way - UZ_NEAR_FROM, t = floor(q / UZ_NEAR_STEP);
    float4 m = LOAD_TEXTURE2D(_UzLampNear, int2(clamp(t, 0.0, 511.0)));
    float2 o = t * UZ_NEAR_STEP + (m.xy * 255.0 - 128.0) * 0.25 - q;                        // from there to the lamp
    float along = dot(o, r.xz), away = max(dot(o, o) - along * along, 0.0) / (way * way);   // how far beside the ray it hangs, seen from the car
    float k = 0.0007 + 0.22 * rough * rough, s = k / (away + k);
    return half3(1.0, m.z, m.w) * half(s * s * s * _UzLampShine * _UzNight.y * saturate(r.y * 7.0 - 0.3) * (1.0 - rough) * (1.0 - rough) / (1.0 + way * way * 0.0016));
}

/// Two headlights on a place: x to the right of their middle, z ahead, up above them, in metres. side = half their distance, range = where the light ends.
/// Low beam: a wide flat fan with a sharp upper edge; it meets the road some metres ahead and is strongest there. high = 1: the upper edge is gone.
half UzHeadlights(float x, float z, half up, float side, float range, half high)
{
    half len = half(saturate(1.0 - z / range)), on = half(saturate((z - 0.4) * 0.32));
    half w = half(1.0 / (0.55 + max(z, 0.0) * 0.40)), a = half(x - side) * w, b = half(x + side) * w;
    half wide = saturate(1.0h - a * a) + saturate(1.0h - b * b);
    half cut = saturate((0.16h + half(z) * (0.006h + 0.16h * high) - up) * (1.6h / (0.3h + half(z) * 0.06h)));
    return on * len * len * wide * wide * 0.5h * cut / (1.0h + half(z * z) * 0.0012h);
}

/// The headlights of the player's car on everything in the city.
half3 UzBeam(float3 p, half3 n)
{
    float3 d = p - _UzBeamAt.xyz;
    half face = saturate(-half(dot(float3(n), d)) * half(rsqrt(max(dot(d, d), 0.04))) * 1.1h + max(n.y, 0.0h) * 0.38h);
    return _UzBeamColor.rgb * (face * UzHeadlights(dot(d, _UzBeamSide.xyz), dot(d, _UzBeamTo.xyz), half(dot(d, _UzBeamUp.xyz)), _UzBeamSide.w, _UzBeamTo.w, half(_UzBeamAt.w)));
}
#endif
