using UnityEngine;

/// Where the player's home stands. Front to the street, yard level with the lowered pavement.
public class HomeSite
{
    public SEdge e;
    public bool right;          // side of the street axis
    public float s;             // metres along the street
    public Vector2 centre;      // middle of the footprint
    public Vector2 front;       // direction the house looks
    public float Yaw => Plan2.Yaw(front);
    public Vector2 YardEdge => centre + front * (CityPlan.HomeDepth * 0.5f);

    public static HomeSite Find(StreetGraph g)
    {
        foreach (var e in g.edges)
        {
            if (e.a.plan.id != CityPlan.HomeA || e.b.plan.id != CityPlan.HomeB) continue;
            var h = new HomeSite { e = e, right = true };
            float best = float.MaxValue;
            for (float s = 0f; s < e.L; s += 0.25f) { float d = Mathf.Abs(e.path.At(s).y - CityPlan.HomeNorth); if (d < best) { best = d; h.s = s; } }
            Vector2 r = Plan2.Right(e.path.Dir(h.s));
            h.front = -r;
            h.centre = e.At(h.s, e.c.Half + SideProfile.Of(e, true).Total + CityPlan.HomeDepth * 0.5f - 0.05f);
            return h;
        }
        return null;
    }

    /// Lane right in front of the yard and the place on it.
    public int Lane(RoadNetwork net, out float along)
    {
        Vector2 q = e.At(s, e.c.lane * 0.5f), d = e.path.Dir(s);
        return net.NearestLane(CityHeight.On(q), 6f, out along, new Vector3(d.x, 0f, d.y));
    }
}
