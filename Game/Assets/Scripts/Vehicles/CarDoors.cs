using UnityEngine;

/// Bonnet, boot and front doors, for everybody who opens and shuts them: the player's button, the man at the gas pump.
/// The rear doors are one piece with the body in every model, so they stay shut.
public static class CarDoors
{
    public static readonly CarPart[] All = { CarPart.Hood, CarPart.Boot, CarPart.DoorL, CarPart.DoorR };

    static CarPieces Of(ICar c) { var d = c.Alive() ? CarDamage.Of(c) : null; return d ? d.Pieces : null; }

    /// Does this car have such a part at all? A Damas has no bonnet, a bus nothing of it.
    public static bool Has(ICar c, CarPart p)
    {
        if (!c.Alive() || !c.Rig) return false;
        if (p == CarPart.DoorL) return c.Rig.door || Of(c) is CarPieces x && x.State(p) != PieceState.Fixed;
        if (c.Rig.pieces != null) foreach (var x in c.Rig.pieces) if (x.part == p) return true;
        return false;
    }

    public static bool Any(ICar c) { foreach (var p in All) if (Opened(c, p)) return true; return false; }
    public static bool Opened(ICar c, CarPart p) { var x = Of(c); return x && x.Opened(p); }
    /// 0 = shut, 1 = wide open.
    public static float HowFar(ICar c, CarPart p) { var x = Of(c); return x ? x.HowFar(p) : 0f; }
    public static PieceState State(ICar c, CarPart p) { var x = Of(c); return x ? x.State(p) : PieceState.Fixed; }

    /// False when it is broken or gone: then only a repair shop helps.
    public static bool Set(ICar c, CarPart p, bool open)
    {
        var x = Of(c); if (!x || !Has(c, p) || !x.CanOpen(p)) return false;
        x.OpenByHand(p, open); return true;
    }

    public static void SetAll(ICar c, bool open) { foreach (var p in All) Set(c, p, open); }

    public static string Name(CarPart p) => p == CarPart.Hood ? "Kapot" : p == CarPart.Boot ? "Bagaj" : "Eshik";

    /// His own car, or the one he drove last, when he stands beside it. reach = metres from its body.
    public static ICar Beside(Vector3 pos, ICar last, float reach)
    {
        ICar best = null; var all = CarRegistry.All;
        for (int i = 0; i < all.Count; i++)
        {
            var c = all[i]; if (!c.Alive() || !c.Rig || (c.transform.position - pos).sqrMagnitude > 100f) continue;
            if (!ReferenceEquals(c, last) && !CarPapers.Of(c).mine) continue;
            if (c.transform.up.y < 0.6f || c is CarController w && w.Wrecked) continue;
            float d = Away(c, pos); if (d < reach) { reach = d; best = c; }
        }
        return best;
    }

    static float Away(ICar c, Vector3 pos)
    {
        Vector3 l = c.transform.InverseTransformPoint(pos); var b = c.Rig.bounds;
        float x = Mathf.Max(0f, Mathf.Abs(l.x - b.center.x) - b.extents.x), z = Mathf.Max(0f, Mathf.Abs(l.z - b.center.z) - b.extents.z);
        return Mathf.Abs(l.y) > 2.2f ? float.MaxValue : Mathf.Sqrt(x * x + z * z);
    }
}
