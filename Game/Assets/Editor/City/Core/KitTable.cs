using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

/// Sizes and zones of the kit pieces, read from Assets/Kit/kit.json.
public class KitItem
{
    public string name, category = "";
    public float w = 4f, h = 4f, d = 4f, weight = 1f;
    public List<string> zones = new List<string>();
    public bool pole;
}

public class KitTable
{
    readonly Dictionary<string, KitItem> items = new Dictionary<string, KitItem>();
    public KitItem this[string n] => items.TryGetValue(n, out var i) ? i : null;
    public bool Has(string n) => items.ContainsKey(n);
    public IEnumerable<KitItem> All => items.Values;

    public static KitTable Load(string json)
    {
        var t = new KitTable();
        var root = MiniJson.Parse(json) as Dictionary<string, object>;
        foreach (var o in (List<object>)root["items"])
        {
            var d = (Dictionary<string, object>)o;
            var size = (List<object>)d["size"];
            var i = new KitItem { name = (string)d["name"], w = F(size[0]), h = F(size[1]), d = F(size[2]) };
            if (d.TryGetValue("category", out var c)) i.category = c as string;
            if (d.TryGetValue("weight", out var w)) i.weight = F(w);
            if (d.TryGetValue("pivot", out var p)) i.pole = (p as string) == "pole";
            if (d.TryGetValue("zones", out var z) && z is List<object> l) foreach (var s in l) i.zones.Add(s as string);
            t.items[i.name] = i;
        }
        // paint variants are called name_b, name_c, name_d
        foreach (var i in t.items.Values)
        {
            int n = i.name.Length;
            string stem = n > 2 && i.name[n - 2] == '_' && i.name[n - 1] >= 'b' && i.name[n - 1] <= 'h' && t.items.ContainsKey(i.name.Substring(0, n - 2)) ? i.name.Substring(0, n - 2) : i.name;
            if (!t.variants.TryGetValue(stem, out var l)) t.variants[stem] = l = new List<string>();
            l.Add(i.name);
        }
        return t;
    }
    readonly Dictionary<string, List<string>> variants = new Dictionary<string, List<string>>();

    /// One of the paint variants of a piece; neighbours get different ones.
    public string Variant(string name, int number) => variants.TryGetValue(name, out var l) && l.Count > 1 ? l[(int)((uint)number % (uint)l.Count)] : name;
    /// Weight of a piece with all its variants.
    public float Weight(string name) { float w = 0f; if (variants.TryGetValue(name, out var l)) foreach (var n in l) w += items[n].weight; return w; }
    static float F(object o) => (float)(double)o;
}

/// Just enough JSON reading for kit.json (works inside and outside Unity).
public static class MiniJson
{
    public static object Parse(string s) { int i = 0; return Value(s, ref i); }
    static void Skip(string s, ref int i) { while (i < s.Length && char.IsWhiteSpace(s[i])) i++; }
    static object Value(string s, ref int i)
    {
        Skip(s, ref i);
        char c = s[i];
        if (c == '{')
        {
            var d = new Dictionary<string, object>(); i++;
            while (true)
            {
                Skip(s, ref i); if (s[i] == '}') { i++; return d; }
                string k = Str(s, ref i); Skip(s, ref i); i++;       // ':'
                d[k] = Value(s, ref i); Skip(s, ref i);
                if (s[i] == ',') i++;
            }
        }
        if (c == '[')
        {
            var l = new List<object>(); i++;
            while (true) { Skip(s, ref i); if (s[i] == ']') { i++; return l; } l.Add(Value(s, ref i)); Skip(s, ref i); if (s[i] == ',') i++; }
        }
        if (c == '"') return Str(s, ref i);
        int j = i; while (i < s.Length && ",]} \t\r\n".IndexOf(s[i]) < 0) i++;
        string w = s.Substring(j, i - j);
        if (w == "true") return true; if (w == "false") return false; if (w == "null") return null;
        return double.Parse(w, CultureInfo.InvariantCulture);
    }
    static string Str(string s, ref int i)
    {
        var b = new StringBuilder(); i++;
        while (s[i] != '"')
        {
            if (s[i] == '\\') { i++; char c = s[i]; if (c == 'u') { b.Append((char)int.Parse(s.Substring(i + 1, 4), NumberStyles.HexNumber)); i += 4; } else b.Append(c == 'n' ? '\n' : c == 't' ? '\t' : c); }
            else b.Append(s[i]);
            i++;
        }
        i++; return b.ToString();
    }
}
