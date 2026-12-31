using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

/// Reads the small binary mesh files written by Blender/kit/kmesh.py (one file per piece, one mesh per LOD).
public static class KitMeshFile
{
    public class Lod
    {
        public Vector3[] pos; public Vector3[] nrm; public Vector2[] uv; public Color32[] col;
        public string[] mats; public int[][] tris;
        public int TriCount { get { int n = 0; foreach (var t in tris) n += t.Length / 3; return n; } }
    }

    public static Lod[] Read(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file));
        if (Encoding.ASCII.GetString(r.ReadBytes(4)) != "KMSH") throw new InvalidDataException(file);
        r.ReadInt32();
        var lods = new Lod[r.ReadInt32()];
        for (int l = 0; l < lods.Length; l++)
        {
            int n = r.ReadInt32(), subs = r.ReadInt32();
            var d = lods[l] = new Lod { pos = new Vector3[n], nrm = new Vector3[n], uv = new Vector2[n], col = new Color32[n], mats = new string[subs], tris = new int[subs][] };
            for (int i = 0; i < n; i++) d.pos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) { d.nrm[i] = new Vector3(r.ReadSByte() / 127f, r.ReadSByte() / 127f, r.ReadSByte() / 127f); r.ReadSByte(); }
            for (int i = 0; i < n; i++) d.uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
            for (int i = 0; i < n; i++) d.col[i] = new Color32(r.ReadByte(), r.ReadByte(), r.ReadByte(), r.ReadByte());
            for (int s = 0; s < subs; s++)
            {
                d.mats[s] = Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));
                var t = d.tris[s] = new int[r.ReadInt32()];
                for (int i = 0; i < t.Length; i++) t[i] = r.ReadInt32();
            }
            GiveDirections(d);
        }
        return lods;
    }

    /// Points whose normal has no length get the one of a triangle they belong to. Light on them would be "no number" otherwise.
    static void GiveDirections(Lod d)
    {
        foreach (var t in d.tris)
            for (int i = 0; i + 2 < t.Length; i += 3)
                for (int k = 0; k < 3; k++)
                {
                    int v = t[i + k];
                    if (d.nrm[v].sqrMagnitude > 0.25f) continue;
                    var n = Vector3.Cross(d.pos[t[i + 1]] - d.pos[t[i]], d.pos[t[i + 2]] - d.pos[t[i]]);
                    if (n.sqrMagnitude > 1e-12f) d.nrm[v] = n.normalized;
                }
        for (int i = 0; i < d.nrm.Length; i++) if (d.nrm[i].sqrMagnitude < 0.25f) d.nrm[i] = Vector3.up;
    }

    struct Vertex { public Vector3 pos; public sbyte nx, ny, nz, nw; public Color32 col; public Vector2 uv; }

    /// Fills the mesh with a compact vertex layout: 28 bytes a vertex.
    public static void Fill(Mesh m, Lod d)
    {
        m.Clear();
        int n = d.pos.Length;
        m.SetVertexBufferParams(n,
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        var v = new Vertex[n];
        for (int i = 0; i < n; i++)
        {
            var q = d.nrm[i].normalized;
            v[i] = new Vertex { pos = d.pos[i], nx = S(q.x), ny = S(q.y), nz = S(q.z), nw = 0, col = d.col[i], uv = d.uv[i] };
        }
        m.SetVertexBufferData(v, 0, 0, n);
        m.indexFormat = n > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
        m.subMeshCount = d.tris.Length;
        for (int s = 0; s < d.tris.Length; s++) m.SetTriangles(d.tris[s], s, false);
        m.RecalculateBounds();
        m.Optimize();
    }

    static sbyte S(float f) => (sbyte)Mathf.RoundToInt(Mathf.Clamp(f, -1f, 1f) * 127f);
}
