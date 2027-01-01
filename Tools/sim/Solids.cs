// People among boxes: part of the stand-in for Unity (see README.md). Everything solid is a box here; a person is an upright capsule.
using System;
using System.Collections.Generic;

namespace UnityEngine
{
    static class Solids
    {
        public static Vector3 Abs(Vector3 v) => new Vector3(MathF.Abs(v.x), MathF.Abs(v.y), MathF.Abs(v.z));

        /// Every solid box on these layers.
        public static IEnumerable<BoxCollider> Near(int mask)
        {
            foreach (var g in World.objects)
            {
                if ((mask & (1 << g.layer)) == 0 || !g.activeInHierarchy) continue;
                foreach (var c in g.parts)
                    if (c is BoxCollider b && b.enabled && !b.isTrigger) yield return b;
                    else if (c is MeshCollider m && m.enabled && !m.isTrigger) foreach (var piece in m.Boxes()) yield return piece;
            }
        }

        /// Do two boxes overlap? way = the shortest way out for the first one.
        public static bool Overlap(Vector3 ca, Vector3 ha, Quaternion qa, Vector3 cb, Vector3 hb, Quaternion qb, out Vector3 way, out float deep)
        {
            Vector3[] u = { qa * Vector3.right, qa * Vector3.up, qa * Vector3.forward }, w = { qb * Vector3.right, qb * Vector3.up, qb * Vector3.forward }; Vector3 d = ca - cb, best = default; float least = float.PositiveInfinity; way = default; deep = 0f;
            bool Apart(Vector3 axis)
            {
                float l = axis.magnitude; if (l < 1e-4f) return false; axis /= l; float s = Vector3.Dot(d, axis), r = 0f; for (int k = 0; k < 3; k++) r += MathF.Abs(Vector3.Dot(u[k], axis)) * ha[k] + MathF.Abs(Vector3.Dot(w[k], axis)) * hb[k];
                float over = r - MathF.Abs(s); if (over <= 0f) return true; if (over < least) { least = over; best = s < 0f ? -axis : axis; } return false;
            }
            for (int k = 0; k < 3; k++) if (Apart(u[k]) || Apart(w[k])) return false;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (Apart(Vector3.Cross(u[i], w[j]))) return false;
            way = best; deep = least; return true;
        }

        /// One move of a person: along walls, up small steps, down to the ground.
        public static CollisionFlags Walk(CharacterController c, Vector3 way)
        {
            if (!c.enabled) return 0; var flags = CollisionFlags.None; var t = c.transform; Vector3 p = t.position; float low = c.center.y - c.height * 0.5f, r = c.radius;
            int mask = -1; for (int l = 0; l < 32; l++) if (Contacts.Never(c.gameObject.layer, l)) mask &= ~(1 << l); mask &= ~(1 << c.gameObject.layer);
            var near = new List<BoxCollider>(); foreach (var b in Near(mask)) if (!Contacts.Apart(c, b.owner ?? b) && b.Away(p + Vector3.up) < 3f + way.magnitude) near.Add(b);
            Vector3 flat = new Vector3(way.x, 0f, way.z); int steps = Math.Max(1, (int)MathF.Ceiling(flat.magnitude / 0.1f));
            for (int s = 0; s < steps; s++)
            {
                p += flat / steps;
                for (int again = 0; again < 3; again++) foreach (var b in near)
                {
                    float most = 0f; Vector3 off = default;
                    for (int k = 0; k <= 4; k++)
                    {
                        Vector3 q = p + Vector3.up * Mathf.Lerp(low + c.stepOffset + 0.02f, low + c.height - r, k / 4f), n = b.ClosestPoint(q), e = q - n; e.y = 0f; float d = e.magnitude;
                        if (MathF.Abs(n.y - q.y) > 0.02f) continue;                                              // above or below this height
                        if (d < 1e-4f) { Overlap(q, new Vector3(r, 0.05f, r), Quaternion.identity, b.transform.TransformPoint(b.center), b.Half, b.transform.rotation, out var o, out float deep); o.y = 0f; if (deep > most && o.sqrMagnitude > 1e-4f) { most = deep; off = o.normalized; } }
                        else if (r - d > most) { most = r - d; off = e / d; }
                    }
                    if (most > 0f) { p += off * most; flags |= CollisionFlags.Sides; }
                }
            }
            float feet = p.y + low, floor = float.NegativeInfinity;
            foreach (var g in World.objects)
            {
                if ((mask & (1 << g.layer)) == 0 || !g.activeInHierarchy) continue;
                foreach (var k in g.parts) if (k is Collider x && x.enabled && !x.isTrigger && !(x is CharacterController) && !Contacts.Apart(c, x) && x.Ray(new Vector3(p.x, feet + c.stepOffset + 0.01f, p.z), Vector3.down, c.stepOffset + 0.02f + MathF.Max(0f, -way.y), 0f, out float d, out _)) floor = MathF.Max(floor, feet + c.stepOffset + 0.01f - d);
            }
            feet += way.y; if (feet <= floor + 0.001f) { feet = floor; flags |= CollisionFlags.Below; }
            p.y = feet - low; t.position = p; return flags;
        }
    }
}
