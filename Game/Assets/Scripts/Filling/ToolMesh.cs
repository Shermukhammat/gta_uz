using System.Collections.Generic;
using UnityEngine;

/// What he holds in his hand at a station: the nozzle of a pump, the plug of a charging post, the connector for gas. Made in code, colours in the corners
/// (the shader UZ/KitBuilding takes them squared, so these are the colours as one sees them). Its own space: the middle of his fist is the origin, +z goes
/// into the hole, +y is up. FuelPlan knows the same points.
public static class ToolMesh
{
    static readonly Color32 Steel = new Color32(196, 199, 204, 255), Dark = new Color32(46, 47, 52, 255), Black = new Color32(27, 28, 31, 255), Rubber = new Color32(38, 38, 42, 255),
                            Brass = new Color32(176, 142, 74, 255), Turquoise = new Color32(40, 176, 162, 255), Grey = new Color32(118, 122, 130, 255);
    /// The colours of the three holders of a pump: AI-92, AI-95, diesel.
    public static readonly Color32[] Petrol = { new Color32(40, 150, 80, 255), new Color32(222, 180, 40, 255), new Color32(200, 52, 42, 255) };

    /// Corners and triangles that are collected to one mesh.
    public class Clay
    {
        public readonly List<Vector3> at = new List<Vector3>(512), up = new List<Vector3>(512); public readonly List<Color32> colour = new List<Color32>(512); public readonly List<int> tris = new List<int>(2048);
        public Matrix4x4 place = Matrix4x4.identity;

        int Add(Vector3 p, Vector3 n, Color32 c) { at.Add(place.MultiplyPoint3x4(p)); up.Add(place.MultiplyVector(n).normalized); colour.Add(c); return at.Count - 1; }

        /// A round bar along a line, with its own thickness at every point. lids: its ends are closed.
        public void Bar(Vector3[] line, float[] thick, int round, Color32 c, bool lids = true)
        {
            int first = at.Count, n = line.Length; Vector3 x = Vector3.right;
            for (int i = 0; i < n; i++)
            {
                Vector3 dir = (line[Mathf.Min(i + 1, n - 1)] - line[Mathf.Max(i - 1, 0)]).normalized;
                x -= dir * Vector3.Dot(x, dir); if (x.sqrMagnitude < 1e-4f) x = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.9f ? Vector3.forward : Vector3.up); x = x.normalized;
                Vector3 y = Vector3.Cross(dir, x);
                for (int k = 0; k < round; k++) { float w = k * Mathf.PI * 2f / round; Vector3 o = x * Mathf.Cos(w) + y * Mathf.Sin(w); Add(line[i] + o * thick[i], o, c); }
            }
            for (int i = 0; i + 1 < n; i++) for (int k = 0; k < round; k++)
            {
                int a = first + i * round + k, b = first + i * round + (k + 1) % round, d = a + round, e = b + round;
                tris.Add(a); tris.Add(b); tris.Add(d); tris.Add(b); tris.Add(e); tris.Add(d);
            }
            if (!lids) return;
            Lid(line[0], (line[0] - line[1]).normalized, first, round, c, false); Lid(line[n - 1], (line[n - 1] - line[n - 2]).normalized, first + (n - 1) * round, round, c, true);
        }

        public void Bar(Vector3 a, Vector3 b, float ra, float rb, int round, Color32 c) => Bar(new[] { a, b }, new[] { ra, rb }, round, c);

        void Lid(Vector3 middle, Vector3 out_, int ring, int round, Color32 c, bool far)
        {
            int first = at.Count;
            for (int k = 0; k < round; k++) { at.Add(at[ring + k]); up.Add(place.MultiplyVector(out_).normalized); colour.Add(c); }
            for (int k = 1; k + 1 < round; k++) { tris.Add(first); tris.Add(first + (far ? k : k + 1)); tris.Add(first + (far ? k + 1 : k)); }
        }

        /// A box that lies along its own axes, turned and put to its middle.
        public void Box(Vector3 middle, Quaternion turn, Vector3 half, Color32 c)
        {
            for (int s = 0; s < 6; s++)
            {
                Vector3 n = s < 2 ? Vector3.right : s < 4 ? Vector3.up : Vector3.forward, u = s < 2 ? Vector3.up : s < 4 ? Vector3.forward : Vector3.right; if (s % 2 == 1) { n = -n; u = -u; }
                Vector3 v = Vector3.Cross(n, u); int first = at.Count;
                for (int k = 0; k < 4; k++) { Vector3 p = n + u * (k == 1 || k == 2 ? 1f : -1f) + v * (k > 1 ? 1f : -1f); Add(middle + turn * Vector3.Scale(p, half), turn * n, c); }
                tris.Add(first); tris.Add(first + 1); tris.Add(first + 2); tris.Add(first); tris.Add(first + 2); tris.Add(first + 3);
            }
        }

        public Mesh Make(string name)
        {
            var m = new Mesh { name = name }; m.SetVertices(at); m.SetNormals(up); m.SetColors(colour);
            m.SetUVs(0, new List<Vector2>(new Vector2[at.Count])); m.SetTriangles(tris, 0); m.RecalculateBounds(); return m;
        }
    }

    static Vector3 V(float y, float z, float x = 0f) => new Vector3(x, y, z);

    /// Handle, lever and the bow before the fingers: the same for all three.
    static void Handle(Clay c, Color32 skin, Color32 lever)
    {
        c.Bar(new[] { FuelPlan.Tail, V(-0.045f, -0.038f), V(0f, 0f), V(0.034f, 0.026f) }, new[] { 0.016f, 0.0175f, 0.0185f, 0.022f }, 8, skin);
        c.Bar(FuelPlan.Tail + FuelPlan.TailOut * 0.045f, FuelPlan.Tail - FuelPlan.TailOut * 0.004f, 0.0155f, 0.0195f, 8, Dark);                                      // the turning joint of the hose
        c.Bar(new[] { V(0.006f, 0.060f), V(-0.026f, 0.034f), V(-0.060f, 0.000f) }, new[] { 0.0055f, 0.007f, 0.006f }, 5, lever);
        c.Bar(new[] { V(0.022f, 0.078f), V(-0.014f, 0.082f), V(-0.052f, 0.052f), V(-0.090f, 0.006f), V(-0.098f, -0.030f), V(-0.088f, -0.064f) }, new[] { 0.007f, 0.006f, 0.0055f, 0.0055f, 0.006f, 0.007f }, 5, skin, false);
    }

    /// The nozzle of a pump, kind = 0 to 2.
    public static void Nozzle(Clay c, int kind)
    {
        Color32 skin = Petrol[Mathf.Clamp(kind, 0, 2)];
        Handle(c, skin, Dark);
        c.Bar(new[] { V(0.020f, 0.010f), V(0.036f, 0.032f), V(0.048f, 0.066f), V(0.050f, 0.100f) }, new[] { 0.020f, 0.028f, 0.028f, 0.023f }, 10, skin);
        c.Bar(V(0.050f, 0.098f), V(0.050f, 0.122f), 0.0265f, 0.0235f, 10, Dark);                                                                                   // the ring that keeps the vapour in
        c.Bar(new[] { V(0.050f, 0.118f), V(0.049f, 0.150f), V(0.044f, 0.176f), V(0.035f, 0.200f), V(0.023f, 0.224f), V(0.010f, 0.248f) }, new[] { 0.0125f, 0.0115f, 0.0115f, 0.0115f, 0.0112f, 0.0108f }, 8, Steel);
    }

    /// The plug of a charging post: a thick round head.
    public static void Plug(Clay c)
    {
        Handle(c, Dark, Grey);
        c.Bar(new[] { V(0.020f, 0.008f), V(0.034f, 0.034f), V(0.038f, 0.078f), V(0.036f, 0.118f) }, new[] { 0.022f, 0.031f, 0.036f, 0.038f }, 10, Dark);
        c.Bar(V(0.036f, 0.116f), V(0.035f, 0.128f), 0.0395f, 0.0395f, 12, Turquoise);
        c.Bar(V(0.035f, 0.126f), V(0.035f, 0.182f), 0.0365f, 0.0355f, 12, Black); c.Bar(V(0.035f, 0.180f), V(0.035f, 0.222f), 0.029f, 0.028f, 12, Grey);
        c.Box(V(0.074f, 0.082f), Quaternion.Euler(4f, 0f, 0f), new Vector3(0.010f, 0.006f, 0.022f), Turquoise);                                                    // the catch under his thumb
    }

    /// The connector for propane and methane: metal, with a heavy ring that locks.
    public static void Gas(Clay c)
    {
        Handle(c, Rubber, Steel);
        c.Bar(new[] { V(0.020f, 0.008f), V(0.034f, 0.032f), V(0.037f, 0.070f), V(0.036f, 0.112f) }, new[] { 0.020f, 0.025f, 0.024f, 0.021f }, 8, Grey);
        c.Bar(new[] { V(0.036f, 0.108f), V(0.0355f, 0.116f), V(0.035f, 0.160f), V(0.035f, 0.168f) }, new[] { 0.024f, 0.030f, 0.030f, 0.024f }, 10, Brass); c.Bar(V(0.035f, 0.166f), V(0.035f, 0.226f), 0.0165f, 0.0155f, 8, Steel);
        c.Bar(new[] { V(0.058f, 0.070f), V(0.082f, 0.050f), V(0.092f, 0.006f) }, new[] { 0.007f, 0.006f, 0.0075f }, 5, Steel);                                      // the lever on top
    }

    /// The nozzle of the fuel truck for planes: as thick as an arm, with a red ring that locks.
    public static void Plane(Clay c)
    {
        Handle(c, Rubber, Steel);
        c.Bar(new[] { V(0.014f, -0.004f), V(0.034f, 0.026f), V(0.040f, 0.070f), V(0.040f, 0.112f) }, new[] { 0.026f, 0.040f, 0.044f, 0.042f }, 12, Grey);
        c.Bar(new[] { V(0.040f, 0.108f), V(0.0395f, 0.116f), V(0.037f, 0.160f), V(0.0365f, 0.168f) }, new[] { 0.046f, 0.056f, 0.056f, 0.046f }, 14, new Color32(196, 48, 38, 255)); c.Bar(V(0.0365f, 0.166f), V(0.035f, 0.226f), 0.040f, 0.038f, 12, Steel);
        foreach (float x in new[] { -1f, 1f }) c.Bar(new[] { V(0.040f, 0.136f, x * 0.050f), V(0.046f, 0.130f, x * 0.088f), V(0.052f, 0.096f, x * 0.096f) }, new[] { 0.008f, 0.008f, 0.009f }, 6, Dark);
    }

    /// What is seen where the cap was: a dark bowl with a neck in it. Flat on the skin, +z looks out of the car.
    public static void Hole(Clay c, float half)
    {
        c.Box(V(0f, -0.004f), Quaternion.identity, new Vector3(half, half, 0.006f), Black);
        c.Bar(V(0f, 0.001f), V(0f, 0.008f), 0.047f, 0.043f, 14, Dark); c.Bar(V(0f, 0.004f), V(0f, 0.0095f), 0.029f, 0.027f, 12, Grey); c.Bar(V(0f, 0.006f), V(0f, 0.0105f), 0.021f, 0.021f, 12, Black);
    }

    static readonly Mesh[] made = new Mesh[6];
    /// 0 to 2 nozzles, 3 plug, 4 gas, 5 for planes. Made once.
    public static Mesh Of(int tool)
    {
        if (made[tool]) return made[tool];
        var c = new Clay(); if (tool < 3) Nozzle(c, tool); else if (tool == 3) Plug(c); else if (tool == 4) Gas(c); else Plane(c);
        return made[tool] = c.Make("Tool " + tool);
    }
}
