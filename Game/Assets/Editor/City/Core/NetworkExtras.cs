using System.Collections.Generic;
using UnityEngine;

/// Player spawn, places on the map and parking along the kerbs.
public static class NetworkExtras
{
    /// In front of the player's home, in driving direction.
    public static void Spawn(StreetGraph g, RoadNetwork net)
    {
        var home = HomeSite.Find(g);
        int lane = home.Lane(net, out float s);
        net.lanes[lane].Sample(s, out var p, out var d);
        net.playerSpawn = p + Vector3.up * 0.02f;
        net.playerSpawnYaw = Plan2.Yaw(new Vector2(d.x, d.z));
    }

    public static SLeg Leg(StreetGraph g, string node, string to)
    {
        foreach (var l in g[node].legs) if (l.Other.plan.id == to) return l;
        return null;
    }

    public static void Places(RoadNetwork net, HomeSite home, List<RoadNetwork.Poi> more = null)
    {
        var list = new List<RoadNetwork.Poi>();
        foreach (var p in CityPlan.places) list.Add(new RoadNetwork.Poi { name = p.name, type = p.type, pos = CityHeight.On(p.p, 0.2f), yaw = p.yaw });
        if (home != null) list.Add(new RoadNetwork.Poi { name = CityPlan.HomeName, type = PoiType.Garage, pos = CityHeight.On(home.YardEdge - home.front * 3f, CityPlan.HomeLift), yaw = home.Yaw });
        if (more != null) list.AddRange(more);
        net.pois = list.ToArray();
    }

    /// Cars parked along the kerbs of two-lane streets. taken = 0..1 share of the places that are kept.
    public static void KerbParking(StreetGraph g, RoadNetwork net, List<RoadNetwork.ParkingSpot> into, System.Func<SEdge, float, bool, bool> free)
    {
        var home = HomeSite.Find(g);
        foreach (var e in g.edges)
        {
            if (e.c.parking <= 0f) continue;
            foreach (bool right in new[] { true, false })
            {
                float s0 = e.legA.laneT + 9f, s1 = e.L - e.legB.laneT - 9f;
                for (float s = s0; s < s1; s += 6.3f)
                {
                    if (home != null && home.e == e && Mathf.Abs(s - home.s) < CityPlan.HomeWidth * 0.5f + (right == home.right ? 9f : 2f)) continue;    // clear view and way out
                    if (free != null && !free(e, s, right)) continue;
                    float w = (e.c.Half - e.c.parking * 0.5f) * (right ? 1f : -1f);
                    Vector2 d = e.path.Dir(s) * (right ? 1f : -1f);
                    into.Add(new RoadNetwork.ParkingSpot { pos = e.On(s, w, 0.02f), yaw = Plan2.Yaw(d) });
                }
            }
        }
        net.parking = into.ToArray();
    }
}
