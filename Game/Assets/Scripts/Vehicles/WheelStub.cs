using System.Collections.Generic;
using UnityEngine;

/// What one sees where a wheel was torn off: the bare brake disc on its hub. Made here from a few circles and dressed in the
/// metal of the cabin texture, once for each place, and kept for the next time.
public static class WheelStub
{
    const int Around = 18;
    static Mesh disc;

    static Vector2 Cell(int i) => new Vector2((i * 24 + 12) / 1024f, 12f / 1024f);        // palette of the cabin texture (Blender/cars/cabin/atlas.py)

    /// off = the wheel is gone: hides it and shows the disc.
    public static void Show(CarController car, int i, bool off)
    {
        var rig = car.Rig; var wheel = rig ? rig.wheels[i] : null;
        if (!wheel) return;
        var stub = wheel.Find("Disc");
        foreach (var r in wheel.GetComponentsInChildren<Renderer>(true)) if (!stub || r.transform != stub) r.forceRenderingOff = off;
        if (!off) { if (stub) stub.gameObject.SetActive(false); return; }
        if (!stub)
        {
            if (rig.cabinRenderers == null || rig.cabinRenderers.Length == 0 || !rig.cabinRenderers[0]) return;
            var g = new GameObject("Disc") { layer = Layers.Car }; stub = g.transform;
            stub.SetParent(wheel, false);
            g.AddComponent<MeshFilter>().sharedMesh = disc ? disc : disc = Make();
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = rig.cabinRenderers[0].sharedMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        float side = rig.WheelRest(i).x < 0f ? -1f : 1f, size = car.Machine.wheels[i].radius;         // the disc stands on the road
        stub.localScale = new Vector3(side, size, size); stub.localPosition = new Vector3(-side * 0.02f, 0f, 0f);
        stub.gameObject.SetActive(true);
    }

    /// Radius 1, lengths along +X (outwards) in metres.
    static Mesh Make()
    {
        var p = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var c = new List<Color32>(); var t = new List<int>();
        // Outline from the inner side over the edge to the hub: x, radius, palette cell.
        Ring(-0.012f, 0.40f, -0.012f, 1f, 10); Ring(-0.012f, 1f, 0.012f, 1f, 9); Ring(0.012f, 1f, 0.012f, 0.52f, 10);
        Ring(0.012f, 0.52f, 0.055f, 0.50f, 12); Ring(0.055f, 0.50f, 0.055f, 0.20f, 12); Ring(0.055f, 0.20f, 0.080f, 0.17f, 15); Ring(0.080f, 0.17f, 0.080f, 0f, 15);
        for (int k = 0; k < 4; k++)                                                                         // the wheel bolts
        {
            float a = (k + 0.5f) * Mathf.PI * 0.5f; Vector3 m = new Vector3(0.055f, Mathf.Cos(a) * 0.36f, Mathf.Sin(a) * 0.36f);
            Bolt(m, 0.05f, 0.030f);
        }
        var mesh = new Mesh { name = "Brake disc", hideFlags = HideFlags.DontSave };
        mesh.SetVertices(p); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetColors(c); mesh.SetTriangles(t, 0); mesh.RecalculateBounds();
        return mesh;

        void Ring(float x0, float r0, float x1, float r1, int cell)
        {
            Vector2 d = new Vector2(x1 - x0, (r1 - r0) * 0.15f).normalized; int from = p.Count;             // in metres the disc is about 0.15 m
            for (int i = 0; i <= Around; i++)
            {
                float a = i * 2f * Mathf.PI / Around, y = Mathf.Cos(a), z = Mathf.Sin(a);
                Vector3 normal = new Vector3(-d.y, d.x * y, d.x * z);
                Add(new Vector3(x0, r0 * y, r0 * z), normal, cell); Add(new Vector3(x1, r1 * y, r1 * z), normal, cell);
                if (i == Around) break;
                int v = from + i * 2;
                t.Add(v); t.Add(v + 2); t.Add(v + 1); t.Add(v + 2); t.Add(v + 3); t.Add(v + 1);
            }
        }
        void Bolt(Vector3 m, float r, float high)
        {
            int from = p.Count;
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f; Vector3 o = new Vector3(0f, Mathf.Cos(a), Mathf.Sin(a));
                Add(m + o * r, o, 9); Add(m + o * r + Vector3.right * high, (o + Vector3.right).normalized, 9);
            }
            for (int i = 0; i < 6; i++)
            {
                int a = from + i * 2, b = from + (i + 1) % 6 * 2;
                t.Add(a); t.Add(b); t.Add(a + 1); t.Add(b); t.Add(b + 1); t.Add(a + 1);
                if (i > 1) { t.Add(from + 1); t.Add(from + (i - 1) * 2 + 1); t.Add(from + i * 2 + 1); }
            }
        }
        void Add(Vector3 at, Vector3 normal, int cell) { p.Add(at); n.Add(normal); uv.Add(Cell(cell)); c.Add(new Color32(200, 0, 168, 248)); }       // A: never hidden, B: no lamp (UZCarDent.hlsl)
    }
}
