using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The small things a filling is made of: the way round boxes, the play of steps, the hose.
public class FillingPartsTests
{
    static List<WalkWay.Block> Boxes(params WalkWay.Block[] b) => new List<WalkWay.Block>(b);

    [Test]
    public void AFreeWayIsStraight()
    {
        var way = new List<Vector2>(); Assert.IsTrue(WalkWay.Find(new Vector2(0, 0), new Vector2(0, 9), Boxes(new WalkWay.Block(new Vector3(3, 0, 4), 0f, 1f, 2f)), 0.3f, way)); Assert.AreEqual(1, way.Count); Assert.AreEqual(new Vector2(0, 9), way[0]);
    }

    [Test]
    public void HeWalksRoundACarTheShorterWay([Values(0f, 30f, 90f, 200f)] float yaw)
    {
        // A car stands between them, its left side is nearer.
        var q = Quaternion.Euler(0f, yaw, 0f); var car = new WalkWay.Block(q * new Vector3(0.5f, 0f, 0f), yaw, 0.9f, 2.3f); Vector3 a = q * new Vector3(0f, 0f, -4f), b = q * new Vector3(0f, 0f, 4f); var way = new List<Vector2>();
        Assert.IsTrue(WalkWay.Find(new Vector2(a.x, a.z), new Vector2(b.x, b.z), Boxes(car), 0.3f, way)); Assert.AreEqual(3, way.Count);
        for (int i = 0; i < 2; i++) { var p = Quaternion.Inverse(q) * new Vector3(way[i].x, 0f, way[i].y); Assert.Less(p.x, -0.69f, "on the left"); Assert.Greater(p.x, -0.80f, "close to it"); }
    }

    [Test]
    public void WhoStandsCloseToItWalksOn()
    {
        // 15 cm from the car, 30 would be wanted: he is not stuck.
        var car = new WalkWay.Block(Vector3.zero, 0f, 0.9f, 2.3f); var way = new List<Vector2>(); Assert.IsTrue(WalkWay.Find(new Vector2(-1.05f, 0f), new Vector2(1.05f, 0f), Boxes(car), 0.3f, way)); Assert.AreEqual(3, way.Count);
    }

    [Test]
    public void BetweenTwoWallsThereIsNoWay()
    {
        var way = new List<Vector2>(); var wall = Boxes(new WalkWay.Block(new Vector3(0, 0, 2), 0f, 5f, 0.2f), new WalkWay.Block(new Vector3(0, 0, -2), 0f, 5f, 0.2f), new WalkWay.Block(new Vector3(5, 0, 0), 0f, 0.2f, 2.2f), new WalkWay.Block(new Vector3(-5, 0, 0), 0f, 0.2f, 2.2f));
        Assert.IsFalse(WalkWay.Find(Vector2.zero, new Vector2(0, 9), wall, 0.3f, way)); Assert.AreEqual(1, way.Count, "straight on, somebody else decides");
    }

    // ------------------------------------------------------------------ the play
    readonly List<string> said = new List<string>(); bool open;
    IEnumerator Seconds(Acts a, string word, float s) { for (float t = 0f; t < s; t += a.Dt) yield return null; said.Add(word); }
    IEnumerator Scene(Acts a) { yield return Seconds(a, "goes", 1f); yield return Seconds(a, "takes", 0.5f); while (!open) yield return Acts.Waits; yield return Seconds(a, "back", 1f); said.Add("end"); }

    [Test]
    public void StepsFollowEachOther()
    {
        said.Clear(); open = false; var a = new Acts(); a.Begin(Scene(a)); int n = 0;
        while (said.Count < 2 && n < 500) { Assert.IsTrue(a.Step(0.02f)); n++; }
        Assert.That(n, Is.InRange(74, 79)); for (int i = 0; i < 100; i++) Assert.IsTrue(a.Step(0.02f)); Assert.AreEqual(2, said.Count, "it waits");
        open = true; n = 0; while (a.Step(0.02f)) n++; Assert.That(n, Is.InRange(49, 53)); Assert.AreEqual("goes takes back end", string.Join(" ", said)); Assert.IsFalse(a.Runs);
    }

    [Test]
    public void InAHurryAllIsDoneAtOnceUpToTheNextWait()
    {
        said.Clear(); open = false; var a = new Acts(); a.Begin(Scene(a)); a.Step(0.02f); a.Skip(); Assert.IsTrue(a.Step(0.02f)); Assert.AreEqual("goes takes", string.Join(" ", said)); Assert.IsFalse(a.Hurry, "over with the wait");
        open = true; a.Step(0.02f); Assert.AreEqual(2, said.Count, "at his usual pace again"); a.Skip(); Assert.IsFalse(a.Step(0.02f)); Assert.AreEqual("end", said[said.Count - 1]);
    }

    // ------------------------------------------------------------------ the hose
    static void Sound(Rope r, Vector3 a, Vector3 b)
    {
        float sum = 0f; for (int i = 0; i < r.at.Length; i++) { Assert.IsFalse(float.IsNaN(r.at[i].x + r.at[i].y + r.at[i].z)); if (i > 0) sum += Vector3.Distance(r.at[i], r.at[i - 1]); if (i > 1 && i < r.at.Length - 2) Assert.GreaterOrEqual(r.at[i].y, r.floor + r.radius - 0.002f, "above the ground"); }
        Assert.Less(Vector3.Distance(r.at[0], a), 1e-4f); Assert.Less(Vector3.Distance(r.at[r.at.Length - 1], b), 1e-4f); Assert.AreEqual(r.length, sum, r.length * 0.06f, "as long as it is");
        for (int i = 2; i < r.at.Length; i++) Assert.Greater(Vector3.Distance(r.at[i], r.at[i - 2]), r.length / (r.at.Length - 1) * 1.15f, "no sharp fold");
    }

    [Test]
    public void AHoseHangsAndComesToRest([Values(1.7f, 2.4f, 3.4f)] float length)
    {
        var r = new Rope(24) { length = length, floor = 2f }; Vector3 a = new Vector3(0f, 2.6f, 0f), b = new Vector3(0.9f, 2.85f, 0.7f); r.Lay(a, Vector3.right, b, new Vector3(-0.64f, -0.77f, 0f)); Sound(r, a, b);
        int n = 0; while (!r.Calm && n < 600) { r.Step(a, Vector3.right, b, new Vector3(-0.64f, -0.77f, 0f), 1f / 60f); n++; } Assert.Less(n, 400, "it rests"); Sound(r, a, b);
    }

    [Test]
    public void ItFollowsTheHandAndStaysOutOfTheCar()
    {
        var r = new Rope(28) { length = 5.2f, floor = 0f, blockTop = 1.4f, block = new WalkWay.Block(new Vector3(0f, 0f, 0f), 0f, 0.9f, 2.25f) }; Vector3 a = new Vector3(0.32f, 1.42f, 2.9f), out_ = Vector3.left, b = new Vector3(0.6f, 0.7f, 2.7f);
        r.Lay(a, out_, b, Vector3.down);
        // round the corner of the nose to the left wing in two seconds
        Vector3[] way = { b, new Vector3(-0.3f, 0.95f, 2.75f), new Vector3(-1.3f, 0.95f, 2.5f), new Vector3(-1.15f, 0.8f, 1.2f) };
        for (int k = 0; k < 3; k++) for (int i = 1; i <= 40; i++) { r.Step(a, out_, Vector3.Lerp(way[k], way[k + 1], i / 40f), Vector3.down, 1f / 60f); }
        b = way[3]; for (int i = 0; i < 300; i++) r.Step(a, out_, b, Vector3.down, 1f / 60f); Sound(r, a, b);
        int inside = 0; foreach (var p in r.at) if (r.block.Away(new Vector2(p.x, p.z)) < -0.05f && p.y > 0.2f) inside++; Assert.LessOrEqual(inside, 1, "through the car");
    }

    [Test]
    public void ItLiesOnTheKerbOfThePumps()
    {
        // the kerb is 0.75 m wide before the box and 17 cm high, the car stands on the road
        var r = new Rope(20) { length = 2.9f, floor = 1f, step = new WalkWay.Block(Vector3.zero, 30f, 0.75f, 4.2f), stepTop = 1.17f }; var q = Quaternion.Euler(0f, 30f, 0f);
        Vector3 a = q * new Vector3(0.29f, 1.6f, 0f), b = q * new Vector3(1.55f, 1.8f, 0.5f), out_ = q * Vector3.right; r.Lay(a, out_, b, Vector3.down); for (int i = 0; i < 400; i++) r.Step(a, out_, b, Vector3.down, 1f / 60f);
        int on = 0, off = 0; for (int i = 2; i < r.at.Length - 2; i++) { var p = r.at[i]; if (r.step.Away(new Vector2(p.x, p.z)) < -0.01f) { Assert.GreaterOrEqual(p.y, 1.17f + r.radius - 0.004f, "not inside the kerb"); if (p.y < 1.2f) on++; } else if (p.y < 1.03f) off++; }
        Assert.Greater(on, 1, "it lies on the kerb"); Assert.Greater(off, 1, "and on the road"); Assert.IsTrue(r.Calm);
    }

    /// The cable of a charging post has no kerb, and much of the city lies lower than 0.
    [Test]
    public void WithoutAKerbItLiesOnTheGroundHoweverLowThatIs([Values(-3f, 0f, 2.5f)] float ground)
    {
        var r = new Rope(20) { length = 4f, floor = ground }; Vector3 a = new Vector3(0f, ground + 1.42f, 0f), b = new Vector3(1.9f, ground + 0.85f, 0.8f); r.Lay(a, Vector3.left, b, Vector3.down);
        for (int i = 0; i < 400; i++) r.Step(a, Vector3.left, b, Vector3.down, 1f / 60f);
        float low = float.MaxValue, high = float.MinValue; foreach (var p in r.at) { low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y); }
        Assert.AreEqual(ground + r.radius, low, 0.004f, "it lies on the ground"); Assert.LessOrEqual(high, a.y + 0.06f, "nothing of it is above the post's end");
    }

    [Test]
    public void ARestingHoseCostsNothing()
    {
        var r = new Rope(24) { length = 2.2f }; Vector3 a = new Vector3(0f, 0.6f, 0f), b = new Vector3(0.9f, 0.85f, 0.7f); r.Lay(a, Vector3.right, b, Vector3.down); for (int i = 0; i < 600; i++) r.Step(a, Vector3.right, b, Vector3.down, 1f / 60f);
        Assert.IsTrue(r.Calm); var was = r.at[9]; r.Step(a, Vector3.right, b, Vector3.down, 1f / 60f); Assert.AreEqual(was, r.at[9]); r.Step(a, Vector3.right, b + Vector3.up * 0.1f, Vector3.down, 1f / 60f); Assert.IsFalse(r.Calm, "the hand moves");
    }

    // ------------------------------------------------------------------ the tools in his hand
    [Test]
    public void ToolsAreSolidThings([Values(0, 1, 2, 3, 4)] int tool)
    {
        var m = ToolMesh.Of(tool); var v = m.vertices; var n = m.normals; var t = m.triangles; Assert.AreEqual(v.Length, n.Length); Assert.AreEqual(v.Length, m.colors32.Length); Assert.That(t.Length / 3, Is.InRange(250, 900));
        Vector3 lo = v[0], hi = v[0]; foreach (var p in v) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
        for (int i = 0; i < t.Length; i += 3)
        {
            Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]); if (face.sqrMagnitude < 1e-14f) continue;
            Assert.Greater(Vector3.Dot(face.normalized, (n[t[i]] + n[t[i + 1]] + n[t[i + 2]]).normalized), 0.5f, "triangle " + i / 3 + " looks inwards");
        }
        Assert.That(hi.z, Is.InRange(0.21f, 0.26f), "reaches into the hole"); Assert.That(lo.y, Is.InRange(-0.15f, -0.07f)); Assert.Less(Mathf.Max(hi.x, -lo.x), 0.05f); Assert.AreSame(m, ToolMesh.Of(tool), "made once");
    }

    [Test]
    public void TheHoseLeavesTheHandleWhereThePlanSays([Values(0, 3, 4)] int tool)
    {
        float near = 1f; foreach (var p in ToolMesh.Of(tool).vertices) near = Mathf.Min(near, (p - (FuelPlan.Tail + FuelPlan.TailOut * 0.045f)).magnitude); Assert.Less(near, 0.02f);
    }
}
