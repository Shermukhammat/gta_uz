using System.Collections.Generic;
using UnityEngine;

/// A small closed town made in code, for tests and the LifeTest scene: 4 junctions (3 with lights),
/// 2 x 2 lane streets, outer loops with 1 or 2 lanes each way, zebras, pavements, a bus stop and parking places.
public static class TestTown
{
    public const float Block = 70f;       // junction centres at +-Block
    public const float R = 15f;           // lanes end this far from the centre
    public const float Zebra = 11f;       // zebra centre line, metres from the junction centre
    public const float LaneWidth = 3.5f;
    public const float Kerb = 0.15f;

    public class Street
    {
        public int ja, armA, jb, armB, lanes;
        public float speed;
        public List<Vector3> mid = new List<Vector3>();
        public float HalfWidth => lanes * LaneWidth;
    }

    public static readonly Vector3[] Centres = { new Vector3(-Block, 0, Block), new Vector3(Block, 0, Block), new Vector3(Block, 0, -Block), new Vector3(-Block, 0, -Block) };
    public static readonly Vector3[] Arms = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };   // N E S W
    const int NoLights = 2;               // junction without lights

    static Vector3 Right(Vector3 d) => new Vector3(d.z, 0f, -d.x);

    public static List<Street> Streets()
    {
        var list = new List<Street>
        {
            Straight(0, 1, 1, 3, 2, 60f), Straight(1, 2, 2, 0, 2, 60f), Straight(2, 3, 3, 1, 2, 60f), Straight(3, 0, 0, 2, 2, 60f),
            Loop(0, 1, 0, 2, 50f), Loop(1, 2, 1, 1, 40f), Loop(2, 3, 2, 2, 50f), Loop(3, 0, 3, 1, 40f)
        };
        return list;
    }

    static Street Straight(int ja, int armA, int jb, int armB, int lanes, float speed)
    {
        var s = new Street { ja = ja, armA = armA, jb = jb, armB = armB, lanes = lanes, speed = speed };
        Vector3 a = Centres[ja] + Arms[armA] * R, b = Centres[jb] + Arms[armB] * R;
        for (int i = 0; i <= 16; i++) s.mid.Add(Vector3.Lerp(a, b, i / 16f));
        return s;
    }

    /// Leaves both junctions on the same side of the town and connects them with two round corners.
    static Street Loop(int ja, int jb, int arm, int lanes, float speed)
    {
        var s = new Street { ja = ja, armA = arm, jb = jb, armB = arm, lanes = lanes, speed = speed };
        const float outWay = 28f, r = 26f;
        Vector3 d = Arms[arm], a = Centres[ja] + d * R, b = Centres[jb] + d * R, side = (b - a).normalized;
        for (int i = 0; i <= 4; i++) s.mid.Add(a + d * (outWay * i / 4f));
        Vector3 c1 = a + d * outWay + side * r, c2 = b + d * outWay - side * r;
        for (int i = 1; i <= 10; i++) { float t = i / 10f * Mathf.PI * 0.5f; s.mid.Add(c1 - side * (r * Mathf.Cos(t)) + d * (r * Mathf.Sin(t))); }
        for (int i = 1; i <= 12; i++) s.mid.Add(Vector3.Lerp(c1 + d * r, c2 + d * r, i / 12f));
        for (int i = 1; i <= 10; i++) { float t = i / 10f * Mathf.PI * 0.5f; s.mid.Add(c2 + side * (r * Mathf.Sin(t)) + d * (r * Mathf.Cos(t))); }
        for (int i = 1; i <= 4; i++) s.mid.Add(b + d * (outWay * (1f - i / 4f)));
        return s;
    }

    static Vector3[] Offset(List<Vector3> mid, float x, bool reverse)
    {
        int n = mid.Count;
        var p = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Vector3 d = (mid[Mathf.Min(n - 1, i + 1)] - mid[Mathf.Max(0, i - 1)]).normalized;
            p[reverse ? n - 1 - i : i] = mid[i] + Right(d) * x;
        }
        return p;
    }

    public static RoadNetwork Build(float greenSeconds = 13f)
    {
        var net = ScriptableObject.CreateInstance<RoadNetwork>();
        var lanes = new List<RoadNetwork.Lane>();
        var streets = Streets();
        // [junction, arm]: lane ids coming in and going out, inner lane first
        var inLanes = new List<int>[4, 4]; var outLanes = new List<int>[4, 4]; var armLanes = new int[4, 4];
        for (int j = 0; j < 4; j++) for (int a = 0; a < 4; a++) { inLanes[j, a] = new List<int>(); outLanes[j, a] = new List<int>(); }

        foreach (var st in streets)
        {
            armLanes[st.ja, st.armA] = armLanes[st.jb, st.armB] = st.lanes;
            for (int way = 0; way < 2; way++)
            {
                int first = lanes.Count;
                for (int k = 0; k < st.lanes; k++)
                {
                    float x = (k + 0.5f) * LaneWidth;
                    var l = new RoadNetwork.Lane
                    {
                        id = lanes.Count, width = LaneWidth, speedKmh = st.speed, street = "Sinov ko'chasi",
                        points = Offset(st.mid, way == 0 ? x : -x, way == 1),
                        left = k > 0 ? first + k - 1 : -1, right = k < st.lanes - 1 ? first + k + 1 : -1
                    };
                    lanes.Add(l);
                    if (way == 0) { outLanes[st.ja, st.armA].Add(l.id); inLanes[st.jb, st.armB].Add(l.id); }
                    else { outLanes[st.jb, st.armB].Add(l.id); inLanes[st.ja, st.armA].Add(l.id); }
                }
            }
        }

        // Ways across the junctions
        for (int j = 0; j < 4; j++)
            for (int a = 0; a < 4; a++)
                for (int k = 0; k < inLanes[j, a].Count; k++)
                {
                    var from = lanes[inLanes[j, a][k]];
                    var next = new List<int>();
                    int straight = (a + 2) % 4, right = (a + 3) % 4, left = (a + 1) % 4;      // seen by a driver coming in from arm a
                    if (k < outLanes[j, straight].Count) next.Add(Connect(lanes, from, lanes[outLanes[j, straight][k]], j, a, TurnType.Straight));
                    if (k == inLanes[j, a].Count - 1) next.Add(Connect(lanes, from, lanes[outLanes[j, right][outLanes[j, right].Count - 1]], j, a, TurnType.Right));
                    if (k == 0) next.Add(Connect(lanes, from, lanes[outLanes[j, left][0]], j, a, TurnType.Left));
                    from.next = next.ToArray();
                }
        net.lanes = lanes.ToArray();

        net.junctions = new RoadNetwork.Junction[4];
        for (int j = 0; j < 4; j++)
        {
            net.junctions[j] = new RoadNetwork.Junction { id = j, center = Centres[j], radius = R };
            if (j == NoLights) continue;
            net.junctions[j].phases = new[]
            {
                new RoadNetwork.SignalPhase { green = new[] { 0, 2 }, walk = new[] { 1, 3 }, seconds = greenSeconds },
                new RoadNetwork.SignalPhase { green = new[] { 1, 3 }, walk = new[] { 0, 2 }, seconds = greenSeconds }
            };
        }

        BuildPavements(net, streets, armLanes);
        net.playerSpawn = new Vector3(LaneWidth * 0.5f, 0f, 0f) + Centres[3] + Vector3.forward * 60f;
        net.playerSpawnYaw = 0f;
        net.bounds = new Bounds(Vector3.zero, new Vector3(320f, 40f, 320f));
        return net;
    }

    static int Connect(List<RoadNetwork.Lane> lanes, RoadNetwork.Lane from, RoadNetwork.Lane to, int junction, int arm, TurnType turn)
    {
        Vector3 a = from.points[from.points.Length - 1], b = to.points[0];
        Vector3 da = (a - from.points[from.points.Length - 2]).normalized, db = (to.points[1] - b).normalized;
        float k = (b - a).magnitude * (turn == TurnType.Straight ? 0.33f : 0.39f);
        int n = turn == TurnType.Straight ? 5 : 14;
        var p = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            float t = i / (n - 1f), q = 1f - t;
            p[i] = q * q * q * a + 3f * q * q * t * (a + da * k) + 3f * q * t * t * (b - db * k) + t * t * t * b;
        }
        lanes.Add(new RoadNetwork.Lane
        {
            id = lanes.Count, points = p, width = LaneWidth, speedKmh = turn == TurnType.Straight ? Mathf.Min(from.speedKmh, to.speedKmh) : 30f,
            next = new[] { to.id }, junction = junction, group = junction == NoLights ? -1 : arm, turn = turn, street = from.street
        });
        return lanes.Count - 1;
    }

    static void BuildPavements(RoadNetwork net, List<Street> streets, int[,] armLanes)
    {
        var pos = new List<Vector3>(); var links = new List<List<int>>(); var cross = new List<RoadNetwork.Crosswalk>();
        int Node(Vector3 p) { pos.Add(new Vector3(p.x, Kerb, p.z)); links.Add(new List<int>()); return pos.Count - 1; }
        void Link(int a, int b) { links[a].Add(b); links[b].Add(a); }

        // Two kerb nodes per junction arm, [.., 0] = left and [.., 1] = right looking away from the junction
        var kerb = new int[4, 4, 2];
        for (int j = 0; j < 4; j++)
        {
            for (int a = 0; a < 4; a++)
            {
                Vector3 d = Arms[a], c = Centres[j] + d * Zebra;
                float x = armLanes[j, a] * LaneWidth + 1.3f;
                kerb[j, a, 0] = Node(c - Right(d) * x);
                kerb[j, a, 1] = Node(c + Right(d) * x);
                cross.Add(new RoadNetwork.Crosswalk { a = kerb[j, a, 0], b = kerb[j, a, 1], junction = j, walkGroup = j == NoLights ? -1 : a });
            }
            for (int a = 0; a < 4; a++) Link(kerb[j, a, 1], kerb[j, (a + 1) % 4, 0]);
        }
        var pois = new List<RoadNetwork.Poi>(); var parking = new List<RoadNetwork.ParkingSpot>();
        for (int i = 0; i < streets.Count; i++)
        {
            var st = streets[i];
            int[] middle = { -1, -1 };
            for (int side = 0; side < 2; side++)
            {
                float x = (st.HalfWidth + 2.2f) * (side == 0 ? 1f : -1f);
                var line = Offset(st.mid, x, false);
                int last = kerb[st.ja, st.armA, side == 0 ? 1 : 0];
                for (int p = 1; p < line.Length - 1; p += 2)
                {
                    int n = Node(line[p]);
                    Link(last, n); last = n;
                    if (Mathf.Abs(p - (line.Length - 1) / 2) <= 1) middle[side] = n;
                }
                Link(last, kerb[st.jb, st.armB, side == 0 ? 0 : 1]);
            }
            if (i == 0) cross.Add(new RoadNetwork.Crosswalk { a = middle[0], b = middle[1] });      // zebra without lights in the middle of the street
            Vector3 m = st.mid[st.mid.Count / 3], dir = (st.mid[st.mid.Count / 3 + 1] - m).normalized;
            if (i == 3 || i == 1)
                pois.Add(new RoadNetwork.Poi { name = i == 3 ? "Bekat" : "Oziq-ovqat", type = i == 3 ? PoiType.BusStop : PoiType.Shop, pos = m + Right(dir) * (st.HalfWidth + 3.2f) + Vector3.up * Kerb, yaw = Mathf.Atan2(-Right(dir).x, -Right(dir).z) * Mathf.Rad2Deg });
            if (i == 5 || i == 7)
                for (int k = 0; k < 4; k++)
                {
                    int q = 16 + k * 3; Vector3 d = (st.mid[q + 1] - st.mid[q]).normalized;
                    parking.Add(new RoadNetwork.ParkingSpot { pos = st.mid[q] + Right(d) * (st.HalfWidth + 1.2f), yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg });
                }
        }
        net.walk = new RoadNetwork.WalkNode[pos.Count];
        for (int i = 0; i < pos.Count; i++) net.walk[i] = new RoadNetwork.WalkNode { pos = pos[i], links = links[i].ToArray(), width = 2.6f };
        net.crosswalks = cross.ToArray(); net.pois = pois.ToArray(); net.parking = parking.ToArray();
    }
}
