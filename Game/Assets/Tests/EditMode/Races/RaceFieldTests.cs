using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// Who races against the player, and what his own car does at the start line.
public class RaceFieldTests
{
    static List<CarSpec> Cars()
    {
        var all = new List<CarSpec>(); var some = new GameObject("any prefab");
        foreach (string id in new[] { "nexia1", "nexia2", "nexia3", "spark", "cobalt", "onix", "tracker", "tico", "matiz", "damas", "lacetti", "gentra", "malibu1", "malibu2", "equinox", "k5", "tesla", "yuanup", "chazor", "han", "zeekr", "l07", "l07h", "s07", "s07h" })
        { var s = ScriptableObject.CreateInstance<CarSpec>(); CarSpecLibrary.Fill(s, id); s.id = id; s.prefab = some; all.Add(s); }
        return all;
    }

    [Test]
    public void TheOthersHaveCarsOfHisClass()
    {
        var cars = Cars(); var rnd = new System.Random(7); var bad = new List<string>();
        foreach (var mine in cars)
            for (int again = 0; again < 20; again++)
            {
                var got = RaceField.Pick(cars, mine, 4, rnd); Assert.AreEqual(4, got.Count); if (mine.id != "han" && mine.id != "zeekr" && mine.id != "damas" && mine.id != "tico" && mine.id != "matiz") CollectionAssert.AllItemsAreUnique(got);
                var ratio = got.Select(c => RaceField.Strength(c) / RaceField.Strength(mine)).ToArray();
                if (again == 0) System.Console.WriteLine($"{mine.id} {RaceField.Strength(mine):0} W/kg against {string.Join(", ", got.Select((c, i) => $"{c.id} {ratio[i]:0.00}"))}");
                for (int i = 0; i < 4; i++) if (ratio[i] < 0.63f || ratio[i] > 1.6f) bad.Add($"{mine.id} against {got[i].id}: {ratio[i]:0.00}");
                for (int i = 1; i < 4; i++) Assert.LessOrEqual(ratio[i - 1], ratio[i], "the slowest stands in front");
            }
        CollectionAssert.IsEmpty(bad.Distinct());
    }

    [Test]
    public void WithFewCarsSomeComeTwice()
    {
        var few = Cars().Take(2).ToList(); var got = RaceField.Pick(few, few[0], 4, new System.Random(1));
        Assert.AreEqual(4, got.Count); Assert.AreEqual(2, got.Distinct().Count());
        CollectionAssert.IsEmpty(RaceField.Pick(new List<CarSpec>(), few[0], 4, new System.Random(1)));
    }

    [Test]
    public void EverybodyHasANameOfHisOwn()
    {
        for (int i = 0; i < 30; i++) CollectionAssert.AllItemsAreUnique(RaceField.Call(5, new System.Random(i)));
    }

    // ------------------------------------------------------------------ at the line
    static float To60(DriveBench b, out float crept, bool held, float wait)
    {
        var hands = new PlayerDriver(); b.car.Driver = hands; Game.Drive(b.car); hands.hold = held;
        GameInput.Touch.throttle = 1f; GameInput.Poll(); Vector3 at = b.car.transform.position; crept = 0f;
        if (!held) GameInput.Touch.throttle = 0f;
        for (float t = 0f; t < wait; t += DriveBench.Dt) { GameInput.Poll(); b.Step(); crept = Mathf.Max(crept, Vector3.Distance(at, b.car.transform.position)); if (t > 1f) revs = Mathf.Max(revs, b.car.Rpm); }
        GameInput.Touch.throttle = 1f; hands.hold = false; float time = 0f;
        while (b.car.SpeedKmh < 60f && time < 30f) { GameInput.Poll(); b.Step(); time += DriveBench.Dt; }
        GameInput.Touch.throttle = 0f; GameInput.Poll(); return time;
    }
    static float revs;

    [TestCase("nexia2")] [TestCase("damas")] [TestCase("zeekr")] [TestCase("malibu2")] [TestCase("chazor")]
    public void HisCarWaitsAtTheLineAndThenGoes(string id)
    {
        float normal, start, still, crept;
        using (var b = new DriveBench(id)) { b.car.Driver = null; normal = To60(b, out _, false, 1.5f); }
        revs = 0f;
        bool motor; using (var b = new DriveBench(id)) { b.car.Driver = null; start = To60(b, out crept, true, 3f); still = revs; motor = b.spec.electric; }
        System.Console.WriteLine($"{id}: 0-60 km/h {normal:0.00} s from standing, {start:0.00} s from the line, {crept * 100f:0.0} cm crept, {still:0} rpm while waiting");
        if (motor) Assert.Less(still, 1f, "a motor does not run up by itself"); else Assert.Greater(still, 3000f, "he can't play with the gas");
        Assert.Less(crept, 0.08f, "the car creeps over the line"); Assert.Less(start, normal * 1.08f + 0.1f, "slower than a normal start");
    }
}
