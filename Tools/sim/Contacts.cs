// Boxes that touch: the third part of the stand-in for Unity (see README.md). Box colliders of bodies push each other and
// walls the way PhysX does it: contact points from the faces, eight rounds of impulses with friction, pushed apart when they
// overlap, then two rounds without that push. OnCollisionEnter, Stay and Exit are called after the step.
using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    static class Contacts
    {
        struct Point { public Vector3 p, a, b, t, s; public float gap, normal, along, side, kn, kt, ks, want; }

        class Pair
        {
            public BoxCollider x, y; public Rigidbody a, b; public Vector3 n, before; public float grip, bounce; public int seen; public bool touching;
            public readonly List<Point> points = new List<Point>(8);
        }

        static readonly Dictionary<(int, int), Pair> pairs = new Dictionary<(int, int), Pair>();
        static readonly HashSet<(int, int)> apart = new HashSet<(int, int)>();
        static readonly bool[,] never = new bool[32, 32];
        static int step;

        public static void Ignore(Collider a, Collider b, bool on) { var k = Key(a, b); if (on) apart.Add(k); else apart.Remove(k); }
        public static void IgnoreLayers(int a, int b, bool on) => never[a, b] = never[b, a] = on; public static bool Never(int a, int b) => never[a, b]; public static bool Apart(Collider a, Collider b) => apart.Count > 0 && apart.Contains(Key(a, b));
        static (int, int) Key(Object a, Object b) { int i = a.GetInstanceID(), j = b.GetInstanceID(); return i < j ? (i, j) : (j, i); }

        public static void Simulate(float dt)
        {
            step++;
            var bodies = new List<Rigidbody>(); var boxes = new List<(BoxCollider c, Rigidbody r, Vector3 at, float far)>();
            void Add(BoxCollider b) => boxes.Add((b, b.attachedRigidbody, b.transform.TransformPoint(b.center), (Vector3.Scale(b.size, b.transform.lossyScale) * 0.5f).magnitude));
            foreach (var g in World.objects)
            {
                if (!g.activeInHierarchy) continue;
                foreach (var c in g.parts)
                    if (c is Rigidbody r) { bodies.Add(r); r.Begin(dt); }
                    else if (c is BoxCollider b && b.enabled && !b.isTrigger) Add(b);
                    else if (c is MeshCollider m && m.enabled && !m.isTrigger) foreach (var piece in m.Boxes()) Add(piece);
            }
            var now = new List<Pair>();
            for (int i = 0; i < boxes.Count; i++)
                for (int j = i + 1; j < boxes.Count; j++)
                {
                    var x = boxes[i]; var y = boxes[j];
                    if (x.r == y.r || (!Free(x.r) && !Free(y.r)) || never[x.c.gameObject.layer, y.c.gameObject.layer]) continue;
                    Vector3 rel = Speed(x.r) - Speed(y.r); float near = 0.02f + rel.magnitude * dt;
                    if ((x.at - y.at).magnitude > x.far + y.far + near || apart.Contains(Key(x.c, y.c))) continue;
                    var p = Touch(x.c, y.c, x.r, y.r, near, rel * dt);
                    if (p == null) continue;
                    if (Free(p.a) && p.a.IsSleeping() && Free(p.b) && !p.b.IsSleeping()) p.a.WakeUp();
                    if (Free(p.b) && p.b.IsSleeping() && Free(p.a) && !p.a.IsSleeping()) p.b.WakeUp();
                    p.before = rel; Prepare(p, dt); now.Add(p);
                }
            for (int k = 0; k < 8; k++) foreach (var p in now) Solve(p, dt, true);
            foreach (var r in bodies) r.End(dt);
            for (int k = 0; k < 2; k++) foreach (var p in now) Solve(p, dt, false);
            foreach (var p in now)
            {
                float push = 0f, least = 1f; foreach (var q in p.points) { push += q.normal; least = MathF.Min(least, q.gap); }
                if (push <= 0f && least > 0.01f) continue;
                p.seen = step; Tell(p, p.touching ? "OnCollisionStay" : "OnCollisionEnter"); p.touching = true;
            }
            foreach (var p in new List<Pair>(pairs.Values)) { if (!p.x || !p.y) { pairs.Remove(Key(p.x, p.y)); continue; } if (p.touching && p.seen != step) { p.touching = false; p.points.Clear(); Tell(p, "OnCollisionExit"); } }
        }

        public static void Clear() { pairs.Clear(); apart.Clear(); }
        static bool Free(Rigidbody r) => r is object && r && !r.isKinematic;
        static Vector3 Speed(Rigidbody r) => r is object && r ? r.linearVelocity : Vector3.zero;

        // ---------------------------------------------------------------- where they touch
        /// way = how far the first box moves in this step, seen from the second: boxes that are still apart only count when they meet on it.
        static Pair Touch(BoxCollider x, BoxCollider y, Rigidbody a, Rigidbody b, float near, Vector3 way)
        {
            Quaternion qa = x.transform.rotation, qb = y.transform.rotation; Vector3 ca = x.transform.TransformPoint(x.center), cb = y.transform.TransformPoint(y.center), ha = Half(x), hb = Half(y), d = ca - cb;
            Vector3[] u = { qa * Vector3.right, qa * Vector3.up, qa * Vector3.forward }, w = { qb * Vector3.right, qb * Vector3.up, qb * Vector3.forward };
            float best = float.NegativeInfinity, late = 0f; Vector3 n = default; int kind = -1;
            bool Try(Vector3 axis, int id, float handicap)
            {
                float len = axis.magnitude; if (len < 1e-4f) return true; axis /= len; float s = Vector3.Dot(d, axis); if (s < 0f) { axis = -axis; s = -s; }
                float ra = 0f, rb = 0f; for (int k = 0; k < 3; k++) { ra += MathF.Abs(Vector3.Dot(u[k], axis)) * ha[k]; rb += MathF.Abs(Vector3.Dot(w[k], axis)) * hb[k]; }
                float gap = s - ra - rb, closing = -Vector3.Dot(way, axis);
                if (gap > 0.01f) { if (closing <= gap - 0.01f) return false; float t = gap / closing; if (t > late) { late = t; n = axis; kind = id; } return true; }
                if (late == 0f && gap - handicap > best) { best = gap - handicap; n = axis; kind = id; } return true;
            }
            for (int k = 0; k < 3; k++) if (!Try(u[k], k, 0f)) return null;
            for (int k = 0; k < 3; k++) if (!Try(w[k], 3 + k, 0f)) return null;
            for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) if (!Try(Vector3.Cross(u[i], w[j]), 6 + i * 3 + j, 0.02f)) return null;
            var key = Key(x, y); if (!pairs.TryGetValue(key, out var p)) pairs[key] = p = new Pair { x = x, y = y, a = a, b = b };
            bool swap = p.x != x; if (swap) { (p.x, p.y, p.a, p.b) = (x, y, a, b); }
            p.points.Clear(); p.n = n;
            if (kind < 6)
            {
                bool first = kind < 3;                                                        // whose face it is
                var fu = first ? u : w; var gu = first ? w : u; Vector3 fc = first ? ca : cb, gc = first ? cb : ca, fh = first ? ha : hb, gh = first ? hb : ha, fn = first ? -n : n; int fk = first ? kind : kind - 3;
                int gk = 0; float most = -1f; for (int k = 0; k < 3; k++) { float t = MathF.Abs(Vector3.Dot(gu[k], fn)); if (t > most) { most = t; gk = k; } }
                Vector3 gn = gu[gk] * (Vector3.Dot(gu[gk], fn) > 0f ? -1f : 1f); int e = (gk + 1) % 3, f = (gk + 2) % 3; Vector3 m = gc + gn * gh[gk];
                var poly = new List<Vector3> { m + gu[e] * gh[e] + gu[f] * gh[f], m - gu[e] * gh[e] + gu[f] * gh[f], m - gu[e] * gh[e] - gu[f] * gh[f], m + gu[e] * gh[e] - gu[f] * gh[f] };
                for (int k = 1; k < 3; k++) { int q = (fk + k) % 3; poly = Cut(poly, fu[q], Vector3.Dot(fu[q], fc) + fh[q]); poly = Cut(poly, -fu[q], -Vector3.Dot(fu[q], fc) + fh[q]); }
                float plane = Vector3.Dot(fn, fc) + fh[fk];
                foreach (var v in poly) { float gap = Vector3.Dot(fn, v) - plane; if (gap <= near) p.points.Add(new Point { p = v - fn * (gap * 0.5f), gap = gap }); }
            }
            else
            {
                int i = (kind - 6) / 3, j = (kind - 6) % 3; Vector3 pa = ca, pb = cb;
                for (int k = 0; k < 3; k++) { if (k != i) pa -= u[k] * (ha[k] * MathF.Sign(Vector3.Dot(u[k], n))); if (k != j) pb += w[k] * (hb[k] * MathF.Sign(Vector3.Dot(w[k], n))); }
                Vector3 r = pa - pb; float bb = Vector3.Dot(u[i], w[j]), dd = Vector3.Dot(u[i], r), ee = Vector3.Dot(w[j], r), den = 1f - bb * bb, s = den < 1e-5f ? 0f : (bb * ee - dd) / den, t = den < 1e-5f ? 0f : (ee - bb * dd) / den;
                Vector3 qa2 = pa + u[i] * s, qb2 = pb + w[j] * t; p.points.Add(new Point { p = (qa2 + qb2) * 0.5f, gap = Vector3.Dot(qa2 - qb2, n) });
            }
            return p.points.Count == 0 ? null : p;
        }

        static Vector3 Half(BoxCollider c) { Vector3 s = Vector3.Scale(c.size, c.transform.lossyScale) * 0.5f; return new Vector3(MathF.Abs(s.x), MathF.Abs(s.y), MathF.Abs(s.z)); }

        static List<Vector3> Cut(List<Vector3> v, Vector3 n, float d)
        {
            var r = new List<Vector3>();
            for (int i = 0; i < v.Count; i++) { Vector3 a = v[i], b = v[(i + 1) % v.Count]; float x = Vector3.Dot(n, a) - d, y = Vector3.Dot(n, b) - d; if (x <= 0f) r.Add(a); if (x < 0f != y < 0f && x != y) r.Add(a + (b - a) * (x / (x - y))); }
            return r;
        }

        // ---------------------------------------------------------------- how they push
        static float Mix(float a, float b, PhysicsMaterialCombine ca, PhysicsMaterialCombine cb)
        {
            int Rank(PhysicsMaterialCombine c) => c == PhysicsMaterialCombine.Average ? 0 : c == PhysicsMaterialCombine.Minimum ? 1 : c == PhysicsMaterialCombine.Multiply ? 2 : 3;
            var m = Rank(ca) > Rank(cb) ? ca : cb; return m == PhysicsMaterialCombine.Average ? (a + b) * 0.5f : m == PhysicsMaterialCombine.Minimum ? MathF.Min(a, b) : m == PhysicsMaterialCombine.Multiply ? a * b : MathF.Max(a, b);
        }

        static void Prepare(Pair p, float dt)
        {
            PhysicsMaterial m = p.x.sharedMaterial, o = p.y.sharedMaterial;
            p.grip = Mix(m ? m.dynamicFriction : 0.6f, o ? o.dynamicFriction : 0.6f, m ? m.frictionCombine : 0, o ? o.frictionCombine : 0); p.bounce = Mix(m ? m.bounciness : 0f, o ? o.bounciness : 0f, m ? m.bounceCombine : 0, o ? o.bounceCombine : 0);
            Vector3 n = p.n;
            for (int i = 0; i < p.points.Count; i++)
            {
                var q = p.points[i]; q.a = Free(p.a) || p.a is object && p.a ? q.p - p.a.worldCenterOfMass : Vector3.zero; q.b = p.b is object && p.b ? q.p - p.b.worldCenterOfMass : Vector3.zero;
                Vector3 v = At(p.a, q.a) - At(p.b, q.b), slide = v - n * Vector3.Dot(v, n);
                q.t = slide.sqrMagnitude > 1e-6f ? slide.normalized : Vector3.Cross(n, MathF.Abs(n.y) < 0.9f ? Vector3.up : Vector3.right).normalized; q.s = Vector3.Cross(n, q.t);
                q.kn = Give(p, q, n); q.kt = Give(p, q, q.t); q.ks = Give(p, q, q.s);
                float fall = Vector3.Dot(v, n); q.want = fall < -2f && q.gap < -fall * dt ? -p.bounce * fall : 0f; q.normal = q.along = q.side = 0f; p.points[i] = q;
            }
        }

        static Vector3 At(Rigidbody r, Vector3 arm) => r is object && r ? r.linearVelocity + Vector3.Cross(r.angularVelocity, arm) : Vector3.zero;
        static float Give(Pair p, in Point q, Vector3 d) { float k = 0f; if (Free(p.a)) k += 1f / p.a.mass + Vector3.Dot(Vector3.Cross(p.a.Spin(Vector3.Cross(q.a, d)), q.a), d); if (Free(p.b)) k += 1f / p.b.mass + Vector3.Dot(Vector3.Cross(p.b.Spin(Vector3.Cross(q.b, d)), q.b), d); return k; }

        static void Solve(Pair p, float dt, bool push)
        {
            for (int i = 0; i < p.points.Count; i++)
            {
                var q = p.points[i]; Vector3 v = At(p.a, q.a) - At(p.b, q.b); float vn = Vector3.Dot(v, p.n), want;
                if (q.gap > 0f) want = push ? -q.gap / dt : MathF.Max(-q.gap / dt, q.normal > 0f ? q.want : -q.gap / dt);
                else want = MathF.Max(q.want, push ? MathF.Min(-q.gap * 0.8f / dt, MathF.Min(Limit(p.a), Limit(p.b))) : 0f);
                float j = (want - vn) / q.kn, sum = MathF.Max(0f, q.normal + j); if (!push && q.gap <= 0f && j > 0f && vn >= 0f) sum = q.normal; j = sum - q.normal; q.normal = sum; Apply(p, q, p.n * j);
                v = At(p.a, q.a) - At(p.b, q.b); float most = p.grip * q.normal, a = q.along - Vector3.Dot(v, q.t) / q.kt, b = q.side - Vector3.Dot(v, q.s) / q.ks, len = MathF.Sqrt(a * a + b * b); if (len > most) { float k = len > 1e-9f ? most / len : 0f; a *= k; b *= k; }
                Apply(p, q, q.t * (a - q.along) + q.s * (b - q.side)); q.along = a; q.side = b; p.points[i] = q;
            }
        }

        static float Limit(Rigidbody r) => Free(r) ? r.maxDepenetrationVelocity : float.PositiveInfinity;
        static void Apply(Pair p, in Point q, Vector3 j) { if (Free(p.a)) p.a.Kick(j, q.a); if (Free(p.b)) p.b.Kick(-j, q.b); }

        // ---------------------------------------------------------------- telling the scripts
        static readonly Dictionary<(Type, string), MethodInfo> calls = new Dictionary<(Type, string), MethodInfo>();

        static void Tell(Pair p, string what)
        {
            Vector3 sum = Vector3.zero; foreach (var q in p.points) sum += p.n * q.normal + q.t * q.along + q.s * q.side;
            Send(p, what, p.a, p.x, p.b, p.y, p.n, sum); Send(p, what, p.b, p.y, p.a, p.x, -p.n, -sum);
        }

        static void Send(Pair p, string what, Rigidbody to, BoxCollider own, Rigidbody from, BoxCollider other, Vector3 n, Vector3 sum)
        {
            bool body = from is object && from; var c = new Collision { rigidbody = body ? from : null, collider = other.owner ?? other, gameObject = body ? from.gameObject : other.gameObject, contactCount = p.points.Count, impulse = sum, relativeVelocity = p.before, points = new ContactPoint[p.points.Count] };
            for (int i = 0; i < c.points.Length; i++) c.points[i] = new ContactPoint { point = p.points[i].p, normal = n };
            var on = new List<GameObject>(); if (to is object && to) on.Add(to.gameObject); if (own && !on.Contains(own.gameObject)) on.Add(own.gameObject);
            foreach (var g in on)
                foreach (var s in g.parts.ToArray())
                {
                    if (!(s is MonoBehaviour)) continue; var key = (s.GetType(), what);
                    if (!calls.TryGetValue(key, out var m)) calls[key] = m = s.GetType().GetMethod(what, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    try { m?.Invoke(s, m.GetParameters().Length == 0 ? null : new object[] { c }); } catch (TargetInvocationException e) { Debug.LogException(e.InnerException); }
                }
        }
    }
}
