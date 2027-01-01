using System;
using System.Collections.Generic;
using UnityEngine;

/// From where one looks at a filling: a camera on a stand that only turns. When he walks behind something, another one that sees him takes over.
public class FillView
{
    public struct Spot { public Vector3 at; public int use; public Spot(Vector3 a, int u) { at = a; use = u; } }

    public Vector3 at { get; private set; }
    public Vector3 look { get; private set; }
    public int Cuts { get; private set; }
    /// He can be seen now.
    public bool Sees { get; private set; }
    /// Places that are left, for tests.
    public readonly List<Spot> spots = new List<Spot>(10);

    FuelPlan plan; int now; float blind, here;

    /// blocked: is there something of the city between two points that the plan does not know? May be null.
    public void Begin(FuelPlan p, bool walks, Func<Vector3, Vector3, bool> blocked)
    {
        plan = p; spots.Clear(); Cuts = 0; blind = here = 0f; now = -1;
        foreach (var v in p.views) Add(v.at, walks, blocked);
        var c = p.car; float up = p.ground;
        void Car(float x, float y, float z) { Vector3 q = c.W(new Vector3(x, 0f, z)); q.y = up + y; Add(q, walks, blocked); }
        if (walks) foreach (float side in new[] { -1f, 1f })
        {
            Car(side * (c.half + 1.9f), 1.9f, c.back - 1.7f); Car(side * (c.half + 2.0f), 1.8f, c.front + 1.8f); Car(side * (c.half + 3.0f), 2.0f, 0f); Car(side * (c.half + 0.75f), 1.95f, c.back - 2.6f); Car(side * (c.half + 0.75f), 1.95f, c.front + 2.6f);
        }
        if (spots.Count == 0 && p.views.Count > 0) spots.Add(new Spot(p.views[0].at, 0));
    }

    void Add(Vector3 p, bool walks, Func<Vector3, Vector3, bool> blocked)
    {
        foreach (var b in plan.blocks) if (b.Away(new Vector2(p.x, p.z)) < 0.10f) return;
        Vector3 to = Chest(plan.filler); if (blocked != null && blocked(p, to)) return;
        int use = 0; if (Free(p, to)) use += 3; if (Free(p, Chest(plan.holder))) use += 2; if (walks && Free(p, Chest(plan.door))) use += 2;
        // Close enough to see his hands, and from a side from where the car does not hide them.
        float far = Flat(p - plan.lid).magnitude; if (far > 5.2f) use -= 2; if (far < 1.2f) use -= 3;
        if (Free(p, plan.lid + plan.lidOut * 0.12f)) use += 2;
        spots.Add(new Spot(p, use));
    }

    static Vector3 Chest(FuelPlan.Place p) => p.at + Vector3.up * 1.15f;
    static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

    /// Is the line free of the things he walks round? Seen from above, a car may be looked over when both are high enough.
    bool Free(Vector3 a, Vector3 b)
    {
        for (int i = 0; i < plan.blocks.Count; i++)
        {
            Vector2 p = plan.blocks[i].In(new Vector2(a.x, a.z)), q = plan.blocks[i].In(new Vector2(b.x, b.z)), d = q - p; float t0 = 0f, t1 = 1f; bool hits = true;
            for (int k = 0; k < 2 && hits; k++)
            {
                float half = (k == 0 ? plan.blocks[i].wide : plan.blocks[i].half) - 0.02f;
                if (Mathf.Abs(d[k]) < 1e-5f) { hits = Mathf.Abs(p[k]) < half; continue; }
                float u = (-half - p[k]) / d[k], v = (half - p[k]) / d[k]; if (u > v) (u, v) = (v, u); t0 = Mathf.Max(t0, u); t1 = Mathf.Min(t1, v); hits = t0 < t1;
            }
            if (hits) return false;
        }
        return true;
    }

    /// Too close, too far, behind a thing: not from there.
    bool Good(Vector3 from, Vector3 chest) { float far = Flat(chest - from).magnitude; return far > 1.15f && far < 8.5f && Free(from, chest); }

    /// One picture. chest = the middle of him, work = what his hands do, near = how much it is about the hands, 0..1. true = it was cut to another place.
    public bool Step(Vector3 chest, Vector3 work, float near, float dt)
    {
        if (spots.Count == 0) return false;
        bool cut = false; here += dt;
        Sees = now >= 0 && Good(spots[now].at, chest); blind = Sees ? 0f : blind + dt;
        if (now < 0 || blind > 0.10f && here > 0.7f)
        {
            int best = -1; float most = -99f;
            for (int i = 0; i < spots.Count; i++)
            {
                if (i == now || !Good(spots[i].at, chest)) continue;
                float w = spots[i].use - Mathf.Abs(Flat(chest - spots[i].at).magnitude - 3.4f) * 0.35f;
                if (w > most) { most = w; best = i; }
            }
            if (best < 0 && now < 0) best = Best();
            if (best >= 0) { cut = now >= 0; now = best; at = spots[now].at; here = blind = 0f; Sees = Good(at, chest); if (cut) Cuts++; look = Aim(chest, work, near); return cut; }
        }
        look = Vector3.Lerp(look, Aim(chest, work, near), 1f - Mathf.Exp(-4.5f * Mathf.Min(dt, 0.1f)));
        return cut;
    }

    int Best() { int b = 0; for (int i = 1; i < spots.Count; i++) if (spots[i].use > spots[b].use) b = i; return b; }
    static Vector3 Aim(Vector3 chest, Vector3 work, float near) => Vector3.Lerp(chest, (chest + work * 2f) / 3f, near);
}
