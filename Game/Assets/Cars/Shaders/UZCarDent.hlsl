// Dents of a crash, made while drawing: up to four places where the body is pushed in. Set by CarDamage.
// Include after UnityPerMaterial with _Dent0.._Dent3 (place, 1 / radius) and _Push0.._Push3 (direction times depth).
#ifndef UZ_CAR_DENT_INCLUDED
#define UZ_CAR_DENT_INCLUDED

void OneDent(float4 dent, float3 push, float3 p, inout float3 move, inout float3 bend, float3 n, inout float amount)
{
    float3 r = (p - dent.xyz) * dent.w;
    float q = saturate(1.0 - dot(r, r)) * step(0.0001, dent.w);
    float w = q * q;
    // crumpled sheet metal: two crossing waves on top of the smooth dent
    const float3 k1 = float3(17.0, 9.0, 13.0), k2 = float3(-11.0, 19.0, 8.0);
    float a = dot(p, k1), b = dot(p, k2);
    float h = w * (0.8 + 0.12 * (sin(a) + sin(b)));
    float3 slope = (-4.0 * q * dent.w) * r * 0.8 + w * 0.12 * (cos(a) * k1 + cos(b) * k2);
    move += push * h;
    bend -= slope * dot(push, n);
    amount += w * saturate(length(push) * 5.0);
}

// Moves the point, turns the normal and returns how damaged the place is, 0..1.
half CarDent(inout float3 p, inout float3 n)
{
    float3 move = 0, bend = 0; float amount = 0;
    OneDent(_Dent0, _Push0.xyz, p, move, bend, n, amount);
    OneDent(_Dent1, _Push1.xyz, p, move, bend, n, amount);
    OneDent(_Dent2, _Push2.xyz, p, move, bend, n, amount);
    OneDent(_Dent3, _Push3.xyz, p, move, bend, n, amount);
    p += move;
    // A point of the model without a direction must not become "no number": the bloom makes a glaring white ball of every
    // such pixel (the airliners at the airport had one, seen from far away they looked like giant lamps).
    n += bend;
    float l = dot(n, n);
    n = l > 1e-4 ? n * rsqrt(l) : float3(0, 1, 0);
    return half(saturate(amount));
}
#endif
