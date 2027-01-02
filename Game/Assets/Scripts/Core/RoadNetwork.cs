using System;
using System.Collections.Generic;
using UnityEngine;

public enum TurnType : byte { Straight, Left, Right, UTurn }
public enum PoiType : byte { Landmark, Fuel, Shop, Food, Bazaar, Mosque, Metro, BusStop, Park, Service, Garage, Station, GunShop, CarDealer, Police, Hospital, Airport, AirBase, Repair, CarPark, Charge, Hangar, Race, Thieves }

/// Streets as data: made by the city generator, used by traffic, people, the radar and the player spawn.
/// Drive on the right. All positions are world space.
public class RoadNetwork : ScriptableObject
{
    [Serializable]
    public class Lane
    {
        public int id;                    // index in lanes[]
        public Vector3[] points;          // centre line in driving direction, 3 to 8 m apart, denser in curves
        public float width = 3.5f;
        public float speedKmh = 60f;
        public int[] next = Array.Empty<int>();   // lanes you can continue on (connectors at a junction)
        public int left = -1, right = -1;         // neighbour lanes in the same direction, for overtaking
        public int junction = -1;         // connector lanes: the junction they cross. Others: -1
        public int group = -1;            // connector lanes: signal group that must be green to enter. -1 = no light
        public TurnType turn;             // connector lanes only
        public string street = "";
        [NonSerialized] public float[] dist;      // distance along the lane at each point
        [NonSerialized] public float length;

        public bool IsConnector => junction >= 0;

        public void Prepare()
        {
            dist = new float[points.Length];
            for (int i = 1; i < points.Length; i++) dist[i] = dist[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            length = points.Length > 0 ? dist[points.Length - 1] : 0f;
        }

        int Segment(float s)
        {
            int lo = 0, hi = points.Length - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (dist[mid] <= s) lo = mid; else hi = mid;
            }
            return lo;
        }

        /// Position and unit direction s metres from the start (clamped to the lane).
        public void Sample(float s, out Vector3 pos, out Vector3 dir)
        {
            if (dist == null) Prepare();
            if (points.Length < 2) { pos = points.Length > 0 ? points[0] : Vector3.zero; dir = Vector3.forward; return; }
            s = Mathf.Clamp(s, 0f, length);
            int i = Segment(s);
            float seg = Mathf.Max(1e-4f, dist[i + 1] - dist[i]);
            Vector3 d = points[i + 1] - points[i];
            pos = points[i] + d * ((s - dist[i]) / seg);
            dir = d / seg;
        }

        /// Closest point on the lane: returns squared distance, s = metres along the lane.
        public float Project(Vector3 p, out float s)
        {
            if (dist == null) Prepare();
            float best = float.MaxValue; s = 0f;
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector3 a = points[i], ab = points[i + 1] - a;
                float l2 = ab.sqrMagnitude;
                float t = l2 > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / l2) : 0f;
                float d2 = (a + ab * t - p).sqrMagnitude;
                if (d2 < best) { best = d2; s = dist[i] + Mathf.Sqrt(l2) * t; }
            }
            return best;
        }
    }

    [Serializable]
    public class SignalPhase
    {
        public int[] green = Array.Empty<int>();       // signal groups that drive in this phase
        public int[] walk = Array.Empty<int>();        // walk groups that cross in this phase
        public float seconds = 14f;                    // green time; yellow and all-red are added by SignalController
    }

    [Serializable]
    public class Junction
    {
        public int id;
        public Vector3 center;
        public float radius = 15f;
        public SignalPhase[] phases = Array.Empty<SignalPhase>();   // empty = no lights, give way to the right
    }

    [Serializable]
    public class WalkNode
    {
        public Vector3 pos;
        public int[] links = Array.Empty<int>();       // walk node indices
        public float width = 2.5f;                     // free pavement width here
    }

    [Serializable]
    public class Crosswalk
    {
        public int a, b;                               // walk nodes on both kerbs
        public int junction = -1;
        public int walkGroup = -1;                     // -1 = zebra without lights, cars must yield
    }

    [Serializable] public class ParkingSpot { public Vector3 pos; public float yaw; }

    [Serializable]
    public class Poi
    {
        public string name;                            // Uzbek name shown on the map
        public PoiType type;
        public Vector3 pos;
        public float yaw;
    }

    public Lane[] lanes = Array.Empty<Lane>();
    public Junction[] junctions = Array.Empty<Junction>();
    public WalkNode[] walk = Array.Empty<WalkNode>();
    public Crosswalk[] crosswalks = Array.Empty<Crosswalk>();
    public ParkingSpot[] parking = Array.Empty<ParkingSpot>();
    public Poi[] pois = Array.Empty<Poi>();
    public Vector3 playerSpawn;
    public float playerSpawnYaw;
    public Bounds bounds;                              // drivable world

    // ---- lookup grid ----------------------------------------------------------------------
    const float Cell = 40f;
    [NonSerialized] Dictionary<long, List<int>> laneGrid;
    [NonSerialized] Dictionary<long, List<int>> walkGrid;

    /// The same lane, or another one of the same street in the same direction.
    public bool SideBySide(int a, int b)
    {
        if (a == b) return true;
        for (int m = lanes[a].left, k = 0; m >= 0 && k < 8; m = lanes[m].left, k++) if (m == b) return true;
        for (int m = lanes[a].right, k = 0; m >= 0 && k < 8; m = lanes[m].right, k++) if (m == b) return true;
        return false;
    }

    static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    static int C(float v) => Mathf.FloorToInt(v / Cell);

    public void Prepare()
    {
        if (laneGrid != null) return;
        laneGrid = new Dictionary<long, List<int>>();
        walkGrid = new Dictionary<long, List<int>>();
        foreach (var l in lanes)
        {
            l.Prepare();
            foreach (var p in l.points) Put(laneGrid, p, l.id);
        }
        for (int i = 0; i < walk.Length; i++) Put(walkGrid, walk[i].pos, i);
    }

    static void Put(Dictionary<long, List<int>> g, Vector3 p, int id)
    {
        long k = Key(C(p.x), C(p.z));
        if (!g.TryGetValue(k, out var list)) g[k] = list = new List<int>();
        if (list.Count == 0 || list[list.Count - 1] != id) if (!list.Contains(id)) list.Add(id);
    }

    /// Lane whose centre line is closest to p, or -1. heading (optional, zero = ignore) prefers lanes going that way.
    public int NearestLane(Vector3 p, float maxDistance, out float s, Vector3 heading = default)
    {
        Prepare();
        s = 0f;
        int best = -1; float bestScore = maxDistance * maxDistance;
        int r = Mathf.CeilToInt(maxDistance / Cell), cx = C(p.x), cz = C(p.z);
        for (int x = cx - r; x <= cx + r; x++)
        for (int z = cz - r; z <= cz + r; z++)
        {
            if (!laneGrid.TryGetValue(Key(x, z), out var list)) continue;
            foreach (int id in list)
            {
                float d2 = lanes[id].Project(p, out float ls);
                if (heading != default)
                {
                    lanes[id].Sample(ls, out _, out var dir);
                    d2 += (1f - Vector3.Dot(dir, heading)) * 60f;
                }
                if (d2 < bestScore) { bestScore = d2; best = id; s = ls; }
            }
        }
        return best;
    }

    /// Fills result with lanes that have a point in the cells touched by the circle. Clears it first.
    public void LanesNear(Vector3 p, float radius, List<int> result) => Collect(ref laneGrid, p, radius, result);
    public void WalkNodesNear(Vector3 p, float radius, List<int> result) => Collect(ref walkGrid, p, radius, result);

    void Collect(ref Dictionary<long, List<int>> grid, Vector3 p, float radius, List<int> result)
    {
        Prepare();
        result.Clear();
        int r = Mathf.CeilToInt(radius / Cell), cx = C(p.x), cz = C(p.z);
        for (int x = cx - r; x <= cx + r; x++)
        for (int z = cz - r; z <= cz + r; z++)
        {
            if (!grid.TryGetValue(Key(x, z), out var list)) continue;
            foreach (int id in list) if (!result.Contains(id)) result.Add(id);
        }
    }
}
