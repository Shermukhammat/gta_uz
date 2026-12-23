using System;
using UnityEngine;

/// Everything the city renderer needs, made by the city generator: ground and house meshes for three distances, the kit
/// models with their detail levels, where every copy stands, and what can be seen from which street corner.
[PreferBinarySerialization]
public class CityData : ScriptableObject
{
    [Serializable]
    public class Part { public Mesh mesh; public int subMesh; public Material material; }

    [Serializable]
    public class Level
    {
        public Part[] parts = Array.Empty<Part>();
        public float until;                 // metres (for scale 1, normal quality); the last level is used further away
    }

    [Serializable]
    public class Model
    {
        public string name;
        public Level[] levels = Array.Empty<Level>();
        public Vector3 centre;              // of the bounds, local
        public float radius = 1f;
        public float end;                   // not drawn beyond this, 0 = as far as its chunk draws copies
        public bool shadow = true;
        public bool leaves;                 // tree or bush
    }

    [Serializable]
    public struct Copy
    {
        public Vector3 pos;
        public float yaw, scale;
        public short model;
    }

    /// Square of 128 m, the smallest step of the city.
    [Serializable]
    public class Chunk
    {
        public int x, z;
        public Vector2 min, max;            // x, z
        public Bounds bounds;               // ground and everything on it
        public int slot;                    // its part (submesh) in the meshes of the sector
        public bool ground;
        public bool groundShadow;           // the overpass throws a shadow
        public int houses;                  // bit k = part k of sector.houses has something here
        public int first, count, tall;      // range in copies[]; the first "tall" ones (trees, lamps) are also drawn when the chunk is not near
    }

    /// 2 x 2 chunks. Submesh 0-3 = one chunk with everything, submesh 4 = all four at once (ground without paint).
    [Serializable]
    public class Sector
    {
        public Vector2 min, max;
        public Bounds bounds;
        public Mesh ground;
        public Part[] houses = Array.Empty<Part>();
        public Part[] trees = Array.Empty<Part>();
        public int[] chunks = Array.Empty<int>();
    }

    /// 4 x 4 chunks for the haze far away: coarse ground, simple houses, half of the trees.
    [Serializable]
    public class Region
    {
        public Vector2 min, max;
        public Bounds bounds;
        public Part[] parts = Array.Empty<Part>();
        public int[] sectors = Array.Empty<int>(), chunks = Array.Empty<int>();
    }

    public float size = 128f;
    public Material groundMaterial;
    public Model[] models = Array.Empty<Model>();
    public Copy[] copies = Array.Empty<Copy>();
    public Chunk[] chunks = Array.Empty<Chunk>();
    public Sector[] sectors = Array.Empty<Sector>();
    public Region[] regions = Array.Empty<Region>();

    // ---- what can be seen from where (baked), for every cell of the street plan:
    //      two bits per chunk (ground, things on it), then one bit per landmark
    public float seenCell = 32f;
    public Vector2 seenOrigin;
    public int seenWidth, seenHeight, seenStride;       // stride = bytes per cell
    public byte[] seen = Array.Empty<byte>();
    public float[] seenLevel = Array.Empty<float>();    // ground height of the cell
    public float seenTop = 7.5f;                        // valid up to this height above it

    /// Start of the cell's bits, -1 = no information here: draw everything.
    public int SeenAt(Vector3 eye)
    {
        if (seen.Length == 0) return -1;
        int x = Mathf.FloorToInt((eye.x - seenOrigin.x) / seenCell), z = Mathf.FloorToInt((eye.z - seenOrigin.y) / seenCell);
        if (x < 0 || z < 0 || x >= seenWidth || z >= seenHeight) return -1;
        int at = (z * seenWidth + x) * seenStride;
        if (eye.y > seenLevel[z * seenWidth + x] + seenTop) return -1;
        return (seen[at] & 1) == 0 ? at : -1;           // first bit set = cell was not baked
    }
    public bool Sees(int at, int bit) { bit += 1; return at < 0 || (seen[at + (bit >> 3)] >> (bit & 7) & 1) != 0; }
    public bool SeesAny(int at, int[] some, int part)
    {
        if (at < 0) return true;
        foreach (int c in some) if (Sees(at, c * 2 + part)) return true;
        return false;
    }
}
