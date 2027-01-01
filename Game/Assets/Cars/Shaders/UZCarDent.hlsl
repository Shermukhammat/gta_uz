// Damage of a crash, made while drawing: parts that are gone, dents, a folded bonnet, dead lamps, scratches. Set by CarDamage and CarPieces.
// Include after UnityPerMaterial with the values of CAR_DAMAGE. Written so that Tools/shade can also draw it without Unity.
#ifndef UZ_CAR_DENT_INCLUDED
#define UZ_CAR_DENT_INCLUDED

// Number of the part a point belongs to (CarPart): vertex colour A, written by Blender/cars/parts.py. 15 = always there.
float CarPart(float a) { return floor(a * 15.9375 + 0.001); }

// Is this part gone? _Gone is the sum of 2^part. Half a unit more, so that an inexact exp2 never hides the wrong part.
bool CarGone(float part) { return fmod(floor((_Gone + 0.5) / exp2(part)), 2.0) > 0.5; }

// Where a point goes that must not be seen.
float4 CarNowhere() { return float4(2.0, 2.0, 2.0, 1.0); }

// Sharp folds instead of waves, -1..1.
float CarRidge(float x) { return abs(frac(x) - 0.5) * 4.0 - 1.0; }

// wave: where the point is on the two families of folds. A hit from the side must move the skin of a door and what is behind it alike,
// or the lining comes through: there the folds do not depend on how deep a point lies.
// push.w = 1 for the inside of the car: seats and dashboard stay, only what is close to the doors gives way.
void OneDent(float4 dent, float4 force, float3 p, float2 wave, inout float3 move, inout float3 bend, float3 n, inout float amount)
{
    float3 r = (p - dent.xyz) * dent.w, push = force.xyz;
    float q = saturate(1.0 - dot(r, r)) * step(0.0001, dent.w);
    float w = q * q * (3.0 - 2.0 * q) * (1.0 - force.w * saturate((0.58 - abs(p.x)) * 6.0));      // pushed in flat, with a steep edge
    float far = length(push), deep = p.x * abs(push.x) / max(far, 0.0001);
    float folds = 0.15 * CarRidge(wave.x - 2.7 * deep) + 0.12 * CarRidge(wave.y + 1.9 * deep);
    move += push * (w * (0.80 + folds));
    bend += r * (9.6 * q * (1.0 - q) * dent.w * dot(push, n));
    amount += w * saturate(far * 5.0);
}

// The bonnet buckles like a tent. _Fold: height, z of its hinge, 1 / its length, how much shorter it gets.
void CarFold(float part, inout float3 p, inout float3 n)
{
    float on = step(abs(part - 3.0), 0.5), t = saturate((p.z - _Fold.y) * _Fold.z), up = t < 0.46 ? t / 0.46 : (1.0 - t) / 0.54;
    p.y += on * _Fold.x * up; p.z -= on * _Fold.w * t;
    n.z -= on * n.y * _Fold.x * _Fold.z * (t < 0.46 ? 2.17 : -1.85);
}

// Moves the point, turns the normal and returns how damaged the place is, 0..1.
half CarDent(inout float3 p, inout float3 n, float part)
{
    float amount = 0.0;
    if (_Fold.x > 0.001) CarFold(part, p, n);
    if (_Dent0.w > 0.0)                                                       // most cars have none
    {
        float3 move = float3(0.0, 0.0, 0.0), bend = float3(0.0, 0.0, 0.0);
        float2 folds = float2(dot(p, float3(2.7, 1.3, 2.1)), dot(p, float3(-1.9, 3.1, 1.2)));
        OneDent(_Dent0, _Push0, p, folds, move, bend, n, amount);
        OneDent(_Dent1, _Push1, p, folds, move, bend, n, amount);
        OneDent(_Dent2, _Push2, p, folds, move, bend, n, amount);
        OneDent(_Dent3, _Push3, p, folds, move, bend, n, amount);
        OneDent(_Dent4, _Push4, p, folds, move, bend, n, amount);
        OneDent(_Dent5, _Push5, p, folds, move, bend, n, amount);
        p += move;
        n += bend;
    }
    float l = dot(n, n);
    n = l > 1e-4 ? n * rsqrt(l) : float3(0, 1, 0);                             // a point without a direction would glow like the sun
    return half(saturate(amount));
}

// 1 for the lamps of a corner that was hit. _Dead: front left, front right, rear left, rear right.
half CarDeadLamp(float3 p)
{
    half4 corner = half4(step(p.x, 0.0) * step(0.0, p.z), step(0.0, p.x) * step(0.0, p.z), step(p.x, 0.0) * step(p.z, 0.0), step(0.0, p.x) * step(p.z, 0.0));
    return half(dot(corner, _Dead)) * half(step(0.25, abs(p.x)));             // the third brake light in the middle stays
}

// Broken glass of a lamp. x = a crack, y = this piece fell out. at = place on the car.
half2 CarShatter(float3 at)
{
    float2 q = float2(at.x + at.z, at.y) * 27.0; q += 0.3 * sin(q.yx * 2.1);
    float2 cell = floor(q), f = q - cell; float near1 = 9.0, near2 = 9.0, piece = 0.0;
    for (int y = -1; y <= 1; y++)
        for (int x = -1; x <= 1; x++)
        {
            float2 o = float2(x, y), h = cell + o; h = frac(sin(float2(dot(h, float2(127.1, 311.7)), dot(h, float2(269.5, 183.3)))) * 437.5453);
            float d = length(o + h - f);
            if (d < near1) { near2 = near1; near1 = d; piece = h.x; } else near2 = min(near2, d);
        }
    return half2(1.0 - smoothstep(0.03, 0.10, near2 - near1), step(0.5, piece));
}

// Paint that is scratched off, 0..1: patches of thin lines along the car. at = place on the car, call it where derivatives are allowed.
half CarScratch(float3 at, half hurt)
{
    float along = at.z + at.x * 0.7;
    float patch = sin(along * 5.3 + at.y * 9.1) * sin(at.y * 12.7 - along * 3.9) + 0.5 * sin(along * 17.0 + 2.0 * sin(at.y * 23.0));
    float lane = at.y * 95.0 + 1.3 * sin(along * 2.9) + 0.6 * sin(along * 7.7), far = saturate(fwidth(lane) * 1.6 - 0.5);
    float line_ = smoothstep(0.35, 0.95, 1.0 - abs(frac(lane) - 0.5) * 2.0) * (0.55 + 0.45 * sin(floor(lane) * 2.4 + along * 9.0));
    return half(smoothstep(0.15, 0.95, patch + hurt * 0.9 - 0.35) * lerp(line_, 0.3, far));
}
#endif
