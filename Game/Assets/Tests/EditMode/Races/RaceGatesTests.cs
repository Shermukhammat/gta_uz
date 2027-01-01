using NUnit.Framework;
using UnityEngine;

/// The gates of light and the arrows at the bends, on the real streets.
public class RaceGatesTests
{
    [TestCase("xiyobon")] [TestCase("chilonzor")] [TestCase("halqa")] [TestCase("tungi")]
    public void TheGatesStandBesideTheRoad(string id)
    {
        var c = RaceCourseTests.Course(id); var run = new RaceRun(Races.Of(id), c); run.Add("Siz", null, RaceRun.Grid(c, 0, out _), true); var s = new RaceGates.Shape();
        for (int g = 0; g < run.gates.Length; g++)
        {
            s.Clear(); bool last = g == run.gates.Length - 1; RaceGates.Gate(s, c, run.gates[g], last); int i = c.Near(run.gates[g]); Vector3 right = Vector3.Cross(Vector3.up, c.way[i]).normalized;
            Assert.AreEqual(s.v.Count, s.c.Count); foreach (int k in s.t) Assert.Less(k, s.v.Count); Assert.Less(s.v.Count, 700); if (last) Assert.Greater(s.v.Count, 100, "the last one carries the flag");
            foreach (var p in s.v) { Assert.IsFalse(float.IsNaN(p.x + p.y + p.z)); Assert.That(p.y - c.at[i].y, Is.InRange(-1f, 7f)); Assert.Less(Vector3.Distance(p, c.at[i]), 20f); }
            // The pillars: nobody has to drive through them.
            for (int k = 0; k < 16; k++) { float side = Vector3.Dot(s.v[k] - c.at[i], right); Assert.IsTrue(side < -c.left[i] - 1.1f || side > c.right[i] + 1.1f, $"{id} {g}: a pillar {side:0.0} m beside the line, the road is {-c.left[i]:0.0} to {c.right[i]:0.0}"); }
        }
    }

    [TestCase("xiyobon", 4)] [TestCase("chilonzor", 4)] [TestCase("halqa", 4)] [TestCase("tungi", 5)]
    public void EveryBendHasItsArrows(string id, int least)
    {
        var c = RaceCourseTests.Course(id); var turns = RaceGates.Turns(c); var s = new RaceGates.Shape(); var line = new System.Text.StringBuilder();
        foreach (var t in turns)
        {
            line.Append($" {t.from:0}-{t.to:0} {(t.side > 0 ? "right" : "left")} {t.angle:0}°"); s.Clear(); RaceGates.Arrows(s, c, t); Assert.AreEqual(24, s.v.Count); Assert.That(t.angle, Is.InRange(28f, 150f));
            Vector3 mid = Vector3.zero; foreach (var p in s.v) mid += p / s.v.Count;
            foreach (var p in s.v) for (int i = 0; i < c.Count; i++)
            {
                Vector3 d = p - c.at[i]; if (Mathf.Abs(d.x * c.way[i].x + d.z * c.way[i].z) > 2f) continue; float side = d.x * c.way[i].z - d.z * c.way[i].x;
                Assert.IsTrue(side < -c.left[i] - 1f || side > c.right[i] + 1f, $"{id}: an arrow on the course at {p}, {side:0.0} m beside the line");
            }
            Assert.Less(Vector3.Distance(mid, c.Point(t.from)), 75f, $"{id}: arrows far from the bend at {mid}");
            // He drives towards them, and they point to where the street goes.
            Assert.Greater(Vector3.Dot(mid - c.Point(t.from), c.way[c.Near(t.from)]), 4f); Vector3 right = Vector3.Cross(Vector3.up, c.way[c.Near(t.from)]), exit = c.Point(t.to + 15f) - c.Point(t.from); Assert.Greater(Vector3.Dot(exit, right) * t.side, 0f);
        }
        System.Console.WriteLine($"{id}: {turns.Count} bends,{line}"); Assert.GreaterOrEqual(turns.Count, least);
    }
}
