// Writes the number of a car on the empty plate in its picture, so that every car in the city can have its own.
// Layout of the picture (pixels of 1024, from the top left): Blender/cars/plates.py. Include after _BaseMap.
//   _Number  eight signs (0-9 = 0..9, A-Z = 10..35, 36 = nothing) in pairs, first + 64 * second. x below 0: no plate (planes, cabins).
//            w below 0: number of a company, 01 123 ABC. Else of a person, 01 A 123 BC. Made by Plates.Code in C#.
#ifndef UZ_CAR_PLATE_INCLUDED
#define UZ_CAR_PLATE_INCLUDED

// 8 added to u marks the plate on the way from the vertices to the pixels. Only plates reach that high in the picture of a car.
float CarPlateMark(float2 uv) { return (uv.y > 0.93 && _Number.x >= 0.0) ? 8.0 : 0.0; }

// uv: without the mark. dx, dy: its derivatives.
half3 CarPlate(float2 uv, float2 dx, float2 dy)
{
    float2 at = float2(uv.x, 1.0 - uv.y) * 1024.0, size = float2(1.504, 1.17);      // place on the plate; pixels of the picture for one of the plate
    float slot, first = 0.0, count = 2.0;
    if (at.x < 49.6) { slot = (at.x - 13.4) / 16.4; size = float2(2.073, 1.333); }                    // the region, smaller
    else
    {
        bool firm = _Number.w < 0.0;
        float s = (at.x - 57.3) / 22.6, a = firm ? 3.0 : 1.0, gap = firm ? 0.885 : 0.4425;             // a = figures before the first gap
        if (s > a) s = max(a, s - gap);
        if (!firm && s > 4.0) s = max(4.0, s - gap);
        slot = s; first = 2.0; count = 6.0;
    }
    float2 to = at; float down = (at.y - 30.0) * size.y;
    if (slot >= 0.0 && slot < count && abs(down) < 25.0)
    {
        float k = first + floor(slot), pair = floor(k * 0.5 + 0.25);
        float two = abs(dot(_Number, float4(pair < 0.5, pair > 0.5 && pair < 1.5, pair > 1.5 && pair < 2.5, pair > 2.5)));
        float high = floor(two / 64.0 + 0.001), c = k - 2.0 * pair > 0.5 ? high : two - 64.0 * high;
        if (c < 35.5)
        {
            float row = floor((c + 4.0) / 16.0 + 0.001);                                              // 12 figures beside the empty plate, then 16 in a row
            to = float2((c + 4.0 - 16.0 * row) * 64.0 + 15.0 + frac(slot) * 34.0, 29.5 + 59.0 * row + down);
            dx *= size; dy *= size;
        }
    }
    // The level of the picture is worked out here. Given the gradient, some drivers still measure the jump from one figure to the next and draw a dark line there.
    float2 px = dx * 1024.0, py = dy * 1024.0;
    float area = abs(px.x * py.y - px.y * py.x), wide = max(dot(px, px), dot(py, py));
    float level = 0.5 * max(log2(max(area, 1e-5)), log2(max(wide, 1e-5)) - 2.0);                        // seen from the side: at most one level sharper than its long way asks for
    return SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, float2(to.x, 1024.0 - to.y) / 1024.0, max(level, 0.0)).rgb;
}
#endif
