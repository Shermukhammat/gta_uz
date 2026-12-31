using System;
using System.Collections.Generic;
using UnityEngine;

/// What a new gas station needs around the model fuel_station: a hard yard under its pumps with a sloping edge, and two ways over the pavement
/// down to the street. Only numbers: how high the ground is comes in as a function, so it runs outside Unity too.
public class StationShape
{
    public const float HalfX = 14f, HalfZ = 11f, Top = 0.015f;                  // the yard of the model
    public const float WayX = 6.9f, WayHalf = 4f;                               // middle and half width of the two ways, seen from the middle of the yard
    const float Edge = 1.15f, Over = 0.025f, Ramp = 1.2f, Ease = 2.6f;          // slope around the yard; height over the pavement; length of the way down from the kerb; of the way down from the yard
    const int Across = 5, Along = 8;

    public readonly GroundBuilder mesh = new GroundBuilder { single = new GroundChunk() };
    readonly Vector2 middle, u, w; readonly float level;
    readonly Func<Vector2, float> ground;

    public StationShape(Vector3 at, float yaw, Func<Vector2, float> ground)
    {
        middle = new Vector2(at.x, at.z); level = at.y; this.ground = ground;
        float a = yaw * Mathf.Deg2Rad; w = new Vector2(Mathf.Sin(a), Mathf.Cos(a)); u = new Vector2(w.y, -w.x);
    }

    public Vector2 At(float a, float b) => middle + u * a + w * b;
    /// Back into the yard: x to its right, y towards the street.
    public Vector2 In(Vector2 p) => new Vector2(Vector2.Dot(p - middle, u), Vector2.Dot(p - middle, w));
    Vector3 P(float a, float b, float y) { var q = At(a, b); return new Vector3(q.x, y, q.y); }
    float G(float a, float b) => ground(At(a, b));

    public void Build() { Yard(); Way(-WayX); Way(WayX); }

    /// Things of the city that would stand on it.
    public bool InWay(Vector3 p)
    {
        var q = In(new Vector2(p.x, p.z));
        return Mathf.Abs(q.x) < HalfX + 0.8f && q.y > -HalfZ - 0.8f && q.y < HalfZ + 0.9f
            || Mathf.Abs(Mathf.Abs(q.x) - WayX) < WayHalf + 0.6f && q.y > 0f && q.y < Kerb(Mathf.Sign(q.x) * WayX) + 0.7f;
    }

    /// Where the pavement in front of it ends: a step down to the street, not only into the hole of a tree.
    public float Kerb(float a)
    {
        for (float b = HalfZ + 0.6f; b < 26f; b += 0.1f)
        {
            float h = G(a, b) - 0.08f, k = 0.2f; while (k < 2.3f && h > G(a, b + k)) k += 0.2f;
            if (k >= 2.3f) return b + 0.1f;
        }
        return HalfZ + 5f;
    }

    // ------------------------------------------------------------------ yard
    void Yard()
    {
        // The model draws its yard itself: this is only for the wheels. A little too large, so no wheel finds a gap at its edge.
        var s = Hard(SurfaceKind.Asphalt); float y = level + Top;
        int a = s.Add(P(-HalfX - 0.02f, -HalfZ - 0.02f, y)), b = s.Add(P(-HalfX - 0.02f, HalfZ + 0.04f, y)), c = s.Add(P(HalfX + 0.02f, HalfZ + 0.04f, y)), d = s.Add(P(HalfX + 0.02f, -HalfZ - 0.02f, y));
        s.tri.AddRange(new[] { a, b, c, a, c, d });

        mesh.surface = SurfaceKind.Concrete;
        const float X = HalfX, Z = HalfZ, In = WayX - WayHalf, Out = WayX + WayHalf;
        Vector2 left = Vector2.left, right = Vector2.right, front = Vector2.up, back = Vector2.down;
        Slope(-X, -Z, X, -Z, back, back); Slope(X, -Z, X, -Z, back, right); Slope(X, -Z, X, Z, right, right); Slope(X, Z, X, Z, right, front);
        Slope(X, Z, Out, Z, front, front); Slope(In, Z, -In, Z, front, front); Slope(-Out, Z, -X, Z, front, front);
        Slope(-X, Z, -X, Z, front, left); Slope(-X, Z, -X, -Z, left, left); Slope(-X, -Z, -X, -Z, left, back);
    }

    SolidMesh Hard(SurfaceKind k) { if (!mesh.single.solid.TryGetValue(k, out var s)) mesh.single.solid[k] = s = new SolidMesh(); return s; }

    /// From the edge of the yard down to the ground. The same start and end point = round a corner.
    void Slope(float ax, float az, float bx, float bz, Vector2 outA, Vector2 outB)
    {
        float len = new Vector2(bx - ax, bz - az).magnitude; int n = len < 0.01f ? 3 : Mathf.CeilToInt(len / 2.5f);
        var tint = GroundBuilder.Tint(0.78f);
        for (int i = 0; i < n; i++) mesh.Quad(Up(i), Up(i + 1), Down(i + 1), Down(i));

        Vector2 Way_(int i) => Vector2.Lerp(outA, outB, i / (float)n).normalized;
        Vector2 On(int i) => new Vector2(Mathf.Lerp(ax, bx, i / (float)n), Mathf.Lerp(az, bz, i / (float)n));
        Vector3 Look(Vector2 o) { var q = u * o.x + w * o.y; return new Vector3(q.x * 0.2f, 1f, q.y * 0.2f).normalized; }
        GV Up(int i) { var p = On(i); return GroundBuilder.Flat(P(p.x, p.y, level + Top), GroundLayer.Concrete, tint, Look(Way_(i))); }
        GV Down(int i) { var p = On(i) + Way_(i) * Edge; return GroundBuilder.Flat(P(p.x, p.y, Mathf.Min(G(p.x, p.y) - 0.03f, level)), GroundLayer.Concrete, tint, Look(Way_(i))); }
    }

    // ------------------------------------------------------------------ way to the street
    void Way(float c)
    {
        var p = new Vector3[Across, Along + 2];
        for (int i = 0; i < Across; i++)
        {
            float a = c + Mathf.Lerp(-WayHalf, WayHalf, i / (Across - 1f)), kerb = Kerb(a), last = kerb - 0.12f, ease = Mathf.Min(Ease, last - HalfZ);
            for (int j = 0; j <= Along; j++)
            {
                float b = Mathf.Lerp(HalfZ, last, j / (float)Along), step = (last - HalfZ) / Along * 0.5f;
                float walk = Mathf.Max(G(a, b), Mathf.Max(G(a, b - step), G(a, Mathf.Min(b + step, last)))) + Over;
                p[i, j] = P(a, b, j == 0 ? level + Top : Mathf.Max(walk, Mathf.Lerp(level + Top, walk, Mathf.Clamp01((b - HalfZ) / ease))));
            }
            p[i, Along + 1] = P(a, kerb + Ramp, G(a, kerb + Ramp) + 0.006f);
        }
        var tint = GroundBuilder.Tint(0.92f);
        GV V(int i, int j) => GroundBuilder.Flat(p[i, j], GroundLayer.AsphaltOld, tint, Vector3.up);
        mesh.surface = SurfaceKind.Asphalt;
        for (int i = 0; i + 1 < Across; i++) for (int j = 0; j <= Along; j++) mesh.Quad(V(i, j), V(i + 1, j), V(i + 1, j + 1), V(i, j + 1));
        // its sides, down into the pavement
        mesh.surface = SurfaceKind.None;
        foreach (int i in new[] { 0, Across - 1 })
        {
            var side = u * (i == 0 ? -1f : 1f); var n = new Vector3(side.x, 0f, side.y);
            GV S(int j, bool foot) { var q = p[i, j]; if (foot) q.y = Mathf.Min(q.y, ground(new Vector2(q.x, q.z))) - 0.06f; return GroundBuilder.Flat(q, GroundLayer.Kerb, GroundBuilder.Tint(0.8f), n); }
            for (int j = 0; j <= Along; j++) mesh.Quad(S(j, false), S(j + 1, false), S(j + 1, true), S(j, true));
        }
    }
}
