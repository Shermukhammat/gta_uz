using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// Cuts the loose parts of a car (bumpers, doors, bonnet ...) out of its near model, so that a crash needs no work on meshes.
/// Which triangle belongs to which part stands in its colour A, written by Blender/cars/parts.py. One file for each car in
/// Assets/Cars/Pieces, made again whenever the prefabs are made.
public static class CarPieceBuilder
{
    public const string Folder = "Assets/Cars/Pieces";

    /// What parts.py writes into the json.
    [Serializable] public class Entry { public int part; public Vector3 center, size, hinge, axis; public bool door; }          // door: the left rear window together with the door it is in (Blender/cars/reardoor.py)

    class Soup { public Vector3[] p, n; public Vector2[] uv; public Color32[] c; public int[] t; }

    static Soup Read(MeshFilter f, Vector3 move)
    {
        if (!f || !f.sharedMesh) return null;
        var s = new Soup();
        using (var d = MeshUtility.AcquireReadOnlyMeshData(f.sharedMesh))
        {
            var a = d[0]; int n = a.vertexCount;
            using (var v = new Unity.Collections.NativeArray<Vector3>(n, Unity.Collections.Allocator.Temp)) { a.GetVertices(v); s.p = v.ToArray(); a.GetNormals(v); s.n = v.ToArray(); }
            using (var u = new Unity.Collections.NativeArray<Vector2>(n, Unity.Collections.Allocator.Temp)) { if (a.HasVertexAttribute(VertexAttribute.TexCoord0)) a.GetUVs(0, u); s.uv = u.ToArray(); }
            using (var c = new Unity.Collections.NativeArray<Color32>(n, Unity.Collections.Allocator.Temp)) { if (a.HasVertexAttribute(VertexAttribute.Color)) a.GetColors(c); s.c = c.ToArray(); }
            var t = new List<int>();
            for (int k = 0; k < a.subMeshCount; k++) { var sm = a.GetSubMesh(k); using (var ix = new Unity.Collections.NativeArray<int>(sm.indexCount, Unity.Collections.Allocator.Temp)) { a.GetIndices(ix, k); t.AddRange(ix.ToArray()); } }
            s.t = t.ToArray();
        }
        if (move != Vector3.zero) for (int i = 0; i < s.p.Length; i++) s.p[i] += move;
        return s;
    }

    /// The triangles of these parts as a mesh of their own, null when there are none.
    static Mesh Cut(string name, Soup s, params CarPart[] parts)
    {
        if (s == null) return null;
        var map = new Dictionary<int, int>(); var from = new List<int>(); var t = new List<int>();
        for (int i = 0; i < s.t.Length; i += 3)
        {
            if (Array.IndexOf(parts, (CarPart)(s.c[s.t[i]].a >> 4)) < 0) continue;
            for (int k = 0; k < 3; k++)
            {
                int v = s.t[i + k];
                if (!map.TryGetValue(v, out int to)) { to = map[v] = from.Count; from.Add(v); }
                t.Add(to);
            }
        }
        if (t.Count == 0) return null;
        var m = new Mesh { name = name, indexFormat = from.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        m.SetVertices(from.Select(i => s.p[i]).ToList()); m.SetNormals(from.Select(i => s.n[i]).ToList());
        m.SetUVs(0, from.Select(i => s.uv[i]).ToList()); m.SetColors(from.Select(i => s.c[i]).ToList());
        m.SetTriangles(t, 0, false); m.Optimize(); m.RecalculateBounds();
        return m;
    }

    /// Never read again in the game: no second copy in memory.
    static void Seal(Mesh m) { var so = new SerializedObject(m); so.FindProperty("m_IsReadable").boolValue = false; so.ApplyModifiedPropertiesWithoutUndo(); }

    /// `hatch`: the rear window opens with the lid although it lies flat (a liftback).
    public static CarPiece[] Make(string id, Entry[] entries, Vector3 doorPivot, Dictionary<string, MeshFilter> model, bool hatch = false)
    {
        string path = $"{Folder}/{id}.asset";
        AssetDatabase.DeleteAsset(path);
        if (entries == null || entries.Length == 0) return new CarPiece[0];
        MeshFilter Of(string name) => model.TryGetValue(name, out var f) ? f : null;
        Soup body = Read(Of("Body_LOD0"), Vector3.zero), door = Read(Of("Door_LOD0"), doorPivot), glass = Read(Of("Glass"), Vector3.zero), doorGlass = Read(Of("DoorGlass"), doorPivot),
            card = Read(Of("DoorCard"), doorPivot), inside = Read(Of("Interior"), Vector3.zero);
        var all = new List<CarPiece>(); var meshes = new List<Mesh>();
        foreach (var e in entries)
        {
            var part = (CarPart)e.part; var q = new CarPiece { part = part, center = e.center, size = e.size, hinge = e.hinge, axis = e.axis };
            string name = id + " " + part;
            switch (part)
            {
                case CarPart.DoorL:
                    q.mesh = Cut(name, door, CarPart.DoorL, CarPart.MirrorL); q.glass = Cut(name + " glass", doorGlass, CarPart.DoorL); q.lining = card == null ? null : Cut(name + " lining", card, Every); break;
                case CarPart.DoorR:
                    q.mesh = Cut(name, body, CarPart.DoorR, CarPart.MirrorR); q.glass = Cut(name + " glass", glass, CarPart.WindDR); q.lining = Cut(name + " lining", inside, CarPart.DoorR); break;
                case CarPart.MirrorL: q.mesh = Cut(name, door, part); break;
                case CarPart.WindF: q.glass = Cut(name, glass, part); break;
                case CarPart.Boot:
                    q.mesh = Cut(name, body, part);                                          // without the salon's own sheet behind it: that one is open at its edges, and his lid stands high above his eyes
                    var rear = entries.FirstOrDefault(x => x.part == (int)CarPart.WindB);
                    if (rear != null && (hatch || Hatch(e, rear)))                          // a tailgate: the window belongs to it, and it hangs from the roof
                    {
                        q.glass = Cut(name + " glass", glass, CarPart.WindB);
                        if (!PieceRules.Sideways(e.axis)) q.hinge = new Vector3(0f, rear.center.y + rear.size.y * 0.5f, rear.center.z + rear.size.z * 0.5f);
                    }
                    break;
                case CarPart.WindL when e.door:
                    q.mesh = Cut(name, body, part); q.glass = Cut(name + " glass", glass, part); q.lining = Cut(name + " lining", inside, part); break;
                case CarPart.WindB: case CarPart.WindL: case CarPart.WindR: case CarPart.WindDR: break;      // they burst: no part of their own
                default: q.mesh = Cut(name, body, part); break;
            }
            if (q.mesh || q.glass)
            {
                var b = q.mesh ? q.mesh.bounds : q.glass.bounds;
                if (q.glass) b.Encapsulate(q.glass.bounds);
                if (q.lining) b.Encapsulate(q.lining.bounds);
                q.center = b.center; q.size = b.size;
            }
            all.Add(q);
            foreach (var m in new[] { q.mesh, q.glass, q.lining }) if (m) meshes.Add(m);
        }
        if (meshes.Count == 0) return all.ToArray();
        Directory.CreateDirectory(Folder);
        foreach (var m in meshes) Seal(m);
        AssetDatabase.CreateAsset(meshes[0], path);
        for (int i = 1; i < meshes.Count; i++) AssetDatabase.AddObjectToAsset(meshes[i], path);
        AssetDatabase.SaveAssetIfDirty(meshes[0]);
        Debug.Log($"[Cars] {id}: {all.Count} loose parts, {meshes.Sum(m => (long)m.GetIndexCount(0) / 3)} triangles: " + string.Join(", ", all.Where(p => p.mesh || p.glass).Select(p => $"{p.part} {(p.mesh ? p.mesh.GetIndexCount(0) / 3 : 0)}+{(p.glass ? p.glass.GetIndexCount(0) / 3 : 0)}+{(p.lining ? p.lining.GetIndexCount(0) / 3 : 0)}")));
        return all.ToArray();
    }

    static readonly CarPart[] Every = (CarPart[])Enum.GetValues(typeof(CarPart));

    /// Does the rear window stand upright above the lid, in one door with it? In a saloon it lies flat in front of the lid. A door with its hinges at the side
    /// always has its window in it: a spare wheel moves its middle far back.
    static bool Hatch(Entry lid, Entry window) => window.size.y > window.size.z * 0.8f && (PieceRules.Sideways(lid.axis) || window.center.z - window.size.z * 0.5f < lid.center.z + 0.02f);
}
