using System.Collections.Generic;
using UnityEngine;

/// A runway in the world. Made by AirfieldBuilder; whoever wants to land a plane finds it here.
public class Runway : MonoBehaviour
{
    public string title = "";
    public Vector3 a, b;                       // its ends, on the ground
    public float half = 22.5f;                 // of its width

    public static readonly List<Runway> All = new List<Runway>();

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public Vector3 Middle => (a + b) * 0.5f;
    /// An airliner needs more than the strip of the small hangar.
    public bool Takes(JetNumbers n) => !n.heavy || (half > 20f && Vector3.Distance(a, b) > 1000f);

    /// The runway with the shortest way for this plane, or the one that he marked on the map. from = the end that the plane comes to first.
    public static Runway For(JetFlight f, Vector3? mark, out Vector3 from, out Vector3 to)
    {
        Runway best = null; float least = float.MaxValue; from = to = default;
        foreach (var r in All)
        {
            if (!r || !r.Takes(f.numbers)) continue;
            bool his = mark.HasValue && Flat(r.Middle - mark.Value) < 750f;
            for (int k = 0; k < 2; k++)
            {
                Vector3 p = k == 0 ? r.a : r.b, q = k == 0 ? r.b : r.a; float way = Landing.Way(f, p, q) - (his ? 1e5f : 0f);
                if (way < least) { least = way; best = r; from = p; to = q; }
            }
        }
        return best;
    }

    static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }
}
