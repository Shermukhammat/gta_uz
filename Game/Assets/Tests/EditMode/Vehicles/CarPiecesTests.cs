using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// Parts that come off the finished car models in a crash, and stay on the road. Cars without a model yet are skipped.
public class CarPiecesTests
{
    static DriveBench Bench(string id)
    {
        var p = CarFactory.Prefab(id);
        if (!p) Assert.Ignore("no model yet");
        var b = new DriveBench(id, prefab: p);
        b.Place(Vector3.zero); b.Run(0.4f);
        return b;
    }

    static CarDamage On(DriveBench b) { var d = b.car.GetComponent<CarDamage>(); if (!d) d = b.car.gameObject.AddComponent<CarDamage>(); d.Init(); return d; }

    /// A wall in front (or behind): physics reports no contacts in edit mode.
    static void Wall(DriveBench b, CarDamage d, float kmh, bool behind = false, float side = 0f)
    {
        float v = kmh / 3.6f; var box = b.car.Rig.bounds; Vector3 at = new Vector3(side, 0.55f, behind ? box.min.z : box.max.z);
        d.Hit(new CarImpact { point = b.car.transform.TransformPoint(at), normal = b.car.transform.TransformDirection(behind ? Vector3.forward : Vector3.back), impulse = b.car.Body.mass * v * 1.05f, speed = v });
    }

    [Test]
    public void EveryModelHasItsParts([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id))
        {
            var rig = b.car.Rig; var box = rig.bounds; box.Expand(0.12f);
            var have = rig.pieces.Select(p => p.part).ToArray();
            foreach (var part in new[] { CarPart.BumperF, CarPart.BumperR, CarPart.Boot, CarPart.DoorL, CarPart.DoorR, CarPart.MirrorL, CarPart.MirrorR, CarPart.WindF, CarPart.WindB })
                Assert.Contains(part, have, id);
            Assert.AreEqual(have.Length, have.Distinct().Count(), "each part once");
            long triangles = 0;
            foreach (var p in rig.pieces)
            {
                Assert.IsTrue(box.Contains(p.center), $"{p.part} inside the car: {p.center}");
                if (p.part >= CarPart.WindB && p.part <= CarPart.WindDR) { Assert.IsFalse(p.mesh || p.glass, "tempered windows burst"); continue; }
                Assert.IsTrue(p.mesh || p.glass, p.part + " has a shape");
                foreach (var m in new[] { p.mesh, p.glass, p.lining }) if (m) { triangles += m.GetIndexCount(0) / 3; Assert.IsFalse(m.isReadable, "one copy in memory"); }
                if (p.part <= CarPart.DoorR) Assert.AreEqual(1f, p.axis.magnitude, 0.01f, p.part + " axis");
                if (p.part <= CarPart.DoorR) Assert.Less(Mathf.Sqrt(p.Box.SqrDistance(p.hinge)), 0.25f, p.part + " hangs on its own edge");
            }
            Assert.That(triangles, Is.InRange(1500, 26000), "loose parts, triangles");
        }
    }

    [Test]
    public void AtCyclingSpeedNothingBreaks([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id)) { var d = On(b); Wall(b, d, 14f); Wall(b, d, 14f); Assert.IsFalse(d.Pieces.Any); Assert.AreEqual(0, CarDebris.Count); }
    }

    [Test]
    public void AtFiftyTheBumperFallsAndTheDoorsHold([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id))
        {
            var d = On(b); CarDebris.Sweep(); Wall(b, d, 54f);
            Assert.AreEqual(PieceState.Off, d.Pieces.State(CarPart.BumperF), "front bumper");
            Assert.AreEqual(PieceState.Fixed, d.Pieces.State(CarPart.DoorL), "driver's door"); Assert.AreEqual(PieceState.Fixed, d.Pieces.State(CarPart.Boot), "boot"); Assert.AreEqual(PieceState.Fixed, d.Pieces.State(CarPart.BumperR), "rear bumper");
            if (d.Pieces.Piece(CarPart.Hood) != null) Assert.That((int)d.Pieces.State(CarPart.Hood), Is.InRange((int)PieceState.Loose, (int)PieceState.Hanging), "bonnet");
            Assert.GreaterOrEqual(CarDebris.Count, 1, "on the road");
            // It comes to rest on the road beside or in front of the car, neither below it nor in the air.
            b.car.Body.isKinematic = true;
            for (int i = 0; i < 50 * 5; i++) Physics.Simulate(0.02f);
            foreach (var p in CarDebris.All)
            {
                Vector3 at = p.transform.position;
                Assert.That(at.y, Is.InRange(0f, 0.6f), p.Part + " lies on the road"); Assert.Less(p.Body.linearVelocity.magnitude, 0.3f, p.Part + " rests");
                Assert.Less(new Vector2(at.x, at.z).magnitude, 14f, p.Part + " stays near");
            }
            CarDebris.Sweep();
        }
    }

    [Test]
    public void AtSeventyTheBonnetOpensAndTheEngineSmokes()
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); Wall(b, d, 72f);
            Assert.GreaterOrEqual(d.Pieces.State(CarPart.Hood), PieceState.Hanging); Assert.Less(d.Engine, CarDamage.SmokeAt); Assert.Greater(d.Steam, 5f);
            Assert.AreNotEqual(0, d.Pieces.BodyMask & 1 << (int)CarPart.BumperF, "the shader leaves the bumper out"); Assert.AreEqual(0, d.Pieces.BodyMask & 1 << (int)CarPart.Inner, "and shows what is behind it");
            CarDebris.Sweep();
        }
    }

    [Test]
    public void ManyContactsBreakAsMuchAsOne()
    {
        float one, many;
        using (var b = Bench("nexia2")) { var d = On(b); Wall(b, d, 50f); one = d.Pieces.Stress(CarPart.Hood); CarDebris.Sweep(); }
        using (var b = Bench("nexia2")) { var d = On(b); for (int i = 1; i <= 10; i++) Wall(b, d, 5f * i); many = d.Pieces.Stress(CarPart.Hood); CarDebris.Sweep(); }
        Assert.AreEqual(one, many, 0.05f); Assert.Greater(one, 5f);
    }

    [Test]
    public void AHitFromBehindSparesTheEngine()
    {
        using (var b = Bench("cobalt"))
        {
            var d = On(b); Wall(b, d, 54f, true);
            Assert.AreEqual(PieceState.Off, d.Pieces.State(CarPart.BumperR)); Assert.AreEqual(PieceState.Fixed, d.Pieces.State(CarPart.BumperF));
            Assert.Greater(d.Engine, 90f); Assert.AreEqual(0f, d.Steam); CarDebris.Sweep();
        }
    }

    /// A bumper on the road is kicked away: the car does not stop, not even when it only rolls.
    [Test]
    public void APartOnTheRoadNeverHoldsACar([Values(1.2f, 4f, 14f)] float speed)
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); CarDebris.Sweep(); Wall(b, d, 54f); d.Repair(); Assert.GreaterOrEqual(CarDebris.Count, 1);
            b.Place(new Vector3(0f, 0f, -30f)); b.car.Body.isKinematic = true; for (int i = 0; i < 150; i++) Physics.Simulate(0.02f); b.car.Body.isKinematic = false;       // it comes to rest
            var part = CarDebris.All[0]; Vector3 lies = part.transform.position;
            b.Place(new Vector3(lies.x, 0f, lies.z - 1.5f - b.car.Rig.bounds.max.z)); b.Run(0.3f); b.SetSpeed(speed * 3.6f); int kicked = 0; float slowest = speed, pressed = 0f;
            for (float t = 0f; t < 4f / speed; t += DriveBench.Dt)
            {
                b.Step(); kicked += CarDebris.Brush(b.car); slowest = Mathf.Min(slowest, b.car.ForwardSpeed);
                Vector3 l = b.car.transform.InverseTransformPoint(part.transform.position); if (Mathf.Abs(l.x) < 0.5f && Mathf.Abs(l.z) < 1.2f) pressed += DriveBench.Dt;
            }
            Debug.Log($"[KICK] at {speed} m/s: kicked {kicked} times, slowest {slowest:F2} m/s, {pressed:F2} s under the middle of the car, now {(part.transform.position - lies).magnitude:F1} m away");
            Assert.Greater(kicked, 0); Assert.Greater(slowest, speed * 0.8f - 0.25f, "it held the car"); Assert.Greater((part.transform.position - lies).magnitude, 0.5f, "it moved");
            CarDebris.Sweep();
        }
    }

    [Test]
    public void AHitInTheDoorBreaksItsWindowAndMirror()
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); var door = d.Pieces.Piece(CarPart.DoorR); float v = 13f;
            d.Hit(new CarImpact { point = b.car.transform.TransformPoint(door.center + Vector3.up * 0.2f), normal = b.car.transform.TransformDirection(Vector3.left), impulse = b.car.Body.mass * v, speed = v });
            Assert.GreaterOrEqual(d.Pieces.State(CarPart.DoorR), PieceState.Loose); Assert.IsTrue(d.Pieces.Burst(CarPart.WindDR)); Assert.AreEqual(PieceState.Fixed, d.Pieces.State(CarPart.DoorL)); Assert.IsTrue(d.Pieces.DriverWindow);
            CarDebris.Sweep();
        }
    }

    [Test]
    public void LoosePartsSwingAndRest([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id))
        {
            var d = On(b); Wall(b, d, 60f);
            for (int i = 0; i < 60 * 6; i++) d.Pieces.Step(1f / 60f);
            foreach (var p in b.car.Rig.pieces)
            {
                if (d.Pieces.State(p.part) == PieceState.Fixed || d.Pieces.State(p.part) == PieceState.Off) continue;
                float a = d.Pieces.Angle(p.part); d.Pieces.Step(1f / 60f);
                Assert.AreEqual(a, d.Pieces.Angle(p.part), 0.4f, p.part + " comes to rest");
            }
            CarDebris.Sweep();
        }
    }

    [Test]
    public void TheWorkshopBringsEverythingBack()
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); var rig = b.car.Rig; var door = rig.door; CarDebris.Sweep();
            d.Pieces.Blow(); Assert.IsNull(rig.door, "the door is gone"); Assert.IsFalse(d.Pieces.DriverWindow); Assert.Greater(CarDebris.Count, 4);
            d.Repair();
            Assert.IsFalse(d.Pieces.Any); Assert.AreSame(door, rig.door); Assert.IsTrue(d.Pieces.DriverWindow);
            foreach (var r in door.GetComponentsInChildren<Renderer>(true)) Assert.IsFalse(r.forceRenderingOff);
            CarDebris.Sweep(); Assert.AreEqual(0, CarDebris.Count);
        }
    }

    [Test]
    public void ASavedCarHasItsDamageAgain()
    {
        string sheet; int mask; float health;
        using (var b = Bench("gentra")) { var d = On(b); Wall(b, d, 55f, false, 0.4f); mask = d.Pieces.BodyMask; health = d.Health; sheet = JsonUtility.ToJson(d.Save()); CarDebris.Sweep(); }
        using (var b = Bench("gentra"))
        {
            var d = On(b); d.Load(JsonUtility.FromJson<DamageSheet>(sheet));
            Assert.AreEqual(mask, d.Pieces.BodyMask); Assert.AreEqual(health, d.Health, 0.01f); Assert.Greater(d.DentCount, 0); Assert.AreEqual(0, CarDebris.Count, "what fell off then does not lie here");
            Assert.Less(sheet.Length, 1600, "small enough for the settings of the game");
        }
    }

    [Test]
    public void TheRoadDoesNotFillUp()
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); CarDebris.Sweep();
            for (int i = 0; i < 14; i++) { d.Pieces.Blow(); d.Repair(); }
            Assert.LessOrEqual(CarDebris.Count, CarDebris.Most * 3 / 2); CarDebris.Sweep();
        }
    }
}
