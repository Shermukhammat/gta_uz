using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// The filling of every car at every pump, driven in both ways and not quite straight: everybody walks round things, reaches what he takes, and no hose is too long.
public class FuelPlanTests
{
    [Serializable] internal class Info { public string id = ""; public Vector3 boundsMin, boundsMax, driverDoor, doorHinge, driverSeat, fill, fillOut, plug, plugOut, valve; public PartInfo[] parts; }
    [Serializable] internal class PartInfo { public int part; public Vector3 center, size; }

    static List<Info> cars;
    internal static List<Info> Cars
    {
        get
        {
            if (cars != null) return cars;
            cars = new List<Info>();
            foreach (var f in Directory.GetFiles(Path.Combine(Application.dataPath, "Cars", "Models"), "*.json")) { var i = JsonUtility.FromJson<Info>(File.ReadAllText(f)); i.id = Path.GetFileNameWithoutExtension(f); cars.Add(i); }
            return cars;
        }
    }

    /// As in the game: the door's edge is where its mesh ends (DoorMover).
    internal static FuelPlan.Shape Shape(Info i, Vector3 at, float yaw)
    {
        float edge = i.driverSeat.z - 0.32f; if (i.parts != null) foreach (var x in i.parts) if (x.part == (int)CarPart.DoorL) edge = x.center.z - x.size.z * 0.5f;
        return FuelPlan.Shape.Of(at, Quaternion.Euler(0f, yaw, 0f), i.boundsMin, i.boundsMax, i.fill, i.fillOut, i.plug, i.plugOut, i.valve, edge);
    }

    static readonly float[] Lanes = { -4.7f, 4.7f, -8.9f, 8.9f };
    internal static Stations.Station Station => new Stations.Station { name = "Sinov", at = new Vector3(100f, 2f, -50f), yaw = 37f, gas = Fuel.Propane, more = Fuel.Methane };

    /// A car in a lane of the yard, a little off its middle.
    internal static FuelPlan.Shape InLane(Info i, Stations.Station s, int lane, bool turned, float along, float aside, float crooked)
    {
        var q = Quaternion.Euler(0f, s.yaw, 0f); float mid = (i.boundsMax.z + i.boundsMin.z) * 0.5f * (turned ? -1f : 1f);
        return Shape(i, s.at + q * new Vector3(Lanes[lane] + aside, 0.02f, Stations.PumpZ + along - mid), s.yaw + (turned ? 180f : 0f) + crooked);
    }

    static float Least(FuelPlan p, Vector3 from, Vector3 to, out float metres)
    {
        var way = new List<Vector2>(); Assert.IsTrue(p.Way(from, to, way)); var a = new Vector2(from.x, from.z); float least = 9f; metres = 0f;
        foreach (var b in way)
        {
            metres += (b - a).magnitude;
            for (int k = 0; k <= 20; k++) foreach (var x in p.blocks) least = Mathf.Min(least, x.Away(Vector2.Lerp(a, b, k / 20f)));
            a = b;
        }
        return least;
    }

    /// Shoulder to wrist: the arm is half a metre long, leaning helps with the rest.
    static float Reach(FuelPlan p, FuelPlan.Place at, FuelPlan.Grip g)
    {
        var q = Quaternion.Euler(0f, at.yaw, 0f); Vector3 shoulder = at.at + q * new Vector3(FuelPlan.Arm, 1.36f, 0f); return Vector3.Distance(shoulder, g.at - q * Vector3.forward * 0.05f);
    }

    static void Good(FuelPlan p, string who, float hose, ref float longest, ref float far, ref float least)
    {
        Assert.IsTrue(p.ok, who + ": " + p.why); float sum = 0f;
        foreach (var (a, b) in new[] { (p.door.at, p.holder.at), (p.holder.at, p.filler.at), (p.filler.at, p.door.at) }) { float l = Least(p, a, b, out float m); least = Mathf.Min(least, l); Assert.Greater(l, 0.115f, who + " walks through something"); sum += m; }
        longest = Mathf.Max(longest, sum); far = Mathf.Max(far, Mathf.Max(Reach(p, p.holder, p.hangs), Reach(p, p.filler, p.sits)));
        Assert.Less(Reach(p, p.holder, p.hangs), 0.80f, who + " reaches the holder"); Assert.Less(Reach(p, p.filler, p.sits), 0.80f, who + " reaches the car");
        Assert.LessOrEqual(p.hose, hose, who + " hose"); Assert.Less(p.Far(p.sits.P(FuelPlan.Tail)) * 1.1f, p.hose, who + ": it hangs, it is not a rod");
        // The tool points into the hole, and the hand that holds it is outside.
        Vector3 into = p.sits.turn * Vector3.forward; Assert.Less(Vector3.Dot(into, p.lidOut), p.underBonnet ? -0.5f : -0.7f, who + " into the car"); Assert.Less(Vector3.Distance(p.sits.P(FuelPlan.InCar), p.lid), 0.01f, who);
        Assert.GreaterOrEqual(p.views.Count, 1, who + ": nowhere to look from"); foreach (var v in p.views) foreach (var b in p.blocks) Assert.Greater(b.Away(new Vector2(v.at.x, v.at.z)), 0.05f, who + ": no camera inside a thing");
    }

    [Test]
    public void PetrolIsInReachForEveryCarInEveryLane()
    {
        float longest = 0f, far = 0f, least = 9f, reel = 0f; var s = Station; int n = 0, rounds = 0;
        foreach (var i in Cars) if (i.fill != Vector3.zero) for (int lane = 0; lane < 4; lane++) foreach (bool turned in new[] { false, true }) foreach (float along in new[] { -1.2f, 0f, 1.2f }) foreach (float aside in new[] { -0.18f, 0f, 0.3f }) foreach (float crooked in new[] { -6f, 0f, 6f })
        {
            var q = Quaternion.Euler(0f, s.yaw, 0f); var c = InLane(i, s, lane, turned, along, aside * Mathf.Sign(Mathf.Abs(Lanes[lane]) - 6.8f) * Mathf.Sign(Lanes[lane]), crooked); var p = FuelPlan.Petrol(s, c, n++ % 3);
            if (!p.ok && p.why.StartsWith("too close")) { Assert.IsTrue(aside < 0f || crooked != 0f, i.id + " " + p.why); continue; }          // he left no room for anybody
            Good(p, $"{i.id} lane {lane} {(turned ? "turned" : "")} {along} {aside} {crooked}", p.round ? 11f : 3.5f, ref longest, ref far, ref least); rounds += p.round ? 1 : 0; if (p.round) reel = Mathf.Max(reel, p.hose);
            Assert.AreEqual(i.fill.x < 0f, Quaternion.Inverse(c.turn) is var z && (z * (p.lid - c.at)).x < 0f, i.id + ": the cap is where this car has it"); Assert.AreEqual(p.round, FuelPlan.Bends(p.blocks[0], p.end, p.root, p.sits.P(FuelPlan.Tail), p.ground, new Vector3[2]) > 0, "the hose goes round the car");
            Vector3 f = Quaternion.Inverse(q) * (p.filler.at - s.at); Assert.Less(Mathf.Abs(Quaternion.Angle(Quaternion.Euler(0f, p.filler.yaw, 0f), q * Quaternion.Euler(0f, p.face < 0f != p.round ? -90f : 90f, 0f))), 25f, "he looks at the car");
        }
        Debug.Log($"[Fuel] {n} fillings, {rounds} round the car with at most {reel:F1} m of hose, longest walk {longest:F1} m, farthest reach {far:F2} m, nearest to a thing {least:F2} m");
    }

    /// Seen on photos of the real cars: L left, R right, r behind, f in front; the fuel cap, then the charging socket.
    [TestCase("nexia2", "Rr", "")] [TestCase("matiz", "Rr", "")] [TestCase("tico", "Lr", "")] [TestCase("onix", "Lr", "")] [TestCase("gentra", "Rr", "")] [TestCase("k5", "Lr", "")] [TestCase("equinox", "Lr", "")]
    [TestCase("tesla", "", "Lr")] [TestCase("zeekr", "", "Lr")] [TestCase("yuanup", "", "Rf")] [TestCase("han", "", "Rr")] [TestCase("l07", "Lr", "Rr")] [TestCase("s07", "Rr", "Lr")] [TestCase("chazor", "Lr", "Rr")]
    public void CapAndSocketAreWhereTheRealCarHasThem(string id, string cap, string socket)
    {
        var i = Cars.Find(x => x.id == id); string Of(Vector3 p) => p == Vector3.zero ? "" : (p.x < 0f ? "L" : "R") + (p.z < 0f ? "r" : "f");
        Assert.AreEqual(cap, Of(i.fill)); Assert.AreEqual(socket, Of(i.plug)); if (cap != "") Assert.Greater(i.fill.x * i.fillOut.x, 0f); if (socket != "") Assert.Greater(i.plug.x * i.plugOut.x, 0f);
    }

    /// The hose lies round the car as he left it, not through it and not in knots.
    [Test]
    public void TheHoseLiesRoundTheCar([Values("nexia2", "onix", "gklass", "l9")] string id, [Values(false, true)] bool turned)
    {
        var s = Station; var i = Cars.Find(x => x.id == id); int seen = 0;
        for (int lane = 0; lane < 4; lane++)
        {
            var p = FuelPlan.Petrol(s, InLane(i, s, lane, turned, 0f, 0f, 2f), 0); Assert.IsTrue(p.ok, p.why); if (!p.round) continue; seen++;
            var bends = new Vector3[2]; var tail = p.sits.P(FuelPlan.Tail); int n = FuelPlan.Bends(p.blocks[0], p.end, p.root, tail, p.ground, bends); var r = new Rope(34) { length = FillShow.Length(p.Far(tail), p.hose), floor = p.ground, block = p.blocks[0], blockTop = p.ground + 1f, solid = true, step = p.kerb, stepTop = p.kerbTop };
            r.Lay(p.root, p.rootOut, tail, p.sits.turn * FuelPlan.TailOut, bends, n); for (int k = 0; k < 600 && !r.Calm; k++) r.Step(p.root, p.rootOut, tail, p.sits.turn * FuelPlan.TailOut, 1f / 60f);
            float sum = 0f; for (int k = 1; k < r.at.Length; k++) sum += Vector3.Distance(r.at[k], r.at[k - 1]); Assert.AreEqual(r.length, sum, r.length * 0.06f, "as long as it is"); Assert.IsTrue(r.Calm, "it rests");
            for (int k = 2; k < r.at.Length - 3; k++) if (r.at[k].y < r.blockTop) Assert.Greater(r.block.Away(new Vector2(r.at[k].x, r.at[k].z)), -0.02f, $"{id} lane {lane}: link {k} in the car");
        }
        Assert.AreEqual(2, seen, "half of the lanes have the pump on the wrong side");
    }

    [Test]
    public void GasGoesUnderTheBonnet()
    {
        float longest = 0f, far = 0f, least = 9f; var s = Station; int n = 0;
        foreach (var i in Cars) for (int lane = 0; lane < 4; lane++) foreach (bool turned in new[] { false, true }) foreach (float along in new[] { -1.0f, 0f, 1.0f }) foreach (float crooked in new[] { -6f, 0f, 6f })
        {
            var p = FuelPlan.Gas(s, InLane(i, s, lane, turned, along, 0f, crooked)); n++;
            if (!p.ok && p.why.StartsWith("too close") && crooked != 0f) continue;
            Good(p, $"{i.id} lane {lane} {(turned ? "turned" : "")} {along} {crooked}", p.round ? 11f : 4.6f, ref longest, ref far, ref least); Assert.AreEqual(i.id != "damas", p.underBonnet);
        }
        Debug.Log($"[Gas] {n} fillings, longest walk {longest:F1} m, farthest reach {far:F2} m, nearest to a thing {least:F2} m");
    }

    [Test]
    public void ThePlugGoesToTheSocketWhereverItIs()
    {
        float longest = 0f, far = 0f, least = 9f; int n = 0, tight = 0; var b = new Stations.Bay { pos = new Vector3(-20f, 1f, 30f), yaw = -75f };
        foreach (var i in Cars) foreach (bool turned in new[] { false, true }) foreach (bool totem in new[] { false, true }) foreach (float along in new[] { -0.5f, -0.2f, 0.05f }) foreach (float aside in new[] { -0.25f, 0f, 0.25f }) foreach (float crooked in new[] { -5f, 0f, 5f })
        {
            if (i.id == "damas") continue;
            var q = Quaternion.Euler(0f, b.yaw, 0f); float mid = (i.boundsMax.z + i.boundsMin.z) * 0.5f * (turned ? -1f : 1f);
            var p = FuelPlan.Charge(b, Shape(i, b.pos + q * new Vector3(aside, 0f, along - mid), b.yaw + (turned ? 180f : 0f) + crooked), totem); n++;
            if (!p.ok && (i.boundsMax.z - i.boundsMin.z > 4.7f || along > 0f)) { tight++; continue; }          // a long car at the very front leaves no way past the post
            Good(p, $"{i.id} {(turned ? "turned" : "")} {(totem ? "totem" : "")} {along} {aside} {crooked}", 10f, ref longest, ref far, ref least);
        }
        Assert.Less(tight, n / 5); Debug.Log($"[Plug] {n} cars, {tight} without a way, longest walk {longest:F1} m, farthest reach {far:F2} m, nearest to a thing {least:F2} m");
    }

    [Test]
    public void WhoStandsAcrossGetsTheHoseWithoutAWalk()
    {
        var s = Station; var i = Cars.Find(x => x.id == "nexia2"); var q = Quaternion.Euler(0f, s.yaw, 0f);
        Assert.IsFalse(FuelPlan.Petrol(s, Shape(i, s.at + q * new Vector3(4.7f, 0f, 3.6f), s.yaw + 50f), 0).ok); Assert.IsFalse(FuelPlan.Petrol(s, Shape(i, s.at + q * new Vector3(5.5f, 0f, 3.6f), s.yaw), 0).ok);
    }
}
