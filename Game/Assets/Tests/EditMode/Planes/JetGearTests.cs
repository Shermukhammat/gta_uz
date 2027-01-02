using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// The wheels of the planes: when they go up and come down by themselves, and how the legs and doors move. Runs without Unity too (Tools/sim).
public class JetGearTests
{
    const float Dt = 1f / 60f;
    static readonly string[] Planes = { "j10", "su57", "f22", "f35", "b787", "uzairways" };

    // ------------------------------------------------------------------ when
    class Pilot
    {
        public readonly JetFlight f; public readonly WheelRule rule = new WheelRule(); public float ground;
        public readonly List<float> changes = new List<float>(); public float time;
        public Pilot(bool heavy = false) : this(heavy ? JetNumbers.Liner(5f) : new JetNumbers()) { }
        public Pilot(JetNumbers n) { f = new JetFlight(n); f.Place(Vector3.zero, 0f); }
        public Pilot Air(float height, float speed, bool down = false)
        {
            f.position = new Vector3(0f, height + f.numbers.stand, 0f); f.velocity = Vector3.forward * speed; f.grounded = false; rule.Put(down); f.gearDown = down; return this;
        }
        public float Height => f.HeightOver(ground);
        public bool Step(JetInput i)
        {
            bool was = rule.Down;
            rule.Step(Dt, f, Height, i); f.gearDown = rule.Down; time += Dt;
            if (rule.Down != was) changes.Add(time);
            return f.Step(Dt, i, ground);
        }
        public void Run(float seconds, JetInput i) { for (float t = 0f; t < seconds; t += Dt) Assert.IsTrue(Step(i), $"broke after {time:F1} s at {f.velocity}"); }
    }

    [Test] public void GoUpSoonAfterTheStart([Values(false, true)] bool heavy)
    {
        var p = new Pilot(heavy); float t = 0f;
        while (p.rule.Down && t < 60f) { Assert.IsTrue(p.Step(new JetInput { throttle = 1f, pitch = 0.6f })); t += Dt; }
        Assert.IsFalse(p.rule.Down, "they never went up"); Assert.Greater(p.Height, 6f, "not on the runway"); Assert.Less(p.Height, 45f, "while it is still near enough to be seen");
        p.Run(15f, new JetInput { throttle = 1f, pitch = 0.5f }); Assert.AreEqual(1, p.changes.Count, "once");
    }

    [Test] public void ComeDownByThemselvesForALanding([Values(false, true)] bool heavy, [Values(-0.15f, -0.4f, -1f)] float stick, [Values(70f, 92f)] float speed)
    {
        var p = new Pilot(heavy).Air(140f, speed); float since = -1f, t = 0f;
        while (!p.f.grounded && t < 90f) { Assert.IsTrue(p.Step(new JetInput { throttle = 0.25f, pitch = stick }), $"broke at {p.f.velocity}, {p.Height:F0} m"); t += Dt; if (p.rule.Down && since < 0f) since = t; }
        Assert.IsTrue(p.f.grounded, "never landed"); Assert.AreEqual(1, p.changes.Count, "down once");
        Assert.Greater(t - since, heavy ? 7.6f : 3.7f, "they have to be all the way out before it touches the ground");
    }

    [Test] public void StayInWhileFlyingLow([Values(-0.5f, 0f)] float stick)
    {
        var p = new Pilot().Air(60f, 125f); p.Run(20f, new JetInput { throttle = 1f, pitch = stick }); Assert.AreEqual(0, p.changes.Count);
    }

    /// Slow and level above the roofs, with small movements of the thumb: they must not go up and down all the time.
    [Test] public void DoNotFlutter()
    {
        foreach (bool down in new[] { false, true })
        {
            var p = new Pilot().Air(50f, 85f, down);
            for (int k = 0; k < 24; k++) p.Run(1.5f, new JetInput { throttle = 0.45f, pitch = k % 2 == 0 ? 0.03f : -0.03f });
            Assert.LessOrEqual(p.changes.Count, 1, down ? "began with wheels" : "began without");
        }
    }

    /// The F-35 that stops in the air: out as soon as it is slow enough for them, and in again when it flies away.
    [Test] public void AreOutWhileItStandsOnItsJets()
    {
        var p = new Pilot(new JetNumbers { hovers = true }).Air(200f, 125f); p.f.SetHover(true); float fast = -1f, t = 0f;
        for (; t < 20f && p.f.Speed > 1f; t += Dt) { Assert.IsTrue(p.Step(default)); if (fast < 0f && p.rule.Down) fast = p.f.Speed; }
        Assert.That(fast, Is.InRange(40f, 100f), "m/s when they came out"); Assert.AreEqual(1, p.changes.Count); Assert.Greater(t - p.changes[0], 3.7f, "out before it stands");
        Assert.IsNotNull(p.rule.Toggle(p.f), "he can pull them in"); Assert.IsTrue(p.rule.Down);
        p.Run(5f, new JetInput { pitch = 1f, rise = 1f }); Assert.AreEqual(1, p.changes.Count, "they stay out while it moves about");
        p.f.SetHover(false); p.Run(1.5f, new JetInput { throttle = 0.9f }); Assert.IsFalse(p.rule.Down, "in again"); p.Run(12f, new JetInput { throttle = 0.9f }); Assert.AreEqual(2, p.changes.Count);
    }

    [Test] public void StayOutWhenItLeavesFromTheGround()
    {
        var p = new Pilot(new JetNumbers { hovers = true }); p.f.SetHover(true); p.Run(4f, new JetInput { rise = 0.3f }); Assert.Less(p.Height, 9f); Assert.IsTrue(p.rule.Down);
        p.f.SetHover(false); p.Run(0.4f, default); Assert.IsTrue(p.rule.Down, "not so near to the ground"); p.Run(6f, new JetInput { throttle = 1f }); Assert.IsFalse(p.rule.Down);
    }

    [Test] public void GoInWhenItGetsFast()
    {
        var p = new Pilot().Air(300f, 125f, true); p.Run(2f, new JetInput { throttle = 1f }); Assert.IsFalse(p.rule.Down);
    }

    [Test] public void GoUpAgainWhenHeDoesNotLandAfterAll()
    {
        var p = new Pilot().Air(40f, 80f, true); p.Run(1f, new JetInput { throttle = 0.4f, pitch = -0.2f }); Assert.IsTrue(p.rule.Down);
        p.Run(5f, new JetInput { throttle = 1f, pitch = 0.6f }); Assert.IsFalse(p.rule.Down);
    }

    [Test] public void AreNotLoweredInALoop()
    {
        var p = new Pilot().Air(900f, 150f);
        for (float t = 0f; t < 20f && p.Height > 60f; t += Dt) p.Step(new JetInput { burner = true, throttle = 1f, pitch = 1f, stunt = true });
        Assert.AreEqual(0, p.changes.Count);
    }

    [Test] public void TheButtonWinsForAWhile()
    {
        var p = new Pilot().Air(300f, 100f); Assert.IsNull(p.rule.Toggle(p.f)); Assert.IsTrue(p.rule.Down);
        p.Run(5f, new JetInput { throttle = 1f }); Assert.IsTrue(p.rule.Down, "his choice stays");
        Assert.IsNull(p.rule.Toggle(p.f)); Assert.IsFalse(p.rule.Down);
        p = new Pilot().Air(60f, 75f, true); Assert.IsNull(p.rule.Toggle(p.f)); p.Run(4f, new JetInput { throttle = 0.4f }); Assert.IsFalse(p.rule.Down);
        // He forgot it and wants to land much later: they come by themselves again.
        p.Run(WheelRule.Hold, new JetInput { throttle = 0.35f }); p.Run(6f, new JetInput { throttle = 0.25f, pitch = -0.4f }); Assert.IsTrue(p.rule.Down);
    }

    [Test] public void TheButtonSaysNoOnTheGroundAndWhenTooFast()
    {
        var p = new Pilot(); Assert.IsNotNull(p.rule.Toggle(p.f)); Assert.IsTrue(p.rule.Down);
        p = new Pilot().Air(400f, 190f); Assert.IsNotNull(p.rule.Toggle(p.f)); Assert.IsFalse(p.rule.Down);
    }

    [Test] public void TellsHimToSlowDown()
    {
        var p = new Pilot().Air(40f, 125f); p.Run(4f, new JetInput { throttle = 1f, pitch = -0.5f }); Assert.IsTrue(p.rule.TooFast);
        p.Run(3f, new JetInput { throttle = 1f }); Assert.IsFalse(p.rule.TooFast, "he only flies low");
    }

    // ------------------------------------------------------------------ how
    [System.Serializable] class Info { public JetGear.Part[] fold = new JetGear.Part[0]; public float foldTime, stand; public bool heavy; }
    static Info Read(string id) => JsonUtility.FromJson<Info>(File.ReadAllText(Path.Combine(Application.dataPath, "Planes", "Models", id + ".json")));

    [Test] public void EveryPlaneHasWheelsThatFold([ValueSource(nameof(Planes))] string id)
    {
        var i = Read(id); Assert.GreaterOrEqual(i.fold.Length, 8, "three legs, their doors and the dark bays"); Assert.Greater(i.foldTime, 2f); Assert.Less(i.foldTime, 9f);
        int moving = 0;
        foreach (var p in i.fold)
        {
            p.At(0f, out var at, out var turn); Assert.Less(Vector3.Distance(at, p.hinge), 1e-4f, "standing: at its hinge");
            Vector3 was = at; Quaternion old = turn; float far = 0f;
            for (int k = 1; k <= 200; k++) { p.At(k / 200f, out at, out turn); Assert.Less(Quaternion.Angle(turn, old), 6f, "a jump"); Assert.Less(Vector3.Distance(at, was), 0.05f, "a jump"); far += Quaternion.Angle(turn, old); was = at; old = turn; }
            if (far > 30f) moving++;
        }
        Assert.GreaterOrEqual(moving, 6, "three legs and their doors");
    }

    /// Reads the points and triangles of Blender/planes/gear.py: level 0 = everything standing, 1 = the same for far away, then the parts.
    static List<(Vector3[] p, List<int> t)> Shapes(string file)
    {
        using var r = new BinaryReader(File.OpenRead(Path.Combine(Application.dataPath, "Planes", "Models", file + ".kmesh")));
        r.ReadBytes(8); int n = r.ReadInt32(); var all = new List<(Vector3[], List<int>)>();
        for (int l = 0; l < n; l++)
        {
            int c = r.ReadInt32(), s = r.ReadInt32(); var p = new Vector3[c]; var t = new List<int>();
            for (int i = 0; i < c; i++) p[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            r.ReadBytes(c * 16);
            for (int k = 0; k < s; k++) { r.ReadBytes(r.ReadInt32()); int m = r.ReadInt32(); for (int i = 0; i < m; i++) t.Add(r.ReadInt32()); }
            all.Add((p, t));
        }
        return all;
    }

    /// The moment the parts take the place of the standing mesh nobody must see a jump.
    [Test] public void PartsBeginExactlyWhereTheStandingWheelsAre([ValueSource(nameof(Planes))] string id)
    {
        var i = Read(id); var s = Shapes(id + "_gear"); Assert.AreEqual(i.fold.Length + 2, s.Count, "a shape for every part");
        var there = new HashSet<Vector3Int>(); Vector3Int Cell(Vector3 p) => Vector3Int.RoundToInt(p * 50f);
        foreach (var p in s[0].p) for (int k = 0; k < 27; k++) there.Add(Cell(p) + new Vector3Int(k % 3 - 1, k / 3 % 3 - 1, k / 9 - 1));
        for (int k = 0; k < i.fold.Length - 1; k++)
        {
            i.fold[k].At(0f, out var at, out var turn); int off = 0;
            foreach (var p in s[k + 2].p) if (!there.Contains(Cell(at + turn * p))) off++;
            Assert.LessOrEqual(off, s[k + 2].p.Length / 100, $"part {k}: points that are not in the standing mesh");
        }
        float low = float.MaxValue; foreach (var p in s[0].p) low = Mathf.Min(low, p.y); Assert.AreEqual(-i.stand, low, 0.06f, "the wheels touch the ground");
        low = float.MaxValue; foreach (var p in s[1].p) low = Mathf.Min(low, p.y); Assert.AreEqual(-i.stand, low, 0.06f, "the far ones too");
    }

    /// Folded in, no wheel or leg may stick out of the body.
    [Test] public void EverythingIsInsideTheBodyAtTheEnd([ValueSource(nameof(Planes))] string id)
    {
        var i = Read(id); var s = Shapes(id + "_gear"); var body = Shapes(id)[0];
        // The lowest skin over a grid of 10 cm.
        const float Cell = 0.1f; var skin = new Dictionary<(int, int), float>();
        for (int k = 0; k < body.t.Count; k += 3)
        {
            Vector3 a = body.p[body.t[k]], b = body.p[body.t[k + 1]], c = body.p[body.t[k + 2]]; float d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z); if (Mathf.Abs(d) < 1e-7f) continue;
            int x0 = Mathf.CeilToInt(Mathf.Min(a.x, b.x, c.x) / Cell), x1 = Mathf.FloorToInt(Mathf.Max(a.x, b.x, c.x) / Cell), z0 = Mathf.CeilToInt(Mathf.Min(a.z, b.z, c.z) / Cell), z1 = Mathf.FloorToInt(Mathf.Max(a.z, b.z, c.z) / Cell);
            for (int x = x0; x <= x1; x++) for (int z = z0; z <= z1; z++)
            {
                float u = ((b.z - c.z) * (x * Cell - c.x) + (c.x - b.x) * (z * Cell - c.z)) / d, v = ((c.z - a.z) * (x * Cell - c.x) + (a.x - c.x) * (z * Cell - c.z)) / d; if (u < 0f || v < 0f || u + v > 1f) continue;
                float y = u * a.y + v * b.y + (1f - u - v) * c.y; if (!skin.TryGetValue((x, z), out float was) || y < was) skin[(x, z)] = y;
            }
        }
        int outside = 0, all = 0; float worst = 0f;
        for (int k = 0; k < i.fold.Length - 1; k++)
        {
            i.fold[k].At(1f, out var at, out var turn);
            foreach (var p in s[k + 2].p)
            {
                Vector3 q = at + turn * p; all++;
                float low = float.MaxValue; for (int x = -1; x <= 1; x++) for (int z = -1; z <= 1; z++) if (skin.TryGetValue((Mathf.RoundToInt(q.x / Cell) + x, Mathf.RoundToInt(q.z / Cell) + z), out float y)) low = Mathf.Min(low, y);
                float sticks = low - q.y; if (sticks > 0.04f) { outside++; worst = Mathf.Max(worst, sticks); }
            }
        }
        Assert.LessOrEqual(outside, all / 50, $"points under the skin, the worst by {worst:F2} m");
    }

    JetGear Made(string id)
    {
        var i = Read(id); var root = new GameObject("Gear"); var g = root.AddComponent<JetGear>(); g.time = i.foldTime; g.parts = i.fold;
        GameObject Under(Transform t, string name) { var o = new GameObject(name); o.transform.SetParent(t, false); return o; }
        g.standing = Under(root.transform, "Standing"); g.moving = Under(root.transform, "Moving");
        foreach (var p in g.parts) p.pivot = Under(g.moving.transform, "Part").transform;
        g.Put(true); return g;
    }

    [Test] public void LegsGoInAndComeOutAgain([ValueSource(nameof(Planes))] string id)
    {
        var g = Made(id);
        try
        {
            Assert.IsTrue(g.standing.activeSelf && !g.moving.activeSelf, "parked: one mesh");
            float t = 0f; while (!g.In && t < 20f) { g.Step(Dt, false); t += Dt; if (!g.In) Assert.IsTrue(!g.standing.activeSelf && g.moving.activeSelf, "the parts while it moves"); }
            Assert.AreEqual(g.time, t, 0.1f); Assert.IsFalse(g.standing.activeSelf || g.moving.activeSelf, "nothing is drawn when all is in");
            g.Step(Dt, true); Assert.IsTrue(g.moving.activeSelf);
            g.parts[0].At(1f - Dt / g.time, out var at, out _); Assert.Less(Vector3.Distance(at, g.parts[0].pivot.localPosition), 0.01f);
            t = 0f; while (!g.Out && t < 20f) { g.Step(Dt, true); t += Dt; }
            Assert.AreEqual(g.time, t, 0.1f); Assert.IsTrue(g.standing.activeSelf && !g.moving.activeSelf);
            g.Step(1f, false); g.Put(true); Assert.IsTrue(g.Out && g.standing.activeSelf && !g.moving.activeSelf, "at once");
        }
        finally { Object.DestroyImmediate(g.gameObject); }
    }

    [Test] public void TurnsRoundOnTheWay()
    {
        var g = Made("f35");
        try { g.Step(g.time * 0.5f, false); Assert.AreEqual(0.5f, g.K, 0.01f); g.Step(g.time * 0.2f, true); Assert.AreEqual(0.3f, g.K, 0.01f); }
        finally { Object.DestroyImmediate(g.gameObject); }
    }
}
