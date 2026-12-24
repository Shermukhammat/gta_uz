using System.Collections.Generic;
using UnityEngine;

/// Finds the bench next to the player and lets him sit down on it. Sits on the Player object.
[RequireComponent(typeof(PlayerOnFoot))]
public class Benches : MonoBehaviour
{
    public static Benches Instance { get; private set; }
    /// A free bench is close enough right now.
    public bool Near { get; private set; }

    const float Cell = 16f, Reach = 1.7f;
    readonly Dictionary<long, List<int>> cells = new Dictionary<long, List<int>>();
    CityWorld world; PlayerOnFoot player; int found = -1; float next;

    void Awake() { Instance = this; player = GetComponent<PlayerOnFoot>(); }
    void OnDestroy() { if (Instance == this) Instance = null; }

    static long Key(int x, int z) => ((long)x << 32) ^ (uint)z;
    static int Of(float v) => Mathf.FloorToInt(v / Cell);

    bool Collect()
    {
        if (world) return true;
        world = FindAnyObjectByType<CityWorld>();
        if (!world || !world.data) { world = null; next = Time.time + 2f; return false; }
        var d = world.data;
        for (int i = 0; i < d.copies.Length; i++)
        {
            if (!d.models[d.copies[i].model].name.StartsWith("bench")) continue;
            long k = Key(Of(d.copies[i].pos.x), Of(d.copies[i].pos.z));
            if (!cells.TryGetValue(k, out var l)) cells[k] = l = new List<int>();
            l.Add(i);
        }
        return true;
    }

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.2f;
        Near = false; found = -1;
        if (Game.Mode != PlayerMode.OnFoot || player.Now != PlayerOnFoot.State.Walking || Wanted.Stars > 0 || !Collect()) return;
        found = Closest(transform.position, Reach);
        Near = found >= 0;
    }

    /// The closest bench that still stands, or -1.
    public int Closest(Vector3 p, float reach)
    {
        if (!Collect()) return -1;
        int best = -1, span = Mathf.CeilToInt(reach / Cell); float d2 = reach * reach;
        for (int x = Of(p.x) - span; x <= Of(p.x) + span; x++)
            for (int z = Of(p.z) - span; z <= Of(p.z) + span; z++)
                if (cells.TryGetValue(Key(x, z), out var l))
                    foreach (int i in l)
                    {
                        float d = (world.data.copies[i].pos - p).sqrMagnitude;
                        if (d < d2 && !world.Hidden(i)) { d2 = d; best = i; }
                    }
        return best;
    }

    public Vector3 PlaceOf(int bench, out Vector3 front) { var c = world.data.copies[bench]; front = Quaternion.Euler(0f, c.yaw, 0f) * Vector3.forward; return c.pos; }

    /// Sits down where he stands, not always in the middle.
    public void Sit()
    {
        if (found < 0 || world.Hidden(found)) return;
        Vector3 p = PlaceOf(found, out Vector3 f), side = new Vector3(f.z, 0f, -f.x);
        float along = Mathf.Clamp(Vector3.Dot(transform.position - p, side), -0.42f, 0.42f);
        player.SitOn(p + side * along + f * 0.04f, f);
        Near = false;
    }
}
