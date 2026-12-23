using UnityEngine;
using UnityEngine.Rendering;

/// Tyre marks of all cars in one mesh. The buffer is a ring: the oldest marks fade out and are used again.
/// One draw call, no memory allocated while driving.
public class SkidMarks : MonoBehaviour
{
    const int Pieces = 1536, FadeAhead = 72;

    struct Vertex { public Vector3 position; public Color32 color; public Vector2 uv; }

    /// One tyre that is drawing right now.
    public struct Track
    {
        public bool on;
        public Vector3 point, left, right;
        public Color32 color;
        public float along;
    }

    readonly Vertex[] vertices = new Vertex[Pieces * 4];
    Mesh mesh;
    MeshRenderer view;
    int next, dirtyFrom, dirtyCount;

    public void Setup(Material material)
    {
        mesh = new Mesh { name = "SkidMarks" };
        mesh.MarkDynamic();
        mesh.SetVertexBufferParams(vertices.Length,
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        var index = new ushort[Pieces * 6];
        for (int i = 0; i < Pieces; i++)
        {
            int v = i * 4, t = i * 6;
            index[t] = (ushort)v; index[t + 1] = (ushort)(v + 2); index[t + 2] = (ushort)(v + 1);
            index[t + 3] = (ushort)(v + 1); index[t + 4] = (ushort)(v + 2); index[t + 5] = (ushort)(v + 3);
        }
        const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices;
        mesh.SetVertexBufferData(vertices, 0, 0, vertices.Length, 0, quiet);
        mesh.SetIndexBufferParams(index.Length, IndexFormat.UInt16);
        mesh.SetIndexBufferData(index, 0, 0, index.Length, quiet);
        mesh.SetSubMesh(0, new SubMeshDescriptor(0, index.Length), quiet);
        mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40000f);
        gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        view = gameObject.AddComponent<MeshRenderer>();
        view.sharedMaterial = material;
        view.shadowCastingMode = ShadowCastingMode.Off; view.receiveShadows = false;
        view.lightProbeUsage = LightProbeUsage.Off; view.reflectionProbeUsage = ReflectionProbeUsage.Off;
        view.enabled = false;
    }

    /// Carries the mark of one tyre on to this point. color.a = how dark. Starts a new mark when the track is off.
    public void Draw(ref Track t, Vector3 point, Vector3 normal, float width, Color32 color)
    {
        point += normal * 0.012f;
        if (!t.on) { t.on = true; t.point = point; t.along = 0f; t.color = new Color32(color.r, color.g, color.b, 0); t.left = t.right = point; return; }

        Vector3 way = point - t.point;
        float length = way.magnitude;
        if (length < 0.14f) return;
        if (length > 4f) { t.on = false; return; }                     // the car was moved
        Vector3 side = Vector3.Cross(normal, way / length) * (width * 0.5f);
        Vector3 left = point - side, right = point + side;
        if (t.along == 0f) { t.left = t.point - side; t.right = t.point + side; }
        float along = t.along + length / 0.7f;

        int v = next * 4;
        vertices[v] = new Vertex { position = t.left, color = t.color, uv = new Vector2(0f, t.along) };
        vertices[v + 1] = new Vertex { position = t.right, color = t.color, uv = new Vector2(1f, t.along) };
        vertices[v + 2] = new Vertex { position = left, color = color, uv = new Vector2(0f, along) };
        vertices[v + 3] = new Vertex { position = right, color = color, uv = new Vector2(1f, along) };
        if (dirtyCount == 0) dirtyFrom = next;
        next = (next + 1) % Pieces;
        dirtyCount = Mathf.Min(Pieces, dirtyCount + 1);

        t.point = point; t.left = left; t.right = right; t.color = color; t.along = along;
    }

    void LateUpdate()
    {
        if (dirtyCount == 0) return;
        // The next pieces to be overwritten get paler, so no mark disappears at once.
        for (int k = 0; k < FadeAhead; k++)
        {
            int v = ((next + k) % Pieces) * 4;
            for (int j = 0; j < 4; j++) vertices[v + j].color.a = (byte)(vertices[v + j].color.a * 15 / 16);
        }
        Send(dirtyFrom, Mathf.Min(Pieces, dirtyCount + FadeAhead));
        dirtyCount = 0;
        view.enabled = true;
    }

    void Send(int from, int count)
    {
        const MeshUpdateFlags quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
        int first = Mathf.Min(count, Pieces - from);
        mesh.SetVertexBufferData(vertices, from * 4, from * 4, first * 4, 0, quiet);
        if (count > first) mesh.SetVertexBufferData(vertices, 0, 0, (count - first) * 4, 0, quiet);
    }

    void OnDestroy() { if (mesh) Destroy(mesh); }
}
