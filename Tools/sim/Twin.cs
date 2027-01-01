// Copies of things that stand in the scene, as Object.Instantiate makes them: the whole tree with all scripts. What Unity saves of a
// script (public fields and [SerializeField]) is copied, references inside the tree point into the copy, and Awake comes last.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    static class Twin
    {
        const BindingFlags All = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

        public static T Of<T>(T o, Transform parent, Vector3? at, Quaternion? q) where T : Object
        {
            var from = o is GameObject g ? g : ((Component)(Object)o).gameObject;
            var map = new Dictionary<Object, Object>();
            var made = Tree(from, null, map); made.name = from.name + "(Clone)";
            foreach (var pair in map) if (pair.Key is Component a && a is not Transform) Fill(a, (Component)pair.Value, map);
            if (parent) made.transform.SetParent(parent, false);
            if (at is Vector3 p) made.transform.position = p;
            if (q is Quaternion r) made.transform.rotation = r;
            Play.Refresh(made);
            return (T)map[o];
        }

        static GameObject Tree(GameObject from, Transform parent, Dictionary<Object, Object> map)
        {
            var g = from.transform is RectTransform ? new GameObject(from.name, typeof(RectTransform)) : new GameObject(from.name);
            g.SetActive(from.activeSelf); g.layer = from.layer; g.tag = from.tag; map[from] = g; map[from.transform] = g.transform;
            if (parent is object) g.transform.SetParent(parent, false);
            g.transform.SetLocalPositionAndRotation(from.transform.localPosition, from.transform.localRotation); g.transform.localScale = from.transform.localScale;
            if (from.transform is RectTransform a && g.transform is RectTransform b) { b.anchorMin = a.anchorMin; b.anchorMax = a.anchorMax; b.pivot = a.pivot; b.sizeDelta = a.sizeDelta; b.anchoredPosition = a.anchoredPosition; }
            foreach (var c in from.parts)
            {
                if (c is Transform) continue;
                var n = (Component)Activator.CreateInstance(c.GetType()); n.gameObject = g; g.parts.Add(n); map[c] = n;
                if (n is MonoBehaviour m) Play.Born(m);
            }
            foreach (var t in from.transform.Children.ToArray()) Tree(t.gameObject, g.transform, map);
            return g;
        }

        /// Unity's own parts are copied completely, of the game's scripts only what Unity would save.
        static void Fill(Component from, Component to, Dictionary<Object, Object> map)
        {
            for (var t = from.GetType(); t != typeof(Component) && t != typeof(MonoBehaviour) && t != null; t = t.BaseType)
            {
                bool own = t.Namespace != null && t.Namespace.StartsWith("UnityEngine");
                foreach (var f in t.GetFields(All))
                {
                    if (f.IsLiteral || f.IsInitOnly) continue;
                    if (!own && (f.IsPublic ? f.IsDefined(typeof(NonSerializedAttribute), false) : !f.IsDefined(typeof(SerializeField), false))) continue;
                    if (typeof(Delegate).IsAssignableFrom(f.FieldType)) continue;
                    f.SetValue(to, Value(f.GetValue(from), map));
                }
            }
        }

        static object Value(object v, Dictionary<Object, Object> map)
        {
            switch (v)
            {
                case null: return null;
                case Object o: return map.TryGetValue(o, out var n) ? n : o;
                case string: return v;
                case Array a when a.Rank == 1: { var b = (Array)a.Clone(); for (int i = 0; i < b.Length; i++) b.SetValue(Value(a.GetValue(i), map), i); return b; }
                case IList l when v.GetType().IsGenericType: { var b = (IList)Activator.CreateInstance(v.GetType()); foreach (var x in l) b.Add(Value(x, map)); return b; }
            }
            var t = v.GetType();
            if (t.IsPrimitive || t.IsEnum || t.Namespace != null && t.Namespace.StartsWith("UnityEngine") || !t.IsDefined(typeof(SerializableAttribute), false)) return v;
            var c = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(v, null);
            foreach (var f in t.GetFields(BindingFlags.Instance | BindingFlags.Public)) if (!f.IsInitOnly && !f.IsLiteral) f.SetValue(c, Value(f.GetValue(v), map));
            return c;
        }
    }
}
