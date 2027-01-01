using System.Collections.Generic;
using UnityEngine;

/// How the marks of the big map make room for each other. Where two would lie on one another the more important one stays and the other is a dot,
/// and a name is written only where it covers nothing. Places in metres, sizes in points of a 1080 high screen, zoom = points per metre.
public static class MapMarks
{
    public class Mark
    {
        public Vector2 at; public int rank; public float name;      // a small rank is important; name = how wide its name is
        public bool large, named;                                   // what came out of it
    }

    public const float Disc = 66f, Dot = 24f;
    const float Reach = 64f;                                        // a fingertip is a good centimetre wide
    const float Line = 32f;

    static readonly List<Mark> order = new List<Mark>();

    public static void Arrange(List<Mark> all, float zoom)
    {
        order.Clear(); order.AddRange(all);
        for (int i = 1; i < order.Count; i++) { var m = order[i]; int k = i - 1; for (; k >= 0 && order[k].rank > m.rank; k--) order[k + 1] = order[k]; order[k + 1] = m; }      // in the same order every time
        for (int i = 0; i < order.Count; i++)
        {
            var m = order[i]; m.large = true; m.named = false;
            for (int k = 0; k < i && m.large; k++) if (order[k].large && ((order[k].at - m.at) * zoom).sqrMagnitude < Disc * Disc * 0.86f) m.large = false;
        }
        for (int i = 0; i < order.Count; i++)
        {
            var m = order[i]; if (!m.large || m.name <= 0f) continue;
            var r = NameOf(m, zoom); bool room = true;
            for (int k = 0; k < order.Count && room; k++)
            {
                var o = order[k]; if (o == m || !o.large) continue;
                if (r.Overlaps(DiscOf(o, zoom)) || o.named && r.Overlaps(NameOf(o, zoom))) room = false;
            }
            m.named = room;
        }
        order.Clear();
    }

    public static Rect DiscOf(Mark m, float zoom) { Vector2 p = m.at * zoom; return new Rect(p.x - Disc * 0.5f, p.y - Disc * 0.5f, Disc, Disc); }
    /// The name stands under the disc.
    public static Rect NameOf(Mark m, float zoom) { Vector2 p = m.at * zoom; return new Rect(p.x - m.name * 0.5f, p.y - Disc * 0.5f - Line, m.name, Line - 1f); }

    /// Which mark a finger at this place means. -1 = none.
    public static int Hit(List<Mark> all, Vector2 metres, float zoom)
    {
        int best = -1; float d = Reach;
        for (int i = 0; i < all.Count; i++) { float k = (all[i].at - metres).magnitude * zoom; if (k < d) { d = k; best = i; } }
        return best;
    }
}
