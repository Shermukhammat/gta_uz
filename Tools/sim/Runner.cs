// Finds the tests by their NUnit attributes and runs them: sim [filter ...] [-part i/n] [-v]
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

static class Runner
{
    static int Main(string[] a)
    {
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Threading.Thread.CurrentThread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
        if (a.Length > 0 && a[0] == "measure") return Measure.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "look") return Look.Run(a.Skip(1).ToArray());
        if (a.Length > 0 && a[0] == "lamps") return Look.Lamps(a[1]);
        if (a.Length > 1 && a[0] == "film") return Film.Run(a.Skip(1).ToArray());
        if (a.Length > 1 && a[0] == "fill") return FillFilm.Run(a.Skip(1).ToArray());
        if (a.Length > 1 && a[0] == "climb") return ClimbFilm.Run(a.Skip(1).ToArray());
        if (a.Length > 2 && a[0] == "ui") return ScreenPages.Run(a.Skip(1).ToArray());
        int part = 0, parts = 1; bool loud = false; var filter = new List<string>();
        for (int i = 0; i < a.Length; i++) if (a[i] == "-part") { var p = a[++i].Split('/'); part = int.Parse(p[0]); parts = int.Parse(p[1]); } else if (a[i] == "-v") loud = true; else filter.Add(a[i]);
        int n = 0, good = 0, bad = 0, off = 0;
        foreach (var t in typeof(Runner).Assembly.GetTypes().OrderBy(t => t.Name))
        {
            bool begun = false;
            foreach (var m in t.GetMethods().Where(m => m.GetCustomAttribute<TestAttribute>() != null || m.GetCustomAttributes<TestCaseAttribute>().Any() || m.GetCustomAttribute<UnityEngine.TestTools.UnityTestAttribute>() != null))
                foreach (var args in Cases(t, m))
                {
                    string name = $"{t.Name}.{m.Name}({string.Join(",", args)})";
                    if (filter.Count > 0 && !filter.Any(f => name.Contains(f, StringComparison.OrdinalIgnoreCase))) continue;
                    if (n++ % parts != part) continue;
                    UnityEngine.Debug.lines.Clear(); string why = null; var clock = System.Diagnostics.Stopwatch.StartNew(); object o = Activator.CreateInstance(t);
                    bool play = typeof(System.Collections.IEnumerator).IsAssignableFrom(m.ReturnType);
                    if (!begun) { begun = true; Call<OneTimeSetUpAttribute>(t, o); }              // such tests keep what they need in static fields
                    try { if (play) UnityEngine.Play.Enter(); Call<SetUpAttribute>(t, o); var r = m.Invoke(o, args); if (play) try { UnityEngine.Play.Run((System.Collections.IEnumerator)r); } catch (Exception e) { throw new TargetInvocationException(e); } }
                    catch (TargetInvocationException e) when (e.InnerException is IgnoreException) { off++; good--; }
                    catch (TargetInvocationException e) { why = e.InnerException is AssertionException x ? x.Message : e.InnerException.ToString(); }
                    finally { try { Call<TearDownAttribute>(t, o); } catch { } if (play) UnityEngine.Play.Leave(); }
                    if (why == null) good++; else { bad++; Console.WriteLine($"FAILED {name}: {why}"); }
                    if (loud) Console.WriteLine($"{(why == null ? "ok" : "FAILED")} {name} {clock.ElapsedMilliseconds} ms");
                    foreach (var l in UnityEngine.Debug.lines) if (loud || l.StartsWith("error") || l.StartsWith("exception")) Console.WriteLine("  " + l);
                }
            if (begun) Call<OneTimeTearDownAttribute>(t, Activator.CreateInstance(t));
        }
        Console.WriteLine($"tests {n / parts}: passed {good}, failed {bad}, skipped {off}");
        return bad > 0 ? 1 : 0;
    }

    static void Call<T>(Type t, object o) where T : Attribute { foreach (var m in t.GetMethods().Where(m => m.GetCustomAttribute<T>() != null)) m.Invoke(o, null); }

    static IEnumerable<object[]> Cases(Type t, MethodInfo m)
    {
        var fixedOnes = m.GetCustomAttributes<TestCaseAttribute>().Select(c => c.args).ToArray(); if (fixedOnes.Length > 0) return fixedOnes;
        IEnumerable<object[]> all = new[] { new object[0] };
        foreach (var p in m.GetParameters())
        {
            object[] v; var s = p.GetCustomAttribute<ValueSourceAttribute>();
            if (s != null) { var from = s.type ?? t; const BindingFlags any = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic; var f = from.GetField(s.name, any); var q = from.GetProperty(s.name, any); v = ((System.Collections.IEnumerable)(f != null ? f.GetValue(null) : q != null ? q.GetValue(null) : from.GetMethod(s.name, any).Invoke(null, null))).Cast<object>().ToArray(); }
            else v = p.GetCustomAttribute<ValuesAttribute>()?.values ?? new object[] { p.ParameterType == typeof(bool) ? false : (object)null };
            if (v.Length == 0) v = p.ParameterType.IsEnum ? Enum.GetValues(p.ParameterType).Cast<object>().ToArray() : new object[] { false, true };      // [Values] alone: every value there is
            all = all.SelectMany(x => v.Select(y => x.Append(y is IConvertible && !p.ParameterType.IsEnum ? Convert.ChangeType(y, p.ParameterType) : y).ToArray())).ToArray();
        }
        return all;
    }
}
