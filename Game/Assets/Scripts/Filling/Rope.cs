using UnityEngine;

/// A hose or a cable between two ends: it hangs, lies on the ground, follows the hand and comes to rest. Points at a fixed distance, no garbage.
public class Rope
{
    public readonly Vector3[] at;
    readonly Vector3[] was;
    /// Whole length in metres. It may change while it is used: the drum in the pump gives and takes.
    public float length = 3f;
    public float radius = 0.014f, floor;
    /// Something it must not go through, up to this height.
    public WalkWay.Block block; public float blockTop;
    /// It may not lie under that thing either: it goes round it.
    public bool solid;
    /// A kerb it may lie on (none when it has no width), and the height of its top.
    public WalkWay.Block step; public float stepTop;
    /// Nothing moves: no need to draw it anew.
    public bool Calm { get; private set; }

    const float Beat = 1f / 60f, Stiff = 1.7f;                          // one step, s; two links are at least so many link lengths long: no sharp folds
    const int Rounds = 14;
    float rest, late;
    Vector3 endA, endB;

    public Rope(int points) { at = new Vector3[points]; was = new Vector3[points]; }

    float Link => length / (at.Length - 1);
    /// The lowest its middle can be here.
    float Low(Vector3 p) => radius + (step.wide > 0f && stepTop > floor && step.Away(new Vector2(p.x, p.z)) < radius ? stepTop : floor);

    /// Puts it there at once: along the corners of a way, hanging in between.
    public void Lay(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB)
    {
        float far = Vector3.Distance(a, b), bow = Mathf.Max(0.2f, (length - far) * 0.6f); int n = at.Length - 1;
        Vector3 a1 = a + outA * bow * 0.6f + Vector3.down * bow, b1 = b + outB * bow * 0.6f + Vector3.down * bow;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n, u = 1f - t;
            at[i] = u * u * u * a + 3f * u * u * t * a1 + 3f * u * t * t * b1 + t * t * t * b;
            at[i].y = Mathf.Max(at[i].y, Low(at[i])); was[i] = at[i];
        }
        Settle(a, outA, b, outB);
    }

    void Settle(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB)
    {
        endA = a; endB = b; Wake();
        for (int i = 0; i < 90; i++) Beats(a, outA, b, outB);
    }

    /// The same, but round these corners (the first so many of them). It lies on the ground between them.
    public void Lay(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB, Vector3[] bends, int count)
    {
        if (count == 0) { Lay(a, outA, b, outB); return; }
        int n = at.Length - 1; float whole = 0f; Vector3 p = a; for (int i = 0; i <= count; i++) { Vector3 q = i < count ? bends[i] : b; whole += Vector3.Distance(p, q); p = q; }
        int leg = 0; float done = 0f; p = a; Vector3 to = bends[0];
        for (int i = 0; i <= n; i++)
        {
            float want = whole * i / n, far = Vector3.Distance(p, to);
            while (leg < count && want > done + far) { done += far; p = to; leg++; to = leg < count ? bends[leg] : b; far = Vector3.Distance(p, to); }
            at[i] = Vector3.Lerp(p, to, far < 1e-4f ? 1f : (want - done) / far); at[i].y = Mathf.Max(at[i].y, Low(at[i])); was[i] = at[i];
        }
        Settle(a, outA, b, outB);
    }

    public void Wake() { Calm = false; rest = 0f; }

    /// One picture. outA and outB: the way it leaves its ends.
    public void Step(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB, float dt)
    {
        if ((a - endA).sqrMagnitude + (b - endB).sqrMagnitude > 1e-8f) Wake();
        if (Calm) return;
        Vector3 fromA = endA, fromB = endB;
        late = Mathf.Min(late + dt, 0.05f);
        int beats = Mathf.FloorToInt(late / Beat); late -= beats * Beat;
        for (int i = 1; i <= beats; i++) { float k = i / (float)beats; Beats(Vector3.Lerp(fromA, a, k), outA, Vector3.Lerp(fromB, b, k), outB); }
        if (beats > 0) { endA = a; endB = b; }
        else { at[0] = a; at[at.Length - 1] = b; }
    }

    void Beats(Vector3 a, Vector3 outA, Vector3 b, Vector3 outB)
    {
        int n = at.Length - 1; float link = Link, fast = 0f;
        for (int i = 1; i < n; i++)
        {
            Vector3 go = (at[i] - was[i]) * 0.965f;
            if (at[i].y <= Low(at[i]) + 0.002f) { go.x *= 0.55f; go.z *= 0.55f; }          // it drags over the ground
            was[i] = at[i];
            at[i] += Vector3.ClampMagnitude(go + Vector3.down * (9.8f * Beat * Beat), 0.25f);
        }
        for (int r = 0; r < Rounds; r++)
        {
            at[0] = a; at[1] = a + outA * link; at[n] = b; at[n - 1] = b + outB * link;
            for (int i = 1; i < n - 1; i++) Hold(i, i + 1, link, i == 1, i + 1 == n - 1, false);
            for (int i = 1; i < n - 2; i++) Hold(i, i + 2, link * Stiff, i == 1, i + 2 == n - 1, true);
            for (int i = n - 2; i > 0; i--) Hold(i, i + 1, link, i == 1, i + 1 == n - 1, false);
            for (int i = 2; i < n - 1; i++) { float low = Low(at[i]); if (at[i].y < low) at[i].y = low; if (blockTop > 0f) Out(ref at[i]); }
        }
        for (int i = 2; i < n - 1; i++) fast = Mathf.Max(fast, (at[i] - was[i]).sqrMagnitude);
        rest = fast < 0.0008f * 0.0008f ? rest + Beat : 0f;
        if (rest > 0.25f) Calm = true;
    }

    /// Two points at this distance. least: only not closer.
    void Hold(int i, int k, float want, bool fixI, bool fixK, bool least)
    {
        Vector3 d = at[k] - at[i]; float far = d.magnitude;
        if (far < 1e-5f || least && far >= want || fixI && fixK) return;
        d *= (far - want) / far;
        if (fixI) at[k] -= d; else if (fixK) at[i] += d; else { at[i] += d * 0.5f; at[k] -= d * 0.5f; }
    }

    void Out(ref Vector3 p)
    {
        if (p.y > blockTop || p.y < floor + 0.12f && !solid) return;              // what lies on the ground may lie under the car
        var q = block.In(new Vector2(p.x, p.z)); float x = block.wide + radius - Mathf.Abs(q.x), y = block.half + radius - Mathf.Abs(q.y);
        if (x <= 0f || y <= 0f) return;
        if (x < y) q.x += x * (q.x < 0f ? -1f : 1f); else q.y += y * (q.y < 0f ? -1f : 1f);
        var w = block.Out(q); p.x = w.x; p.z = w.y;
    }
}
