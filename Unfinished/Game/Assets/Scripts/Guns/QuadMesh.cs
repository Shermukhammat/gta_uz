using UnityEngine;
using UnityEngine.Rendering;

/// Many small quads in one mesh and one draw call, written again every frame while there is something to see. No garbage.
public class QuadMesh
{
    public struct Corner { public Vector3 position; public Vector3 normal; public Color32 color; public Vector2 uv; }

    const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
    readonly Corner[] corners; readonly Mesh mesh; readonly MeshRenderer view; readonly int most;
    int count, shown;

    public QuadMesh(Transform parent, string name, Material material, int most)
    {
        this.most = most; corners = new Corner[most * 4];
        mesh = new Mesh { name = name }; mesh.MarkDynamic();
        mesh.SetVertexBufferParams(corners.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        var index = new ushort[most * 6];
        for (int i = 0; i < most; i++) { int v = i * 4, t = i * 6; index[t] = index[t + 3] = (ushort)v; index[t + 1] = (ushort)(v + 1); index[t + 2] = index[t + 4] = (ushort)(v + 2); index[t + 5] = (ushort)(v + 3); }
        mesh.SetIndexBufferParams(index.Length, IndexFormat.UInt16); mesh.SetIndexBufferData(index, 0, 0, index.Length, Quiet);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40000f);
        var g = new GameObject(name); g.transform.SetParent(parent, false);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        view = g.AddComponent<MeshRenderer>(); view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off; view.receiveShadows = false; view.lightProbeUsage = LightProbeUsage.Off; view.reflectionProbeUsage = ReflectionProbeUsage.Off;
        view.enabled = false;
    }

    public void Begin() => count = 0;

    /// middle, half of both sides, and the cell of the texture (x, y, width, height).
    public void Add(Vector3 middle, Vector3 right, Vector3 up, Vector3 normal, Color32 color, in Rect cell)
    {
        if (count >= most) return;
        int v = count++ * 4;
        Put(v, middle - right - up, normal, color, cell.xMin, cell.yMin); Put(v + 1, middle - right + up, normal, color, cell.xMin, cell.yMax);
        Put(v + 2, middle + right + up, normal, color, cell.xMax, cell.yMax); Put(v + 3, middle + right - up, normal, color, cell.xMax, cell.yMin);
    }

    void Put(int i, Vector3 p, Vector3 n, Color32 c, float u, float v)
    {
        ref var k = ref corners[i];
        k.position = p; k.normal = n; k.color = c; k.uv.x = u; k.uv.y = v;
    }

    public void End()
    {
        if (count > 0) mesh.SetVertexBufferData(corners, 0, 0, count * 4, 0, Quiet);
        if (count != shown) { mesh.SetSubMesh(0, new SubMeshDescriptor(0, count * 6), Quiet); shown = count; }
        if (view.enabled != count > 0) view.enabled = count > 0;
    }

    public void Destroy() { if (mesh) Object.Destroy(mesh); }
}
