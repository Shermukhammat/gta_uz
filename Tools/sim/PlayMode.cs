// Play mode: the fourth part of the stand-in for Unity (see README.md). Scripts get Awake, OnEnable, Start, FixedUpdate, Update,
// LateUpdate, OnDisable and OnDestroy like in Unity, in the order of DefaultExecutionOrder. A test with [UnityTest] runs frame by
// frame. Cars that Unity would load from a prefab are built from their numbers (Assets.Prefab).
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace UnityEngine
{
    static class Play
    {
        public static bool on;
        static readonly List<MonoBehaviour> all = new List<MonoBehaviour>();
        static readonly List<Object> dying = new List<Object>();
        static readonly List<Coroutine> routines = new List<Coroutine>();
        static readonly Dictionary<(Type, string), MethodInfo> calls = new Dictionary<(Type, string), MethodInfo>();
        static readonly Dictionary<Type, int> orders = new Dictionary<Type, int>();

        static void Call(MonoBehaviour m, string what)
        {
            var key = (m.GetType(), what);
            if (!calls.TryGetValue(key, out var f))
            {
                for (var t = key.Item1; t != null && t != typeof(MonoBehaviour) && f == null; t = t.BaseType) f = t.GetMethod(what, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly, null, Type.EmptyTypes, null);
                calls[key] = f;
            }
            if (f == null) return;
            try { f.Invoke(m, null); } catch (TargetInvocationException e) { Debug.LogException(e.InnerException); Broken ??= e.InnerException; }
        }

        /// The first exception of a script: a test that caused it has failed.
        public static Exception Broken;

        static int Order(MonoBehaviour m)
        {
            var t = m.GetType();
            if (!orders.TryGetValue(t, out int o)) orders[t] = o = t.GetCustomAttribute<DefaultExecutionOrder>()?.order ?? 0;
            return o;
        }

        internal static void Added(MonoBehaviour m) { if (!on) return; all.Add(m); Refresh(m); }

        /// Part of a copy that is not complete yet: it wakes up when Refresh is called for the whole copy.
        internal static void Born(MonoBehaviour m) { if (on) all.Add(m); }

        internal static void Refresh(MonoBehaviour m)
        {
            if (!on || m.dead) return;
            bool there = m.gameObject.activeInHierarchy;
            if (there && !m.awake) { m.awake = true; Call(m, "Awake"); }
            bool live = there && m.enabled;
            if (live == m.live) return;
            m.live = live; Call(m, live ? "OnEnable" : "OnDisable");
        }

        internal static void Refresh(GameObject g) { if (on) foreach (var m in g.GetComponentsInChildren<MonoBehaviour>(true)) Refresh(m); }

        internal static void Gone(MonoBehaviour m) { if (!on || !m.awake) return; if (m.live) { m.live = false; Call(m, "OnDisable"); } Call(m, "OnDestroy"); all.Remove(m); }

        internal static void Later(Object o) => dying.Add(o);

        static MonoBehaviour[] Live() => all.Where(m => m.live && !m.dead).OrderBy(Order).ToArray();
        static void Each(string what) { foreach (var m in Live()) if (m.live && !m.dead) Call(m, what); }
        static void StartNew() { foreach (var m in Live()) if (!m.started && m.live && !m.dead) { m.started = true; Call(m, "Start"); } }

        // ---------------------------------------------------------------- one picture
        static float clock;

        public static void Frame()
        {
            float real = Time.captureDeltaTime > 0f ? Time.captureDeltaTime : 1f / 60f, dt = real * Time.timeScale, step = Time.fixedDeltaTime;
            clock += dt; Time.frameCount++; Time.unscaledDeltaTime = real; Time.unscaledTime += real; Time.realtimeSinceStartup += real;
            StartNew();
            while (Time.fixedTime + step <= clock + 1e-6f)
            {
                Time.fixedTime += step; Time.time = Time.fixedTime; Time.deltaTime = step;
                Each("FixedUpdate"); Contacts.Simulate(step);
            }
            Time.time = clock; Time.deltaTime = dt;
            Graphics.drawn.Clear(); StartNew(); Each("Update");
            foreach (var r in routines.ToArray()) if (!r.Step()) routines.Remove(r);
            Each("LateUpdate");
            foreach (var o in dying.ToArray()) Object.DestroyImmediate(o); dying.Clear();
        }

        internal static Coroutine Begin(MonoBehaviour m, IEnumerator e) { var r = new Coroutine { owner = m }; r.stack.Push(e); if (r.Step()) routines.Add(r); return r; }
        internal static void Stop(MonoBehaviour m) => routines.RemoveAll(r => r.owner == m);

        /// Runs a [UnityTest] to its end.
        public static void Run(IEnumerator test)
        {
            var c = new Coroutine(); c.stack.Push(test);
            while (c.Step()) { if (Broken != null) throw Broken; Frame(); }
            if (Broken != null) throw Broken;
        }

        public static void Enter() { Leave(); on = true; Broken = null; clock = Time.time = Time.fixedTime = 0f; Time.deltaTime = 0f; Time.timeScale = 1f; Time.captureDeltaTime = 0f; Contacts.Clear(); foreach (var m in Clears) m.Invoke(null, null); }

        /// What the game forgets when play mode starts.
        static readonly System.Reflection.MethodInfo[] Clears = typeof(Play).Assembly.GetTypes().SelectMany(t => t.GetMethods(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.DeclaredOnly))
            .Where(m => m.GetCustomAttributes(typeof(RuntimeInitializeOnLoadMethodAttribute), false).Cast<RuntimeInitializeOnLoadMethodAttribute>().Any(a => a.when == RuntimeInitializeLoadType.SubsystemRegistration)).ToArray();

        public static void Leave()
        {
            foreach (var g in World.objects.ToArray()) if (!g.dead) Object.DestroyImmediate(g);
            all.Clear(); dying.Clear(); routines.Clear(); on = false; Time.deltaTime = 0.02f; Time.captureDeltaTime = 0f; Contacts.Clear();
        }
    }

    public class Coroutine
    {
        internal MonoBehaviour owner; internal readonly Stack<IEnumerator> stack = new Stack<IEnumerator>(); float until; Coroutine other;
        internal bool Step()
        {
            if (owner is object && (owner.dead || !owner.gameObject.activeInHierarchy)) return false;
            if (Time.time < until || other != null && other.stack.Count > 0) return true;
            other = null;
            while (stack.Count > 0)
            {
                if (!stack.Peek().MoveNext()) { stack.Pop(); continue; }
                switch (stack.Peek().Current)
                {
                    case IEnumerator inner: stack.Push(inner); continue;
                    case WaitForSeconds w: until = Time.time + w.seconds; return true;
                    case Coroutine c: other = c; return true;
                    default: return true;
                }
            }
            return false;
        }
    }
    public class WaitForSeconds { internal float seconds; public WaitForSeconds(float s) { seconds = s; } } public class WaitForFixedUpdate { } public class WaitForEndOfFrame { }

    /// What the game finds under Assets: here every car is made of its numbers.
    static class Assets
    {
        static readonly Dictionary<string, Object> made = new Dictionary<string, Object>();

        public static Object Load(string path, Type type)
        {
            if (path.EndsWith("/Data/City/Roads.asset") && type == typeof(RoadNetwork)) return ScreenPages.Roads();
            if (!Play.on) return null;
            string id = System.IO.Path.GetFileNameWithoutExtension(path);
            if (made.TryGetValue(path, out var o) && o) return o;
            if (path.Contains("/Data/Cars/") && type == typeof(CarSpec)) { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); s.name = id; return made[path] = s; }
            if (path.Contains("/Prefabs/Cars/") && type == typeof(GameObject)) { var s = (CarSpec)Load($"Assets/Data/Cars/{id}.asset", typeof(CarSpec)); return made[path] = new GameObject(id, true) { clone = () => Dress(CarFactory.Build(s), id) }; }
            if (path.Contains("/People/Prefabs/") && type == typeof(GameObject)) { var g = new GameObject(id, true) { clone = () => Bones.Make(id).gameObject }; g.AddComponent<Person>(); return made[path] = g; }
            if (path.EndsWith("/UiSkin.asset")) return made[path] = ScreenPages.Skin();
            if (path.Contains("/Planes/Prefabs/") && type == typeof(GameObject)) { var g = new GameObject(id, true) { clone = () => { var c = new GameObject(id); c.SetActive(false); Plane(c, id); return c; } }; Plane(g, id); return made[path] = g; }
            return null;
        }

        [Serializable] class Numbers { public Vector3 boundsMin, boundsMax, driverSeat, fill, fillOut, plug, plugOut, valve, backSeat, doorPivot, wheelHub; public float wheelTilt; public Piece[] parts; } [Serializable] class Piece { public int part; }

        /// For films of people at real cars: their driver's door and steering wheel move too.
        public static bool Doors;

        /// What CarAssembler gives the real car out of its file: how big it is, where its driver sits, where it is filled, which parts can come off.
        static GameObject Dress(CarController c, string id)
        {
            string file = Application.dataPath + $"/Cars/Models/{CarSpecLibrary.ModelOf(id)}.json"; if (!System.IO.File.Exists(file)) return c.gameObject;
            var n = JsonUtility.FromJson<Numbers>(System.IO.File.ReadAllText(file)); var r = c.Rig; var was = r.bounds; r.bounds = new Bounds((n.boundsMin + n.boundsMax) * 0.5f, n.boundsMax - n.boundsMin);
            foreach (var b in c.GetComponentsInChildren<BoxCollider>(true)) { b.center = new Vector3(b.center.x, b.center.y, r.bounds.center.z + b.center.z * (r.bounds.size.z / was.size.z)); b.size = new Vector3(b.size.x * (r.bounds.size.x / was.size.x), b.size.y, b.size.z * (r.bounds.size.z / was.size.z)); }      // what it runs into ends where the car ends
            r.driverSeat = n.driverSeat; r.backSeat = n.backSeat;
            if (Doors && n.doorPivot != Vector3.zero)
            {
                Transform At(string name, Vector3 p, float tilt) { var t = new GameObject(name).transform; t.SetParent(r.body ? r.body : r.transform, false); t.position = r.transform.TransformPoint(p); t.localRotation = Quaternion.Euler(tilt, 0f, 0f); return t; }
                if (!r.door) r.door = At("Door", n.doorPivot, 0f); if (!r.steeringWheel) r.steeringWheel = At("SteeringWheel", n.wheelHub, n.wheelTilt);
            }
            r.fill = n.fill; r.fillOut = n.fillOut; r.plug = n.plug; r.plugOut = n.plugOut; r.valve = n.valve; if (n.parts != null) r.pieces = n.parts.Select(p => new CarPiece { part = (CarPart)p.part }).ToArray(); return c.gameObject;
        }

        /// A plane with its numbers, its feelers, its boxes, its folding wheels and its roof, without its picture: what PlaneBuilder makes of the same files.
        static void Plane(GameObject g, string id)
        {
            var i = PlaneInfo.Read(id); var j = g.AddComponent<Jet>(); if (!shapes.TryGetValue(id, out var points)) { points = Points(Application.dataPath + $"/Planes/Models/{id}.kmesh"); if (i.moves.Length > 0) points = points.Concat(Points(Application.dataPath + $"/Planes/Models/{id}_move.kmesh")).ToArray(); shapes[id] = points; }
            j.id = i.id; j.title = i.title; j.length = i.Length; j.wide = i.wide; j.numbers = i.Numbers(); j.tank = i.Tank(); j.port = i.port; j.portOut = i.portOut; j.feelers = i.Feelers(points); j.views = new Renderer[] { g.AddComponent<MeshRenderer>() };
            Transform Child(Transform under, string name) { var c = new GameObject(name); c.transform.SetParent(under, false); return c.transform; }
            j.eye = Child(g.transform, "Eye"); j.eye.localPosition = i.cockpit.There ? i.cockpit.eye : i.eye; if (i.cockpit.There) { var c = j.cockpit = Child(g.transform, "Cockpit").gameObject.AddComponent<JetCockpit>(); c.plan = i.cockpit; c.chair = Child(c.transform, "Chair"); c.chair.localPosition = i.roof.seat; c.stick = Child(c.transform, "Stick"); c.lever = Child(c.transform, "Lever"); c.Rest(); c.screens = c.gameObject.AddComponent<JetScreens>(); c.screens.cockpit = c; } j.nozzles = i.nozzles.Select(n => { var t = Child(g.transform, "Nozzle"); t.localPosition = n; return t; }).ToArray();
            if (i.lift.leaves.Length > 0) { var l = j.lift = Child(g.transform, "Lift").gameObject.AddComponent<JetLift>(); l.plan = i.lift; l.Joints(Child); l.Carry(j.nozzles[0]); }
            j.belly = i.Belly; if (i.moves.Length > 0) { var m = j.surfaces = Child(g.transform, "Surfaces").gameObject.AddComponent<JetSurfaces>(); m.parts = i.moves; m.Joints(Child); m.rest = Child(m.transform, "Rest").gameObject; m.moving.SetActive(false); }
            var gear = j.gear = Child(g.transform, "Gear").gameObject.AddComponent<JetGear>(); gear.time = i.foldTime; gear.standing = Child(gear.transform, "Standing").gameObject; gear.moving = Child(gear.transform, "Folding").gameObject;
            gear.parts = i.fold; foreach (var p in gear.parts) p.pivot = Child(gear.moving.transform, "Hinge"); gear.moving.SetActive(false);
            if (!shapes.TryGetValue(id + "_gear", out var wheels)) shapes[id + "_gear"] = wheels = Points(Application.dataPath + $"/Planes/Models/{id}_gear.kmesh");
            var solid = Child(g.transform, "Solid").gameObject; solid.layer = Layers.Prop; j.solids = i.Boxes(points, wheels).Select(b => { var c = solid.AddComponent<BoxCollider>(); c.center = b.center; c.size = b.size; return (Collider)c; }).ToArray();
            if (!i.Opens) return; var roof = j.roof = Child(g.transform, "Roof").gameObject.AddComponent<JetRoof>(); roof.roof = i.roof; roof.ladder = i.ladder; roof.lid = Child(roof.transform, "Lid"); roof.steps = i.ladder.slides.Select(_ => Child(roof.transform, "Steps")).ToArray(); if (i.ladder.There) roof.door = Child(roof.transform, "Door"); roof.Put(false, false);
        }
        static readonly Dictionary<string, Vector3[]> shapes = new Dictionary<string, Vector3[]>();

        /// The corners of the nearest shape in a file of KitMeshFile.
        static Vector3[] Points(string file)
        {
            using var r = new System.IO.BinaryReader(System.IO.File.OpenRead(file)); r.ReadInt32(); r.ReadInt32(); r.ReadInt32(); var p = new Vector3[r.ReadInt32()]; r.ReadInt32();
            for (int k = 0; k < p.Length; k++) p[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); return p;
        }
    }
}
namespace UnityEngine.TestTools { public class UnityTestAttribute : Attribute { } }
namespace NUnit.Framework
{
    public class TimeoutAttribute : Attribute { public TimeoutAttribute(int ms) { } }
    public static class StringAssert { public static void Contains(string part, string text, string note = null) => Assert.IsTrue(text != null && text.Contains(part), $"{note} \"{text}\" has no \"{part}\""); }
    public static class CollectionAssert
    { public static void AllItemsAreUnique(System.Collections.IEnumerable a) { var seen = new System.Collections.Generic.HashSet<object>(); foreach (var o in a) if (!seen.Add(o)) throw new AssertionException("twice: " + o); } public static void IsEmpty(System.Collections.IEnumerable a, string m = null) { var t = new System.Collections.Generic.List<string>(); foreach (var o in a) t.Add(o?.ToString()); if (t.Count > 0) throw new AssertionException((m == null ? "" : m + ": ") + string.Join("; ", t)); }
        public static void AreEqual(System.Collections.IEnumerable want, System.Collections.IEnumerable got, string note = "")
        {
            var a = new System.Collections.Generic.List<object>(); foreach (var x in want) a.Add(x);
            var b = new System.Collections.Generic.List<object>(); foreach (var x in got) b.Add(x);
            string line = "expected <" + string.Join(", ", a) + ">, got <" + string.Join(", ", b) + "> " + note;
            Assert.AreEqual(a.Count, b.Count, line);
            for (int i = 0; i < a.Count; i++) Assert.IsTrue(Equals(a[i], b[i]), line);
        }
    }
}
