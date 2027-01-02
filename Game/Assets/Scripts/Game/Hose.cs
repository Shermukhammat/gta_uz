using UnityEngine;

/// The hose of a pump and the cable of a charging post: a thin tube that hangs between two points. Made when the filling begins, gone when it ends.
public class Hose : MonoBehaviour
{
    /// Set by the scene (ShopDoors). Without it nothing is drawn.
    public static Material Rubber;

    const int Along = 27, Round = 6;

    /// From the pump beside the car to its filler cap.
    public static Hose Pump(Stations.Station s, ICar c)
    {
        var q = Quaternion.Euler(0f, s.yaw, 0f);
        Vector3 p = Quaternion.Inverse(q) * (c.transform.position - s.at);
        float island = p.x < 0f ? -Stations.PumpX : Stations.PumpX, face = Mathf.Sign(p.x - island);
        Vector3 cap = Cap(c, false, s.at + q * new Vector3(island, 0f, Stations.PumpZ), -0.30f, 0.86f, out var outCap);
        float z = (Quaternion.Inverse(q) * (cap - s.at)).z;
        z = Mathf.Abs(z - Stations.PumpZ + Stations.PumpApart) < Mathf.Abs(z - Stations.PumpZ - Stations.PumpApart) ? Stations.PumpZ - Stations.PumpApart : Stations.PumpZ + Stations.PumpApart;
        return Make(s.at + q * new Vector3(island + face * 0.33f, 1.30f, z), q * new Vector3(face, 0f, 0f), cap, outCap, 0.016f, s.at.y + Stations.Yard, c);
    }

    /// From the post in front of the place to the socket.
    public static Hose Plug(Stations.Bay b, ICar c)
    {
        var q = Quaternion.Euler(0f, b.yaw, 0f);
        Vector3 post = b.pos + q * new Vector3(Stations.PostX, Stations.PlugHeight, Stations.PostZ - Stations.PlugOut);
        Vector3 cap = Cap(c, true, post, 0.27f, 0.80f, out var outCap);
        return Make(post, q * Vector3.back, cap, outCap, 0.014f, b.pos.y, c);
    }

    /// Where this car has its fuel cap or its socket. Nobody has looked for it: in the side of the car that looks at p; along: part of its length, + = in front.
    static Vector3 Cap(ICar c, bool socket, Vector3 p, float along, float height, out Vector3 away)
    {
        var t = c.transform; var r = c.Rig; Vector3 known = !r ? Vector3.zero : socket ? r.plug : r.fill;
        if (known != Vector3.zero) { away = t.TransformDirection(socket ? r.plugOut : r.fillOut); return t.TransformPoint(known); }
         var size = c.Spec.size; float side = Vector3.Dot(p - t.position, t.right) < 0f ? -1f : 1f;
        away = t.right * side;
        return t.TransformPoint(new Vector3(side * size.x * 0.455f, Mathf.Min(height, size.y * 0.56f), along * size.z));
    }

    static Hose Make(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB, float radius, float ground, ICar c)
    {
        if (!Rubber) return null;
        // It hangs as a hose does, and lies round the car when that is in between.
        var size = c.Rig ? c.Rig.bounds : new Bounds(Vector3.zero, c.Spec.size); var car = new WalkWay.Block(c.transform.TransformPoint(size.center), c.transform.eulerAngles.y, size.extents.x, size.extents.z);
        var bends = new Vector3[2]; int n = FuelPlan.Bends(car, 0f, a, b, ground, bends); float far = FuelPlan.Far(car, 0f, a, b, ground);
        var rope = new Rope(Along + 1) { length = far * 1.12f + 0.6f, radius = radius, floor = ground, block = car, blockTop = ground + 1f, solid = n > 0 };
        rope.Lay(a, outA, b, (outB + Vector3.down).normalized, bends, n); var line = rope.at;
        var v = new Vector3[(Along + 1) * Round]; var tri = new int[Along * Round * 6];
        for (int i = 0; i <= Along; i++)
        {
            Vector3 dir = (line[Mathf.Min(i + 1, Along)] - line[Mathf.Max(i - 1, 0)]).normalized, x = Vector3.Cross(dir, Mathf.Abs(dir.y) > 0.95f ? Vector3.right : Vector3.up).normalized, y = Vector3.Cross(x, dir);
            for (int k = 0; k < Round; k++)
            {
                float w = k * Mathf.PI * 2f / Round;
                v[i * Round + k] = line[i] - a + (x * Mathf.Cos(w) + y * Mathf.Sin(w)) * radius;
                if (i == Along) continue;
                int q = (i * Round + k) * 6, k1 = (k + 1) % Round, p0 = i * Round + k, p1 = i * Round + k1, p2 = p0 + Round, p3 = p1 + Round;
                tri[q] = p0; tri[q + 1] = p2; tri[q + 2] = p1; tri[q + 3] = p1; tri[q + 4] = p2; tri[q + 5] = p3;
            }
        }
        var m = new Mesh { name = "Hose", vertices = v, triangles = tri };
        m.RecalculateNormals(); m.RecalculateBounds();
        var go = new GameObject("Hose"); go.transform.position = a;
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = Rubber; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.AddComponent<Hose>();
    }

    void OnDestroy() { var f = GetComponent<MeshFilter>(); if (f && f.sharedMesh) Destroy(f.sharedMesh); }
}
