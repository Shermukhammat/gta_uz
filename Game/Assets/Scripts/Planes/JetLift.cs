using System;
using UnityEngine;

/// What opens and turns when a fighter stands on its jets (F-35): the door over the fan behind the cockpit, the doors beside it, in the belly and under the tail, the fan, and the
/// nozzle, whose pipe bends down in three joints. Cut by Blender/planes/lift.py, put together by PlaneBuilder. Only the near shape of the plane has them: from further away
/// everything is shut.
public class JetLift : MonoBehaviour
{
    /// A part that turns about its hinge. at = where that is, in the space of what carries it; axis and angle (degrees) = how it turns; from and to = when, in shares of the whole
    /// change; under = the part that carries it, -1 = the plane.
    [Serializable] public class Leaf { public Vector3 at, axis; public float angle, from, to = 1f; public int under = -1; }
    /// fan = number of the shape that spins, about its place `spin`. nozzle = the leaf at whose end the flame comes out.
    [Serializable] public class Plan { public Leaf[] leaves = new Leaf[0]; public Vector3 spin; public int fan, nozzle; }

    public Plan plan = new Plan();
    public Transform[] joints = new Transform[0];
    public Transform fan;

    float shown = -1f, turned;

    /// An empty object for every part at its hinge, inside what carries it. The shapes hang in them.
    public void Joints(Func<Transform, string, Transform> child)
    {
        joints = new Transform[plan.leaves.Length];
        for (int k = 0; k < joints.Length; k++)
        {
            var l = plan.leaves[k]; joints[k] = child(l.under < 0 ? transform : joints[l.under], "Leaf" + k); joints[k].localPosition = l.at;
        }
        fan = child(transform, "Fan"); fan.localPosition = plan.spin;
    }

    /// The nozzle moves with the last piece of the pipe. While all is shut.
    public void Carry(Transform nozzle) => nozzle.SetParent(joints[plan.nozzle], true);

    /// open: 0 shut, 1 the nozzle looks down. blows: how fast the fan turns, 0..1.
    public void Show(float open, float blows, float dt)
    {
        if (open != shown)
        {
            shown = open;
            for (int k = 0; k < joints.Length; k++)
            {
                var l = plan.leaves[k]; float x = Mathf.Clamp01((open - l.from) / (l.to - l.from));
                joints[k].localRotation = Quaternion.AngleAxis(l.angle * x * x * (3f - 2f * x), l.axis);
            }
        }
        if (blows <= 0f || !fan) return;
        turned = Mathf.Repeat(turned + 1080f * blows * dt, 360f);
        fan.localRotation = Quaternion.AngleAxis(turned, Vector3.up);
    }
}
