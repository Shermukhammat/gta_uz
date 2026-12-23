using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Finds out on the graphics card which chunks can be seen from every 32 m cell of the city, looking all around from
/// several places at driver and camera height. The result makes the game skip everything hidden behind houses.
public static partial class CityBuilder
{
    const float SeenCell = 32f;
    const int SeenW = 60, SeenH = 54;

    static void BakeSight(CityData data)
    {
        if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsComputeShaders) { Debug.LogWarning("[City] no graphics card: visibility not baked"); return; }
        var shader = Shader.Find("Hidden/UZ/MarkSeen");
        if (!shader) { Debug.LogError("[City] MarkSeen shader missing"); return; }
        var mat = new Material(shader);
        int marks0 = data.chunks.Length * 2, own = 0; foreach (var q in layout.pieces) if (q.own) own++;
        int ids = marks0 + own, bytes = (ids + 1 + 7) / 8, cells = SeenW * SeenH; own = 0;
        Vector2 origin = new Vector2(-SeenW * SeenCell * 0.5f, -SeenH * SeenCell * 0.5f);

        // one mesh for everything that hides, one for trees (seen but never hiding)
        var solid = new Bag(); var trees = new Bag();
        var number = new Dictionary<int, int>(); for (int i = 0; i < data.chunks.Length; i++) number[data.chunks[i].z * GroundBuilder.Cells + data.chunks[i].x] = i;
        for (int i = 0; i < data.chunks.Length; i++) { var g = ground.chunks[data.chunks[i].x, data.chunks[i].z]; if (g != null) { int n = solid.v.Count; foreach (var v in g.v) { solid.v.Add(v.p); solid.uv.Add(new Vector2(i * 2, 0f)); } for (int t = 0; t < g.tri.Count; t += 3) if (!g.v[g.tri[t]].Cable) { solid.t.Add(n + g.tri[t]); solid.t.Add(n + g.tri[t + 1]); solid.t.Add(n + g.tri[t + 2]); } } }
        foreach (var q in layout.pieces)
        {
            int mine = q.own ? marks0 + own++ : -1;
            var k = Prefab(q.kit); if (k == null || (!q.own && DrawsOf(k.item) == Draws.Near)) continue;
            int id = q.own ? mine : number[GroundBuilder.Cell(q.p.y) * GroundBuilder.Cells + GroundBuilder.Cell(q.p.x)] * 2 + 1;
            bool thin = k.item.category == "tree" || k.item.category == "lamp" || k.item.category == "billboard" || k.item.category == "stall" || k.item.category == "bus_stop";
            var bag = thin ? trees : solid; var m = Place(q);
            foreach (var p in k.far) { var raw = Read(p.Key); int n = bag.v.Count; foreach (var v in raw.v) { bag.v.Add(m.MultiplyPoint3x4(v)); bag.uv.Add(new Vector2(id, 0f)); } foreach (int t in raw.t) bag.t.Add(n + t); }
        }
        Mesh a = solid.Make(), b = trees.Make();

        var marks = new ComputeBuffer(cells * ids, 4); marks.SetData(new uint[cells * ids]);
        const int W = 480, H = 260;
        var rt = new RenderTexture(W, H, 32, RenderTextureFormat.ARGB32); rt.Create();
        var cmd = new CommandBuffer { name = "Sight" };
        var level = new float[cells]; var used = new bool[cells];
        var rnd = new System.Random(5); int looks = 0;
        // three pictures of 120 degrees each
        var proj = GL.GetGPUProjectionMatrix(Perspective(120f, (float)W / H, 0.3f, 3500f), true);
        for (int c = 0; c < cells; c++)
        {
            Vector2 mid = origin + new Vector2((c % SeenW + 0.5f) * SeenCell, (c / SeenW + 0.5f) * SeenCell);
            level[c] = CityHeight.At(mid);
            var eyes = new List<Vector3>();
            for (int tries = 0; tries < 60 && eyes.Count < 6; tries++)
            {
                Vector2 p = tries == 0 ? mid : mid + new Vector2((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f) * SeenCell;
                if ((layout.What(p) & CityLayout.Building) != 0) continue;
                eyes.Add(CityHeight.On(p, eyes.Count % 3 == 0 ? 1.4f : eyes.Count % 3 == 1 ? 2.6f : 5.5f));
            }
            foreach (var e in graph.edges) if (e.Deck) { float s = e.path.Project(mid, out float w); if (Mathf.Abs(w) < 24f && e.Rise(s) > 1f) { eyes.Add(e.On(s, 0f, 1.6f)); eyes.Add(e.On(s, 0f, 3.4f)); level[c] = Mathf.Max(level[c], e.On(s, 0f).y); } }      // on the overpass
            if (eyes.Count == 0) continue;
            used[c] = true;
            cmd.Clear();
            cmd.SetRandomWriteTarget(1, marks);
            cmd.SetGlobalInt("_Row", c * ids);
            foreach (var eye in eyes)
                for (int f = 0; f < 3; f++)
                {
                    var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, Quaternion.Euler(-14f, f * 120f, 0f), Vector3.one).inverse;
                    cmd.SetRenderTarget(rt); cmd.ClearRenderTarget(true, true, Color.black);
                    cmd.SetGlobalMatrix("_VP", proj * view);
                    cmd.DrawMesh(a, Matrix4x4.identity, mat, 0, 0);
                    cmd.DrawMesh(a, Matrix4x4.identity, mat, 0, 1);
                    cmd.DrawMesh(b, Matrix4x4.identity, mat, 0, 1);
                    looks++;
                }
            cmd.ClearRandomWriteTargets();
            Graphics.ExecuteCommandBuffer(cmd);
            if (c % 16 == 15) GL.Flush();
        }
        var got = new uint[cells * ids]; marks.GetData(got);
        marks.Release(); rt.Release(); cmd.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(mat); Object.DestroyImmediate(a); Object.DestroyImmediate(b);

        // a few pixels at the end of a street are not worth a draw call
        for (int c = 0; c < cells; c++)
        {
            Vector2 mid = origin + new Vector2((c % SeenW + 0.5f) * SeenCell, (c / SeenW + 0.5f) * SeenCell);
            for (int i = 0; i < marks0; i++)
            {
                uint n = got[c * ids + i]; if (n == 0) continue;
                var ch = data.chunks[i / 2]; float d = Mathf.Sqrt(Mathf.Pow(Mathf.Max(0f, Mathf.Max(ch.min.x - mid.x, mid.x - ch.max.x)), 2f) + Mathf.Pow(Mathf.Max(0f, Mathf.Max(ch.min.y - mid.y, mid.y - ch.max.y)), 2f));
                if (n < (d < 90f ? 1u : d < 220f ? 4u : 8u)) got[c * ids + i] = 0;
            }
        }
        // a cell also sees what its neighbours see: no holes when driving over the border
        var seen = new byte[cells * bytes]; long sum = 0; int count = 0;
        for (int c = 0; c < cells; c++)
        {
            if (!used[c]) { seen[c * bytes] = 1; continue; }
            int cx = c % SeenW, cz = c / SeenW;
            for (int i = 0; i < ids; i++)
            {
                bool on = false;
                for (int dz = -1; dz <= 1 && !on; dz++) for (int dx = -1; dx <= 1 && !on; dx++) { int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= SeenW || z >= SeenH) continue; if (dx != 0 && dz != 0) continue; int k = z * SeenW + x; if (used[k] && got[k * ids + i] != 0) on = true; }
                if (!on) continue;
                seen[c * bytes + ((i + 1) >> 3)] |= (byte)(1 << ((i + 1) & 7)); sum++;
            }
            count++;
        }
        data.seen = seen; data.seenCell = SeenCell; data.seenOrigin = origin; data.seenWidth = SeenW; data.seenHeight = SeenH; data.seenStride = bytes; data.seenLevel = level; data.seenTop = 6.5f;
        EditorUtility.SetDirty(data);
        Debug.Log($"[City] visibility: {looks} looks from {count} cells, on average {(float)sum / Mathf.Max(1, count):F0} of {ids} parts can be seen");
    }

    static Matrix4x4 Perspective(float across, float aspect, float near, float far)
    {
        float up = 2f * Mathf.Atan(Mathf.Tan(across * 0.5f * Mathf.Deg2Rad) / aspect) * Mathf.Rad2Deg;
        return Matrix4x4.Perspective(up, aspect, near, far);
    }

    class Bag
    {
        public readonly List<Vector3> v = new List<Vector3>(); public readonly List<Vector2> uv = new List<Vector2>(); public readonly List<int> t = new List<int>();
        public Mesh Make() { var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0, false); m.bounds = new Bounds(Vector3.zero, Vector3.one * 1e5f); m.UploadMeshData(true); return m; }
    }
}
