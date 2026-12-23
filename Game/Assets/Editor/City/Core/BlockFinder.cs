using System.Collections.Generic;
using Clipper2Lib;
using UnityEngine;

/// One piece of land between streets.
public class CityBlock
{
    public int id;
    public Paths64 area;                       // outer line and holes
    public List<Vector2> line;                 // outer line
    public Vector2 centre;
    public float size;                         // square metres
    public string name = "";                   // from the plan, see BlockPlan
    public bool Contains(Vector2 p) => Poly.Inside(area, p);
}

/// Cuts the land into blocks: everything that is not street, pavement or canal.
public class BlockFinder
{
    public Paths64 corridors;                  // streets with their pavements
    public Paths64 canal;
    public Paths64 outside;                    // land beyond the ring road
    public Paths64 underDeck;
    public readonly List<CityBlock> blocks = new List<CityBlock>();
    public const float Edge = 1300f;

    public static BlockFinder Find(StreetGraph g)
    {
        var f = new BlockFinder();
        var all = new Paths64();
        f.underDeck = new Paths64();
        foreach (var e in g.edges)
        {
            if (e.Deck) { foreach (var p in DeckMesher.Footprint(e)) f.underDeck.Add(Poly.To(p)); continue; }
            float l = -(e.c.Half + SideProfile.Of(e, false).Total), r = e.c.Half + SideProfile.Of(e, true).Total;
            var a = new List<Vector2>(); var b = new List<Vector2>();
            foreach (float s in RoadMesher.Rows(e, e.CutA, e.L - e.CutB, 10f)) { a.Add(e.At(s, l)); b.Add(e.At(s, r)); }
            a.Reverse(); b.AddRange(a);
            all.Add(Poly.To(b));
        }
        foreach (var n in g.nodes)
        {
            var o = new List<Vector2>();
            foreach (var l in n.legs) o.AddRange(RoadMesher.CornerOuter(l.left));
            all.Add(Poly.To(o));
        }
        f.corridors = Poly.Union(Poly.Grow(all, 0.006f));

        var cl = new List<Vector2>(); var cr = new List<Vector2>();
        var c = CityHeight.canal;
        for (int i = 0; i < c.p.Count; i++) { cl.Add(c.Off(c.s[i], -CityHeight.CanalHalf)); cr.Add(c.Off(c.s[i], CityHeight.CanalHalf)); }
        cr.Reverse(); cl.AddRange(cr);
        f.canal = new Paths64 { Poly.To(cl) };

        var land = Poly.Sub(Poly.Sub(Poly.Sub(Poly.Rect(-Edge, -Edge, Edge, Edge), f.corridors), f.canal), f.underDeck);
        f.outside = new Paths64();
        foreach (var part in Poly.Parts(land))
        {
            var line = Poly.From(part[0]);
            float size = Poly.Area(part);
            if (size < 6f) continue;
            bool rim = false; foreach (var q in line) if (Mathf.Abs(q.x) > Edge - 1f || Mathf.Abs(q.y) > Edge - 1f) rim = true;
            if (rim) { f.outside.AddRange(part); continue; }
            Vector2 m = Vector2.zero; foreach (var q in line) m += q;
            f.blocks.Add(new CityBlock { id = f.blocks.Count, area = part, line = line, size = size, centre = m / line.Count });
        }
        return f;
    }

    public CityBlock At(Vector2 p) { foreach (var b in blocks) if (b.Contains(p)) return b; return null; }
}
