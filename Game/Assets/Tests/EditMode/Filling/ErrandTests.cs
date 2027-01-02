using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The filling as a play, with somebody who only has feet: every car, every lane, every step of it.
public class ErrandTests
{
    /// Gets out and in like the hero does, in the same time.
    class Feet : IFiller
    {
        public Vector3 at; public float yaw, speed, clock; public Vector3 seat; public FuelPlan.Place beside; public bool sits = true;
        public Vector3 At => at; public float Yaw => yaw; public float Size => 1f;
        public bool Out(float dt) { clock += dt; if (clock < 1.5f) return false; clock = 0f; sits = false; at = beside.at; yaw = beside.yaw + 14f; return true; }
        public bool In(float dt) { clock += dt; if (clock < 2.3f) return false; clock = 0f; sits = true; at = seat; return true; }
        public void Stand(Vector3 p, float y, float v, float dt) { at = p; yaw = y; speed = v; }
        public void Halt() => speed = 0f;
    }

    static Feet Driver(FuelPlan p) { Vector3 s = p.car.W(new Vector3(-0.36f, 0f, 0f)); return new Feet { at = s, seat = s, yaw = p.door.yaw, beside = p.door }; }

    class Log { public readonly List<string> sounds = new List<string>(); public int ins, offs; public string All => string.Join(" ", sounds); }
    static Errand Start(FuelPlan p, IFiller who, Errand.Job job, bool from, bool to, Log log)
    {
        var e = new Errand(p, who, job, from, to) { Sound = (id, at, v) => log.sounds.Add(id) }; e.In = () => log.ins++; e.Off = () => log.offs++; return e;
    }

    const float Dt = 1f / 30f;

    /// Plays on until it is so far, and looks at every picture that nothing jumps and nobody walks through things.
    static float Until(Errand e, Feet f, System.Func<bool> far, string who, FillView view, ref float seen, ref float all)
    {
        float t = 0f; var tool = e.Tool; bool sat = f.sits, taken = e.Taken; Vector3 was = f.at; float yaw = f.yaw;
        while (!far())
        {
            bool more = e.Step(Dt); t += Dt; Assert.Less(t, 20f, who + " never ends");
            if (sat == f.sits && !f.sits)
            {
                Assert.Less(Vector3.Distance(f.at, was), 2.35f * Dt + 0.002f, who + " jumps"); Assert.Less(Mathf.Abs(Mathf.DeltaAngle(yaw, f.yaw)), 430f * Dt + 1f, who + " spins");
                foreach (var b in e.plan.blocks) Assert.Greater(b.Away(new Vector2(f.at.x, f.at.z)), 0.10f, who + " in a thing");
            }
            if (taken && e.Taken) Assert.Less(Vector3.Distance(e.Tool.at, tool.at), 5.2f * Dt, who + ": the tool jumps");
            if (view != null && !f.sits) { view.Step(f.at + Vector3.up * 1.15f, e.Tool.at, e.Hold, Dt); all += Dt; if (view.Sees) seen += Dt; }
            tool = e.Tool; sat = f.sits; taken = e.Taken; was = f.at; yaw = f.yaw;
            if (!more) break;
        }
        return t;
    }

    static float Until(Errand e, Feet f, System.Func<bool> far, string who) { float a = 0f, b = 0f; return Until(e, f, far, who, null, ref a, ref b); }

    [Test]
    public void EveryCarIsFilledByHand()
    {
        float slow = 0f, sum = 0f, back = 0f, seen = 0f, all = 0f, least = 1f; int n = 0, cuts = 0, most = 0; var s = FuelPlanTests.Station;
        foreach (var i in FuelPlanTests.Cars) if (i.fill != Vector3.zero) for (int lane = 0; lane < 4; lane++) foreach (bool turned in new[] { false, true }) foreach (float along in new[] { -1.1f, 0.4f })
        {
            var p = FuelPlan.Petrol(s, FuelPlanTests.InLane(i, s, lane, turned, along, 0f, 3f), n % 3); if (!p.ok) continue;
            string who = $"{i.id} lane {lane} {(turned ? "turned" : "")} {along}"; var f = Driver(p); var log = new Log(); var e = Start(p, f, Errand.Job.Fill, true, true, log); var view = new FillView(); view.Begin(p, true, null); float a = 0f, b = 0f;
            float t = Until(e, f, () => e.Plugged, who, view, ref a, ref b); slow = Mathf.Max(slow, t); sum += t; n++;
            Assert.AreEqual("tool_off tool_in", log.All, who); Assert.AreEqual(1, log.ins, who); Assert.AreEqual(1f, e.Hold, who); Assert.AreEqual(1f, e.Flap, who); Assert.Less(Vector3.Distance(f.at, new Vector3(p.filler.at.x, p.ground, p.filler.at.z)), 0.01f, who);
            Assert.Less(Vector3.Distance(e.Tool.at, p.sits.at), 0.001f, who); for (int k = 0; k < 60; k++) Assert.IsTrue(e.Step(Dt), "it waits");
            e.Return(); t = Until(e, f, () => !e.Runs, who, view, ref a, ref b); back = Mathf.Max(back, t); Assert.IsFalse(e.Runs, who); Assert.IsTrue(f.sits, who); Assert.AreEqual("tool_off tool_in tool_out tool_on", log.All, who); Assert.AreEqual(1, log.offs);
            Assert.AreEqual(0f, e.Hold); Assert.AreEqual(0f, e.Flap); Assert.IsFalse(e.Taken); seen += a; all += b; least = Mathf.Min(least, a / b); cuts += view.Cuts; most = Mathf.Max(most, view.Cuts);
        }
        Debug.Log($"[Errand] {n} fillings, fuel runs after {sum / n:F1} s, at most {slow:F1} s, back in at most {back:F1} s; seen {seen / all:P1} of the time, least {least:P0}, {cuts / (float)n:F1} cuts, at most {most}");
        Assert.Greater(n, 300); Assert.Less(sum / n, 9f); Assert.Less(slow, 13f); Assert.Less(back, 13f); Assert.Greater(seen / all, 0.95f); Assert.Less(most, 10);
    }

    [Test]
    public void GasIsBroughtByAWorkerWhoWaitsAtTheHolder()
    {
        var s = FuelPlanTests.Station; float slow = 0f;
        foreach (var i in FuelPlanTests.Cars)
        {
            var p = FuelPlan.Gas(s, FuelPlanTests.InLane(i, s, 1, true, 0f, 0f, 0f)); Assert.IsTrue(p.ok, i.id + p.why); var f = new Feet { sits = false, at = new Vector3(p.holder.at.x, p.ground, p.holder.at.z) + Vector3.forward * 0.6f }; var log = new Log();
            var e = Start(p, f, Errand.Job.Gas, false, false, log); for (int k = 0; k < 150; k++) Assert.IsTrue(e.Step(Dt)); Assert.IsFalse(e.Taken, "he waits"); Assert.AreEqual("", log.All);
            e.asked = true; slow = Mathf.Max(slow, Until(e, f, () => e.Plugged, i.id)); Assert.AreEqual("tool_off gas_on", log.All); Assert.AreEqual(p.underBonnet, e.Bonnet, i.id);
            e.Return(); Until(e, f, () => !e.Runs, i.id); Assert.AreEqual("tool_off gas_on gas_off tool_on", log.All); Assert.IsFalse(e.Bonnet);
        }
        Debug.Log($"[Errand] gas runs after at most {slow:F1} s"); Assert.Less(slow, 10f);
    }

    [Test]
    public void ThePlugStaysInTheCarAndIsFetchedLater([Values(false, true)] bool turned)
    {
        var b = new Stations.Bay { pos = new Vector3(-20f, 1f, 30f), yaw = -75f }; float slow = 0f;
        foreach (var i in FuelPlanTests.Cars)
        {
            if (i.id == "damas") continue; var q = Quaternion.Euler(0f, b.yaw, 0f); float mid = (i.boundsMax.z + i.boundsMin.z) * 0.5f * (turned ? -1f : 1f);
            var p = FuelPlan.Charge(b, FuelPlanTests.Shape(i, b.pos + q * new Vector3(0f, 0f, -0.3f - mid), b.yaw + (turned ? 180f : 0f)), false); Assert.IsTrue(p.ok, i.id + p.why); var f = Driver(p); var log = new Log();
            var e = Start(p, f, Errand.Job.Plug, true, false, log); slow = Mathf.Max(slow, Until(e, f, () => !e.Runs, i.id)); Assert.IsTrue(e.Plugged, i.id); Assert.AreEqual(0f, e.Hold); Assert.AreEqual(1, log.ins); Assert.AreEqual("tool_off plug", log.All); Assert.IsFalse(f.sits, "he may go for a walk");
            log = new Log(); f.at = p.car.W(new Vector3(-2.6f, 0f, 1f)); e = Start(p, f, Errand.Job.Unplug, false, false, log); Assert.IsTrue(e.Plugged); Until(e, f, () => !e.Runs, i.id); Assert.AreEqual(1, log.offs); Assert.AreEqual("unplug tool_on", log.All); Assert.IsFalse(e.Taken); Assert.AreEqual(0f, e.Flap);
            f = Driver(p); e = Start(p, f, Errand.Job.Unplug, true, true, new Log()); Until(e, f, () => !e.Runs, i.id); Assert.IsTrue(f.sits, "and drives on");
        }
        Debug.Log($"[Errand] plugged in and free after at most {slow:F1} s"); Assert.Less(slow, 12f);
    }

    static FuelPlan One(int kind) { var s = FuelPlanTests.Station; return FuelPlan.Petrol(s, FuelPlanTests.InLane(FuelPlanTests.Cars.Find(x => x.id == "nexia2"), s, 1, false, 0f, 0f, 0f), kind); }

    [Test]
    public void WhoIsInAHurryHasItAtOnce()
    {
        var p = One(0); var f = Driver(p); var log = new Log(); var e = Start(p, f, Errand.Job.Fill, true, true, log); e.Step(Dt); e.Skip(); Assert.IsTrue(e.Step(Dt)); Assert.IsTrue(e.Plugged); Assert.AreEqual(1, log.ins); Assert.AreEqual(1f, e.Hold); Assert.IsFalse(f.sits); Assert.IsFalse(e.Hurry);
        e.Return(); e.Skip(); Assert.IsFalse(e.Step(Dt)); Assert.IsTrue(f.sits); Assert.AreEqual(0f, e.Flap); Assert.AreEqual("tool_in tool_on", log.All, "in the dark one hears only the last of it");
    }

    [Test]
    public void CalledBackHeTurnsRound([Values(1.7f, 2.6f, 3.9f, 5.2f)] float after)
    {
        var p = One(1); var f = Driver(p); var log = new Log(); var e = Start(p, f, Errand.Job.Fill, true, true, log); for (float t = 0f; t < after; t += Dt) e.Step(Dt);
        bool took = e.Taken, was = e.Plugged; e.Return(); Until(e, f, () => !e.Runs, "called back"); Assert.IsTrue(f.sits); Assert.IsFalse(e.Taken); Assert.AreEqual(0f, e.Hold); Assert.AreEqual(log.sounds.Contains("tool_off"), log.sounds.Contains("tool_on")); Assert.AreEqual(log.ins, log.offs);
    }

    [Test]
    public void AnotherKindMeansAnotherNozzle()
    {
        var p = One(0); var f = Driver(p); var log = new Log(); var e = Start(p, f, Errand.Job.Fill, true, true, log); Until(e, f, () => e.Plugged, "first"); var second = One(2); e.Change(second); Until(e, f, () => !e.Plugged, "out"); Until(e, f, () => e.Plugged, "second");
        Assert.AreSame(second, e.plan); Assert.AreEqual("tool_off tool_in tool_out tool_on tool_off tool_in", log.All); e.Return(); Until(e, f, () => !e.Runs, "home"); Assert.IsTrue(f.sits); Assert.AreEqual(2, log.ins);
    }
}
