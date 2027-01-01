using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// Gates, laps, places and prizes of a race.
public class RaceRunTests
{
    static RaceRun New(string id, out RaceCourse c)
    {
        c = RaceCourseTests.Course(id); var r = new RaceRun(Races.Of(id), c);
        r.Add("Bobur", null, RaceRun.Grid(c, 0, out _)); r.Add("Siz", null, RaceRun.Grid(c, 1, out _), true); r.Go(); return r;
    }

    [TestCase("xiyobon")] [TestCase("chilonzor")] [TestCase("halqa")] [TestCase("tungi")]
    public void TheGatesLeadRoundTheCourse(string id)
    {
        var r = New(id, out var c); float last = RaceRun.Line; var line = new System.Text.StringBuilder();
        foreach (float g in r.gates) { Assert.Greater(g - last, 50f, $"{id}: two gates side by side at {g}"); Assert.Less(g - last, 340f, $"{id}: nothing for a long way before {g}"); line.Append($" {g:0}"); last = g; }
        Assert.AreEqual(r.Finish, last, 0.01f); System.Console.WriteLine($"{id}: {r.gates.Length} gates,{line}");
        if (r.plan.laps > 1) { int per = r.gates.Length / r.plan.laps; for (int i = 0; i + per < r.gates.Length; i++) Assert.AreEqual(r.gates[i] + c.Length, r.gates[i + per], 0.01f, "the gates stand elsewhere in the next lap"); }
    }

    /// Drives the player along the line; every: metres for each step.
    static void Drive(RaceRun r, RaceCourse c, float from, float to, float side = 0f, float speed = 25f)
    {
        for (float s = from; s < to; s += speed * 0.02f) r.Step(0.02f, c.Point(s, side), c.way[c.Near(s)] * speed);
    }

    [Test]
    public void HeDrivesThreeLapsAndArrives()
    {
        var r = New("xiyobon", out var c); Drive(r, c, 20f, c.Length * 0.5f); Assert.AreEqual(1, r.Lap); Assert.Greater(r.Next, 0);
        Drive(r, c, c.Length * 0.5f, c.Length + 60f); Assert.AreEqual(2, r.Lap); Drive(r, c, c.Length + 60f, 2f * c.Length + 60f); Assert.AreEqual(3, r.Lap); Assert.IsFalse(r.Me.Home);
        Drive(r, c, 2f * c.Length + 60f, 3f * c.Length + 60f); Assert.IsTrue(r.Me.Home); Assert.AreEqual(1, r.Me.place); Assert.AreEqual(r.Time, r.Me.time, 3f);
    }

    [Test]
    public void AShortCutDoesNotCount()
    {
        // Across the block: from the first street straight to the last one, the gates between them are missing.
        var r = New("xiyobon", out var c); Drive(r, c, 20f, 70f); int next = r.Next; float metres = r.Me.metres; Vector3 a = c.Point(70f), b = c.Point(c.Length - 60f);
        for (float t = 0f; t < 1f; t += 0.004f) r.Step(0.02f, Vector3.Lerp(a, b, t), (b - a).normalized * 25f);
        Drive(r, c, c.Length - 60f, c.Length + 40f);
        Assert.AreEqual(next, r.Next); Assert.Less(r.Me.metres, r.gates[next] + 1f); Assert.AreEqual(1, r.Lap); Assert.GreaterOrEqual(r.Me.metres, metres - 60f);
    }

    [Test]
    public void WhoLeavesTheCourseIsOutAfterAWhile()
    {
        var r = New("chilonzor", out var c); Drive(r, c, 20f, 200f); Vector3 aside = c.Point(200f, 60f);
        for (float t = 0f; t < RaceRun.Patience - 1f; t += 0.02f) r.Step(0.02f, aside, Vector3.zero);
        Assert.IsFalse(r.Me.gone); Assert.Greater(r.Lost, 10f); Drive(r, c, 205f, 230f); Assert.AreEqual(0f, r.Lost, "back on the road");
        for (float t = 0f; t < RaceRun.Patience + 1f; t += 0.02f) r.Step(0.02f, aside, Vector3.zero);
        Assert.IsTrue(r.Me.gone); Assert.AreEqual(2, r.Me.place);
    }

    [Test]
    public void TheWrongWayIsNoticed()
    {
        var r = New("halqa", out var c); Drive(r, c, 20f, 300f); for (float s = 300f; s > 240f; s -= 0.4f) r.Step(0.02f, c.Point(s), -c.way[c.Near(s)] * 20f);
        Assert.Greater(r.Wrong, 1.5f); Drive(r, c, 240f, 260f); Assert.AreEqual(0f, r.Wrong);
    }

    [Test]
    public void PlacesAndPrizes()
    {
        var c = RaceCourseTests.Course("halqa"); var p = Races.Of("halqa"); var r = new RaceRun(p, c);
        var a = r.Add("A", null, 100f); var b = r.Add("B", null, 90f); var me = r.Add("Siz", null, 80f, true); var d = r.Add("D", null, 70f); r.Go();
        b.metres = 500f; a.metres = 400f; d.metres = 20f; d.gone = true; r.Step(0.02f, c.Point(80f), Vector3.zero);
        Assert.AreEqual(1, b.place); Assert.AreEqual(2, a.place); Assert.AreEqual(3, me.place); Assert.AreEqual(4, d.place);
        a.metres = r.Finish + 1f; r.Step(0.02f, c.Point(80f), Vector3.zero); b.metres = r.Finish + 5f; r.Step(0.02f, c.Point(80f), Vector3.zero);
        Assert.AreEqual(1, a.place, "who arrived first stays first"); Assert.AreEqual(2, b.place);
        Assert.AreEqual(p.prize, RaceRun.Prize(p, 1)); Assert.Greater(RaceRun.Prize(p, 2), p.fee); Assert.AreEqual(p.fee, RaceRun.Prize(p, 3)); Assert.AreEqual(0, RaceRun.Prize(p, 4));
        Assert.Less(r.Hurry(a), 1f);
    }

    [TestCase("xiyobon")] [TestCase("chilonzor")] [TestCase("halqa")] [TestCase("tungi")]
    public void TheCarsStandBesideEachOtherBeforeTheLine(string id)
    {
        var c = RaceCourseTests.Course(id); var at = new List<Vector3>();
        for (int k = 0; k < 5; k++)
        {
            float s = RaceRun.Grid(c, k, out float side); int i = c.Near(s); Assert.GreaterOrEqual(s, 3f); Assert.LessOrEqual(s, RaceRun.Line - 5f); Assert.LessOrEqual(Mathf.Abs(c.bend[i]), 1f / 60f, $"{id}: they stand in a bend");
            Assert.GreaterOrEqual(side, -c.left[i] - 0.01f); Assert.LessOrEqual(side, c.right[i] + 0.01f);
            Vector3 p = c.Point(s, side), w = c.way[i], r = new Vector3(w.z, 0f, -w.x);
            foreach (var q in at) { Vector3 v = p - q; Assert.IsTrue(Mathf.Abs(Vector3.Dot(v, r)) > 2.6f || Mathf.Abs(Vector3.Dot(v, w)) > 5.4f, $"{id}: car {k} stands in another one"); }
            at.Add(p);
        }
    }
}
