// Objects, bodies and rays: the second part of the stand-in for Unity (see README.md).
// Rigid bodies move like in Unity (forces, inertia, gravity, no gyroscopic term). Box colliders push each other: Contacts.cs.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace UnityEngine
{
    [Flags] public enum HideFlags { None = 0, HideAndDontSave = 61, DontSave = 52 }
    /// What Unity's editor says to code that still uses something that is gone.
    public class MissingReferenceException : Exception { public MissingReferenceException(string s) : base(s) { } }
    public class Object
    {
        static int next = 1; readonly int id = next++; internal bool dead; public virtual string name { get; set; } = ""; public HideFlags hideFlags;
        public int GetInstanceID() => id;
        public static implicit operator bool(Object o) => o is object && !o.dead;
        public static bool operator ==(Object a, Object b) { bool x = a is null || a.dead, y = b is null || b.dead; return x || y ? x == y : ReferenceEquals(a, b); }
        public static bool operator !=(Object a, Object b) => !(a == b);
        public override bool Equals(object o) => ReferenceEquals(this, o); public override int GetHashCode() => id;
        public static void DontDestroyOnLoad(Object o) { } public static void Destroy(Object o, float t = 0f) { if (Play.on) { if (o is object && !o.dead) Play.Later(o); } else DestroyImmediate(o); }
        public static void DestroyImmediate(Object o, bool assets = false)
        {
            if (o is null || o.dead) return;
            if (o is GameObject g) { foreach (var c in g.transform.Children.ToArray()) DestroyImmediate(c.gameObject); foreach (var c in g.parts.ToArray()) { if (c is MonoBehaviour m) Play.Gone(m); c.dead = true; } g.transform.Detach(); World.objects.Remove(g); }
            else if (o is Component p) { if (p is MonoBehaviour m) Play.Gone(m); p.gameObject.parts.Remove(p); }
            o.dead = true;
        }
        public static T Instantiate<T>(T o) where T : Object => o is GameObject g && g.clone != null ? (T)(Object)g.clone() : o is ScriptableObject ? (T)Copy(o) : Plain(o) ? Twin.Of(o, null, null, null) : throw new NotSupportedException("Instantiate");
        /// Something that was put together in the scene (a test's car or person), not one of the prefabs of Assets.Load.
        static bool Plain(Object o) => o is GameObject g ? g.clone == null : o is Component c && c.gameObject.clone == null;
        /// Like Unity: lists of plain classes are copied too, so that the copy can be changed.
        static object Copy(object o)
        {
            var clone = typeof(object).GetMethod("MemberwiseClone", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); var c = clone.Invoke(o, null);
            foreach (var f in o.GetType().GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance))
                if (f.GetValue(o) is Array a && a.Rank == 1)
                {
                    var b = (Array)a.Clone(); var e = a.GetType().GetElementType();
                    if (e.IsClass && e != typeof(string) && !typeof(Object).IsAssignableFrom(e) && e.IsDefined(typeof(SerializableAttribute), false)) for (int i = 0; i < b.Length; i++) if (b.GetValue(i) is object x) b.SetValue(clone.Invoke(x, null), i);
                    f.SetValue(c, b);
                }
            return c;
        }
        public static T Instantiate<T>(T o, Transform parent) where T : Object { if (Plain(o)) return Twin.Of(o, parent, null, null); var c = Instantiate(o); if (c is GameObject g) g.transform.SetParent(parent, false); return c; }
        public static T Instantiate<T>(T o, Vector3 at, Quaternion q) where T : Object { if (Plain(o)) return Twin.Of(o, null, at, q); var c = Instantiate(o); if (c is GameObject g) g.transform.SetPositionAndRotation(at, q); return c; }
        /// The new one gets its place before it wakes up, as in Unity.
        public static T Instantiate<T>(T o, Vector3 at, Quaternion q, Transform parent) where T : Object { if (Plain(o)) return Twin.Of(o, parent, at, q); var g = (o is GameObject x ? x : ((Component)(Object)o).gameObject).clone(); g.transform.SetParent(parent, false); g.transform.SetPositionAndRotation(at, q); g.SetActive(true); return o is GameObject ? (T)(Object)g : g.GetComponent<T>(); }
        public static T FindAnyObjectByType<T>() where T : Object => World.objects.SelectMany(g => g.parts).OfType<T>().FirstOrDefault();
        public static T[] FindObjectsByType<T>(FindObjectsInactive i, FindObjectsSortMode m) where T : Object => World.objects.SelectMany(g => g.parts).OfType<T>().Where(o => i == FindObjectsInactive.Include || Shown(o)).ToArray();
        static bool Shown(Object o) => o is Component c ? c.gameObject.activeInHierarchy : !(o is GameObject g) || g.activeInHierarchy;      // as in Unity: what is switched off is not found
        public static T[] FindObjectsByType<T>(FindObjectsSortMode m) where T : Object => FindObjectsByType<T>(FindObjectsInactive.Exclude, m);
        public override string ToString() => name;
    }
    public enum FindObjectsSortMode { None, InstanceID } public enum FindObjectsInactive { Exclude, Include }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject, new() => new T(); }

    static class World { public static readonly List<GameObject> objects = new List<GameObject>(); }

    public sealed class GameObject : Object
    {
        internal readonly List<Component> parts = new List<Component>(); public Transform transform { get; } public int layer; public string tag = "Untagged"; bool on = true;
        public GameObject(string name = "", params Type[] types) { this.name = name; transform = types.Contains(typeof(RectTransform)) ? new RectTransform() : new Transform(); transform.gameObject = this; parts.Add(transform); World.objects.Add(this); foreach (var t in types) if (t != typeof(RectTransform)) AddComponent(t); }
        /// A prefab: not in the scene, Instantiate calls clone.
        internal GameObject(string name, bool prefab) { this.name = name; transform = new Transform { gameObject = this }; parts.Add(transform); on = false; } internal Func<GameObject> clone;
        public GameObject gameObject => this; public bool activeSelf => on; public bool activeInHierarchy { get { for (var t = transform; t is object; t = t.parent) if (!t.gameObject.on) return false; return true; } }
        public void SetActive(bool v) { if (on == v) return; on = v; Play.Refresh(this); } public SceneManagement.Scene scene => default;
        public Component AddComponent(Type t) { var c = (Component)Activator.CreateInstance(t); c.gameObject = this; parts.Add(c); if (c is MonoBehaviour m) Play.Added(m); return c; }
        public T AddComponent<T>() where T : Component => (T)AddComponent(typeof(T));
        public T GetComponent<T>() { foreach (var c in parts) if (c is T t) return t; return default; }
        public bool TryGetComponent<T>(out T c) { c = GetComponent<T>(); return c is Object o ? o : c != null; }
        public T GetComponentInParent<T>() { for (var t = transform; t is object; t = t.parent) { var c = t.gameObject.GetComponent<T>(); if (c != null) return c; } return default; }
        public T GetComponentInChildren<T>(bool inactive = false) { foreach (var c in GetComponentsInChildren<T>(inactive)) return c; return default; }
        public T[] GetComponentsInChildren<T>(bool inactive = false) { var r = new List<T>(); void Go(Transform t) { if (!inactive && !t.gameObject.on) return; foreach (var c in t.gameObject.parts) if (c is T x) r.Add(x); foreach (var c in t.Children) Go(c); } Go(transform); return r.ToArray(); }
        public static GameObject CreatePrimitive(PrimitiveType t) { var g = new GameObject(t.ToString()); g.AddComponent<MeshFilter>(); g.AddComponent<MeshRenderer>(); if (t == PrimitiveType.Cube) g.AddComponent<BoxCollider>(); else g.AddComponent<SphereCollider>(); return g; }
        public static GameObject Find(string n) => World.objects.FirstOrDefault(g => g.name == n);
    }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; } public Transform transform { get { if (dead) throw new MissingReferenceException($"The object of type '{GetType().Name}' has been destroyed but you are still trying to access it."); return gameObject.transform; } } public string tag { get => gameObject.tag; set => gameObject.tag = value; } public override string name { get => gameObject is null ? "" : gameObject.name; set { if (gameObject is object) gameObject.name = value; } }
        public T GetComponent<T>() => gameObject.GetComponent<T>(); public bool TryGetComponent<T>(out T c) => gameObject.TryGetComponent(out c); public T GetComponentInParent<T>() => gameObject.GetComponentInParent<T>();
        public void GetComponentsInChildren<T>(bool i, List<T> into) { into.Clear(); into.AddRange(gameObject.GetComponentsInChildren<T>(i)); }
        public T GetComponentInChildren<T>(bool i = false) => gameObject.GetComponentInChildren<T>(i); public T[] GetComponentsInChildren<T>(bool i = false) => gameObject.GetComponentsInChildren<T>(i);
    }
    public class Behaviour : Component { bool works = true; public bool enabled { get => works; set { if (works == value) return; works = value; if (this is MonoBehaviour m) Play.Refresh(m); } } public bool isActiveAndEnabled => enabled && gameObject.activeInHierarchy; }
    public class MonoBehaviour : Behaviour { internal bool awake, live, started; public Coroutine StartCoroutine(IEnumerator e) => Play.on ? Play.Begin(this, e) : null; public void StopAllCoroutines() => Play.Stop(this); public void Invoke(string m, float t) { } public static void print(object o) => Debug.Log(o); }

    public class Transform : Component, IEnumerable
    {
        internal readonly List<Transform> Children = new List<Transform>(); Transform up_; Vector3 p, s = Vector3.one; Quaternion q = Quaternion.identity;
        internal void Detach() { up_?.Children.Remove(this); up_ = null; }
        public Transform parent { get => up_; set => SetParent(value, true); } public Transform root => up_ is null ? this : up_.root; public int childCount => Children.Count; public Transform GetChild(int i) => Children[i]; public IEnumerator GetEnumerator() => Children.ToArray().GetEnumerator();
        public void SetParent(Transform t, bool stay = true) { Vector3 a = position; Quaternion r = rotation; up_?.Children.Remove(this); up_ = t; t?.Children.Add(this); if (stay) { position = a; rotation = r; } if (Play.on && gameObject is object) Play.Refresh(gameObject); }
        public Vector3 localPosition { get => p; set => p = value; } public Quaternion localRotation { get => q; set => q = value.normalized; } public Vector3 localScale { get => s; set => s = value; } public Vector3 localEulerAngles { get => q.eulerAngles; set => q = Quaternion.Euler(value); }
        public Vector3 lossyScale => up_ is null ? s : Vector3.Scale(up_.lossyScale, s);
        public Vector3 position { get => up_ is null ? p : up_.TransformPoint(p); set => p = up_ is null ? value : up_.InverseTransformPoint(value); }
        public Quaternion rotation { get => up_ is null ? q : up_.rotation * q; set => q = (up_ is null ? value : Quaternion.Inverse(up_.rotation) * value).normalized; }
        public Vector3 eulerAngles { get => rotation.eulerAngles; set => rotation = Quaternion.Euler(value); } public Vector3 right => rotation * Vector3.right; public Vector3 up { get => rotation * Vector3.up; set => rotation = Quaternion.FromToRotation(Vector3.up, value); } public Vector3 forward { get => rotation * Vector3.forward; set => rotation = Quaternion.LookRotation(value); }
        public Vector3 TransformPoint(Vector3 v) { Vector3 l = p + q * Vector3.Scale(s, v); return up_ is null ? l : up_.TransformPoint(l); } public Vector3 TransformPoint(float x, float y, float z) => TransformPoint(new Vector3(x, y, z));
        public Vector3 InverseTransformPoint(Vector3 v) { Vector3 l = up_ is null ? v : up_.InverseTransformPoint(v); l = Quaternion.Inverse(q) * (l - p); return new Vector3(l.x / s.x, l.y / s.y, l.z / s.z); }
        public Vector3 TransformDirection(Vector3 v) => rotation * v; public Vector3 TransformDirection(float x, float y, float z) => rotation * new Vector3(x, y, z); public Vector3 InverseTransformDirection(Vector3 v) => Quaternion.Inverse(rotation) * v; public Vector3 TransformVector(Vector3 v) => rotation * Vector3.Scale(lossyScale, v);
        public Matrix4x4 localToWorldMatrix { get { var m = Matrix4x4.TRS(p, q, s); return up_ is null ? m : up_.localToWorldMatrix * m; } } public Matrix4x4 worldToLocalMatrix => localToWorldMatrix.inverse;
        public void SetPositionAndRotation(Vector3 a, Quaternion r) { rotation = r; position = a; } public void SetLocalPositionAndRotation(Vector3 a, Quaternion r) { p = a; q = r.normalized; } public void SetAsFirstSibling() => SetSiblingIndex(0); public void SetAsLastSibling() => SetSiblingIndex(int.MaxValue); public int GetSiblingIndex() => up_ is null ? 0 : up_.Children.IndexOf(this); public void SetSiblingIndex(int i) { if (up_ is null) return; up_.Children.Remove(this); up_.Children.Insert(Mathf.Clamp(i, 0, up_.Children.Count), this); }
        public void LookAt(Vector3 t) => rotation = Quaternion.LookRotation(t - position); public void Rotate(Vector3 e) => q = q * Quaternion.Euler(e); public void Rotate(float x, float y, float z) => Rotate(new Vector3(x, y, z)); public Transform Find(string n) => Children.FirstOrDefault(c => c.name == n); public bool IsChildOf(Transform t) { for (var c = this; c is object; c = c.up_) if (c == t) return true; return false; }
    }

    public enum ForceMode { Force = 0, Impulse = 1, VelocityChange = 2, Acceleration = 5 } public enum RigidbodyInterpolation { None, Interpolate, Extrapolate } public enum CollisionDetectionMode { Discrete, Continuous, ContinuousDynamic, ContinuousSpeculative }
    [Flags] public enum RigidbodyConstraints { None = 0, FreezeRotation = 112 }
    public class Rigidbody : Component
    {
        public float mass = 1f, linearDamping, angularDamping = 0.05f, maxAngularVelocity = 7f, maxDepenetrationVelocity = 10f; public bool useGravity = true; bool fixed_; public RigidbodyInterpolation interpolation; public CollisionDetectionMode collisionDetectionMode; public RigidbodyConstraints constraints;
        /// Like Unity: as long as nobody gives the turning weights they come from the body's box colliders.
        public Vector3 inertiaTensor { get => given ?? (Vector3)(own ??= Boxy()); set => given = value; } Vector3? given, own;
        Vector3 Boxy()
        {
            Vector3 sum = Vector3.zero, h; float volume = 0f; var boxes = new List<BoxCollider>(); foreach (var b in gameObject.GetComponentsInChildren<BoxCollider>()) if (!b.isTrigger) { boxes.Add(b); h = b.Half; volume += h.x * h.y * h.z; }
            if (volume <= 0f) return Vector3.one;
            foreach (var b in boxes) { h = b.Half; float m = mass * h.x * h.y * h.z / volume; Vector3 a = transform.InverseTransformPoint(b.transform.TransformPoint(b.center)) - centerOfMass; sum += new Vector3(h.y * h.y + h.z * h.z, h.x * h.x + h.z * h.z, h.x * h.x + h.y * h.y) * (m / 3f) + new Vector3(a.y * a.y + a.z * a.z, a.x * a.x + a.z * a.z, a.x * a.x + a.y * a.y) * m; }
            return sum;
        }
        public Vector3 centerOfMass; public Quaternion inertiaTensorRotation = Quaternion.identity; Vector3 v, w; bool asleep; Vector3? toPos; Quaternion? toRot;
        public bool isKinematic { get => fixed_; set { fixed_ = value; if (value) v = w = dv = dw = Vector3.zero; } }
        public Vector3 position { get => transform.position; set => transform.position = value; } public Quaternion rotation { get => transform.rotation; set => transform.rotation = value; } public Vector3 worldCenterOfMass => position + rotation * centerOfMass;
        public Vector3 linearVelocity { get => v; set { v = value; asleep = false; } } public Vector3 angularVelocity { get => w; set { w = Vector3.ClampMagnitude(value, maxAngularVelocity); asleep = false; } }
        internal void Kick(Vector3 j, Vector3 arm) { v += j / mass; w += Spin(Vector3.Cross(arm, j)); }
        internal Vector3 Spin(Vector3 t) { Quaternion r = rotation * inertiaTensorRotation; Vector3 l = Quaternion.Inverse(r) * t; return r * new Vector3(l.x / inertiaTensor.x, l.y / inertiaTensor.y, l.z / inertiaTensor.z); }
        /// Forces wait for the step: until then the speed stays as it was, as in Unity.
        Vector3 dv, dw;
        public void AddForce(Vector3 f, ForceMode m = ForceMode.Force) { if (fixed_) return; asleep = false; float dt = Time.fixedDeltaTime; dv += m == ForceMode.Force ? f * (dt / mass) : m == ForceMode.Acceleration ? f * dt : m == ForceMode.Impulse ? f / mass : f; }
        public void AddTorque(Vector3 t, ForceMode m = ForceMode.Force) { if (fixed_) return; asleep = false; float dt = Time.fixedDeltaTime; dw += m == ForceMode.Force ? Spin(t) * dt : m == ForceMode.Acceleration ? t * dt : m == ForceMode.Impulse ? Spin(t) : t; }
        public void AddForceAtPosition(Vector3 f, Vector3 at, ForceMode m = ForceMode.Force) { AddForce(f, m); AddTorque(Vector3.Cross(at - worldCenterOfMass, f), m); }
        public Vector3 GetPointVelocity(Vector3 at) => v + Vector3.Cross(w, at - worldCenterOfMass); public void MovePosition(Vector3 at) => toPos = at; public void MoveRotation(Quaternion r) => toRot = r;
        public void Sleep() { asleep = true; v = w = dv = dw = Vector3.zero; } public void WakeUp() => asleep = false; public bool IsSleeping() => asleep;
        internal void Begin(float dt)
        {
            if (fixed_) { v = toPos is Vector3 a ? (a - position) / dt : Vector3.zero; if (toRot is Quaternion r) { (r * Quaternion.Inverse(rotation)).ToAngleAxis(out float deg, out Vector3 axis); if (deg > 180f) deg -= 360f; w = axis * (deg * Mathf.Deg2Rad / dt); } else w = Vector3.zero; return; }
            if (asleep) return;
            v += dv; w += dw; dv = dw = Vector3.zero; if (useGravity) v += Physics.gravity * dt; v *= MathF.Max(0f, 1f - linearDamping * dt); w *= MathF.Max(0f, 1f - angularDamping * dt); w = Vector3.ClampMagnitude(w, maxAngularVelocity);
        }
        internal void End(float dt)
        {
            if (fixed_) { if (toPos is Vector3 a) position = a; if (toRot is Quaternion r) rotation = r; toPos = null; toRot = null; v = w = Vector3.zero; return; }
            if (asleep) return;
            w = Vector3.ClampMagnitude(w, maxAngularVelocity);
            Vector3 c = worldCenterOfMass + v * dt; float turn = w.magnitude; Quaternion q = turn > 1e-9f ? Quaternion.AngleAxis(turn * dt * Mathf.Rad2Deg, w / turn) * rotation : rotation; q = q.normalized; transform.SetPositionAndRotation(c - q * centerOfMass, q);
        }
    }

    public enum PhysicsMaterialCombine { Average, Multiply, Minimum, Maximum }
    public class PhysicsMaterial : Object { public PhysicsMaterial(string n = "") { name = n; } public float dynamicFriction, staticFriction, bounciness; public PhysicsMaterialCombine frictionCombine, bounceCombine; }
    public class Collider : Component { public bool enabled = true, isTrigger; public PhysicsMaterial sharedMaterial; public Rigidbody attachedRigidbody => GetComponentInParent<Rigidbody>(); internal virtual bool Ray(Vector3 o, Vector3 d, float max, float fat, out float t, out Vector3 n) { t = 0; n = default; return false; } public virtual Bounds bounds => new Bounds(transform.position, Vector3.zero); public virtual Vector3 ClosestPoint(Vector3 p) => transform.position; public bool Raycast(Ray r, out RaycastHit hit, float max) { bool any = Ray(r.origin, r.direction.normalized, max, 0f, out float t, out Vector3 n); hit = new RaycastHit { distance = t, normal = n, point = r.origin + r.direction.normalized * t, collider = this }; return any; } }
    public class BoxCollider : Collider
    {
        public Vector3 center, size = Vector3.one; internal Collider owner;      // owner = the mesh collider this box is a piece of
        internal Vector3 Half => Solids.Abs(Vector3.Scale(size, transform.lossyScale) * 0.5f);
        public override Bounds bounds { get { Quaternion q = transform.rotation; Vector3 h = Half; return new Bounds(transform.TransformPoint(center), (Solids.Abs(q * new Vector3(h.x, 0, 0)) + Solids.Abs(q * new Vector3(0, h.y, 0)) + Solids.Abs(q * new Vector3(0, 0, h.z))) * 2f); } }
        public override Vector3 ClosestPoint(Vector3 p) { Quaternion q = transform.rotation; Vector3 c = transform.TransformPoint(center), a = Quaternion.Inverse(q) * (p - c), h = Half; for (int k = 0; k < 3; k++) a[k] = Mathf.Clamp(a[k], -h[k], h[k]); return c + q * a; }
        internal float Away(Vector3 p) { Vector3 a = Quaternion.Inverse(transform.rotation) * (p - transform.TransformPoint(center)), h = Vector3.Scale(size, transform.lossyScale) * 0.5f, d = default; for (int k = 0; k < 3; k++) d[k] = MathF.Max(0f, MathF.Abs(a[k]) - MathF.Abs(h[k])); return d.magnitude; }
        internal override bool Ray(Vector3 o, Vector3 d, float max, float fat, out float t, out Vector3 n)
        {
            Quaternion q = transform.rotation, i = Quaternion.Inverse(q); Vector3 h = Vector3.Scale(size, transform.lossyScale) * 0.5f, c = transform.TransformPoint(center), a = i * (o - c), b = i * d; h += Vector3.one * fat; float lo = float.NegativeInfinity, hi = float.PositiveInfinity; int axis = -1; n = default; t = 0;
            for (int k = 0; k < 3; k++) { float hk = MathF.Abs(h[k]); if (MathF.Abs(b[k]) < 1e-9f) { if (MathF.Abs(a[k]) > hk) return false; continue; } float u = (-hk - a[k]) / b[k], w = (hk - a[k]) / b[k]; if (u > w) (u, w) = (w, u); if (u > lo) { lo = u; axis = k; } hi = MathF.Min(hi, w); if (lo > hi) return false; }
            if (lo < 0f || lo > max || axis < 0) return false; Vector3 m = default; m[axis] = b[axis] > 0f ? -1f : 1f; n = q * m; t = lo; return true;          // from inside: no hit, like Unity
        }
    }
    public class SphereCollider : Collider { public Vector3 center; public float radius = 0.5f; } public class CapsuleCollider : Collider { public Vector3 center; public float radius = 0.5f, height = 2f; public override Bounds bounds => new Bounds(transform.TransformPoint(center), new Vector3(radius * 2f, height, radius * 2f)); } public class WheelCollider : Collider { } public class CharacterController : Collider { public Vector3 center; public float radius = 0.5f, height = 2f, stepOffset = 0.3f, minMoveDistance, skinWidth = 0.08f, slopeLimit = 45f; public bool isGrounded { get; private set; } public override Bounds bounds => new Bounds(transform.TransformPoint(center), new Vector3(radius * 2f, height, radius * 2f)); public CollisionFlags Move(Vector3 way) { var f = Solids.Walk(this, way); isGrounded = (f & CollisionFlags.Below) != 0; return f; } } [Flags] public enum CollisionFlags { None = 0, Sides = 1, Above = 2, Below = 4 }
    public class MeshCollider : Collider
    {
        public Mesh sharedMesh { get => mesh; set { mesh = value; boxes = null; } } Mesh mesh; List<BoxCollider> boxes;
        /// Every loose piece of the mesh as a box around it: what a car runs into. Only for the things that stand along the streets.
        internal List<BoxCollider> Boxes()
        {
            if (boxes != null) return boxes; boxes = new List<BoxCollider>(); if (mesh is null || gameObject.layer != 10) return boxes;
            var up = Enumerable.Range(0, mesh.v.Count).ToArray(); int Top(int i) { while (up[i] != i) i = up[i]; return i; }
            for (int i = 0; i < mesh.t.Count; i += 3) { int a = Top(mesh.t[i]); up[Top(mesh.t[i + 1])] = a; up[Top(mesh.t[i + 2])] = a; }
            foreach (var g in mesh.t.Distinct().GroupBy(Top)) { Vector3 lo = mesh.v[g.First()], hi = lo; foreach (int i in g) { lo = Vector3.Min(lo, mesh.v[i]); hi = Vector3.Max(hi, mesh.v[i]); } boxes.Add(new BoxCollider { gameObject = gameObject, center = (lo + hi) * 0.5f, size = hi - lo, owner = this, sharedMaterial = sharedMaterial }); }
            return boxes;
        }
        internal override bool Ray(Vector3 o, Vector3 d, float max, float fat, out float t, out Vector3 n)
        {
            t = max; n = default; bool hit = false; if (sharedMesh is null) return false; var v = sharedMesh.v; var f = sharedMesh.t; Vector3 at = transform.position;
            for (int i = 0; i < f.Count; i += 3)
            {
                Vector3 a = v[f[i]] + at, e = v[f[i + 1]] + at - a, g = v[f[i + 2]] + at - a, m = Vector3.Cross(e, g); float k = Vector3.Dot(m, d); if (k >= -1e-9f) continue;       // one-sided
                float s = Vector3.Dot(a - o, m) / k; if (s < 0f || s > t) continue; Vector3 p = o + d * s - a; float u = Vector3.Dot(Vector3.Cross(p, g), m) / m.sqrMagnitude, w = Vector3.Dot(Vector3.Cross(e, p), m) / m.sqrMagnitude; if (u < -1e-5f || w < -1e-5f || u + w > 1.00001f) continue; t = s; n = m.normalized; hit = true;
            }
            return hit;
        }
    }
    public class Mesh : Object { public bool isReadable => true; public int subMeshCount = 1; public Rendering.IndexFormat indexFormat; internal List<Vector3> v = new List<Vector3>(); internal List<int> t = new List<int>(); public Bounds bounds; public Vector3[] normals; public Color32[] colors32; public Color[] colors; public Vector2[] uv; public void MarkDynamic() { } public void RecalculateBounds() { } public void RecalculateNormals() { } public Vector3[] vertices { get => v.ToArray(); set => v = value.ToList(); } public int[] triangles { get => t.ToArray(); set => t = value.ToList(); } public void SetVertices(List<Vector3> a) => v = new List<Vector3>(a); public void SetTriangles(List<int> a, int s) => t = new List<int>(a); public void SetColors(List<Color> a) => colors = a.ToArray(); public void SetColors(List<Color32> a) => colors32 = a.ToArray(); public void SetNormals(List<Vector3> a) => normals = a.ToArray(); public void SetUVs(int channel, List<Vector2> a) { } public void Clear() { v.Clear(); t.Clear(); } }
    /// Meshes that are drawn without a thing in the scene: of one picture.
    public struct RenderParams { public Material material; public Bounds worldBounds; public Rendering.ShadowCastingMode shadowCastingMode; public bool receiveShadows; public int layer; public RenderParams(Material m) { this = default; material = m; } }
    public static class Graphics
    {
        public static readonly List<(Mesh mesh, Matrix4x4 at, Material material)> drawn = new List<(Mesh, Matrix4x4, Material)>();
        public static void RenderMeshInstanced(in RenderParams p, Mesh m, int part, Matrix4x4[] at, int count = -1, int first = 0) { for (int i = 0; i < (count < 0 ? at.Length : count); i++) drawn.Add((m, at[first + i], p.material)); }
    }
    public enum LineTextureMode { Stretch, Tile } public struct GradientColorKey { public GradientColorKey(Color c, float t) { } } public struct GradientAlphaKey { public GradientAlphaKey(float a, float t) { } } public class Gradient { public GradientColorKey[] colorKeys; public GradientAlphaKey[] alphaKeys; }
    public class TrailRenderer : Renderer { public bool emitting, autodestruct; public float time, minVertexDistance; public AnimationCurve widthCurve; public Gradient colorGradient; public LineTextureMode textureMode; public void Clear() { } }
    public class MeshFilter : Component { public Mesh sharedMesh; } public class Renderer : Component { public bool isVisible => true; public bool enabled = true, receiveShadows, forceRenderingOff; public Rendering.ShadowCastingMode shadowCastingMode; public Material sharedMaterial; public Material[] sharedMaterials; public Rendering.LightProbeUsage lightProbeUsage; public Rendering.ReflectionProbeUsage reflectionProbeUsage; public Bounds bounds; public void SetPropertyBlock(MaterialPropertyBlock b) { } public void GetPropertyBlock(MaterialPropertyBlock b) { } } public class MeshRenderer : Renderer { } public class SkinnedMeshRenderer : Renderer { }
    public class Material : Object { public HideFlags hideFlags; public bool enableInstancing; public Material() { } public Material(Material from) { } public Material(Shader s) { } public void SetTexture(string n, Texture t) { } public void SetColor(string n, Color c) { } public bool HasProperty(int i) => false; public void SetFloat(int i, float f) { } } public class MaterialPropertyBlock { public void Clear() { } public void SetColor(int i, Color c) { } public void SetVector(int i, Vector4 v) { } public void SetFloat(int i, float f) { } } public struct LOD { public Renderer[] renderers; public float screenRelativeTransitionHeight; } public class LODGroup : Component { public float size = 1f; public int lodCount => levels.Length; LOD[] levels = new LOD[0]; public LOD[] GetLODs() => levels; public void SetLODs(LOD[] l) => levels = l; public void ForceLOD(int i) { } } public class Animator : Behaviour { public float speed = 1f; } public class AudioClip : Object { public float length = 1f; public static AudioClip Create(string n, int samples, int channels, int rate, bool stream) => new AudioClip { name = n, length = samples / (float)rate }; public void SetData(float[] d, int at) { } }
    public class Shader : Object { public static Shader Find(string s) => new Shader(); public static int PropertyToID(string s) => s.GetHashCode(); public static void SetGlobalFloat(int i, float f) { } }
    public class Camera : Behaviour { public float nearClipPlane = 0.3f, farClipPlane = 1000f, fieldOfView = 60f, aspect = 2.2556f; static Camera told; /// The one that was given, or the first one with the tag, as in Unity.
        public static Camera main { get => told ? told : World.objects.Where(g => g.tag == "MainCamera" && g.activeInHierarchy).Select(g => g.GetComponent<Camera>()).FirstOrDefault(c => c && c.enabled); set => told = value; } public Vector3 WorldToViewportPoint(Vector3 p) { Vector3 v = Quaternion.Inverse(transform.rotation) * (p - transform.position); float k = MathF.Tan(fieldOfView * Mathf.Deg2Rad * 0.5f) * v.z; return new Vector3(0.5f + 0.5f * v.x / (k * aspect), 0.5f + 0.5f * v.y / k, v.z); } } public static class RenderSettings { public static float fogDensity = 0.00125f; } public class AudioListener : Behaviour { } public class AudioSource : Behaviour { public AudioClip clip; public bool loop, mute, playOnAwake, isPlaying, ignoreListenerPause, bypassEffects, bypassListenerEffects, bypassReverbZones; public int priority; public float volume = 1f, pitch = 1f, spatialBlend, minDistance = 1f, maxDistance = 500f, dopplerLevel = 1f, time; public void Play() => isPlaying = true; public void Stop() => isPlaying = false; public void Pause() => isPlaying = false; public void PlayOneShot(AudioClip c, float v = 1f) { } }

    public struct RaycastHit { public Vector3 point, normal; public float distance; public Collider collider; public Rigidbody rigidbody => collider ? collider.attachedRigidbody : null; public Transform transform => collider.transform; }
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide } public enum SimulationMode { FixedUpdate, Update, Script } public struct ContactPoint { public Vector3 point, normal; } public class Collision { public Rigidbody rigidbody; public Collider collider; public GameObject gameObject; public int contactCount; public Vector3 impulse, relativeVelocity; internal ContactPoint[] points; public ContactPoint GetContact(int i) => points[i]; }
    public static class Physics
    {
        public static Vector3 gravity = new Vector3(0f, -9.81f, 0f); public static SimulationMode simulationMode; public static void SyncTransforms() { }
        public static void IgnoreCollision(Collider a, Collider b, bool on = true) => Contacts.Ignore(a, b, on); public static void IgnoreLayerCollision(int a, int b, bool on = true) => Contacts.IgnoreLayers(a, b, on);
        public static bool queriesHitTriggers; public static void Simulate(float dt) { Contacts.Simulate(dt); Time.time += dt; Time.fixedTime += dt; Time.frameCount++; }
        static bool Cast(Vector3 o, Vector3 d, float fat, out RaycastHit hit, float max, int mask)
        {
            hit = default; float best = max; bool any = false; d = d.normalized;
            foreach (var g in World.objects) { if ((mask & (1 << g.layer)) == 0) continue; foreach (var c in g.parts) if (c is Collider k && k.enabled && k.Ray(o, d, best, fat, out float t, out Vector3 n) && t <= best && g.activeInHierarchy) { best = t; any = true; hit = new RaycastHit { distance = t, normal = n, point = o + d * t, collider = k }; } }
            return any;
        }
        public static bool Raycast(Vector3 o, Vector3 d, out RaycastHit hit, float max = float.PositiveInfinity, int mask = -5, QueryTriggerInteraction q = 0) => Cast(o, d, 0f, out hit, max, mask);
        public static bool Raycast(Vector3 o, Vector3 d, float max = float.PositiveInfinity, int mask = -5, QueryTriggerInteraction q = 0) => Cast(o, d, 0f, out _, max, mask);
        public static bool Linecast(Vector3 a, Vector3 b, int mask = -5, QueryTriggerInteraction q = 0) => Cast(a, b - a, 0f, out _, (b - a).magnitude, mask); public static bool Linecast(Vector3 a, Vector3 b, out RaycastHit hit, int mask = -5, QueryTriggerInteraction q = 0) => Cast(a, b - a, 0f, out hit, (b - a).magnitude, mask);
        public static int RaycastNonAlloc(Vector3 o, Vector3 d, RaycastHit[] hits, float max = float.PositiveInfinity, int mask = -5, QueryTriggerInteraction q = 0) { if (!Cast(o, d, 0f, out var h, max, mask)) return 0; hits[0] = h; return 1; }
        public static int SphereCastNonAlloc(Vector3 o, float r, Vector3 d, RaycastHit[] hits, float max = float.PositiveInfinity, int mask = -5, QueryTriggerInteraction q = 0) { if (!Cast(o, d, r, out var h, max, mask)) return 0; hits[0] = h; return 1; }
        public static bool SphereCast(Vector3 o, float r, Vector3 d, out RaycastHit hit, float max = float.PositiveInfinity, int mask = -5, QueryTriggerInteraction q = 0) => Cast(o, d, r, out hit, max, mask);
        /// A standing or lying body of a person against the boxes.
        public static bool CheckCapsule(Vector3 a, Vector3 b, float r, int mask = -5, QueryTriggerInteraction q = 0) { foreach (var x in Solids.Near(mask)) for (int k = 0; k <= 6; k++) if (x.Away(Vector3.Lerp(a, b, k / 6f)) < r) return true; return false; }
        public static int OverlapBoxNonAlloc(Vector3 mid, Vector3 half, Collider[] c, Quaternion turn, int mask = -5, QueryTriggerInteraction q = 0) { int n = 0; foreach (var x in Solids.Near(mask)) if (n < c.Length && Solids.Overlap(mid, half, turn, x.transform.TransformPoint(x.center), x.Half, x.transform.rotation, out _, out _)) c[n++] = x.owner ?? x; return n; }
        public static bool ComputePenetration(Collider a, Vector3 pa, Quaternion qa, Collider b, Vector3 pb, Quaternion qb, out Vector3 way, out float deep) { way = default; deep = 0f; return a is BoxCollider x && b is BoxCollider y && Solids.Overlap(pa + qa * (Quaternion.Inverse(x.transform.rotation) * (x.transform.TransformPoint(x.center) - x.transform.position)), x.Half, qa, pb + qb * (Quaternion.Inverse(y.transform.rotation) * (y.transform.TransformPoint(y.center) - y.transform.position)), y.Half, qb, out way, out deep); }
        public static bool CheckSphere(Vector3 p, float r, int mask = -5, QueryTriggerInteraction q = 0) => false; /// Only boxes.
        public static int OverlapSphereNonAlloc(Vector3 p, float r, Collider[] c, int mask = -5, QueryTriggerInteraction q = 0)
        { int n = 0; foreach (var g in World.objects) { if ((mask & (1 << g.layer)) == 0 || !g.activeInHierarchy) continue; foreach (var x in g.parts) if (n < c.Length && x is BoxCollider b && b.enabled && b.Away(p) < r) c[n++] = b.owner ?? b; } return n; }
    }

    public static class Time { public static float time, fixedTime, deltaTime = 0.02f, fixedDeltaTime = 0.02f, unscaledDeltaTime = 0.02f, unscaledTime, timeScale = 1f, realtimeSinceStartup, captureDeltaTime; public static int frameCount; }
    public static class Debug { public static readonly List<string> lines = new List<string>(); public static void Log(object o) => lines.Add($"{o}"); public static void LogWarning(object o, Object c = null) => lines.Add($"warning: {o}"); public static void LogError(object o, Object c = null) => lines.Add($"error: {o}"); public static void LogException(Exception e) => lines.Add($"exception: {e}"); }
    public static class Application { static string Here([System.Runtime.CompilerServices.CallerFilePath] string p = "") => p; public static string dataPath => System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Here()), "../../Game/Assets")); public static bool isPlaying => Play.on; public static bool isEditor => true; public static bool isBatchMode => true; public static string version = "0.0.0"; public static void Quit() { } public static int targetFrameRate; } public static class SystemInfo { public static float batteryLevel = 0.76f; public static string deviceModel = "stand-in"; public static int systemMemorySize = 8192, graphicsMemorySize = 2048, processorCount = 8; } public static class Screen { public static int notchLeft, notchRight; public static Rect safeArea => new Rect(notchLeft, 0, width - notchLeft - notchRight, height); public static int width = 2436, height = 1080; public static float dpi = 400f; }
    public static class PlayerPrefs { static readonly Dictionary<string, object> d = new Dictionary<string, object>(); public static int GetInt(string k, int v = 0) => d.TryGetValue(k, out var o) ? (int)o : v; public static float GetFloat(string k, float v = 0f) => d.TryGetValue(k, out var o) ? (float)o : v; public static string GetString(string k, string v = "") => d.TryGetValue(k, out var o) ? (string)o : v; public static void SetInt(string k, int v) => d[k] = v; public static void SetFloat(string k, float v) => d[k] = v; public static void SetString(string k, string v) => d[k] = v; public static bool HasKey(string k) => d.ContainsKey(k); public static void DeleteKey(string k) => d.Remove(k); public static void DeleteAll() => d.Clear(); public static void Save() { } }
    public static class Random { static System.Random r = new System.Random(1); public static float value => (float)r.NextDouble(); public static float Range(float a, float b) => a + (b - a) * value; public static int Range(int a, int b) => b > a ? r.Next(a, b) : a; public static void InitState(int s) => r = new System.Random(s); public static Vector2 insideUnitCircle { get { Vector3 v = insideUnitSphere; return new Vector2(v.x, v.y); } } public static Vector3 onUnitSphere { get { Vector3 v = insideUnitSphere; return v.sqrMagnitude > 1e-6f ? v.normalized : Vector3.up; } } public static Vector3 insideUnitSphere => new Vector3(value - .5f, value - .5f, value - .5f); }

    public class HeaderAttribute : Attribute { public HeaderAttribute(string s) { } } public class TooltipAttribute : Attribute { public TooltipAttribute(string s) { } } public class RangeAttribute : Attribute { public RangeAttribute(float a, float b) { } } public class SerializeField : Attribute { } public class TextAreaAttribute : Attribute { public TextAreaAttribute(int least = 3, int most = 3) { } } public class MinAttribute : Attribute { public MinAttribute(float f) { } } public class HideInInspector : Attribute { }
    public class RequireComponent : Attribute { public RequireComponent(Type t) { } } public class DisallowMultipleComponent : Attribute { } public class DefaultExecutionOrder : Attribute { public readonly int order; public DefaultExecutionOrder(int i) { order = i; } } public class CreateAssetMenuAttribute : Attribute { public string menuName, fileName; } public class AddComponentMenu : Attribute { public AddComponentMenu(string s) { } } public class ExecuteAlways : Attribute { } public class PreferBinarySerialization : Attribute { }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad, AfterAssembliesLoaded, BeforeSplashScreen, SubsystemRegistration } public class RuntimeInitializeOnLoadMethodAttribute : Attribute { public readonly RuntimeInitializeLoadType when; public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType t = 0) => when = t; }
}
namespace UnityEngine.SceneManagement { public struct Scene { public UnityEngine.GameObject[] GetRootGameObjects() => UnityEngine.World.objects.Where(g => g.transform.parent is null).ToArray(); } public static class SceneManager { public static Scene GetActiveScene() => default; } }
namespace UnityEngine.Rendering { public enum ShadowCastingMode { Off, On } public enum LightProbeUsage { Off } public enum ReflectionProbeUsage { Off } public enum IndexFormat { UInt16, UInt32 } }
namespace UnityEditor { public static class AssetDatabase { public static T LoadAssetAtPath<T>(string p) where T : UnityEngine.Object => (T)UnityEngine.Assets.Load(p, typeof(T)); public static void CreateAsset(UnityEngine.Object o, string p) { } public static string GUIDToAssetPath(string g) => g; public static string[] FindAssets(string what, string[] where) { if (what == "t:RoadNetwork") return new[] { "Assets/Data/City/Roads.asset" }; var found = new List<string>(); foreach (var w in where) { string d = System.IO.Path.Combine(UnityEngine.Application.dataPath, "..", w); if (System.IO.Directory.Exists(d)) foreach (var f in System.IO.Directory.GetFiles(d, what.Contains("Prefab") ? "*.prefab" : "*")) found.Add(w + "/" + System.IO.Path.GetFileName(f)); } return found.ToArray(); } } public static class EditorUtility { public static void SetDirty(UnityEngine.Object o) { } } }

namespace NUnit.Framework
{
    public class TestAttribute : Attribute { } public class SetUpAttribute : Attribute { } public class TearDownAttribute : Attribute { } public class OneTimeSetUpAttribute : Attribute { } public class OneTimeTearDownAttribute : Attribute { } public class TestFixtureAttribute : Attribute { } [AttributeUsage(AttributeTargets.Method, AllowMultiple = true)] public class TestCaseAttribute : Attribute { public object[] args; public TestCaseAttribute(params object[] a) => args = a; }
    public class ValueSourceAttribute : Attribute { public Type type; public string name; public ValueSourceAttribute(string n) => name = n; public ValueSourceAttribute(Type t, string n) { type = t; name = n; } } public class ValuesAttribute : Attribute { public object[] values; public ValuesAttribute(params object[] v) => values = v; }
    public class AssertionException : Exception { public AssertionException(string m) : base(m) { } } public class IgnoreException : Exception { public IgnoreException(string m) : base(m) { } }
    public class Constraint { internal Func<object, bool> ok; internal string text; } public class RangeConstraint : Constraint { }
    public static class Is { static double N(object o) => Convert.ToDouble(o); public static RangeConstraint InRange(IComparable a, IComparable b) => new RangeConstraint { ok = o => N(o) >= N(a) && N(o) <= N(b), text = $"in range ({a}, {b})" }; public static Constraint GreaterThan(object b) => new Constraint { ok = o => N(o) > N(b), text = $"greater than {b}" }; public static Constraint LessThan(object b) => new Constraint { ok = o => N(o) < N(b), text = $"less than {b}" }; public static Constraint EqualTo(object b) => new Constraint { ok = o => Equals(o, b), text = $"equal to {b}" }; public static Constraint True => new Constraint { ok = o => (bool)o, text = "true" }; public static Constraint Null => new Constraint { ok = o => o is null, text = "null" }; }
    public static class Assert
    { public static void Contains(object wanted, System.Collections.ICollection all, string m = null) { foreach (var x in all) if (Equals(x, wanted)) return; throw new AssertionException((m ?? "") + ": not there: " + wanted); }
        static void Fail(string m, string want, object got) => throw new AssertionException($"{m}{(m == null ? "" : ": ")}expected {want}, was {(got is float f ? f.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture) : got)}"); static double N(object o) => Convert.ToDouble(o);
        public static void Less(IComparable a, IComparable b, string m = null) { if (!(N(a) < N(b))) Fail(m, "less than " + b, a); } public static void Greater(IComparable a, IComparable b, string m = null) { if (!(N(a) > N(b))) Fail(m, "greater than " + b, a); } public static void LessOrEqual(IComparable a, IComparable b, string m = null) { if (!(N(a) <= N(b))) Fail(m, "at most " + b, a); } public static void GreaterOrEqual(IComparable a, IComparable b, string m = null) { if (!(N(a) >= N(b))) Fail(m, "at least " + b, a); }
        public static void AreEqual(double a, double b, double d, string m = null) { if (!(Math.Abs(a - b) <= d)) Fail(m, $"{a} +/- {d}", (float)b); } public static void AreEqual(object a, object b, string m = null) { if (!Equals(a, b) && !(a is IConvertible && b is IConvertible && !(a is string) && !(a is Enum) && !(b is Enum) && N(a) == N(b))) Fail(m, $"{a}", b); } public static void AreNotEqual(object a, object b, string m = null) { if (Equals(a, b)) Fail(m, "not " + a, b); } public static void AreNotSame(object a, object b, string m = null) { if (ReferenceEquals(a, b)) throw new AssertionException((m ?? "") + " the same object"); }
        public static void AreSame(object a, object b, string m = null) { if (!ReferenceEquals(a, b)) Fail(m, "the same " + a, b); }
        public static void IsTrue(bool b, string m = null) { if (!b) Fail(m, "true", b); } public static void IsFalse(bool b, string m = null) { if (b) Fail(m, "false", b); } public static void IsNotEmpty(string s, string m = null) { if (string.IsNullOrEmpty(s)) Fail(m, "some text", "nothing"); } public static void IsNull(object o, string m = null) { if (o is UnityEngine.Object u ? u : o != null) Fail(m, "null", o); } public static void IsNotNull(object o, string m = null) { if (!(o is UnityEngine.Object u ? u : o != null)) Fail(m, "something", "null"); }
        public static void That(object o, Constraint c, string m = null) { if (!c.ok(o)) Fail(m, c.text, o); } public static void That(bool b, string m = null) => IsTrue(b, m); public static void Fail(string m = null) => throw new AssertionException(m); public static void Ignore(string m = null) => throw new IgnoreException(m);
    }
}
