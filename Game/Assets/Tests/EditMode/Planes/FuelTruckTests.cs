using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// The round of the fuel truck on the apron, and the way of the hose to every jet on every place of the hangar.
public class FuelTruckTests
{
    static readonly float[] Stands = { -8.25f, 8.25f, 24.75f };
    static readonly string[] Ids = { "j10", "f35", "su57", "f22" };

    static TruckLoop To(float stand) => new TruckLoop(FuelTruck.Place, stand - FuelTruck.Beside - FuelTruck.Hook.z, FuelTruck.Radius);

    [Test]
    public void ItsRoundIsSmoothAndEndsWhereItBegan()
    {
        foreach (float x in Stands)
        {
            var l = To(x); Vector3 was = l.At(0f, out float yawWas, out _); Assert.AreEqual(FuelTruck.Place, was); Assert.Greater(l.There, 10f); Assert.Less(l.Whole, 220f);
            for (float s = 0.1f; s <= l.Whole; s += 0.1f)
            {
                var p = l.At(s, out float yaw, out float bend); Vector3 way = (p - was) / 0.1f;
                Assert.AreEqual(1f, way.magnitude, 0.01f, $"at {s:0.0}"); Assert.Less(Vector3.Angle(way, Quaternion.Euler(0f, yaw, 0f) * Vector3.forward), 1.5f, $"its nose is ahead, at {s:0.0}");
                Assert.Less(Mathf.Abs(Mathf.DeltaAngle(yaw, yawWas)), 1f); was = p; yawWas = yaw;
                Assert.That(p.x, Is.InRange(-48.5f, 41f), "on the apron"); Assert.That(p.z, Is.InRange(19f, 68f));
            }
            Assert.Less(Vector3.Distance(l.At(l.Whole, out float end, out _), FuelTruck.Place), 0.01f); Assert.AreEqual(0f, Mathf.DeltaAngle(90f, end), 0.1f);
        }
    }

    [Test]
    public void TheHoseReachesEveryJetOnEveryPlace()
    {
        var made = new List<GameObject>();
        try
        {
            foreach (string id in Ids) for (int k = 0; k < 3; k++)
            {
                var i = PlaneInfo.Read(id); string note = id + " on place " + (k + 1); Assert.AreNotEqual(Vector3.zero, i.port, note); Assert.Less(i.port.x, -0.4f, "on its left");
                Assert.That(i.litres, Is.InRange(4000f, 15000f)); Assert.That(i.minutes, Is.InRange(15f, 20f));
                var g = new GameObject(id); made.Add(g); g.transform.position = new Vector3(Stands[k], i.stand, -1f);
                var l = To(Stands[k]); Vector3 at = l.At(l.There, out float yaw, out _); var q = Quaternion.Euler(0f, yaw, 0f); at += Vector3.right * FuelTruck.Axles - q * Vector3.forward * FuelTruck.Axles;
                var others = new List<WalkWay.Block>(); for (int n = 0; n < 3; n++) others.Add(new WalkWay.Block(new Vector3(Stands[n], 0f, 0f), 0f, Mathf.Max(0.55f, -i.port.x - 0.06f), i.Length * 0.5f));
                var p = FuelPlan.Jet(at + q * FuelTruck.Hook, q * Vector3.left, at + q * FuelTruck.Root, new WalkWay.Block(at, yaw, FuelTruck.Half, FuelTruck.Long), g.transform, i.port, i.portOut, others, 0.02f);
                Assert.IsTrue(p.ok, note + ": " + p.why); Assert.That(p.lid.y, Is.InRange(1.1f, 1.8f), note + " he reaches it from the ground");
                Assert.Greater(p.blocks[0].Away(new Vector2(p.holder.at.x, p.holder.at.z)), 0.25f, note + " not in the truck"); foreach (var b in others) Assert.Greater(b.Away(new Vector2(p.filler.at.x, p.filler.at.z)), 0.3f, note + " not in the jet");
                Assert.Less(p.holder.at.z, FuelTruck.Place.z - FuelTruck.Half, note + " on the side of the hall"); Assert.Less(p.Far(p.sits.P(FuelPlan.Tail)), FuelPlan.JetHose - 1f, note);
                foreach (var b in others) Assert.Greater(b.Away(new Vector2(p.looks.at.x, p.looks.at.z)), 0.3f, note + " where he looks on"); var way = new List<Vector2>(); var home = FuelTruck.Waits; Assert.IsTrue(p.Way(home, p.holder.at, way), note); Assert.IsTrue(p.Way(p.filler.at, p.holder.at, way), note); Assert.IsTrue(p.Way(p.holder.at, home, way), note);
            }
        }
        finally { foreach (var g in made) Object.DestroyImmediate(g); }
    }
}
