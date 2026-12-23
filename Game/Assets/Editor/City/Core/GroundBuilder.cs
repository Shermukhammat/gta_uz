using System;
using System.Collections.Generic;
using UnityEngine;

/// Layers of the ground texture array (same order in GroundTextures).
public enum GroundLayer : byte { Asphalt, AsphaltOld, Paving, Concrete, Grass, Dirt, Granite, Decal, Gravel, Kerb, Clay, Field }

/// One vertex of the ground meshes, drawn by the shader UZ/Ground.
public struct GV : IEquatable<GV>
{
    public Vector3 p, n;
    public Color32 c;            // rgb: colour change, 128 = none. a: ambient occlusion
    public Vector2 uv;           // metres divided by the size of the tile
    public byte layer;
    public byte mode;            // 1 = paint or stain: uv2 looks up the decal sheet, drawn over the asphalt colour; 2 = high above the ground (overpass), 3 = both
    public byte wear;            // strength of the dark tyre tracks
    public byte extra;           // layer under a decal
    public bool Decal => (mode & 1) != 0;
    public bool Cable => mode == 2 && extra == 1;     // hanging cable, only drawn near the camera
    public Vector2 uv2;          // x = position across the lanes (1 = one lane), or decal uv

    static int Q(float f, float s) => Mathf.RoundToInt(f * s);
    public bool Equals(GV o) => Q(p.x, 500f) == Q(o.p.x, 500f) && Q(p.y, 500f) == Q(o.p.y, 500f) && Q(p.z, 500f) == Q(o.p.z, 500f)
        && Q(n.x, 50f) == Q(o.n.x, 50f) && Q(n.y, 50f) == Q(o.n.y, 50f) && Q(n.z, 50f) == Q(o.n.z, 50f)
        && c.r == o.c.r && c.g == o.c.g && c.b == o.c.b && c.a == o.c.a && Q(uv.x, 200f) == Q(o.uv.x, 200f) && Q(uv.y, 200f) == Q(o.uv.y, 200f)
        && layer == o.layer && mode == o.mode && wear == o.wear && extra == o.extra && Q(uv2.x, 1000f) == Q(o.uv2.x, 1000f) && Q(uv2.y, 1000f) == Q(o.uv2.y, 1000f);
    public override bool Equals(object o) => o is GV g && Equals(g);
    public override int GetHashCode()
    {
        unchecked
        {
            int h = Q(p.x, 500f); h = h * 486187739 ^ Q(p.z, 500f); h = h * 486187739 ^ Q(p.y, 500f);
            h = h * 31 ^ layer; h = h * 31 ^ mode; h = h * 31 ^ c.r; h = h * 31 ^ Q(uv2.x, 1000f);
            return h;
        }
    }
}

/// Ground of one square of the city.
public class GroundChunk
{
    public int cx, cz;
    public readonly List<GV> v = new List<GV>();
    public readonly List<int> tri = new List<int>();
    readonly Dictionary<GV, int> index = new Dictionary<GV, int>();
    public readonly Dictionary<SurfaceKind, SolidMesh> solid = new Dictionary<SurfaceKind, SolidMesh>();

    public int Add(in GV g)
    {
        if (index.TryGetValue(g, out int i)) return i;
        i = v.Count; v.Add(g); index[g] = i;
        return i;
    }
}

/// What the collider is made of. Same names as SurfaceType in the game (the core also runs outside Unity).
public enum SurfaceKind : byte { Asphalt, Concrete, Paving, Dirt, Grass, Gravel, Water, Metal, None = 255 }

public class SolidMesh
{
    public readonly List<Vector3> v = new List<Vector3>();
    public readonly List<int> tri = new List<int>();
    readonly Dictionary<(int, int, int), int> index = new Dictionary<(int, int, int), int>();
    public int Add(Vector3 p)
    {
        var k = (Mathf.RoundToInt(p.x * 200f), Mathf.RoundToInt(p.y * 200f), Mathf.RoundToInt(p.z * 200f));
        if (index.TryGetValue(k, out int i)) return i;
        i = v.Count; v.Add(p); index[k] = i;
        return i;
    }
}

/// Collects triangles into square chunks of the city.
public class GroundBuilder
{
    public const float Size = 128f;             // chunk size
    public const int Cells = 16;                // chunks along each side of the map
    public const float Origin = -Size * Cells * 0.5f;
    public readonly GroundChunk[,] chunks = new GroundChunk[Cells, Cells];

    /// Collider kind for the triangles added next.
    public SurfaceKind surface = SurfaceKind.Asphalt;

    public static int Cell(float x) => Mathf.Clamp(Mathf.FloorToInt((x - Origin) / Size), 0, Cells - 1);
    /// When set, everything goes into one mesh (land outside the city).
    public GroundChunk single;
    public GroundChunk At(float x, float z)
    {
        if (single != null) return single;
        int i = Cell(x), j = Cell(z);
        return chunks[i, j] ?? (chunks[i, j] = new GroundChunk { cx = i, cz = j });
    }

    /// Adds a triangle so that its front looks the way its vertex normals point.
    public void Tri(in GV a, in GV b, in GV c)
    {
        Vector3 g = Vector3.Cross(b.p - a.p, c.p - a.p);
        if (g.sqrMagnitude < 1e-9f) return;
        bool flip = Vector3.Dot(g, a.n + b.n + c.n) < 0f;
        var m = At((a.p.x + b.p.x + c.p.x) / 3f, (a.p.z + b.p.z + c.p.z) / 3f);
        int i = m.Add(a), j = m.Add(b), k = m.Add(c);
        if (i == j || j == k || i == k) return;
        m.tri.Add(i); m.tri.Add(flip ? k : j); m.tri.Add(flip ? j : k);
        if (surface == SurfaceKind.None) return;
        if (!m.solid.TryGetValue(surface, out var s)) m.solid[surface] = s = new SolidMesh();
        i = s.Add(a.p); j = s.Add(b.p); k = s.Add(c.p);
        if (i == j || j == k || i == k) return;
        s.tri.Add(i); s.tri.Add(flip ? k : j); s.tri.Add(flip ? j : k);
    }

    /// Four corners in order around the quad.
    public void Quad(in GV a, in GV b, in GV c, in GV d)
    {
        // split along the shorter diagonal
        if ((a.p - c.p).sqrMagnitude <= (b.p - d.p).sqrMagnitude) { Tri(a, b, c); Tri(a, c, d); }
        else { Tri(a, b, d); Tri(b, c, d); }
    }

    /// rows along the street, columns across it.
    public void Grid(GV[][] g, Func<int, int, bool> skip = null)
    {
        for (int i = 0; i + 1 < g.Length; i++)
            for (int j = 0; j + 1 < g[i].Length; j++)
            {
                if (skip != null && skip(i, j)) continue;
                Quad(g[i][j], g[i][j + 1], g[i + 1][j + 1], g[i + 1][j]);
            }
    }

    public const float CableR = 0.018f;          // same number in UZ/Ground

    // ---- small helpers for vertices
    public static readonly float[] Tile = { 5f, 4f, 2.4f, 3f, 4f, 4f, 4.8f, 1f, 3f, 1f, 4f, 16f };     // size of one texture tile in metres, per layer

    public static Color32 Tint(float r, float g, float b, float ao = 1f) =>
        new Color32((byte)Mathf.Clamp(Mathf.RoundToInt(r * 128f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(g * 128f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(b * 128f), 0, 255), (byte)Mathf.Clamp(Mathf.RoundToInt(ao * 255f), 0, 255));
    public static Color32 Tint(float v, float ao = 1f) => Tint(v, v, v, ao);

    /// Flat ground vertex with world-aligned texture.
    public static GV Flat(Vector3 p, GroundLayer layer, Color32 tint, Vector3 n)
    {
        float t = Tile[(int)layer];
        return new GV { p = p, n = n, c = tint, layer = (byte)layer, uv = new Vector2(p.x / t, p.z / t) };
    }

    public void Stats(out int tris, out int verts, out int solidTris, out int used)
    {
        tris = verts = solidTris = used = 0;
        foreach (var c in chunks)
        {
            if (c == null) continue;
            used++; tris += c.tri.Count / 3; verts += c.v.Count;
            foreach (var s in c.solid.Values) solidTris += s.tri.Count / 3;
        }
    }
}
