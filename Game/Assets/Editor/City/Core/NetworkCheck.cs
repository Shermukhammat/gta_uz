using System.Collections.Generic;
using UnityEngine;

/// Rules every road network must meet. Used by the builder and by the tests. Returns problems as text.
public static class NetworkCheck
{
    public static List<string> Run(RoadNetwork net)
    {
        var bad = new List<string>();
        var into = new int[net.lanes.Length];
        for (int i = 0; i < net.lanes.Length; i++)
        {
            var l = net.lanes[i];
            l.Prepare();
            if (l.id != i) bad.Add($"lane {i} has id {l.id}");
            if (l.points.Length < 2 || l.length < 1f) { bad.Add($"lane {i} ({l.street}) is only {l.length:F2} m long"); continue; }
            if (l.next.Length == 0) bad.Add($"lane {i} ({l.street}) ends nowhere at {l.points[l.points.Length - 1]}");
            foreach (int nx in l.next)
            {
                into[nx]++;
                float gap = Vector3.Distance(l.points[l.points.Length - 1], net.lanes[nx].points[0]);
                if (gap > 0.05f) bad.Add($"lane {i} to {nx} ({l.street}): gap {gap:F2} m");
                if (net.lanes[nx].points.Length < 2) continue;
                Vector3 d0 = (l.points[l.points.Length - 1] - l.points[l.points.Length - 2]).normalized, d1 = (net.lanes[nx].points[1] - net.lanes[nx].points[0]).normalized;
                if (Vector3.Dot(d0, d1) < 0.94f) bad.Add($"lane {i} to {nx} ({l.street}): kink {Mathf.Acos(Mathf.Clamp(Vector3.Dot(d0, d1), -1f, 1f)) * Mathf.Rad2Deg:F0} deg at {net.lanes[nx].points[0]}");
            }
            for (int k = 1; k + 1 < l.points.Length; k++)
            {
                Vector3 a = l.points[k] - l.points[k - 1], b = l.points[k + 1] - l.points[k];
                if (Vector3.Dot(a.normalized, b.normalized) < 0.85f) bad.Add($"lane {i} ({l.street}) turns sharply at {l.points[k]}");
                if (a.magnitude > 10.5f) bad.Add($"lane {i} ({l.street}) has points {a.magnitude:F1} m apart");
            }
            if (l.left >= 0 && net.lanes[l.left].right != i) bad.Add($"lane {i}: left neighbour does not point back");
            if (l.right >= 0 && net.lanes[l.right].left != i) bad.Add($"lane {i}: right neighbour does not point back");
        }
        for (int i = 0; i < into.Length; i++) if (into[i] == 0 && net.lanes[i].left < 0 && net.lanes[i].right < 0) bad.Add($"lane {i} ({net.lanes[i].street}) can never be reached");

        foreach (var j in net.junctions)
        {
            var used = new HashSet<int>(); var walks = new HashSet<int>();
            foreach (var l in net.lanes) if (l.junction == j.id && l.group >= 0) used.Add(l.group);
            foreach (var c in net.crosswalks) if (c.junction == j.id && c.walkGroup >= 0) walks.Add(c.walkGroup);
            if (used.Count == 0 && j.phases.Length > 0) bad.Add($"junction {j.id} has phases but no groups");
            if (used.Count > 0 && j.phases.Length < 2) bad.Add($"junction {j.id} has {j.phases.Length} phases");
            foreach (int gr in used) { bool ok = false; foreach (var p in j.phases) if (System.Array.IndexOf(p.green, gr) >= 0) ok = true; if (!ok) bad.Add($"junction {j.id}: group {gr} never gets green"); }
            foreach (int gr in walks) { bool ok = false; foreach (var p in j.phases) if (System.Array.IndexOf(p.walk, gr) >= 0) ok = true; if (!ok) bad.Add($"junction {j.id}: walk group {gr} never gets green"); }
            // crossing paths must not be green together
            var con = new List<RoadNetwork.Lane>();
            foreach (var l in net.lanes) if (l.junction == j.id) con.Add(l);
            foreach (var p in j.phases)
                for (int x = 0; x < con.Count; x++)
                    for (int y = x + 1; y < con.Count; y++)
                    {
                        if (System.Array.IndexOf(p.green, con[x].group) < 0 || System.Array.IndexOf(p.green, con[y].group) < 0) continue;
                        if ((con[x].points[0] - con[y].points[0]).magnitude < 13f) continue;      // same approach
                        if (NetworkBuilder.Close(con[x].points, con[y].points, 1.9f)) bad.Add($"junction {j.id}: lanes {con[x].id} and {con[y].id} cross on green");
                    }
        }

        // pavements: everything connected, links both ways
        for (int i = 0; i < net.walk.Length; i++)
        {
            if (net.walk[i].links.Length == 0) bad.Add($"walk node {i} is alone at {net.walk[i].pos}");
            foreach (int k in net.walk[i].links) if (System.Array.IndexOf(net.walk[k].links, i) < 0) bad.Add($"walk link {i} to {k} is one way");
        }
        if (net.walk.Length > 0)
        {
            var seen = new bool[net.walk.Length]; var todo = new Stack<int>(); int parts = 0, biggest = 0;
            var cross = new Dictionary<int, List<int>>();
            foreach (var c in net.crosswalks) { Add(cross, c.a, c.b); Add(cross, c.b, c.a); }
            for (int i = 0; i < seen.Length; i++)
            {
                if (seen[i]) continue;
                parts++; int size = 0; todo.Push(i); seen[i] = true;
                while (todo.Count > 0)
                {
                    int k = todo.Pop(); size++;
                    foreach (int m in net.walk[k].links) if (!seen[m]) { seen[m] = true; todo.Push(m); }
                    if (cross.TryGetValue(k, out var l2)) foreach (int m in l2) if (!seen[m]) { seen[m] = true; todo.Push(m); }
                }
                biggest = Mathf.Max(biggest, size);
            }
            if (biggest < net.walk.Length * 0.9f) bad.Add($"pavements fall apart into {parts} parts, biggest {biggest} of {net.walk.Length}");
        }

        // can every lane be reached from the spawn street?
        if (net.lanes.Length > 0)
        {
            int start = net.NearestLane(net.playerSpawn, 6f, out _);
            if (start < 0) bad.Add($"spawn {net.playerSpawn} is not on a road");
            else
            {
                var seen = new bool[net.lanes.Length]; var todo = new Stack<int>(); todo.Push(start); seen[start] = true;
                while (todo.Count > 0)
                {
                    var l = net.lanes[todo.Pop()];
                    foreach (int k in l.next) if (!seen[k]) { seen[k] = true; todo.Push(k); }
                    if (l.left >= 0 && !seen[l.left]) { seen[l.left] = true; todo.Push(l.left); }
                    if (l.right >= 0 && !seen[l.right]) { seen[l.right] = true; todo.Push(l.right); }
                }
                int lost = 0, ex = -1;
                for (int i = 0; i < seen.Length; i++) if (!seen[i]) { lost++; ex = i; }
                if (lost > 0) bad.Add($"{lost} lanes cannot be reached from the spawn, for example {ex} ({net.lanes[ex].street})");
            }
        }
        return bad;
    }

    static void Add(Dictionary<int, List<int>> d, int k, int v) { if (!d.TryGetValue(k, out var l)) d[k] = l = new List<int>(); l.Add(v); }
}
