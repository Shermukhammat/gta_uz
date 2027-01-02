using System.Collections.Generic;
using UnityEngine;

/// The way of somebody on foot between things he cannot walk through: a car, pumps, pillars. Seen from above (x and z), heights do not matter.
public static class WalkWay
{
    /// One thing in the way, a box that may be turned.
    public struct Block
    {
        public Vector2 at, along; public float wide, half;                 // middle; the way its length points (1 long); half width and half length
        public Block(Vector3 middle, float yaw, float halfWide, float halfLong)
        {
            at = new Vector2(middle.x, middle.z); wide = halfWide; half = halfLong;
            along = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
        }
        /// A point seen from it: x to its right, y along it.
        public Vector2 In(Vector2 p) { p -= at; return new Vector2(p.x * along.y - p.y * along.x, p.x * along.x + p.y * along.y); }
        public Vector2 Out(Vector2 q) => at + new Vector2(q.x * along.y + q.y * along.x, q.y * along.y - q.x * along.x);
        /// Metres to its side, below 0 = inside.
        public float Away(Vector2 p) { var q = In(p); return Mathf.Max(Mathf.Abs(q.x) - wide, Mathf.Abs(q.y) - half); }
    }

    static readonly List<Vector2> places = new List<Vector2>(40);
    static readonly List<float> rooms = new List<float>(12), cost = new List<float>(40);
    static readonly List<int> before = new List<int>(40);
    static readonly List<bool> done = new List<bool>(40);

    /// Fills way with the corners to walk round and the goal. false = there is no way with so much room beside him, way is the straight line then.
    public static bool Find(Vector2 from, Vector2 to, List<Block> blocks, float room, List<Vector2> way)
    {
        way.Clear(); places.Clear(); rooms.Clear(); cost.Clear(); before.Clear(); done.Clear();
        // Who stands closer to something already may walk along it as close as that.
        foreach (var b in blocks) rooms.Add(Mathf.Min(room, Mathf.Min(b.Away(from), b.Away(to)) - 0.02f));
        if (Free(from, to, blocks)) { way.Add(to); return true; }
        places.Add(from); places.Add(to);
        for (int i = 0; i < blocks.Count; i++)
        {
            float x = Mathf.Max(0.02f, blocks[i].wide + rooms[i] + 0.03f), y = Mathf.Max(0.02f, blocks[i].half + rooms[i] + 0.03f);
            for (int k = 0; k < 4; k++)
            {
                Vector2 p = blocks[i].Out(new Vector2(k < 2 ? -x : x, k % 2 == 0 ? -y : y)); bool free = true;
                for (int j = 0; j < blocks.Count && free; j++) free = j == i || blocks[j].Away(p) > rooms[j];
                if (free) places.Add(p);
            }
        }
        for (int i = 0; i < places.Count; i++) { cost.Add(i == 0 ? 0f : float.MaxValue); before.Add(-1); done.Add(false); }
        while (true)
        {
            int best = -1;
            for (int i = 0; i < places.Count; i++) if (!done[i] && cost[i] < float.MaxValue && (best < 0 || cost[i] < cost[best])) best = i;
            if (best < 0) { way.Add(to); return false; }
            if (best == 1) break;
            done[best] = true;
            for (int i = 1; i < places.Count; i++)
            {
                if (done[i]) continue;
                float c = cost[best] + (places[i] - places[best]).magnitude;
                if (c < cost[i] && Free(places[best], places[i], blocks)) { cost[i] = c; before[i] = best; }
            }
        }
        for (int i = 1; i > 0; i = before[i]) way.Insert(0, places[i]);
        return true;
    }

    static bool Free(Vector2 a, Vector2 b, List<Block> blocks)
    {
        for (int i = 0; i < blocks.Count; i++) if (Cuts(blocks[i].In(a), blocks[i].In(b), Mathf.Max(0.01f, blocks[i].wide + rooms[i]), Mathf.Max(0.01f, blocks[i].half + rooms[i]))) return false;
        return true;
    }

    /// Does the line a-b go through this thing, when it were so much bigger on all sides?
    public static bool Cuts(Block k, Vector2 a, Vector2 b, float grow) => Cuts(k.In(a), k.In(b), k.wide + grow, k.half + grow);

    /// Does the line a-b go through a box round the origin?
    static bool Cuts(Vector2 a, Vector2 b, float x, float y)
    {
        Vector2 d = b - a; float t0 = 0f, t1 = 1f;
        for (int i = 0; i < 2; i++)
        {
            float half = i == 0 ? x : y;
            if (Mathf.Abs(d[i]) < 1e-5f) { if (Mathf.Abs(a[i]) >= half) return false; continue; }
            float u = (-half - a[i]) / d[i], v = (half - a[i]) / d[i];
            if (u > v) (u, v) = (v, u);
            t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, v);
            if (t0 >= t1) return false;
        }
        return true;
    }
}
