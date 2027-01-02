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
                var within = box; if (p.part == CarPart.MirrorL || p.part == CarPart.MirrorR) within.Expand(new Vector3(0.14f, 0f, 0f));      // the box is the body without its mirrors
                Assert.IsTrue(within.Contains(p.center), $"{p.part} inside the car: {p.center}");
                if (p.part == CarPart.WindL && p.mesh) { Assert.AreEqual("malibu2", id, "only the police car has a back door that opens"); Assert.AreEqual(1f, p.axis.magnitude, 0.01f); Assert.Less(Mathf.Sqrt(p.Box.SqrDistance(p.hinge)), 0.25f, "hangs on its own edge"); continue; }
                if (p.part >= CarPart.WindB && p.part <= CarPart.WindDR) { Assert.IsFalse(p.mesh || p.glass, "tempered windows burst"); continue; }
                Assert.IsTrue(p.mesh || p.glass, p.part + " has a shape");
                foreach (var m in new[] { p.mesh, p.glass, p.lining }) if (m) { triangles += m.GetIndexCount(0) / 3; Assert.IsFalse(m.isReadable, "one copy in memory"); }
                if (p.part <= CarPart.DoorR) Assert.AreEqual(1f, p.axis.magnitude, 0.01f, p.part + " axis");
                if (p.part <= CarPart.DoorR) Assert.Less(Mathf.Sqrt(p.Box.SqrDistance(p.hinge)), 0.25f, p.part + " hangs on its own edge");
            }
            Assert.That(triangles, Is.InRange(1500, 36000), "loose parts, triangles");      // all of them at once; the Han has 32,800, folded door edges included
        }
    }

    [Test]
    public void ThePoliceCarHasABackDoorAndASeatBehindIt()
    {
        using (var b = Bench("malibu2"))
        {
            var d = On(b); Assert.IsTrue(d.Pieces.RearDoor); var rig = b.car.Rig; var door = rig.pieces.First(p => p.part == CarPart.WindL);
            Assert.Less(door.hinge.x, -0.5f, "on the driver's side"); Assert.Less(Mathf.Abs(rig.backSeat.z - door.center.z), 0.7f, "the seat is behind this door"); Assert.Less(rig.backSeat.x, 0f);
        }
    }

    [Test]
    public void AtCyclingSpeedNothingBreaks([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id)) { var d = On(b); Wall(b, d, 14f); Wall(b, d, 14f); Assert.IsFalse(d.Pieces.Any); Assert.AreEqual(0, CarDebris.Count); }
    }

    [Test]
    public void ABrokenCarKeepsItsBetterModelFurtherAway()
    {
        using (var b = Bench("cobalt"))
        {
            var d = On(b); float size = b.car.Rig.lod.size;
            Wall(b, d, 14f); Assert.AreEqual(size, b.car.Rig.lod.size, 1e-3f, "scratches do not count");
            Wall(b, d, 60f); Assert.IsTrue(d.Pieces.Any); Assert.AreEqual(size * 2f, b.car.Rig.lod.size, 1e-3f);
            d.Repair(); Assert.AreEqual(size, b.car.Rig.lod.size, 1e-3f, "as new");
        }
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
            var d = On(b); CarDebris.Sweep(); b.SetSpeed(speed * 3.6f); float alone = speed;
            for (float t = 0f; t < 4f / speed; t += DriveBench.Dt) { b.Step(); alone = Mathf.Min(alone, b.car.ForwardSpeed); }                                  // the same roll with nothing on the road
            b.Place(Vector3.zero); b.Run(0.4f); Wall(b, d, 54f); d.Repair(); Assert.GreaterOrEqual(CarDebris.Count, 1);
            void Parts() { foreach (var p in CarDebris.All) p.Step(DriveBench.Dt); }                                                                       // edit mode calls no FixedUpdate
            b.Place(new Vector3(0f, 0f, -30f)); b.car.Body.isKinematic = true; for (int i = 0; i < 150; i++) { Parts(); Physics.Simulate(0.02f); } b.car.Body.isKinematic = false;       // it comes to rest
            var part = CarDebris.All[0]; Vector3 lies = part.transform.position;
            b.Place(new Vector3(lies.x, 0f, lies.z - 1.5f - b.car.Rig.bounds.max.z)); b.Run(0.3f); b.SetSpeed(speed * 3.6f); int kicked = 0; float slowest = speed, pressed = 0f;
            for (float t = 0f; t < 4f / speed; t += DriveBench.Dt)
            {
                b.Step(); Parts(); kicked += CarDebris.Brush(b.car); slowest = Mathf.Min(slowest, b.car.ForwardSpeed);
                Vector3 l = b.car.transform.InverseTransformPoint(part.transform.position); if (Mathf.Abs(l.x) < 0.5f && Mathf.Abs(l.z) < 1.2f) pressed += DriveBench.Dt;
            }
            Debug.Log($"[KICK] at {speed} m/s: kicked {kicked} times, slowest {slowest:F2} m/s ({alone:F2} on a free road), {pressed:F2} s under the middle of the car, now {(part.transform.position - lies).magnitude:F1} m away");
            Assert.Greater(kicked, 0); Assert.Greater(slowest, alone - speed * 0.05f - 0.1f, "it held the car"); Assert.Greater((part.transform.position - lies).magnitude, 0.5f, "it moved");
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

    // ------------------------------------------------------------------ opened by hand
    static void Hands(CarDamage d, float seconds) { for (float t = 0f; t < seconds; t += 0.02f) d.Pieces.Step(0.02f); }
    static readonly CarPart[] Lids = { CarPart.Hood, CarPart.Boot, CarPart.DoorR };

    [Test]
    public void HisHandOpensBonnetBootAndDoor([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id))
        {
            var d = On(b); var x = d.Pieces; var rig = b.car.Rig; float size = rig.lod.size, health = d.Health; int mask = x.BodyMask, opened = 0;
            foreach (var part in Lids)
            {
                if (!x.CanOpen(part)) { Assert.IsFalse(rig.pieces.Any(p => p.part == part && p.mesh), part + " is there, so it opens"); continue; }
                opened++; Assert.IsFalse(x.Opened(part)); x.OpenByHand(part, true); Assert.IsTrue(x.Opened(part), part + " is on its way"); Hands(d, 1.2f);
                Assert.AreEqual(1f, x.HowFar(part), 1e-3f); Assert.That(Mathf.Abs(x.Angle(part)), Is.InRange(part == CarPart.Hood ? 40f : 50f, 82f), part + " stands wide open, degrees");
                Assert.AreNotEqual(0, x.BodyMask & 1 << (int)part, part + " is not drawn twice");
            }
            Assert.Greater(opened, 1, "a car without a bonnet still has a boot and a door"); Assert.IsTrue(x.Open);
            Assert.IsFalse(x.Any, "nothing is broken"); Assert.AreEqual(health, d.Health); Assert.AreEqual(0, CarDebris.Count);
            Assert.IsTrue(d.Save().Clean, "an open bonnet is not saved as damage");
            foreach (var part in Lids) x.OpenByHand(part, false);
            Hands(d, 0.8f);
            foreach (var part in Lids) { Assert.AreEqual(0f, x.HowFar(part)); Assert.IsFalse(x.Opened(part)); }
            Assert.IsFalse(x.Open); Assert.AreEqual(mask, x.BodyMask, "as before"); Assert.AreEqual(size, rig.lod.size, 1e-3f);
        }
    }

    /// The Gelandewagen's back door has its hinges on the left and the spare wheel on it: it goes to the side, never up, and its window goes with it.
    [Test]
    public void TheBackDoorOfTheGelandewagenOpensToTheSide()
    {
        using (var b = Bench("gklass"))
        {
            var d = On(b); var p = d.Pieces.Piece(CarPart.Boot); Assert.IsTrue(p.glass, "its window"); Assert.Greater(Mathf.Abs(p.axis.y), 0.9f); Assert.Less(p.hinge.x, -0.5f);
            d.Pieces.OpenByHand(CarPart.Boot, true); Hands(d, 1.2f); Assert.That(d.Pieces.Angle(CarPart.Boot), Is.InRange(65f, 82f));
            var look = b.car.transform.GetComponentsInChildren<Transform>().First(t => t.name == "Loose part"); Vector3 was = p.center, now = look.localPosition + look.localRotation * p.center;
            Assert.AreEqual(was.y, now.y, 0.01f); Assert.Less(now.z, was.z - 0.3f, "behind the car"); Assert.Less(now.x, was.x - 0.2f, "over to its hinges"); CarDebris.Sweep();
        }
    }

    /// The inside of a tailgate belongs to the salon's model: it may not hang in the open boot, and torn off its frame it doesn't look good at the lid either.
    [Test]
    public void TheLiningOfATailgateIsGoneWhileItIsOpen([Values("l9", "gklass", "x5", "spark", "yuanup", "s07", "l07")] string id)
    {
        using (var b = Bench(id))
        {
            var d = On(b); Assert.IsFalse(d.Pieces.Piece(CarPart.Boot).lining, "no loose sheet"); int bit = 1 << (int)CarPart.Boot;
            Assert.AreEqual(0, d.Pieces.CabinMask & bit); d.Pieces.OpenByHand(CarPart.Boot, true); Assert.AreNotEqual(0, d.Pieces.CabinMask & bit, "not left behind in the air");
            Hands(d, 1f); d.Pieces.OpenByHand(CarPart.Boot, false); Hands(d, 1f); Assert.AreEqual(0, d.Pieces.CabinMask & bit, "back in its place"); CarDebris.Sweep();
        }
    }

    [Test]
    public void DrivingOffShutsEverything()
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); d.Pieces.OpenByHand(CarPart.Boot, true); d.Pieces.OpenByHand(CarPart.Hood, true); Hands(d, 1.2f); Assert.AreEqual(1f, d.Pieces.HowFar(CarPart.Boot), 1e-3f);
            b.SetSpeed(5f); Hands(d, 0.5f); Assert.IsTrue(d.Pieces.Opened(CarPart.Boot), "it may roll out of a garage with an open boot");
            b.SetSpeed(20f); Hands(d, 0.8f); Assert.IsFalse(d.Pieces.Open);
        }
    }

    [Test]
    public void ACrashWithAnOpenBonnetBreaksItLikeAShutOne()
    {
        using (var b = Bench("nexia2"))
        {
            var d = On(b); CarDebris.Sweep(); d.Pieces.OpenByHand(CarPart.Hood, true); d.Pieces.OpenByHand(CarPart.Boot, true); Hands(d, 1.2f);
            Wall(b, d, 95f); var hood = d.Pieces.State(CarPart.Hood); Assert.AreNotEqual(PieceState.Fixed, hood); Assert.AreEqual(0f, d.Pieces.HowFar(CarPart.Hood), "nobody holds it any more");
            Assert.IsFalse(d.Pieces.CanOpen(CarPart.Hood), "only a workshop helps now"); d.Pieces.OpenByHand(CarPart.Hood, true); Assert.IsFalse(d.Pieces.Opened(CarPart.Hood));
            Hands(d, 3f); d.Repair(); Assert.IsFalse(d.Pieces.Any || d.Pieces.Open); Assert.IsTrue(d.Pieces.CanOpen(CarPart.Hood)); Assert.AreEqual(0f, d.Pieces.HowFar(CarPart.Boot));
            CarDebris.Sweep();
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

    /// A very hard hit right at a wheel: it flies off, rolls away and comes to rest lying flat. The car keeps the bare disc.
    [Test]
    public void AVeryHardHitTakesTheWheelNextToIt([Values("nexia2", "tico", "damas", "tesla")] string id)
    {
        using (var b = Bench(id))
        {
            Random.InitState(7); var d = On(b); CarDebris.Sweep(); float v = 34f; b.SetSpeed(v * 3.6f); b.Step(); Vector3 rest = b.car.Rig.WheelRest(1); var box = b.car.Rig.bounds;
            d.Hit(new CarImpact { point = b.car.transform.TransformPoint(new Vector3(box.max.x, rest.y, rest.z + 0.1f)), normal = b.car.transform.TransformDirection(new Vector3(-0.8f, 0f, -0.6f)), impulse = b.car.Body.mass * v, speed = v });
            Assert.AreEqual(1 << 1, b.car.WheelsOff, "the front right wheel, and only that one");
            var wheel = CarDebris.All.Single(p => p.Wheel != Vector2.zero);
            foreach (var r in b.car.Rig.wheels[1].GetComponentsInChildren<MeshRenderer>(true)) Assert.IsTrue(r.forceRenderingOff || r.name == "Disc", r.name + " is not drawn any more");
            b.car.Body.isKinematic = true; Vector3 from = wheel.transform.position; float far = 0f, high = 0f, rests = -1f;
            for (int i = 0; i < 50 * 14; i++)
            {
                wheel.Step(0.02f); Physics.Simulate(0.02f); Vector3 at = wheel.transform.position;
                far = Mathf.Max(far, (at - from).magnitude); high = Mathf.Max(high, at.y);
                if (rests < 0f && wheel.Body.linearVelocity.magnitude < 0.1f && wheel.Body.angularVelocity.magnitude < 0.2f) rests = i * 0.02f; else if (wheel.Body.linearVelocity.magnitude > 0.3f) rests = -1f;
            }
            Debug.Log($"[WHEEL] {id}: rolled {far:F1} m, at most {high:F2} m high, rests after {rests:F1} s, axle {Mathf.Abs(wheel.transform.right.y):F2} upright");
            Assert.Greater(far, 3f, "it rolls away"); Assert.Less(high, 2.5f); Assert.Greater(rests, 0f, "it comes to rest"); Assert.That(wheel.transform.position.y, Is.InRange(0.02f, 0.5f));
            Assert.Greater(wheel.transform.right.y * wheel.Face, 0.7f, "it lies with its rim on top");
            CarDebris.Sweep();
        }
    }

    [Test]
    public void AHitInTheMiddleOfTheNoseLeavesTheWheels([ValueSource(typeof(CarSpecLibrary), nameof(CarSpecLibrary.Ids))] string id)
    {
        using (var b = Bench(id)) { var d = On(b); for (int i = 0; i < 3; i++) Wall(b, d, 95f); Assert.AreEqual(0, b.car.WheelsOff); CarDebris.Sweep(); }
    }

    [Test]
    public void AMissingWheelIsSavedAndTheWorkshopPutsItBack()
    {
        string sheet;
        using (var b = Bench("cobalt")) { var d = On(b); b.car.LoseWheel(2); Assert.IsFalse(d.Save().Clean, "a wheel is missing"); sheet = JsonUtility.ToJson(d.Save()); }
        using (var b = Bench("cobalt"))
        {
            var d = On(b); CarDebris.Sweep(); d.Load(JsonUtility.FromJson<DamageSheet>(sheet));
            Assert.AreEqual(1 << 2, b.car.WheelsOff); Assert.AreEqual(0, CarDebris.Count, "the wheel does not lie here"); b.Run(1f);
            var drawn = b.car.Rig.wheels[2].GetComponentsInChildren<MeshRenderer>(true);
            Assert.IsTrue(drawn.Where(r => r.name != "Disc").All(r => r.forceRenderingOff)); Assert.IsTrue(drawn.Single(r => r.name == "Disc").enabled);
            d.Repair(); b.Run(1f);
            Assert.AreEqual(0, b.car.WheelsOff); Assert.IsTrue(drawn.Where(r => r.name != "Disc").All(r => !r.forceRenderingOff)); Assert.IsTrue(d.Save().Clean);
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
