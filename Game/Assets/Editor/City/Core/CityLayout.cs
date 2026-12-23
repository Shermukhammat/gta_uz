using System;
using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

/// One placed kit piece.
public class Piece
{
    public string kit;
    public Vector2 p;
    public float yaw, y, scale = 1f;
    public bool flip;                 // mirrored left-right
    public int junction = -1, group = -1;   // traffic lights
    public bool walker;
    public bool building;             // stands on its own level base
    public bool own;                  // keep as its own named object in the scene
}

/// A paved, sown or watered part of a block. Later areas cut earlier ones.
public class GroundArea
{
    public Paths64 area;
    public GroundLayer layer;
    public SurfaceKind surface;
    public float lift = 0.18f;
    public bool kerb;                 // raised edge around it (yard roads, parking)
    public bool raised;               // bed that stands above the paving, with its own stone edge
    public float shade = 1f;
    public bool water;
}

/// Stretch of a street side that belongs to one block.
public class Frontage
{
    public SEdge e; public bool right; public float s0, s1; public CityBlock block;
    public float Sign => right ? 1f : -1f;
    public float Outer => e.c.Half + SideProfile.Of(e, right).Total;
    public float Len => s1 - s0;
    public Vector2 At(float s, float inside) => e.At(s, Sign * (Outer + inside));
    public Vector2 In(float s) => Plan2.Right(e.path.Dir(s)) * Sign;       // from the street into the block
    public float FaceYaw(float s) => Plan2.Yaw(-In(s));
}

/// Everything that stands or lies in the blocks, plus a half-metre map of what is taken.
public class CityLayout
{
    public readonly StreetGraph g;
    public readonly BlockFinder land;
    public readonly KitTable kit;
    public readonly List<Piece> pieces = new List<Piece>();
    public readonly Dictionary<CityBlock, List<GroundArea>> areas = new Dictionary<CityBlock, List<GroundArea>>();
    public readonly Dictionary<CityBlock, GroundLayer> baseLayer = new Dictionary<CityBlock, GroundLayer>();
    public readonly List<Opening> openings = new List<Opening>();
    /// Paved instead of green strip beside the kerb, without lowering it (bus stops).
    public readonly List<Opening> paved = new List<Opening>();
    public readonly Dictionary<SEdge, List<float>> midZebras = new Dictionary<SEdge, List<float>>();
    public readonly List<RoadNetwork.ParkingSpot> parking = new List<RoadNetwork.ParkingSpot>();
    public readonly List<RoadNetwork.Poi> pois = new List<RoadNetwork.Poi>();
    public readonly List<KeyValuePair<List<Vector2>, float>> paths = new List<KeyValuePair<List<Vector2>, float>>();
    public readonly List<Frontage> fronts = new List<Frontage>();

    // ---- what is where, 0.5 m cells
    public const byte Street = 1, Building = 2, Hard = 4, Crown = 8, Water = 16, Thing = 32, NoTree = 64;
    const float Cell = 0.5f, Half = 1000f;
    const int N = (int)(2f * Half / Cell);
    readonly byte[] map = new byte[N * N];
    static int I(float v) => Mathf.FloorToInt((v + Half) / Cell);

    public CityLayout(StreetGraph graph, BlockFinder blocks, KitTable table)
    {
        g = graph; land = blocks; kit = table;
        for (int i = 0; i < map.Length; i++) map[i] = Street;
        foreach (var b in land.blocks) { MarkPoly(b.area, Street, true); areas[b] = new List<GroundArea>(); baseLayer[b] = GroundLayer.Grass; }
        FindFronts();
    }

    /// Sets (or clears) a bit in all cells whose middle is inside the polygon.
    public void MarkPoly(Paths64 a, byte bit, bool clear = false)
    {
        if (a.Count == 0) return;
        var bb = Clipper.GetBounds(a);
        int y0 = Mathf.Max(0, I(bb.top / 1000f)), y1 = Mathf.Min(N - 1, I(bb.bottom / 1000f));
        var xs = new List<KeyValuePair<double, int>>();
        for (int j = y0; j <= y1; j++)
        {
            double y = ((j + 0.5) * Cell - Half) * 1000.0;
            xs.Clear();
            foreach (var p in a)
                for (int i = 0, k = p.Count - 1; i < p.Count; k = i++)
                {
                    var q = p[k]; var r = p[i];
                    if ((q.Y > y) == (r.Y > y)) continue;
                    xs.Add(new KeyValuePair<double, int>(q.X + (y - q.Y) / (double)(r.Y - q.Y) * (r.X - q.X), r.Y > q.Y ? 1 : -1));
                }
            xs.Sort((u, v) => u.Key.CompareTo(v.Key));
            int w = 0;
            for (int i = 0; i + 1 < xs.Count; i++)
            {
                w += xs[i].Value;
                if (w == 0) continue;
                int x0 = Mathf.Max(0, Mathf.CeilToInt((float)(xs[i].Key / 1000.0 + Half) / Cell - 0.5f)), x1 = Mathf.Min(N - 1, Mathf.FloorToInt((float)(xs[i + 1].Key / 1000.0 + Half) / Cell - 0.5f));
                for (int x = x0; x <= x1; x++) if (clear) map[j * N + x] &= (byte)~bit; else map[j * N + x] |= bit;
            }
        }
    }

    bool Box(Vector2 c, float w, float d, float yaw, Func<int, bool> cell)
    {
        Vector2 f = Plan2.FromYaw(yaw), r = Plan2.Right(f);
        float hx = Mathf.Abs(r.x) * w * 0.5f + Mathf.Abs(f.x) * d * 0.5f, hy = Mathf.Abs(r.y) * w * 0.5f + Mathf.Abs(f.y) * d * 0.5f;
        int x0 = I(c.x - hx), x1 = I(c.x + hx), y0 = I(c.y - hy), y1 = I(c.y + hy);
        for (int j = y0; j <= y1; j++)
            for (int i = x0; i <= x1; i++)
            {
                Vector2 q = new Vector2((i + 0.5f) * Cell - Half, (j + 0.5f) * Cell - Half) - c;
                if (Mathf.Abs(Vector2.Dot(q, r)) > w * 0.5f || Mathf.Abs(Vector2.Dot(q, f)) > d * 0.5f) continue;
                if (i < 0 || j < 0 || i >= N || j >= N) { if (!cell(-1)) return false; continue; }
                if (!cell(j * N + i)) return false;
            }
        return true;
    }

    public bool Free(Vector2 c, float w, float d, float yaw, byte mask) => Box(c, w, d, yaw, k => k >= 0 && (map[k] & mask) == 0);
    public void Mark(Vector2 c, float w, float d, float yaw, byte bit) => Box(c, w, d, yaw, k => { if (k >= 0) map[k] |= bit; return true; });
    public bool FreeRound(Vector2 c, float r, byte mask)
    {
        for (float y = -r; y <= r; y += Cell) for (float x = -r; x <= r; x += Cell) if (x * x + y * y <= r * r) { int i = I(c.x + x), j = I(c.y + y); if (i < 0 || j < 0 || i >= N || j >= N || (map[j * N + i] & mask) != 0) return false; }
        return true;
    }
    public void MarkRound(Vector2 c, float r, byte bit)
    {
        for (float y = -r; y <= r; y += Cell) for (float x = -r; x <= r; x += Cell) if (x * x + y * y <= r * r) { int i = I(c.x + x), j = I(c.y + y); if (i >= 0 && j >= 0 && i < N && j < N) map[j * N + i] |= bit; }
    }
    public byte What(Vector2 p) { int i = I(p.x), j = I(p.y); return i < 0 || j < 0 || i >= N || j >= N ? Street : map[j * N + i]; }

    int next;                          // walks through the paint variants

    // ---- placing -------------------------------------------------------------------------------
    /// Building with free space around it. Null when it does not fit.
    public Piece Building_(string name, Vector2 p, float yaw, float margin = 4f, bool force = false, bool onPaving = false)
    {
        var k = kit[name];
        if (k == null) { Debug.LogWarning("[City] kit has no " + name); return null; }
        byte block = (byte)(onPaving ? Building | Water : Building | Hard | Water);
        if (!force && (!Free(p, k.w + 2f * margin, k.d + 2f * margin, yaw, block) || !Free(p, k.w + 0.4f, k.d + 0.4f, yaw, Street))) return null;
        Mark(p, k.w + 0.6f, k.d + 0.6f, yaw, Building);
        var q = new Piece { kit = kit.Variant(name, next++), p = p, yaw = yaw, building = !onPaving, y = onPaving ? CityHeight.At(p) + 0.2f : Base(p, k.w, k.d, yaw) };
        pieces.Add(q);
        return q;
    }

    /// Like Building_, but looks around for the closest free place.
    public Piece Close(string name, Vector2 p, float yaw, float reach = 16f, float margin = 0.6f)
    {
        for (float r = 0f; r <= reach; r += 1f)
            for (int i = 0; i < (r == 0f ? 1 : 12); i++)
            {
                var q = Building_(name, p + Plan2.Rot(new Vector2(r, 0f), i * 30f), yaw, margin, false, true);
                if (q != null) return q;
            }
        Debug.LogWarning($"[City] no room for {name} near {p}");
        return null;
    }

    /// Floor level of a building: near the highest corner, so doors are never buried.
    public static float Base(Vector2 p, float w, float d, float yaw)
    {
        var c = Plan2.Box(p, w * 0.5f, d * 0.5f, yaw);
        float hi = float.MinValue, sum = 0f;
        foreach (var q in c) { float h = CityHeight.At(q); hi = Mathf.Max(hi, h); sum += h * 0.25f; }
        return Mathf.Lerp(sum, hi, 0.6f) + 0.2f;
    }

    /// Small thing standing on the ground.
    public Piece Thing_(string name, Vector2 p, float yaw, float lift = 0.17f, float scale = 1f, float clear = 0.4f, bool force = false)
    {
        if (!FreeRound(p, 0.6f, Street)) return null;                      // never on a street or its pavement
        if (!force && clear > 0f && !FreeRound(p, clear, (byte)(Building | Thing | Water))) return null;
        if (clear > 0f) MarkRound(p, clear, Thing);
        if (name != "fence_3m" && !name.StartsWith("wall_")) name = kit.Variant(name, next++);        // rows keep one paint
        var q = new Piece { kit = name, p = p, yaw = yaw, scale = scale, y = CityHeight.At(p) + lift };
        pieces.Add(q);
        return q;
    }

    /// Crown of a tree kind for scale 1: widest radius, height where it opens, radius of what hangs lower than that.
    public static void Crown_(string kind, out float radius, out float opens, out float low)
    {
        switch (kind)
        {
            case "chinar_a": radius = 8.2f; opens = 4.9f; low = 0.4f; return;
            case "chinar_b": radius = 6.2f; opens = 3.45f; low = 0.6f; return;
            case "poplar": radius = 3f; opens = 0f; low = 1.9f; return;
            case "pine": radius = 3.5f; opens = 0f; low = 3.5f; return;
            default: radius = 4.4f; opens = 0f; low = 4.2f; return;            // mulberry
        }
    }
    /// Radius of the leaves below 3.4 m, where a car or its camera could touch them.
    public static float LowCrown(string kind, float scale) { Crown_(kind, out float r, out float o, out float low); return o <= 0f || o * scale >= 3.4f ? low * scale : r * scale * 0.9f; }

    /// Does the tree have room here? Leaves may touch a wall but not hang into it, and nothing low reaches over the pavement.
    public bool TreeFits(string kind, Vector2 p, float scale, float wall)
    {
        Crown_(kind, out float r, out _, out _);
        return FreeRound(p, Mathf.Max(wall, r * scale * 0.74f), Building) && FreeRound(p, LowCrown(kind, scale) + 0.1f, Street) && FreeRound(p, LowCrown(kind, scale) * 0.6f, Hard);
    }

    public Piece Tree(string name, Vector2 p, float yaw, float scale, float lift = 0.16f, float trunk = 1.6f, float wall = 2f, bool force = false)
    {
        if (!FreeRound(p, 0.6f, Street)) return null;
        if (!force)
        {
            if (!FreeRound(p, trunk, (byte)(Building | Hard | Thing | Water | Crown | NoTree))) return null;
            // too narrow for this kind: a slimmer one
            if (!TreeFits(name, p, scale, wall))
            {
                if (name != "chinar_b" && TreeFits("chinar_b", p, 1f, wall)) { name = "chinar_b"; scale = 1f; }
                else if (TreeFits("poplar", p, 0.85f, 1.5f)) { name = "poplar"; scale = 0.85f; }
                else return null;
            }
        }
        MarkRound(p, 1.2f, Thing);
        Crown_(name, out float radius, out _, out _);
        MarkRound(p, radius * scale * 0.55f, Crown);
        var q = new Piece { kit = name, p = p, yaw = yaw, scale = scale, y = CityHeight.At(p) + lift };
        pieces.Add(q);
        return q;
    }

    public GroundArea Ground(CityBlock b, Paths64 area, GroundLayer layer, float lift = 0.18f, bool kerb = false, bool hard = true, float shade = 1f)
    {
        var a = new GroundArea { area = area, layer = layer, lift = lift, kerb = kerb, shade = shade, surface = Kind(layer) };
        areas[b].Add(a);
        if (hard) MarkPoly(area, Hard);
        return a;
    }
    public static SurfaceKind Kind(GroundLayer l)
    {
        switch (l)
        {
            case GroundLayer.Asphalt: case GroundLayer.AsphaltOld: return SurfaceKind.Asphalt;
            case GroundLayer.Paving: case GroundLayer.Granite: return SurfaceKind.Paving;
            case GroundLayer.Concrete: case GroundLayer.Kerb: return SurfaceKind.Concrete;
            case GroundLayer.Gravel: return SurfaceKind.Gravel;
            case GroundLayer.Dirt: case GroundLayer.Clay: return SurfaceKind.Dirt;
            default: return SurfaceKind.Grass;
        }
    }
    public void Walk(List<Vector2> line, float width) => paths.Add(new KeyValuePair<List<Vector2>, float>(line, width));

    // ---- street sides --------------------------------------------------------------------------
    void FindFronts()
    {
        foreach (var e in g.edges)
        {
            if (e.Deck) continue;
            foreach (bool right in new[] { true, false })
            {
                float o = (e.c.Half + SideProfile.Of(e, right).Total + 1.2f) * (right ? 1f : -1f);
                Frontage cur = null;
                for (float s = e.CutA; s <= e.L - e.CutB; s += 2f)
                {
                    var b = land.At(e.At(s, o));
                    if (cur != null && cur.block == b) { cur.s1 = s; continue; }
                    cur = null;
                    if (b != null) { cur = new Frontage { e = e, right = right, s0 = s, s1 = s, block = b }; fronts.Add(cur); }
                }
            }
        }
    }
    public List<Frontage> Of(CityBlock b) => fronts.FindAll(f => f.block == b);
    public Frontage Front(CityBlock b, string street)
    {
        Frontage best = null;
        foreach (var f in fronts) if (f.block == b && f.e.street.StartsWith(street) && (best == null || f.Len > best.Len)) best = f;
        return best;
    }

    /// Yard entrance: lowers kerb and pavement.
    public void Open(Frontage f, float s, float width, bool asphalt = true) => openings.Add(new Opening { e = f.e, right = f.right, s0 = s - width * 0.5f, s1 = s + width * 0.5f, asphalt = asphalt });
    public bool Opened(SEdge e, bool right, float s, float room)
    {
        foreach (var o in openings) if (o.e == e && o.right == right && s > o.s0 - room && s < o.s1 + room) return true;
        return false;
    }
}
