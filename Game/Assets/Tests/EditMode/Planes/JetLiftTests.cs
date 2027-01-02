using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// What opens and turns on the F-35 when it stands on its jets: the doors, the fan behind the cockpit and the nozzle, with the shapes of the real files.
/// Runs without Unity too (Tools/sim).
public class JetLiftTests
{
    GameObject made; JetLift lift; Transform nozzle; Vector3[][] shapes; PlaneInfo info;

    [SetUp] public void Make()
    {
        info = PlaneInfo.Read("f35"); made = new GameObject("Plane"); lift = made.AddComponent<JetLift>(); lift.plan = info.lift;
        Transform Child(Transform under, string name) { var g = new GameObject(name); g.transform.SetParent(under, false); return g.transform; }
        lift.Joints(Child); nozzle = Child(made.transform, "Nozzle"); nozzle.localPosition = info.nozzles[0]; lift.Carry(nozzle); lift.Show(0f, 0f, 0f);
        if (shapes == null) shapes = Shapes(Application.dataPath + "/Planes/Models/f35_lift.kmesh");
    }

    [TearDown] public void Clean() => UnityEngine.Object.DestroyImmediate(made);

    /// The corners of every shape in the file.
    static Vector3[][] Shapes(string file)
    {
        using var r = new BinaryReader(File.OpenRead(file)); r.ReadInt32(); r.ReadInt32(); var all = new Vector3[r.ReadInt32()][];
        for (int l = 0; l < all.Length; l++)
        {
            var p = all[l] = new Vector3[r.ReadInt32()]; int parts = r.ReadInt32();
            for (int k = 0; k < p.Length; k++) p[k] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
            r.ReadBytes(p.Length * (4 + 8 + 4)); for (int k = 0; k < parts; k++) { r.ReadBytes(r.ReadInt32()); r.ReadBytes(r.ReadInt32() * 4); }
        }
        return all;
    }

    Transform Joint(int shape) => shape == lift.plan.fan ? lift.fan : lift.joints[shape];

    [Test] public void OnlyTheF35HasIt([Values("j10", "su57", "f22", "b787", "uzairways")] string id) => Assert.AreEqual(0, PlaneInfo.Read(id).lift.leaves.Length);

    [Test] public void EveryShapeHasItsJoint()
    {
        Assert.AreEqual(shapes.Length, lift.joints.Length + 1, "shapes in the file, and joints in the numbers"); Assert.AreEqual(shapes.Length - 1, lift.plan.fan); Assert.AreSame(lift.joints[lift.plan.nozzle], nozzle.parent);
        Assert.Less(Vector3.Distance(info.nozzles[0], nozzle.position), 0.001f, "the flame comes out of the nozzle");
        foreach (var l in lift.plan.leaves) { Assert.Less(l.from, l.to); Assert.AreEqual(1f, l.axis.magnitude, 0.01f); }
    }

    [Test] public void ShutItIsAllInTheHull()
    {
        for (int s = 0; s < shapes.Length; s++) foreach (var p in shapes[s])
        {
            var q = Joint(s).TransformPoint(p); Assert.Less(Mathf.Abs(q.x), 0.80f, "shape " + s); Assert.That(q.y, Is.InRange(-1.05f, 1.15f), "shape " + s); Assert.That(q.z, Is.InRange(-6.5f, 3.3f), "shape " + s);
        }
        Assert.Less(Vector3.Angle(-nozzle.forward, Vector3.back), 0.1f);
    }

    [Test] public void OpenItsNozzleLooksDownAndNothingTouchesTheGround()
    {
        float low = 0f;
        for (float k = 0f; k <= 1.001f; k += 0.05f) { lift.Show(k, k, 0.02f); for (int s = 0; s < shapes.Length; s++) foreach (var p in shapes[s]) low = Mathf.Min(low, Joint(s).TransformPoint(p).y); }
        Assert.Less(Vector3.Angle(-nozzle.forward, Vector3.down), 8f); Assert.Less(nozzle.position.y, -0.9f, "it came out of the hull");
        Assert.Greater(low + info.stand, 0.45f, "m between its lowest part and the ground");
    }

    /// The doors under the tail are out of the way as soon as the pipe moves, and until it is back.
    [Test] public void TheDoorsMakeRoomForThePipe()
    {
        int pipe = lift.plan.nozzle;
        for (float k = lift.plan.leaves[pipe].from; k <= 1.001f; k += 0.025f)
        {
            lift.Show(k, k, 0.02f); var wide = new Dictionary<(int, int), float>();
            (int, int) Cell(Vector3 q) => (Mathf.RoundToInt(q.y * 8f), Mathf.RoundToInt(q.z * 8f));
            for (int s = pipe - 2; s <= pipe; s++) foreach (var p in shapes[s]) { var q = Joint(s).TransformPoint(p); wide.TryGetValue(Cell(q), out float w); wide[Cell(q)] = Mathf.Max(w, Mathf.Abs(q.x)); }
            for (int s = pipe - 4; s < pipe - 2; s++) foreach (var p in shapes[s])
            {
                var q = Joint(s).TransformPoint(p); if (q.y < -0.62f && wide.TryGetValue(Cell(q), out float w)) Assert.Less(w, Mathf.Abs(q.x), $"at {k:F2} the pipe goes through a door, {q}");
            }
        }
    }

    [Test] public void TheFanTurnsOnlyWhileItBlows()
    {
        var was = lift.fan.localRotation; lift.Show(0f, 0f, 0.02f); Assert.AreEqual(was, lift.fan.localRotation); lift.Show(0.6f, 0.6f, 0.02f); Assert.Greater(Quaternion.Angle(was, lift.fan.localRotation), 3f);
        for (int i = 0; i < 400; i++) lift.Show(1f, 1f, 0.02f); Assert.Less(Vector3.Distance(lift.plan.spin, lift.fan.localPosition), 0.001f); Assert.Less(Vector3.Angle(Vector3.up, lift.fan.up), 0.1f);
    }
}
