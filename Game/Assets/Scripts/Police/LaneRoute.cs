using System.Collections.Generic;
using UnityEngine;

/// The shortest way along the lanes from one place to another, in driving direction. Used by the police.
/// Before a junction a car may change to a lane beside its own: without that, a third of all places could not be reached.
public class LaneRoute
{
    readonly RoadNetwork net;
    readonly float[] cost; readonly int[] from; readonly int[] seen;
    readonly List<(float cost, int lane)> heap = new List<(float, int)>(256);
    int round;
    const float Change = 6f;                 // metres that each lane to the side counts: nobody weaves without a reason
    /// Metres of street that a change of lanes needs. 0 = it goes anywhere: the police cut across. Who keeps to the rules of the traffic rather makes a detour.
    public float room;
    const float Detour = 1500f;

    public LaneRoute(RoadNetwork net)
    {
        this.net = net; net.Prepare();
        cost = new float[net.lanes.Length]; from = new int[net.lanes.Length]; seen = new int[net.lanes.Length];
    }

    /// Fills way with lanes from start to goal, both included; each one follows the lane before it or a lane beside that one.
    /// When the goal lies on a lane beside the start and far enough ahead for a driver who keeps to the rules, the way is only the goal's lane.
    /// Returns the metres driven, or -1 when there is no way.
    public float Find(int start, float startS, int goal, float goalS, List<int> way)
    {
        way.Clear();
        if (start < 0 || goal < 0) return -1f;
        if (start == goal && goalS >= startS) { way.Add(start); return goalS - startS; }
        if (room > 0f && net.SideBySide(start, goal))
        {
            net.lanes[start].Sample(startS, out var here, out _); net.lanes[goal].Project(here, out float beside);
            int k = 1; for (int side = 0; side < 2; side++) { int m = start, n = 0; while (m >= 0 && m != goal && n < 8) { m = side == 0 ? net.lanes[m].left : net.lanes[m].right; n++; } if (m == goal) k = n; }
            if (goalS - beside >= room * k + 20f) { way.Add(goal); return goalS - beside + k * Change; }
        }
        round++; heap.Clear();
        // The start lane is left at once, so that a goal behind the car on the same lane is reached by going around.
        Onwards(start, net.lanes[start].length - startS, net.lanes[start].length - startS);
        while (heap.Count > 0)
        {
            var (c, l) = Pop();
            if (c > cost[l] + 0.001f) continue;
            if (l == goal || net.SideBySide(l, goal))
            {
                for (int k = l, i = 0; i < 4000; i++) { way.Add(k == l ? goal : k); if (from[k] == start) break; k = from[k]; }
                way.Add(start); way.Reverse();
                return c + goalS;
            }
            Onwards(l, c + net.lanes[l].length, net.lanes[l].length);
        }
        return -1f;
    }

    /// Everywhere a car can go at the end of this lane, also from the lanes beside it.
    void Onwards(int lane, float c, float metres)
    {
        foreach (int n in net.lanes[lane].next) Reach(n, lane, c);
        int k = 1;
        for (int m = net.lanes[lane].left; m >= 0 && k < 7; m = net.lanes[m].left, k++) foreach (int n in net.lanes[m].next) Reach(n, lane, c + Aside(k, metres));
        k = 1;
        for (int m = net.lanes[lane].right; m >= 0 && k < 7; m = net.lanes[m].right, k++) foreach (int n in net.lanes[m].next) Reach(n, lane, c + Aside(k, metres));
    }

    /// What it costs to move over k lanes on so many metres of street.
    float Aside(int k, float metres) => k * Change + (room > 0f && metres < room * k + 20f ? Detour : 0f);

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
