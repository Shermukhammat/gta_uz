using System.Collections.Generic;
using UnityEngine;

/// Lamps, signs, bins, benches, fences and trees that a fast car knocks over, and bushes that it presses flat. Light things also fall when a car leans on
/// them, so that nothing small ever holds a car. The city draws them as instances and all their
/// colliders of one 128 m square are one mesh, so nothing has to exist before the crash: the copy is taken out of the
/// picture, its triangles out of the collider, and an ordinary object falls over in its place.
/// Everything stands again when the player is far away.
public class Breakables : MonoBehaviour
{
    /// speed = m/s needed, keep = part of the speed the car keeps, fling = small thing that flies away.
    /// flat = falls over its long side like a fence, size = m from the middle to its solid parts, sound = when not wood or metal.
    /// soft = no collider at all: a bush that is pressed flat, reach = how far from its middle the car touches it.
    struct Kind { public float speed, keep, size, reach; public bool fling, wood, leaves, flat, soft; public string sound; }

    static bool KindOf(string name, out Kind k)
    {
        k = default; k.size = 0.9f;
        if (name == "bush") { k.soft = k.leaves = true; k.keep = 0.985f; k.reach = 0.55f; k.sound = "bush"; }
        else if (name == "hedge_2m") { k.soft = k.leaves = true; k.keep = 0.96f; k.reach = 0.7f; k.sound = "bush"; }
        else if (name == "flower_bed") { k.soft = k.leaves = true; k.keep = 0.96f; k.reach = 0.8f; k.sound = "bush"; }
        else if (name.StartsWith("fence_3m")) { k.speed = 2.5f; k.keep = 0.9f; k.flat = true; k.sound = "fence"; }
        else if (name == "container_bins") { k.speed = 3.5f; k.keep = 0.6f; k.flat = true; k.size = 2.5f; k.sound = "bin"; }
        else if (name.StartsWith("billboard")) { k.speed = 14f; k.keep = 0.5f; }
        else if (name.StartsWith("sign_") || name == "bin" || name == "bollard") { k.speed = name == "bin" ? 1.5f : 2f; k.keep = 0.94f; k.fling = name == "bin"; if (k.fling) k.sound = "bin"; }
        else if (name == "bench") { k.speed = 2f; k.keep = 0.85f; k.fling = k.wood = true; }
        else if (name.StartsWith("lamp_")) { k.speed = 9.5f; k.keep = 0.70f; }
        else if (name == "utility_pole") { k.speed = 11f; k.keep = 0.6f; k.wood = true; }
        else if (name == "mulberry" || name == "pine" || name == "poplar") { k.speed = 12.5f; k.keep = 0.5f; k.wood = k.leaves = true; }
        else if (name.StartsWith("chinar")) { k.speed = 19f; k.keep = 0.35f; k.wood = k.leaves = true; }       // old and thick
        else return false;
        return true;
    }

    /// The collider of one square, with its solid pieces kept apart.
    class Square
    {
        public MeshCollider collider;
        public Mesh whole, now;
        public int[] tris;
        public int[] piece;                 // of every vertex
        public Vector3[] middle;            // of every piece
        public readonly HashSet<int> gone = new HashSet<int>();
        public readonly List<int> left = new List<int>();
    }

    class Fallen
    {
        public int copy; public Square square; public readonly List<int> pieces = new List<int>();
        public Transform t; public Vector3 foot, axis, speed; public Quaternion rest;
        public float angle, turning, time, height, scale; public bool fling, soft;
    }

    static Breakables instance;
    CityWorld city;
    readonly Dictionary<Collider, Square> squares = new Dictionary<Collider, Square>();
    readonly List<Fallen> down = new List<Fallen>();
    Kind[] kinds; bool[] breaks;        // of every model of the city
    float next;
    const int MostSoft = 90;            // pressed bushes lying around, more are only taken away

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => instance = null;

    static Breakables Get()
    {
        if (instance) return instance;
        var c = FindAnyObjectByType<CityWorld>();
        if (!c || !c.data) return null;
        instance = c.gameObject.AddComponent<Breakables>();
        instance.city = c;
        var models = c.data.models;
        instance.kinds = new Kind[models.Length]; instance.breaks = new bool[models.Length];
        for (int i = 0; i < models.Length; i++) instance.breaks[i] = KindOf(models[i].name, out instance.kinds[i]);
        return instance;
    }

    /// A car that leans on something with its foot on the pedal does as much as a hit at this speed, m/s: lamps, poles and trees hold.
    public const float Leant = 6f;
    const float Weakest = 1.5f;

    /// Does this model of the city give way to a hit at this speed (m/s)?
    public static bool GivesWay(string model, float into) => KindOf(model, out var k) && !k.soft && into >= k.speed;

    /// A car leans on it. True when it fell: the way is free.
    public static bool Push(Collider c, Vector3 point, Vector3 velocity)
    {
        if (c.gameObject.layer != Layers.Prop || !(c is MeshCollider m) || !Application.isPlaying) return false;
        var b = Get();
        return b && b.Break(m, point, velocity, Leant, out _);
    }

    /// A car ran into something. True when it broke; keep = part of the speed the car keeps.
    public static bool Hit(Collider c, Vector3 point, Vector3 velocity, float into, out float keep)
    {
        keep = 1f;
        if (into < Weakest || c.gameObject.layer != Layers.Prop || !(c is MeshCollider m) || !Application.isPlaying) return false;
        var b = Get();
        return b && b.Break(m, point, velocity, into, out keep);
    }

    bool Break(MeshCollider c, Vector3 point, Vector3 velocity, float into, out float keep)
    {
        keep = 1f;
        int copy = Nearest(point, out Kind kind);
        if (copy < 0 || into < kind.speed) return false;
        var s = Read(c);
        if (s == null) return false;
        var data = city.data; var place = data.copies[copy]; var model = data.models[place.model];

        var f = new Fallen { copy = copy, square = s, foot = place.pos, fling = kind.fling, height = model.centre.y * 2f * place.scale };
        for (int i = 0; i < s.middle.Length; i++)
        {
            Vector3 w = c.transform.TransformPoint(s.middle[i]) - place.pos;
            if (w.x * w.x + w.z * w.z < kind.size * kind.size && !s.gone.Contains(i)) { s.gone.Add(i); f.pieces.Add(i); }
        }
        if (f.pieces.Count == 0) return false;
        Rebuild(s);
        city.Hide(copy, true);

        f.t = Copy(model, place, 0, out f.rest);
        Vector3 along = new Vector3(velocity.x, 0f, velocity.z).normalized;
        // A tall thing falls to the side of the road, not along it: the car drives on right behind the hit and would sit in the leaves.
        Vector3 aside = along;
        if (kind.flat)
        {
            Vector3 face = f.rest * Vector3.forward;
            aside = Vector3.Dot(face, along) >= 0f ? face : -face;
        }
        else if (!kind.fling)
        {
            float side = Vector3.Dot(place.pos - point, Vector3.Cross(Vector3.up, along));
            aside = Quaternion.Euler(0f, side >= 0f ? 62f : -62f, 0f) * along;
        }
        f.axis = Vector3.Cross(Vector3.up, aside);
        f.speed = along * (velocity.magnitude * 0.75f) + Vector3.up * Mathf.Min(6f, 0.5f + velocity.magnitude * 0.3f);
        f.turning = kind.fling ? velocity.magnitude * 25f : 14f + velocity.magnitude * (kind.leaves ? 1f : 2.2f);
        down.Add(f);
        enabled = true;

        if (kind.wood || kind.leaves) CrashEffects.Splinters(point, kind.leaves);
        if (kind.sound != null) Sfx.Play(kind.sound, point, 0.9f);
        else Sfx.Play(kind.wood ? "wood_break" : "hit_metal", point, kind.fling ? 0.7f : 1f, kind.wood ? 1f : 0.6f);
        keep = kind.keep;
        return true;
    }

    /// An ordinary object that looks like this copy of the city.
    static Transform Copy(CityData.Model model, in CityData.Copy place, int level, out Quaternion rest)
    {
        var go = new GameObject("Fallen " + model.name);
        go.transform.SetPositionAndRotation(place.pos, rest = Quaternion.Euler(0f, place.yaw, 0f));
        go.transform.localScale = Vector3.one * place.scale;
        var parts = model.levels[Mathf.Min(level, model.levels.Length - 1)].parts;
        for (int i = 0; i < parts.Length; i++)
        {
            var mesh = parts[i].mesh;
            if (!mesh || System.Array.FindIndex(parts, q => q.mesh == mesh) != i) continue;          // one object per mesh, with all its materials
            var g = new GameObject("Part"); g.transform.SetParent(go.transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mats = new Material[mesh.subMeshCount];
            for (int k = 0; k < mats.Length; k++) mats[k] = parts[i].material;
            foreach (var q in parts) if (q.mesh == mesh && q.subMesh < mats.Length) mats[q.subMesh] = q.material;
            var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = mats;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
        }
        return go.transform;
    }

    /// The car at this place presses bushes, hedges and flower beds flat: they have no colliders. Returns the part of its speed it keeps.
    public static float Sweep(Vector3 pos, Quaternion turn, float halfWidth, float halfLength, Vector3 velocity)
    {
        if (!Application.isPlaying) return 1f;
        var b = Get();
        return b ? b.Press(pos, turn, halfWidth, halfLength, velocity) : 1f;
    }

    float Press(Vector3 p, Quaternion turn, float halfWidth, float halfLength, Vector3 velocity)
    {
        float keep = 1f; var data = city.data; Vector3 side = turn * Vector3.right, ahead = turn * Vector3.forward;
        for (int c = 0; c < data.chunks.Length; c++)
        {
            ref var ch = ref data.chunks[c];
            if (p.x < ch.min.x - 4f || p.x > ch.max.x + 4f || p.z < ch.min.y - 4f || p.z > ch.max.y + 4f) continue;
            for (int i = ch.first; i < ch.first + ch.count; i++)
            {
                ref var q = ref data.copies[i];
                float dx = q.pos.x - p.x, dz = q.pos.z - p.z;
                if (dx * dx + dz * dz > 36f || !breaks[q.model] || !kinds[q.model].soft || Mathf.Abs(q.pos.y - p.y) > 2f || city.Hidden(i)) continue;
                ref var kind = ref kinds[q.model];
                float r = kind.reach * q.scale;
                if (Mathf.Abs(dx * side.x + dz * side.z) > halfWidth + r || Mathf.Abs(dx * ahead.x + dz * ahead.z) > halfLength + r) continue;
                city.Hide(i, true); keep *= kind.keep;
                var f = new Fallen { copy = i, foot = q.pos, soft = true, scale = q.scale };
                if (down.Count < MostSoft)
                {
                    f.t = Copy(data.models[q.model], q, 1, out f.rest);
                    Vector3 along = new Vector3(velocity.x, 0f, velocity.z).normalized;
                    f.axis = Vector3.Cross(Vector3.up, along);
                }
                else f.time = -1f;
                down.Add(f); enabled = true;
                Vector3 at = q.pos + Vector3.up * 0.4f;
                CrashEffects.Splinters(at, true);
                Sfx.Play(kind.sound, at, Mathf.Clamp(0.35f + velocity.magnitude * 0.03f, 0.4f, 0.9f));
            }
        }
        return keep;
    }

    int Nearest(Vector3 p, out Kind kind)
    {
        kind = default;
        int best = -1; float d = 1.6f * 1.6f; var data = city.data;
        foreach (var ch in data.chunks)
        {
            if (p.x < ch.min.x - 2f || p.x > ch.max.x + 2f || p.z < ch.min.y - 2f || p.z > ch.max.y + 2f) continue;
            for (int i = ch.first; i < ch.first + ch.count; i++)
            {
                Vector3 q = data.copies[i].pos;
                float a = (q.x - p.x) * (q.x - p.x) + (q.z - p.z) * (q.z - p.z);
                if (a >= d || Mathf.Abs(q.y - p.y) > 4f || city.Hidden(i) || !breaks[data.copies[i].model] || kinds[data.copies[i].model].soft) continue;
                d = a; best = i; kind = kinds[data.copies[i].model];
            }
        }
        return best;
    }

    Square Read(MeshCollider c)
    {
        if (squares.TryGetValue(c, out var s)) return s;
        var m = c.sharedMesh;
        if (!m || !m.isReadable) { squares[c] = null; return null; }
        s = new Square { collider = c, whole = m, tris = m.triangles };
        var v = m.vertices;
        // Vertices that share a triangle belong to the same piece.
        var up = new int[v.Length];
        for (int i = 0; i < up.Length; i++) up[i] = i;
        int Top(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
        for (int i = 0; i < s.tris.Length; i += 3)
        {
            int a = Top(s.tris[i]); up[Top(s.tris[i + 1])] = a; up[Top(s.tris[i + 2])] = a;
        }
        s.piece = new int[v.Length];
        var number = new Dictionary<int, int>(); var sum = new List<Vector3>(); var count = new List<int>();
        for (int i = 0; i < v.Length; i++)
        {
            int t = Top(i);
            if (!number.TryGetValue(t, out int n)) { number[t] = n = sum.Count; sum.Add(Vector3.zero); count.Add(0); }
            s.piece[i] = n; sum[n] += v[i]; count[n]++;
        }
        s.middle = new Vector3[sum.Count];
        for (int i = 0; i < s.middle.Length; i++) s.middle[i] = sum[i] / count[i];
        s.now = new Mesh { name = m.name + " broken", indexFormat = m.indexFormat, vertices = v };
        return squares[c] = s;
    }

    void Rebuild(Square s)
    {
        if (s.gone.Count == 0) { s.collider.sharedMesh = s.whole; return; }
        s.left.Clear();
        for (int i = 0; i < s.tris.Length; i += 3)
            if (!s.gone.Contains(s.piece[s.tris[i]])) { s.left.Add(s.tris[i]); s.left.Add(s.tris[i + 1]); s.left.Add(s.tris[i + 2]); }
        s.collider.sharedMesh = null;
        if (s.left.Count == 0) return;
        s.now.SetTriangles(s.left, 0);
        s.collider.sharedMesh = s.now;
    }

    // ------------------------------------------------------------------ falling
    void Update()
    {
        float dt = Time.deltaTime;
        foreach (var f in down)
        {
            if (!f.t || f.time < 0f) continue;
            f.time += dt;
            if (f.soft) Flatten(f); else if (f.fling) Fly(f, dt); else Topple(f, dt);
        }
        if (Time.time < next || !Game.Focus) return;
        next = Time.time + 1f;
        for (int i = down.Count - 1; i >= 0; i--)
        {
            var f = down[i];
            Vector3 r = f.foot - Game.Focus.position;
            if (r.x * r.x + r.z * r.z < 260f * 260f) continue;
            foreach (int p in f.pieces) f.square.gone.Remove(p);
            if (f.square != null) Rebuild(f.square);
            city.Hide(f.copy, false);
            if (f.t) Destroy(f.t.gameObject);
            down.RemoveAt(i);
        }
        if (down.Count == 0) enabled = false;
    }

    const float Lying = 86f;

    /// Turns around its foot like a felled tree: slowly first, then faster, and bounces once.
    void Topple(Fallen f, float dt)
    {
        f.turning += Mathf.Sin((f.angle + 6f) * Mathf.Deg2Rad) * 9.8f * 1.5f / Mathf.Max(1f, f.height * 0.67f) * Mathf.Rad2Deg * dt;
        f.angle += f.turning * dt;
        if (f.angle > Lying)
        {
            f.angle = Lying;
            if (f.turning > 45f) { Sfx.Play(f.height > 5f ? "crash_light" : "hit_metal", f.foot, 0.6f, 0.6f); f.turning *= -0.16f; }
            else { f.turning = 0f; f.time = -1f; }                                   // lies still
        }
        f.t.rotation = Quaternion.AngleAxis(f.angle, f.axis) * f.rest;
    }

    /// Down to a fifth of its height in a tenth of a second, leaning the way the car went.
    static void Flatten(Fallen f)
    {
        float k = Mathf.Clamp01(f.time / 0.12f);
        f.t.localScale = new Vector3(f.scale * (1f + 0.15f * k), f.scale * Mathf.Lerp(1f, 0.2f, k), f.scale * (1f + 0.15f * k));
        f.t.rotation = Quaternion.AngleAxis(4f * k, f.axis) * f.rest;
        if (k >= 1f) f.time = -1f;
    }

    void Fly(Fallen f, float dt)
    {
        f.speed += Vector3.down * (9.8f * dt);
        Vector3 p = f.t.position + f.speed * dt;
        if (p.y < f.foot.y + 0.2f && f.speed.y < 0f)
        {
            p.y = f.foot.y + 0.2f;
            f.speed = new Vector3(f.speed.x * 0.55f, -f.speed.y * 0.3f, f.speed.z * 0.55f); f.turning *= 0.5f;
            if (f.speed.sqrMagnitude < 0.6f) { f.angle = 90f; f.time = -1f; }
        }
        else f.angle += f.turning * dt;
        f.t.SetPositionAndRotation(p, Quaternion.AngleAxis(f.angle, f.axis) * f.rest);
    }
}
