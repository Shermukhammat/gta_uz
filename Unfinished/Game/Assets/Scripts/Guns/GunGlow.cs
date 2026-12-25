using UnityEngine;

/// Things that shine for a moment: the flash at the muzzle, tracers and sparks. All in one additive draw call.
public class GunGlow
{
    struct Bit { public Vector3 at, speed; public float life, age, width, length, fall; public Color32 color; }
    struct Flash { public Transform muzzle; public float age, size, roll; }

    const int Bits = 72; const float FlashTime = 0.05f;
    static readonly Rect Star = new Rect(0f, 0.5f, 0.5f, 0.5f), Flame = new Rect(0.5f, 0.5f, 0.5f, 0.5f), Line = new Rect(0f, 0f, 0.5f, 0.5f), Dot = new Rect(0.5f, 0f, 0.5f, 0.5f);
    readonly Bit[] bits = new Bit[Bits]; readonly Flash[] flashes = new Flash[6];
    readonly QuadMesh quads;
    int nextBit, nextFlash;
    bool awake;

    public GunGlow(Transform parent, Material m) { quads = new QuadMesh(parent, "GunGlow", m, Bits + 6 * 4); for (int i = 0; i < Bits; i++) bits[i].age = 1f; for (int i = 0; i < flashes.Length; i++) flashes[i].age = 1f; }
    public void Destroy() => quads.Destroy();

    public void AddFlash(Transform muzzle, float size) { flashes[nextFlash++ % flashes.Length] = new Flash { muzzle = muzzle, size = size, roll = Random.value * 360f }; awake = true; }

    void Add(in Bit b) { bits[nextBit++ % Bits] = b; awake = true; }

    public void Tracer(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from; float far = way.magnitude;
        if (far < 2.5f) return;
        const float speed = 230f; float length = Mathf.Min(7f, far * 0.45f);
        way /= far;
        Add(new Bit { at = from + way * length, speed = way * speed, life = (far - length) / speed, width = 0.016f, length = length, color = new Color32(255, 196, 108, 200) });
    }

    public void Sparks(Vector3 at, Vector3 normal, Vector3 dir, int n)
    {
        Vector3 off = Vector3.Reflect(dir, normal);
        for (int i = 0; i < n; i++)
        {
            Vector3 v = (normal * 0.6f + off * 0.7f + Random.insideUnitSphere * 0.9f) * Random.Range(2.5f, 7f);
            Add(new Bit { at = at + normal * 0.01f, speed = v, life = Random.Range(0.10f, 0.28f), width = Random.Range(0.004f, 0.008f), length = 0.02f, fall = 9f, color = new Color32(255, (byte)Random.Range(150, 220), 90, 255) });
        }
        Add(new Bit { at = at + normal * 0.02f, speed = Vector3.zero, life = 0.05f, width = 0.09f, color = new Color32(255, 210, 140, 255) });
    }

    public void Step(float dt, Vector3 eye)
    {
        if (!awake) return;
        awake = false; quads.Begin();
        for (int i = 0; i < Bits; i++)
        {
            ref var b = ref bits[i];
            if (b.age >= b.life) continue;
            awake = true;
            Vector3 to = b.at - eye; float far = to.magnitude;
            float k = 1f - b.age / b.life; var c = b.color; c.a = (byte)(c.a * Mathf.Clamp01(k * 1.6f));
            if (b.length <= 0f)
            {
                Vector3 r = Vector3.Cross(Vector3.up, to).normalized * (b.width * (0.6f + 0.4f * k)); Vector3 u = Vector3.Cross(to, r).normalized * r.magnitude;
                quads.Add(b.at, r, u, Vector3.up, c, Dot);
            }
            else
            {
                float v = b.speed.magnitude; Vector3 along = b.speed / Mathf.Max(0.01f, v); float length = b.fall > 0f ? Mathf.Max(b.length, v * 0.022f) : b.length;
                Vector3 side = Vector3.Cross(along, to).normalized * Mathf.Max(b.width, far * 0.0011f);         // never thinner than a pixel
                quads.Add(b.at - along * (length * 0.5f), side, along * (length * 0.5f), Vector3.up, c, Line);
            }
            b.age += dt; b.speed.y -= b.fall * dt; b.at += b.speed * dt;
        }
        for (int i = 0; i < flashes.Length; i++)
        {
            ref var f = ref flashes[i];
            if (f.age >= FlashTime || !f.muzzle) continue;
            awake = true;
            float k = 1f - f.age / FlashTime, s = f.size * (0.75f + 0.35f * k); var c = new Color32(255, 214, 150, (byte)(255f * Mathf.Sqrt(k)));
            Vector3 at = f.muzzle.position, z = f.muzzle.forward; Quaternion q = Quaternion.AngleAxis(f.roll, z);
            Vector3 a = q * f.muzzle.right, b = q * f.muzzle.up;
            quads.Add(at + z * (s * 0.15f), a * (s * 0.12f), z * (s * 0.24f), Vector3.up, c, Flame);
            quads.Add(at + z * (s * 0.15f), b * (s * 0.12f), z * (s * 0.24f), Vector3.up, c, Flame);
            Vector3 r = Vector3.Cross(Vector3.up, at - eye).normalized, u = Vector3.Cross(at - eye, r).normalized;
            Quaternion spin = Quaternion.AngleAxis(f.roll, (at - eye).normalized);
            quads.Add(at + z * 0.02f, spin * r * (s * 0.17f), spin * u * (s * 0.17f), Vector3.up, c, Star);
            quads.Add(at + z * 0.02f, r * (s * 0.42f), u * (s * 0.42f), Vector3.up, new Color32(255, 170, 90, (byte)(70f * k)), Dot);
            f.age += dt;
        }
        quads.End();
    }
}
