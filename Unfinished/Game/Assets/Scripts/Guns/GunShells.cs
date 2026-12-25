using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

/// Empty shells that jump out of the guns, bounce once or twice and are gone after a moment. One mesh, one draw call.
public class GunShells
{
    struct Shell { public Vector3 at, speed, spin; public Quaternion turn; public float life, floor; public int kind; public byte bounces; }
    struct Point { public Vector3 position, normal; public Vector4 tangent; public Vector2 uv; }

    const int Most = 14; const float Stay = 2.2f;
    const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers;
    readonly Shell[] shells = new Shell[Most];
    readonly Point[][] shapes = new Point[4][]; readonly ushort[][] faces = new ushort[4][];
    Point[] points = new Point[0]; ushort[] index = new ushort[0];
    readonly Mesh mesh; readonly MeshRenderer view; int next; bool awake;

    public GunShells(Transform parent, Material m)
    {
        mesh = new Mesh { name = "GunShells" }; mesh.MarkDynamic(); mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 40000f);
        var g = new GameObject("GunShells"); g.transform.SetParent(parent, false); g.AddComponent<MeshFilter>().sharedMesh = mesh;
        view = g.AddComponent<MeshRenderer>(); view.sharedMaterial = m; view.shadowCastingMode = ShadowCastingMode.Off; view.lightProbeUsage = LightProbeUsage.Off; view.enabled = false;
    }

    public void Destroy() { if (mesh) Object.Destroy(mesh); }

    /// The shape of a shell is read once per kind of gun.
    public void Know(GunKind kind, Mesh shape)
    {
        int k = (int)kind;
        if (!shape || shapes[k] != null) return;
        var v = shape.vertices; var n = shape.normals; var t = shape.tangents; var uv = shape.uv; var f = shape.triangles;
        shapes[k] = new Point[v.Length]; faces[k] = new ushort[f.Length];
        for (int i = 0; i < v.Length; i++) shapes[k][i] = new Point { position = v[i], normal = n[i], tangent = t[i], uv = uv[i] };
        for (int i = 0; i < f.Length; i++) faces[k][i] = (ushort)f[i];
        int mostV = 0, mostF = 0;
        for (int i = 0; i < 4; i++) if (shapes[i] != null) { mostV = Mathf.Max(mostV, shapes[i].Length); mostF = Mathf.Max(mostF, faces[i].Length); }
        points = new Point[mostV * Most]; index = new ushort[mostF * Most];
        mesh.SetVertexBufferParams(points.Length, new VertexAttributeDescriptor(VertexAttribute.Position), new VertexAttributeDescriptor(VertexAttribute.Normal),
            new VertexAttributeDescriptor(VertexAttribute.Tangent, VertexAttributeFormat.Float32, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 2));
        mesh.SetIndexBufferParams(index.Length, IndexFormat.UInt16);
    }

    public void Throw(Transform eject, GunKind kind, Vector3 carried)
    {
        if (shapes[(int)kind] == null) return;
        Vector3 at = eject.position;
        float floor = Physics.Raycast(at, Vector3.down, out var hit, 3f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore) ? hit.point.y : at.y - 1.4f;
        Vector3 v = eject.right * UnityEngine.Random.Range(1.5f, 2.3f) + Vector3.up * UnityEngine.Random.Range(0.9f, 1.6f) + UnityEngine.Random.insideUnitSphere * 0.3f;
        shells[next++ % Most] = new Shell { at = at, speed = v + Vector3.ClampMagnitude(carried, 6f), spin = UnityEngine.Random.onUnitSphere * UnityEngine.Random.Range(500f, 1100f), turn = eject.rotation, life = Stay, floor = floor, kind = (int)kind };
        awake = true;
    }

    public void Step(float dt)
    {
        if (!awake) return;
        awake = false; int nv = 0, ni = 0;
        for (int i = 0; i < Most; i++)
        {
            ref var s = ref shells[i];
            if (s.life <= 0f) continue;
            awake = true; s.life -= dt;
            if (s.bounces < 3)
            {
                s.speed.y -= 9.8f * dt; s.at += s.speed * dt;
                float spin = s.spin.magnitude;
                s.turn = Quaternion.AngleAxis(spin * dt, s.spin / Mathf.Max(1f, spin)) * s.turn;
                if (s.at.y < s.floor + 0.006f && s.speed.y < 0f)
                {
                    s.at.y = s.floor + 0.006f; s.bounces++;
                    if (s.bounces == 1) Sfx.Play("gun_shell_drop", s.at, 0.35f, s.kind == (int)GunKind.Shotgun ? 0.7f : 1f);
                    s.speed = new Vector3(s.speed.x * 0.5f, -s.speed.y * 0.32f, s.speed.z * 0.5f); s.spin *= 0.45f;
                    if (s.bounces == 3 || Mathf.Abs(s.speed.y) < 0.25f) { s.bounces = 3; s.turn = Quaternion.LookRotation(new Vector3(s.turn.x + 0.1f, 0f, s.turn.z), Vector3.up); }
                }
            }
            float size = Mathf.Clamp01(s.life * 5f);                       // gone without a jump
            var p = shapes[s.kind]; var f = faces[s.kind];
            for (int k = 0; k < f.Length; k++) index[ni++] = (ushort)(f[k] + nv);
            for (int k = 0; k < p.Length; k++)
            {
                ref var o = ref points[nv++];
                o.position = s.at + s.turn * p[k].position * size; o.normal = s.turn * p[k].normal; Vector3 t = s.turn * (Vector3)p[k].tangent; o.tangent = new Vector4(t.x, t.y, t.z, p[k].tangent.w); o.uv = p[k].uv;
            }
        }
        if (nv > 0)
        {
            mesh.SetVertexBufferData(points, 0, 0, nv, 0, Quiet); mesh.SetIndexBufferData(index, 0, 0, ni, Quiet);
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, ni), Quiet);
        }
        view.enabled = nv > 0;
    }
}
