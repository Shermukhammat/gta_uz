using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;

namespace UnityEngine
{
    /// Unity's JsonUtility: public fields of [Serializable] classes, arrays, lists, vectors and colours. Like in Unity an empty reference is
    /// written as a new object, an empty text as "" and an empty array as []. A field that the text does not have is 0 or empty after reading,
    /// whatever its initializer says (that is what Unity's manual promises, so nothing may rely on more).
    public static class JsonUtility
    {
        static IEnumerable<FieldInfo> Fields(Type t) => t.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
            .Where(f => !f.IsInitOnly && !f.IsNotSerialized && (f.IsPublic || f.IsDefined(typeof(SerializeField), false)) && Known(f.FieldType));

        static Type Item(Type t) => t.IsArray ? t.GetElementType() : t.IsGenericType && t.GetGenericTypeDefinition() == typeof(List<>) ? t.GetGenericArguments()[0] : null;
        static bool Plain(Type t) => t.IsPrimitive || t.IsEnum || t == typeof(string);
        static bool Known(Type t) => Plain(t) || (Item(t) is Type i ? Item(i) == null && Known(i) : t.Namespace == "UnityEngine" && t.IsValueType || t.IsDefined(typeof(SerializableAttribute), false));

        public static string ToJson(object o, bool pretty = false) { var b = new StringBuilder(); if (o != null) Write(b, o, o.GetType(), 0); return b.ToString(); }

        static void Write(StringBuilder b, object o, Type t, int deep)
        {
            if (deep > 10) throw new Exception("JsonUtility: deeper than Unity goes");
            if (t == typeof(string)) { b.Append(JsonSerializer.Serialize((string)o ?? "")); return; }
            if (t == typeof(bool)) { b.Append((bool)o ? "true" : "false"); return; }
            if (t.IsEnum) { b.Append(Convert.ToInt64(o).ToString(CultureInfo.InvariantCulture)); return; }
            if (t.IsPrimitive) { b.Append(((IFormattable)o).ToString(t == typeof(float) ? "G9" : null, CultureInfo.InvariantCulture)); return; }
            if (Item(t) is Type i)
            {
                b.Append('['); bool first = true;
                if (o != null) foreach (var x in (IEnumerable)o) { if (!first) b.Append(','); first = false; Write(b, x, i, deep + 1); }
                b.Append(']'); return;
            }
            o = o ?? Activator.CreateInstance(t);
            b.Append('{'); bool one = true;
            foreach (var f in Fields(t)) { if (!one) b.Append(','); one = false; b.Append('"').Append(f.Name).Append("\":"); Write(b, f.GetValue(o), f.FieldType, deep + 1); }
            b.Append('}');
        }

        public static T FromJson<T>(string text) { if (string.IsNullOrEmpty(text)) return default; using (var d = JsonDocument.Parse(text)) return (T)Read(d.RootElement, typeof(T)); }

        /// Changes only what the text has.
        public static void FromJsonOverwrite(string text, object o) { using (var d = JsonDocument.Parse(text)) foreach (var f in Fields(o.GetType())) if (d.RootElement.TryGetProperty(f.Name, out var v)) f.SetValue(o, Read(v, f.FieldType)); }

        static object Read(JsonElement e, Type t)
        {
            if (t == typeof(string)) return e.ValueKind == JsonValueKind.String ? e.GetString() : "";
            if (t == typeof(bool)) return e.ValueKind == JsonValueKind.True;
            if (t.IsEnum) return Enum.ToObject(t, e.GetInt64());
            if (t.IsPrimitive) return Convert.ChangeType(double.Parse(e.GetRawText(), CultureInfo.InvariantCulture), t, CultureInfo.InvariantCulture);
            if (Item(t) is Type i)
            {
                var all = e.EnumerateArray().Select(x => Read(x, i)).ToArray();
                if (t.IsArray) { var a = Array.CreateInstance(i, all.Length); for (int k = 0; k < all.Length; k++) a.SetValue(all[k], k); return a; }
                var l = (IList)Activator.CreateInstance(t); foreach (var x in all) l.Add(x); return l;
            }
            object o = System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(t);
            foreach (var f in Fields(t))
                if (e.TryGetProperty(f.Name, out var v)) f.SetValue(o, Read(v, f.FieldType));
                else if (f.FieldType == typeof(string)) f.SetValue(o, "");
                else if (Item(f.FieldType) is Type k) f.SetValue(o, f.FieldType.IsArray ? Array.CreateInstance(k, 0) : Activator.CreateInstance(f.FieldType));
                else if (!f.FieldType.IsValueType) f.SetValue(o, Read(JsonDocument.Parse("{}").RootElement, f.FieldType));
            return o;
        }
    }
}
