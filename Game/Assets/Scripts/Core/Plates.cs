using System.Collections.Generic;
using UnityEngine;

/// Number plates. Every car in the city has its own number, kept without spaces: 01A274KB belongs to a person (region, letter,
/// three figures, two letters), 01482RAA to a company (region, three figures, three letters).
public static class Plates
{
    /// Letters a new number is made of. I and O are left out, they look like 1 and 0. A player may choose them.
    const string Letters = "ABCDEFGHJKLMNPQRSTUVXYZ", Signs = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ";
    /// Regions outside the city of Tashkent (01) and the villages around it (10).
    static readonly int[] Far = { 20, 25, 30, 40, 50, 60, 70, 75, 80, 85, 90, 95 };
    static readonly HashSet<string> taken = new HashSet<string>();
    /// Numbers of the player's cars, also of those that are not in the world right now.
    static readonly HashSet<string> held = new HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { taken.Clear(); held.Clear(); }

    /// A number that no other car has now. Give it back with Free.
    public static string New()
    {
        for (int i = 0; ; i++)
        {
            float r = Random.value;
            string n = (r < 0.80f ? 1 : r < 0.91f ? 10 : Far[Random.Range(0, Far.Length)]).ToString("00"), figures = Random.Range(1, 1000).ToString("000");
            n += Random.value < 0.88f ? Letter() + figures + Letter() + Letter() : figures + Letter() + Letter() + Letter();
            if (!held.Contains(n) && taken.Add(n) || i > 200) return n;
        }
    }

    static string Letter() => Letters[Random.Range(0, Letters.Length)].ToString();

    /// false: another car has it already.
    public static bool Take(string number) => Valid(number) && taken.Add(number);
    public static void Free(string number) { if (number != null) taken.Remove(number); }
    public static bool Taken(string number) => number != null && (taken.Contains(number) || held.Contains(number));
    /// A car of the player has this number until LetGo, whoever frees it on the street.
    public static void Hold(string number) { if (Valid(number)) held.Add(number); }
    public static void LetGo(string number) { if (number == null) return; held.Remove(number); taken.Remove(number); }
    public static bool Owned(string number) => number != null && held.Contains(number);

    /// What a number of one's own choice costs, so'm. 777, 005 or 300 with three equal letters is the dearest.
    public static int Price(string n)
    {
        if (!Valid(n)) return 0;
        bool firm = Figure(n[2]);
        string f = n.Substring(firm ? 2 : 3, 3), l = firm ? n.Substring(5) : n[2] + n.Substring(6);
        int nice = f[0] == f[1] && f[1] == f[2] ? 4 : f.StartsWith("00") || f.EndsWith("00") ? 3 : f[0] == f[2] ? 2 : f[0] == f[1] || f[1] == f[2] ? 1 : 0;
        if (l[0] == l[1] && l[1] == l[2]) nice += 2;
        return 1000000 + 500000 * Mathf.Min(nice, 4);
    }

    /// What somebody typed, as a number: big letters, no spaces. Not checked, see Valid.
    public static string Clean(string typed)
    {
        var b = new System.Text.StringBuilder(8);
        foreach (char c in typed ?? "") { char u = char.ToUpperInvariant(c); if (Signs.IndexOf(u) >= 0) b.Append(u); }
        return b.ToString();
    }

    public static bool Valid(string n)
    {
        if (n == null || n.Length != 8 || !Figure(n[0]) || !Figure(n[1]) || (n[0] == '0' && n[1] == '0')) return false;
        bool firm = Figure(n[2]);
        for (int i = 2; i < 8; i++) if (Figure(n[i]) != (firm ? i < 5 : i > 2 && i < 6) || Signs.IndexOf(n[i]) < 0) return false;
        return true;
    }

    static bool Figure(char c) => c >= '0' && c <= '9';

    /// 01 A 274 KB
    public static string Pretty(string n) => !Valid(n) ? n : Figure(n[2]) ? $"{n.Substring(0, 2)} {n.Substring(2, 3)} {n.Substring(5)}" : $"{n.Substring(0, 2)} {n[2]} {n.Substring(3, 3)} {n.Substring(6)}";

    /// What UZCarPlate.hlsl reads: eight signs in pairs, first + 64 * second, w below 0 for a company. Not valid: an empty plate.
    public static Vector4 Code(string n)
    {
        if (!Valid(n)) return new Vector4(36 + 64 * 36, 36 + 64 * 36, 36 + 64 * 36, 36 + 64 * 36);
        float Pair(int i) => Signs.IndexOf(n[i]) + 64 * Signs.IndexOf(n[i + 1]);
        return new Vector4(Pair(0), Pair(2), Pair(4), Figure(n[2]) ? -Pair(6) : Pair(6));
    }
}
