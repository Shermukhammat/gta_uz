using UnityEngine;

/// Bullet marks on walls, ground and cars: a pool of 40 in one draw call. Marks on cars and loose things move with them.
public class GunMarks
{
    struct Mark { public bool on, stuck; public Transform thing; public Vector3 at, normal, right; public float size, fade; public Color32 color; public int cell; }

    const int Most = 40;
    readonly Mark[] marks = new Mark[Most];
    readonly QuadMesh quads;
    int next; bool changed; int moving;

    public GunMarks(Transform parent, Material m) { quads = new QuadMesh(parent, "GunMarks", m, Most); }
    public void Destroy() => quads.Destroy();
    public int Count { get { int n = 0; foreach (var m in marks) if (m.on) n++; return n; } }

    /// cell: 0 chipped stone, 1 dent in metal, 2 hole in soft things, 3 hole in glass. thing = null: never moves.
    public void Add(Vector3 at, Vector3 normal, Transform thing, int cell, float size, Color32 color)
    {
        Vector3 side = Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        side = Quaternion.AngleAxis(Random.value * 360f, normal) * side;
        var m = new Mark { on = true, thing = thing, stuck = thing, at = at, normal = normal, right = side, size = size, color = color, cell = cell, fade = 1f };
        if (thing) { m.at = thing.InverseTransformPoint(at); m.normal = thing.InverseTransformDirection(normal); m.right = thing.InverseTransformDirection(side); }
        marks[next] = m; next = (next + 1) % Most;
        changed = true;
    }

    public void Step(float dt)
    {
        // The three oldest marks get paler before their place is used again.
        for (int k = 0; k < 3; k++)
        {
            ref var o = ref marks[(next + k) % Most];
            if (!o.on || o.fade <= 0.25f + k * 0.25f) continue;
            o.fade -= dt; changed = true;
        }
        if (!changed && moving == 0) return;
        changed = false; moving = 0; quads.Begin();
        for (int i = 0; i < Most; i++)
        {
            ref var m = ref marks[i];
            if (!m.on) continue;
            Vector3 p = m.at, n = m.normal, r = m.right;
            if (m.stuck)
            {
                if (!m.thing || !m.thing.gameObject.activeInHierarchy) { m.on = false; continue; }        // the car is gone, or back in the pool
                p = m.thing.TransformPoint(p); n = m.thing.TransformDirection(n); r = m.thing.TransformDirection(r); moving++;
            }
            var c = m.color; c.a = (byte)(c.a * Mathf.Clamp01(m.fade));
            quads.Add(p + n * 0.004f, r * m.size, Vector3.Cross(n, r) * m.size, n, c, new Rect((m.cell & 1) * 0.5f, (m.cell >> 1) * 0.5f, 0.5f, 0.5f));
        }
        quads.End();
    }
}
