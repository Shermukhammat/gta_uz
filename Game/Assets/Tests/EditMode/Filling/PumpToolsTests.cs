using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The nozzles, connectors and plugs that hang in their holders while nobody fills.
public class PumpToolsTests
{
    static Vector3 Middle(Mesh m, int ring) { var v = m.vertices; Vector3 s = Vector3.zero; for (int i = 0; i < FillShow.Round; i++) s += v[ring * FillShow.Round + i]; return s / FillShow.Round; }

    /// The one he takes must be the one that hung there: same place, same turn, and its hose between the same two points.
    [Test]
    public void TheOneHeTakesHungThere()
    {
        var s = FuelPlanTests.Station; var all = new List<PumpTools.Item>(); PumpTools.Rest(s, null, all); Assert.AreEqual(32, all.Count, "24 nozzles and 8 for gas"); var seen = new HashSet<int>(); int plans = 0;
        foreach (var car in FuelPlanTests.Cars) for (int lane = 0; lane < 4; lane++) for (int way = 0; way < 2; way++) for (int kind = 0; kind < 4; kind++)
        {
            var shape = FuelPlanTests.InLane(car, s, lane, way == 1, kind % 2 == 0 ? 0.6f : -0.6f, 0f, 0f); var p = kind == 3 ? FuelPlan.Gas(s, shape) : FuelPlan.Petrol(s, shape, kind); if (!p.ok) continue; plans++;
            int at = all.FindIndex(x => (x.hangs - p.hangs.at).sqrMagnitude < 1e-4f); Assert.GreaterOrEqual(at, 0, $"{car.id}: nothing hangs at pump {p.pump}, face {p.face}, place {p.hook}"); seen.Add(at); var i = all[at];
            Assert.AreEqual(FillShow.Kind(p), i.shape); Vector3 spout = new Vector3(0f, 0.045f, 0.14f); Assert.Less(Vector3.Distance(i.at.MultiplyPoint3x4(spout), p.hangs.P(spout)), 0.002f, "turned the same way");
            var line = PumpTools.Line(i.line); Assert.Less(Vector3.Distance(i.hose.MultiplyPoint3x4(Middle(line, 0)), p.root), 0.003f, "the hose comes out of the pump"); Assert.Less(Vector3.Distance(i.hose.MultiplyPoint3x4(Middle(line, PumpTools.Rings - 1)), p.hangs.P(FuelPlan.Tail)), 0.003f, "and ends in the handle");
        }
        Assert.Greater(seen.Count, 20, "most of them are used by somebody"); Debug.Log($"[Tools] {plans} plans use {seen.Count} of {all.Count} tools, {ToolMesh.Of(0).triangles.Length / 3} triangles a nozzle");
    }

    /// What is asked for by a wrong name is simply not heard: nobody would notice.
    [Test]
    public void ItsSoundsAreThere([Values("tool_off", "tool_in", "tool_out", "tool_on", "gas_on", "gas_off", "plug", "unplug", "pump", "pump_click", "pump_stop", "pump_end")] string id)
    {
        var f = new System.IO.FileInfo(System.IO.Path.Combine(Application.dataPath, "Audio", "Sfx", id + ".wav")); Assert.IsTrue(f.Exists, id); Assert.Greater(f.Length, 20000, id);
    }

    [Test]
    public void AStationWithoutGasHasNoGasHoses() { var s = FuelPlanTests.Station; s.gas = s.more = Fuel.None; var all = new List<PumpTools.Item>(); PumpTools.Rest(s, null, all); Assert.AreEqual(24, all.Count); foreach (var x in all) Assert.Less(x.shape, 3); }

    /// It hangs in one loop, beside the pump and not in it, and its lowest part is on the kerb or above it.
    [Test]
    public void ItsHoseHangsInALoop([Values(0, 1, 2, 3)] int line)
    {
        var m = PumpTools.Line(line); float low = float.MaxValue, far = 0f; Vector3 a = Middle(m, 0), b = Middle(m, PumpTools.Rings - 1); int lowest = 0;
        for (int i = 0; i < PumpTools.Rings; i++) { var p = Middle(m, i); if (p.y < low) { low = p.y; lowest = i; } far = Mathf.Max(far, new Vector2(p.x - a.x, p.z - a.z).magnitude); }
        float ground = line == 3 ? 0f : FuelPlan.Kerb; Assert.GreaterOrEqual(low, ground + 0.008f, "above what it stands on"); Assert.Less(low, Mathf.Min(a.y, b.y) - 0.1f, "it hangs down"); Assert.That(lowest, Is.InRange(3, PumpTools.Rings - 4)); Assert.Less(far, 0.75f, "nobody trips over it");
        if (line < 3) for (int i = 1; i < PumpTools.Rings; i++) { var p = Middle(m, i); Assert.Greater(line == 0 ? p.x : -p.z, -0.01f, "not inside the pump"); }
        Assert.AreSame(m, PumpTools.Line(line), "made once");
    }
}
