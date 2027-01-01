using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Meshes for the distance: ground and simple houses of 2 x 2 chunks in one mesh, and very coarse squares of 4 x 4 chunks
/// for the haze. See CityWorld for when each of them is drawn.
public static partial class CityBuilder
{
    // ---------------------------------------------------------------- what is drawn how
    /// Trees, lamps and other tall things stay instances in the middle distance, houses are merged, small things end near.
    enum Draws { Near, Middle, Merged }
    static Draws DrawsOf(KitItem k)
    {
        switch (k.category)
        {
            case "tree": case "lamp": case "bus_stop": case "billboard": case "kiosk": case "stall": case "metro": case "fountain": return Draws.Middle;
            case "bush": case "hedge": case "green": case "bench": case "bin": case "bollard": case "sign": case "signal": case "pole": case "fence": return Draws.Near;
            default: return Draws.Merged;
        }
    }

    // ---------------------------------------------------------------- merged low detail models
    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    struct FarVertex { public Vector3 p; public sbyte nx, ny, nz, nw; public Color32 c; public ushort u, v; }
    static readonly VertexAttributeDescriptor[] FarLayout =
    {
        new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
        new VertexAttributeDescriptor(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
        new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float16, 2),
    };

    class Merged { public readonly List<FarVertex> v = new List<FarVertex>(); public readonly List<int> t = new List<int>(); public readonly int[] end = new int[4]; }

    /// Adds the last detail level of a piece to the mesh of its material.
    static void Append(SortedDictionary<string, Merged> to, Dictionary<string, Material> mats, Piece q, float wide = 1f)
    {
        var k = Prefab(q.kit); if (k == null) return;
        var m = Place(q); if (wide != 1f) m *= Matrix4x4.Scale(new Vector3(wide, 1f + (wide - 1f) * 0.4f, wide));
        foreach (var part in k.far)
        {
            string id = part.Value.name; mats[id] = part.Value;
            if (!to.TryGetValue(id, out var a)) to[id] = a = new Merged();
            var src = Read(part.Key); int n = a.v.Count;
            for (int i = 0; i < src.v.Length; i++)
            {
                Vector3 p = m.MultiplyPoint3x4(src.v[i]), nr = m.MultiplyVector(src.n[i]).normalized;
                a.v.Add(new FarVertex { p = p, nx = N8(nr.x), ny = N8(nr.y), nz = N8(nr.z), c = NightCode.House(src.c[i], q.p), u = Mathf.FloatToHalf(src.uv[i].x), v = Mathf.FloatToHalf(src.uv[i].y) });
            }
            for (int i = 0; i < src.t.Length; i += 3) { a.t.Add(n + src.t[i]); a.t.Add(n + src.t[q.flip ? i + 2 : i + 1]); a.t.Add(n + src.t[q.flip ? i + 1 : i + 2]); }
        }
    }

    /// parts: submesh 0-3 = chunks, 4 = everything (its triangles are listed a second time).
    static Mesh MergedMesh(Merged a, string name, bool parts)
    {
        var v = a.v.ToArray(); int n = a.t.Count;
        var m = new Mesh { name = name, indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertexBufferParams(v.Length, FarLayout); m.SetVertexBufferData(v, 0, 0, v.Length);
        m.subMeshCount = parts ? 5 : 1;
        if (parts) for (int k = 0; k < 4; k++) { int from = k > 0 ? a.end[k - 1] : 0; m.SetIndices(a.t.GetRange(from, a.end[k] - from), MeshTopology.Triangles, k, false); }
        m.SetIndices(a.t, 0, n, MeshTopology.Triangles, parts ? 4 : 0, false);
        m.RecalculateBounds();
        return m;
    }

    /// The game never reads these meshes again: no second copy in memory.
    static Mesh Sealed(Mesh m) { var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); return m; }

    static Mesh GroundOf(GroundChunk[] four, string name)
    {
        var v = new List<GroundVertex>(); var tri = new List<int>[5]; for (int i = 0; i < 5; i++) tri[i] = new List<int>();
        for (int k = 0; k < 4; k++)
        {
            var c = four[k]; if (c == null) continue;
            int n = v.Count;
            foreach (var g in c.v) v.Add(Pack(g));
            for (int i = 0; i < c.tri.Count; i += 3)
            {
                int a = c.tri[i], b = c.tri[i + 1], d = c.tri[i + 2];
                tri[k].Add(n + a); tri[k].Add(n + b); tri[k].Add(n + d);
                // from far away: no paint, no stains, no cables, no tops of kerb stones
                var ga = c.v[a];
                if (ga.Decal || ga.Cable || (ga.layer == (byte)GroundLayer.Kerb && ga.n.y > 0.8f && c.v[b].n.y > 0.8f && c.v[d].n.y > 0.8f)) continue;
                tri[4].Add(n + a); tri[4].Add(n + b); tri[4].Add(n + d);
            }
        }
        if (v.Count == 0) return null;
        var m = new Mesh { name = name, indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        var raw = v.ToArray();
        m.SetVertexBufferParams(raw.Length, GroundLayout); m.SetVertexBufferData(raw, 0, 0, raw.Length);
        m.subMeshCount = 5; for (int i = 0; i < 5; i++) m.SetIndices(tri[i], MeshTopology.Triangles, i, false);
        m.Optimize(); m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- average colours of the ground, 2 m apart
    const int ToneN = 1024; const float ToneCell = 2f;
    static Vector4[] tone;                     // rgb linear, w = weight

    static void MakeTone()
    {
        // average colour of every texture layer
        var png = new Texture2D(2, 2, TextureFormat.RGBA32, false); png.LoadImage(File.ReadAllBytes(TexDir + "/Ground.png"));
        var px = png.GetPixels32(); int W = png.width, H = png.height, tw = W / 4, th = H / 3; layerTone = new Vector3[12];
        for (int l = 0; l < 12; l++)
        {
            int x0 = l % 4 * tw, y0 = H - (l / 4 + 1) * th; Vector3 sum = Vector3.zero; int n = 0;
            for (int y = 0; y < th; y += 5) for (int x = 0; x < tw; x += 5) { Color c = ((Color)px[(y0 + y) * W + x0 + x]).linear; sum += new Vector3(c.r, c.g, c.b); n++; }
            layerTone[l] = sum / n;
        }
        UnityEngine.Object.DestroyImmediate(png);
        tone = new Vector4[ToneN * ToneN];
        const float half = ToneN * ToneCell * 0.5f;
        foreach (var c in ground.chunks)
        {
            if (c == null) continue;
            for (int i = 0; i < c.tri.Count; i += 3)
            {
                GV a = c.v[c.tri[i]], b = c.v[c.tri[i + 1]], d = c.v[c.tri[i + 2]];
                if (a.Decal || a.n.y < 0.3f || a.p.y > CityHeight.At(a.p.x, a.p.z) + 0.8f) continue;
                Vector2 A = new Vector2(a.p.x + half, a.p.z + half) / ToneCell, B = new Vector2(b.p.x + half, b.p.z + half) / ToneCell, D = new Vector2(d.p.x + half, d.p.z + half) / ToneCell;
                float area = Plan2.Cross(B - A, D - A); if (Mathf.Abs(area) < 1e-4f) continue;
                Vector3 t = new Vector3(a.c.r + b.c.r + d.c.r, a.c.g + b.c.g + d.c.g, a.c.b + b.c.b + d.c.b) / (3f * 128f), col = Vector3.Scale(layerTone[a.layer], t) * (1f - 0.1f * a.wear / 255f);
                int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.x, B.x, D.x))), x1 = Mathf.Min(ToneN - 1, Mathf.CeilToInt(Mathf.Max(A.x, B.x, D.x))), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(A.y, B.y, D.y))), y1 = Mathf.Min(ToneN - 1, Mathf.CeilToInt(Mathf.Max(A.y, B.y, D.y)));
                for (int y = y0; y <= y1; y++)
                    for (int x = x0; x <= x1; x++)
                    {
                        Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                        float u = Plan2.Cross(B - p, D - p) / area, w = Plan2.Cross(D - p, A - p) / area;
                        if (u < 0f || w < 0f || u + w > 1f) continue;
                        tone[y * ToneN + x] = new Vector4(col.x, col.y, col.z, 1f);
                    }
            }
        }
    }
    static Vector3[] layerTone;

    /// Ground of 512 m: one vertex every 16 m with the average colour around it, plus the overpass as it is.
    static Mesh CoarseGround(Vector2 min, GroundChunk[] chunks, string name)
    {
        const int N = 32; const float step = 16f;
        var v = new List<GroundVertex>(); var t = new List<int>(); var id = new int[N + 1, N + 1];
        var paint = layerTone[(int)GroundLayer.Concrete];
        for (int z = 0; z <= N; z++)
            for (int x = 0; x <= N; x++)
            {
                id[x, z] = -1;
                Vector2 p = min + new Vector2(x, z) * step; int cx = Mathf.RoundToInt(p.x / ToneCell) + ToneN / 2, cy = Mathf.RoundToInt(p.y / ToneCell) + ToneN / 2; Vector4 sum = Vector4.zero;
                for (int j = -5; j < 5; j++) for (int i = -5; i < 5; i++) { int X = cx + i, Y = cy + j; if (X >= 0 && Y >= 0 && X < ToneN && Y < ToneN) sum += tone[Y * ToneN + X]; }
                if (sum.w < 1f) continue;
                sum /= sum.w; id[x, z] = v.Count;
                v.Add(Pack(new GV { p = CityHeight.On(p, 0.06f), n = CityHeight.Normal(p), c = GroundBuilder.Tint(sum.x / paint.x, sum.y / paint.y, sum.z / paint.z, 0.94f), layer = (byte)GroundLayer.Concrete, uv = p / 3f }));
            }
        for (int z = 0; z < N; z++)
            for (int x = 0; x < N; x++)
            {
                int a = id[x, z], b = id[x, z + 1], c = id[x + 1, z + 1], d = id[x + 1, z];
                if (a >= 0 && b >= 0 && c >= 0) { t.Add(a); t.Add(b); t.Add(c); }
                if (a >= 0 && c >= 0 && d >= 0) { t.Add(a); t.Add(c); t.Add(d); }
            }
        foreach (var c in chunks)
        {
            if (c == null) continue;
            var map = new Dictionary<int, int>(); int Take(int i) { if (!map.TryGetValue(i, out int k)) { map[i] = k = v.Count; v.Add(Pack(c.v[i])); } return k; }
            for (int i = 0; i < c.tri.Count; i += 3)
            {
                var g = c.v[c.tri[i]]; if (g.Decal || g.Cable || g.layer == (byte)GroundLayer.Kerb) continue;
                float up = Mathf.Max(g.p.y - CityHeight.At(g.p.x, g.p.z), c.v[c.tri[i + 1]].p.y - CityHeight.At(c.v[c.tri[i + 1]].p.x, c.v[c.tri[i + 1]].p.z)); if (up < 1.2f) continue;
                t.Add(Take(c.tri[i])); t.Add(Take(c.tri[i + 1])); t.Add(Take(c.tri[i + 2]));
            }
        }
        if (t.Count == 0) return null;
        var raw = v.ToArray(); var m = new Mesh { name = name, indexFormat = IndexFormat.UInt16 };
        m.SetVertexBufferParams(raw.Length, GroundLayout); m.SetVertexBufferData(raw, 0, 0, raw.Length); m.SetIndices(t, MeshTopology.Triangles, 0, false); m.RecalculateBounds();
        return m;
    }

    // ---------------------------------------------------------------- all of it
    static void FarMeshes(CityData data, List<Piece>[,] per, CityMeshes fGround, CityMeshes fFar)
    {
        MakeTone();
        var at = new Dictionary<int, int>(); for (int i = 0; i < data.chunks.Length; i++) at[data.chunks[i].z * GroundBuilder.Cells + data.chunks[i].x] = i;
        var sectors = new List<CityData.Sector>(); var regions = new List<CityData.Region>();
        long groundTris = 0, plainTris = 0, houseTris = 0, treeTris = 0, regionTris = 0; int meshes = 0;
        const int R = GroundBuilder.Cells / 4;
        for (int rz = 0; rz < R; rz++)
            for (int rx = 0; rx < R; rx++)
            {
                var region = new CityData.Region { min = new Vector2(GroundBuilder.Origin + rx * 4 * GroundBuilder.Size, GroundBuilder.Origin + rz * 4 * GroundBuilder.Size) }; region.max = region.min + Vector2.one * 4f * GroundBuilder.Size;
                var inR = new List<int>(); var secs = new List<int>(); var rough = new SortedDictionary<string, Merged>(); var mats = new Dictionary<string, Material>(); var grounds = new List<GroundChunk>(); bool firstR = true;
                for (int s = 0; s < 4; s++)
                {
                    int sx = rx * 4 + s % 2 * 2, sz = rz * 4 + s / 2 * 2;
                    var se = new CityData.Sector { min = new Vector2(GroundBuilder.Origin + sx * GroundBuilder.Size, GroundBuilder.Origin + sz * GroundBuilder.Size) }; se.max = se.min + Vector2.one * 2f * GroundBuilder.Size;
                    var four = new GroundChunk[4]; var houses = new SortedDictionary<string, Merged>(); var trees = new SortedDictionary<string, Merged>(); var ids = new List<int>(); bool first = true;
                    for (int k = 0; k < 4; k++)
                    {
                        int x = sx + k % 2, z = sz + k / 2;
                        if (at.TryGetValue(z * GroundBuilder.Cells + x, out int c))
                        {
                            ids.Add(c); inR.Add(c); var ch = data.chunks[c]; ch.slot = k; var g = ground.chunks[x, z];
                            if (g != null && g.tri.Count > 0) { four[k] = g; ch.ground = true; grounds.Add(g); }
                            if (per[x, z] != null)
                                foreach (var q in per[x, z])
                                {
                                    if (q.own) continue;
                                    var it = kit[q.kit]; var reach = DrawsOf(it);
                                    if (reach == Draws.Merged) { Append(houses, mats, q); if (it.category != "wall") Append(rough, mats, q); }
                                    else if (it.category == "tree") { Append(trees, mats, q); if (((int)(q.p.x * 3f) + (int)(q.p.y * 5f)) % 2 == 0) Append(rough, mats, q, 1.3f); }
                                }
                        }
                        foreach (var h in houses.Values) h.end[k] = h.t.Count;
                    }
                    if (ids.Count == 0) continue;
                    string name = $"{sx:00}_{sz:00}";
                    var gm = GroundOf(four, "Ground_" + name);
                    if (gm) { se.ground = Keep(fGround, Sealed(gm)); for (int k = 0; k < 4; k++) groundTris += gm.GetIndexCount(k) / 3; plainTris += gm.GetIndexCount(4) / 3; meshes++; }
                    var hp = new List<CityData.Part>(); var tp = new List<CityData.Part>();
                    foreach (var kv in houses) { var m = MergedMesh(kv.Value, "Far_" + name + "_" + kv.Key, true); hp.Add(new CityData.Part { mesh = Keep(fFar, Sealed(m)), material = mats[kv.Key] }); houseTris += kv.Value.t.Count / 3; meshes++; }
                    foreach (var kv in trees) { var m = MergedMesh(kv.Value, "Trees_" + name + "_" + kv.Key, false); tp.Add(new CityData.Part { mesh = Keep(fFar, Sealed(m)), material = mats[kv.Key] }); treeTris += kv.Value.t.Count / 3; meshes++; }
                    se.houses = hp.ToArray(); se.trees = tp.ToArray(); se.chunks = ids.ToArray();
                    // sizes of the chunks: ground, houses, trees
                    foreach (int c in ids)
                    {
                        var ch = data.chunks[c]; bool any = false; Bounds b = default;
                        void Grow(Bounds o) { if (any) b.Encapsulate(o); else { b = o; any = true; } }
                        if (ch.ground) Grow(gm.GetSubMesh(ch.slot).bounds);
                        for (int k = 0; k < hp.Count; k++) if (hp[k].mesh.GetIndexCount(ch.slot) > 0) { ch.houses |= 1 << k; Grow(hp[k].mesh.GetSubMesh(ch.slot).bounds); }
                        for (int i = ch.first; i < ch.first + ch.count; i++) { var cp = data.copies[i]; var mo = data.models[cp.model]; float w = mo.radius * cp.scale; Vector3 mid = cp.pos + Quaternion.Euler(0f, cp.yaw, 0f) * mo.centre * cp.scale; Grow(new Bounds(mid, Vector3.one * w * 1.6f)); }
                        ch.bounds = b;
                        if (first) { se.bounds = b; first = false; } else se.bounds.Encapsulate(b);
                    }
                    secs.Add(sectors.Count); sectors.Add(se);
                    if (firstR) { region.bounds = se.bounds; firstR = false; } else region.bounds.Encapsulate(se.bounds);
                }
                if (secs.Count == 0) continue;
                var parts = new List<CityData.Part>();
                var cg = CoarseGround(region.min, grounds.ToArray(), $"Region_{rx}_{rz}");
                if (cg) { parts.Add(new CityData.Part { mesh = Keep(fGround, Sealed(cg)), material = groundMat }); regionTris += cg.GetIndexCount(0) / 3; meshes++; }
                foreach (var kv in rough) { var m = MergedMesh(kv.Value, $"Region_{rx}_{rz}_{kv.Key}", false); parts.Add(new CityData.Part { mesh = Keep(fFar, Sealed(m)), material = mats[kv.Key] }); regionTris += kv.Value.t.Count / 3; meshes++; }
                region.parts = parts.ToArray(); region.sectors = secs.ToArray(); region.chunks = inR.ToArray(); regions.Add(region);
            }
        data.sectors = sectors.ToArray(); data.regions = regions.ToArray();
        Debug.Log($"[City] ground {groundTris} triangles near, {plainTris} far; far houses {houseTris}, far trees {treeTris}, very far {regionTris}; {meshes} meshes");
    }
}
