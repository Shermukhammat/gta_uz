using System.Collections.Generic;
using UnityEngine;

/// The shortest way along the lanes from one place to another, in driving direction. Used by the police.
public class LaneRoute
{
    readonly RoadNetwork net;
    readonly float[] cost; readonly int[] from; readonly int[] seen;
    readonly List<(float cost, int lane)> heap = new List<(float, int)>(256);
    int round;

    public LaneRoute(RoadNetwork net)
    {
        this.net = net; net.Prepare();
        cost = new float[net.lanes.Length]; from = new int[net.lanes.Length]; seen = new int[net.lanes.Length];
    }

    /// Fills way with lanes from start to goal, both included. Returns the metres driven, or -1 when there is no way.
    public float Find(int start, float startS, int goal, float goalS, List<int> way)
    {
        way.Clear();
        if (start < 0 || goal < 0) return -1f;
        if (start == goal && goalS >= startS) { way.Add(start); return goalS - startS; }
        round++; heap.Clear();
        // The start lane is left at once, so that a goal behind the car on the same lane is reached by going around.
        foreach (int n in net.lanes[start].next) Reach(n, start, net.lanes[start].length - startS);
        while (heap.Count > 0)
        {
            var (c, l) = Pop();
            if (c > cost[l] + 0.001f) continue;
            if (l == goal)
            {
                for (int k = l, i = 0; i < 4000; i++) { way.Add(k); if (from[k] == start) break; k = from[k]; }
                way.Add(start); way.Reverse();
                return c + goalS;
            }
            foreach (int n in net.lanes[l].next) Reach(n, l, c + net.lanes[l].length);
        }
        return -1f;
    }

    void Reach(int lane, int by, float c)
    {
        if (lane < 0 || lane >= cost.Length || (seen[lane] == round && cost[lane] <= c)) return;
        seen[lane] = round; cost[lane] = c; from[lane] = by;
        heap.Add((c, lane));
        for (int i = heap.Count - 1; i > 0;)
        {
            int up = (i - 1) / 2;
            if (heap[up].cost <= heap[i].cost) break;
            (heap[up], heap[i]) = (heap[i], heap[up]); i = up;
        }
    }

    (float, int) Pop()
    {
        var top = heap[0]; int last = heap.Count - 1;
        heap[0] = heap[last]; heap.RemoveAt(last);
        for (int i = 0; ;)
        {
            int a = i * 2 + 1, b = a + 1, least = i;
            if (a < heap.Count && heap[a].cost < heap[least].cost) least = a;
            if (b < heap.Count && heap[b].cost < heap[least].cost) least = b;
            if (least == i) return top;
            (heap[least], heap[i]) = (heap[i], heap[least]); i = least;
        }
    }
}
