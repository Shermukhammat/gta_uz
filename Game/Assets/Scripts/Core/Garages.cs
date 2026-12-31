using System;
using System.Collections.Generic;
using UnityEngine;

/// Where the player can keep cars: three places at home, car parks that he can buy, and his own hangar outside the city. One number counts all
/// places through, bought or not, so a car keeps its number whatever he buys later: a new lot always comes last. MyCars knows what is his,
/// HomeGarage puts the cars there.
public static class Garages
{
    public class Lot
    {
        public string id, name;
        public int places, first;             // first = number of its first place
        public long price;                    // so'm, 0 = home
        public Vector2 at;                    // x, z of its parking places in the city
        public bool hangar;                   // the places are in his hangar (AirfieldBuilder), jets stand there too (MyJets)
    }

    public static readonly Lot[] All = Count(
        new Lot { id = "home", name = "Uyim", places = 3, at = new Vector2(-716f, 353f) },
        new Lot { id = "labzak", name = "Labzak avtoturargohi", places = 4, price = 350000000, at = new Vector2(-453f, 472f) },
        new Lot { id = "markaz", name = "Markaz avtoturargohi", places = 6, price = 900000000, at = new Vector2(192f, 6f) },
        new Lot { id = "angar", name = "Shaxsiy angar", places = 6, price = 10000000000, hangar = true });

    public static readonly Lot Hangar = Array.Find(All, l => l.hangar);

    public static int Places { get; private set; }

    static Lot[] Count(params Lot[] all)
    {
        int n = 0;
        foreach (var l in all) { l.first = n; n += l.places; }
        Places = n;
        return all;
    }

    /// The parking places of the city that belong to a car park: side by side in one row, the nearest to its point in the middle. Numbers of
    /// RoadNetwork.parking, in the order of the row. Empty for the home and the hangar, and when the city has no parking places there.
    public static int[] Row(RoadNetwork roads, Lot lot) => lot == null || lot.price <= 0 || lot.hangar ? Array.Empty<int>() : Row(roads, lot.at, lot.places);

    /// So many parking places side by side, the nearest to this point (x, z) in the middle.
    public static int[] Row(RoadNetwork roads, Vector2 at, int places)
    {
        if (!roads) return Array.Empty<int>();
        var all = roads.parking;
        int mid = -1; float best = 20f * 20f;
        for (int i = 0; i < all.Length; i++)
        {
            float d = new Vector2(all[i].pos.x - at.x, all[i].pos.z - at.y).sqrMagnitude;
            if (d < best) { best = d; mid = i; }
        }
        if (mid < 0) return Array.Empty<int>();
        Quaternion q = Quaternion.Euler(0f, all[mid].yaw, 0f); Vector3 ahead = q * Vector3.forward, side = q * Vector3.right;
        var row = new List<(float along, int i)>();
        for (int i = 0; i < all.Length; i++)
        {
            Vector3 d = all[i].pos - all[mid].pos;
            if (Mathf.Abs(Vector3.Dot(d, ahead)) < 0.6f && Mathf.Abs(Vector3.Dot(d, side)) < places * 3.2f && Mathf.Abs(Mathf.DeltaAngle(all[i].yaw, all[mid].yaw)) < 8f) row.Add((Vector3.Dot(d, side), i));
        }
        row.Sort((a, b) => Mathf.Abs(a.along).CompareTo(Mathf.Abs(b.along)));
        if (row.Count > places) row.RemoveRange(places, row.Count - places);
        row.Sort((a, b) => a.along.CompareTo(b.along));
        return row.ConvertAll(r => r.i).ToArray();
    }

    /// The lot of a place, null = there is no such place.
    public static Lot Of(int place)
    {
        if (place >= 0) foreach (var l in All) if (place < l.first + l.places) return l;
        return null;
    }
}
