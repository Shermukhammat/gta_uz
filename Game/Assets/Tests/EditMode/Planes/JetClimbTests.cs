using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// Getting into the fighters: the glass roof and the ladder, and the way of hips, hands and feet, tried with both heroes at every plane.
/// Runs without Unity too (Tools/sim).
public class JetClimbTests
{
    static readonly string[] Fighters = { "j10", "su57", "f22", "f35" };
    const float Dt = 1f / 30f;
    GameObject made;

    JetRoof Roof(string id)
    {
        var i = PlaneInfo.Read(id); Assert.IsTrue(i.Opens, id + " has no roof that opens"); made = new GameObject("Plane"); var r = made.AddComponent<JetRoof>(); r.roof = i.roof; r.ladder = i.ladder;
        Transform Child() { var g = new GameObject("Part"); g.transform.SetParent(made.transform, false); return g.transform; }
        r.lid = Child(); r.steps = new[] { Child(), Child(), Child() }; r.Put(false, false); return r;
    }

    /// The two heroes: size and height of the hips in the sitting animation.
    static JetClimb Way(JetRoof r, bool she) => new JetClimb(r, she ? 0.917f : 1f, 0.46f);
    static float Size(bool she) => she ? 0.917f : 1f;

    [TearDown] public void Clean() { if (made) UnityEngine.Object.DestroyImmediate(made); }

    [Test] public void TheRoofOpensAndTheLadderComesDown([ValueSource(nameof(Fighters))] string id)
    {
        var r = Roof(id); Assert.IsTrue(r.Shut); Assert.AreEqual(Vector3.zero, r.lid.localPosition - r.roof.hinge); Assert.IsFalse(r.steps[0].gameObject.activeSelf, "the ladder is in the hull");
        r.Want(true, true); float t = 0f, was = 0f;
        while ((r.Open < 1f || r.Down < 1f) && t < 5f) { r.Step(Dt); t += Dt; Assert.GreaterOrEqual(r.Open, was); was = r.Open; }
        Assert.That(t, Is.InRange(1.2f, 2f), "seconds"); Assert.IsFalse(r.Shut);
        for (int i = 0; i < 3; i++) { Assert.IsTrue(r.steps[i].gameObject.activeSelf); Assert.Less(Vector3.Distance(r.ladder.top, r.steps[i].localPosition), 0.001f, "section " + i); }
        // The edge over his head went far enough away from the seat.
        Vector3 head = r.roof.seat + new Vector3(0f, 0.9f, 0f), before = head - r.roof.hinge, now = r.lid.localPosition + r.lid.localRotation * before; Assert.Greater(Vector3.Distance(head, now), 0.55f, "he would bump his head");
        r.Want(false, false); for (t = 0f; !r.Shut && t < 5f; t += Dt) r.Step(Dt); Assert.IsTrue(r.Shut); Assert.IsFalse(r.steps[0].gameObject.activeSelf); Assert.Less(Vector3.Distance(r.lid.localPosition, r.roof.hinge), 1e-4f); Assert.Less(Quaternion.Angle(r.lid.localRotation, Quaternion.identity), 0.01f);
    }

    [Test] public void HeStartsOnTheGroundAndEndsInTheSeat([ValueSource(nameof(Fighters))] string id, [Values(false, true)] bool she)
    {
        var r = Roof(id); var w = Way(r, she); var a = w.At(0f);
        Assert.AreEqual(r.ladder.foot.y, a.root.y, 0.001f); Assert.AreEqual(90f, a.yaw, 0.01f); Assert.IsFalse(a.sits); Assert.AreEqual(0f, a.held); Assert.AreEqual(0f, a.legs); Assert.AreEqual(0f, a.arms);
        Assert.Less(Vector3.Distance(w.Foot, a.root), 0.01f); Assert.That(r.ladder.foot.x - a.root.x, Is.InRange(0.25f, 0.7f), "an arm's length before the ladder");
        var b = w.At(w.time); Assert.IsTrue(b.sits); Assert.AreEqual(0f, b.yaw, 0.01f); Assert.AreEqual(0f, b.held); Assert.AreEqual(0f, b.legs); Assert.AreEqual(0f, b.arms);
        Assert.Less(Vector3.Distance(r.roof.seat, b.root + Vector3.up * (0.46f * Size(she))), 0.001f); Assert.That(w.time, Is.InRange(3.3f, 5f), "seconds");
    }

    /// The feet are on rungs, one of them stands while the other goes up; the hands hold rungs or the sill.
    [Test] public void OneFootAlwaysStands([ValueSource(nameof(Fighters))] string id, [Values(false, true)] bool she)
    {
        var r = Roof(id); var w = Way(r, she); float size = Size(she), from = JetClimb.Lead + JetClimb.PerRung; var was = w.At(from);
        for (float t = from + Dt; t < w.climb; t += Dt)
        {
            var p = w.At(t); float l = Vector3.Distance(p.footL, was.footL), q = Vector3.Distance(p.footR, was.footR); Assert.Less(Mathf.Min(l, q), 0.004f, $"{t:F2} s: both feet in the air"); was = p;
            float still = l < q ? p.footL.y : p.footR.y, rung = (still - JetAnkle * size - r.ladder.foot.y) / r.ladder.rung; Assert.Less(Mathf.Abs(rung - Mathf.Round(rung)), 0.05f, $"{t:F2} s: between two rungs");
        }
    }
    const float JetAnkle = 0.09f;

    /// No jumps: nothing goes faster than people move, and backwards it is the same way.
    [Test] public void NothingJumps([ValueSource(nameof(Fighters))] string id, [Values(false, true)] bool she)
    {
        var w = Way(Roof(id), she); var was = w.At(0f);
        for (float t = Dt; t <= w.time + Dt; t += Dt)
        {
            var p = w.At(Mathf.Min(t, w.time)); string at = $"{t:F2} s of {w.climb:F2} + {w.time - w.climb:F2}";
            void Slow(Vector3 a, Vector3 b, float metres, string what) => Assert.Less(Vector3.Distance(a, b) / Dt, metres, $"{at}: {what} too fast");
            Slow(p.hips, was.hips, 2.2f, "hips"); Slow(p.handL, was.handL, 5.2f, "left hand"); Slow(p.handR, was.handR, 5.2f, "right hand"); Slow(p.footL, was.footL, 6.3f, "left foot"); Slow(p.footR, was.footR, 6.3f, "right foot");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(p.yaw, was.yaw)), 7f, at + ": turns too fast"); Assert.Less(Mathf.Abs(p.held - was.held) + Mathf.Abs(p.legs - was.legs) + Mathf.Abs(p.arms - was.arms), 0.9f, at); was = p;
        }
    }

    /// Below the sill everything stays outside the hull, and inside over the floor and the seat.
    [Test] public void NothingGoesThroughTheHull([ValueSource(nameof(Fighters))] string id, [Values(false, true)] bool she)
    {
        var r = Roof(id); var w = Way(r, she); float side = -r.ladder.edge.x, sill = r.ladder.edge.y;
        for (float t = 0f; t < w.time; t += Dt)
        {
            var p = w.At(t); if (p.legs < 1f && p.held < 1f) continue;
            foreach (var (q, what) in new[] { (p.footL, "left foot"), (p.footR, "right foot"), (p.hips, "hips") })
            {
                bool outside = q.x < -side; if (outside && q.y < sill + 0.06f) { float ladder = r.ladder.foot.x + (q.y - r.ladder.foot.y) * (r.ladder.top.x - r.ladder.foot.x) / (r.ladder.top.y - r.ladder.foot.y); Assert.Less(q.x, Mathf.Max(ladder, r.ladder.top.x) + 0.03f, $"{t:F2} s: the {what} goes through the ladder"); }
                if (!outside) Assert.Greater(q.y, r.roof.seat.y - 0.12f, $"{t:F2} s: the {what} goes through the seat");
                if (Mathf.Abs(q.x + side) < 0.05f) Assert.Greater(q.y, sill + 0.06f, $"{t:F2} s: the {what} goes through the sill");
            }
        }
    }

#if UNITY_EDITOR
    static readonly string[] Heroes = { "bolta", "aziza" };

    /// The real bodies: hands and feet get to where they should be. Who is small cannot reach everything for a moment while the sitting animation begins.
    [UnityTest] public IEnumerator TheirArmsAndLegsAreLongEnough([ValueSource(nameof(Fighters))] string id, [ValueSource(nameof(Heroes))] string who)
    {
        var r = Roof(id); var g = (GameObject)UnityEngine.Object.Instantiate(UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/People/Prefabs/{who}.prefab")); g.transform.SetParent(made.transform, false);
        yield return null; var person = g.GetComponent<Person>(); var w = new JetClimb(r, person.scale, person.seatHip); var body = new ClimbBody(person); var all = g.GetComponentsInChildren<Transform>(true); var turns = Array.ConvertAll(all, x => x.localRotation); var places = Array.ConvertAll(all, x => x.localPosition);
        float worst = 0f, when = 0f, apart = 0f;
        for (float t = 0f; t <= w.time; t += Dt)
        {
            for (int k = 1; k < all.Length; k++) { all[k].localRotation = turns[k]; all[k].localPosition = places[k]; }
            var p = w.At(t); g.transform.localPosition = p.root; g.transform.localRotation = Quaternion.Euler(0f, p.yaw, 0f); body.Show(made.transform, p);
            if (body.Off > worst) { worst = body.Off; when = t; } if (body.Off > 0.08f) apart += Dt;
        }
        Debug.Log($"[Climb] {id} {who}: {w.climb:F2} + {w.time - w.climb:F2} s, the worst {worst * 100f:F1} cm at {when:F2} s, {apart:F2} s more than 8 cm"); Assert.Less(worst, 0.15f, $"metres at {when:F2} s"); Assert.Less(apart, 0.35f, "seconds");
    }
#endif
}
