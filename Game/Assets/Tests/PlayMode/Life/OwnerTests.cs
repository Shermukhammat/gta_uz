using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// What drivers do whose car is taken: run after it, pull the thief out, take it back, or only call the police.
public class OwnerTests : StreetBench
{
    readonly List<Say> said = new List<Say>();
    TrafficCar target;

    static int Look(OwnerRules.Way way) { for (int i = 0; i < 1000; i++) if (OwnerRules.Of(i, 1.35f) == way) return i; return -1; }

    /// The hero stands at the door of a car that waits at a light, its driver is one of this kind, and presses the button.
    IEnumerator Take(OwnerRules.Way way, bool wall = false)
    {
        yield return Make(14, 0, new Vector3(-70f, 0.05f, -4f));
        world.AddComponent<PoliceForce>(); Wanted.Set(0); said.Clear(); Speech.Said += Note; target = null;
        yield return Wait(6f);
        float t = 0f;
        while (target == null && t < 60f)
        {
            t += Time.deltaTime;
            foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.Light && c.agent.v < 0.05f && c.Length < 6f && CarDoorway.DoorCanOpen(c.car)) target = c;
            yield return null;
        }
        Assert.IsNotNull(target, "nobody waits at a light");
        target.driverLook = Look(way);
        Vector3 door = CarEntry.HandlePlace(target.car); var t0 = target.car.transform; var box = target.car.Rig.bounds;
        if (wall)
        {
            var w = new GameObject("Wall") { layer = Layers.Building }; w.transform.SetParent(world.transform); w.AddComponent<BoxCollider>().size = new Vector3(0.4f, 2.5f, 4f);
            w.transform.SetPositionAndRotation(t0.TransformPoint(new Vector3(box.min.x - 0.6f, 1.2f, target.car.Rig.driverSeat.z)), t0.rotation); Physics.SyncTransforms();
            door = t0.TransformPoint(new Vector3(box.max.x + 0.7f, 0f, target.car.Rig.driverSeat.z));
        }
        player.BeginOnFoot(new Vector3(door.x, 0.05f, door.z), 0f);
        yield return Wait(0.6f); yield return Press(() => GameInput.Touch.enterExit = true);
    }

    void Note(Speech.Line l, Vector3 at) => said.Add(l.say);
    [TearDown] public void Quiet() => Speech.Said -= Note;

    bool Driving => player.Now == PlayerOnFoot.State.Driving;
    PedestrianManager.Body Owner { get { foreach (var b in crowd.Bodies) if (b.look == target.driverLook) return b; return null; } }

    [Test]
    public void EverybodyIsOneOfThreeKindsAndOldPeopleOnlyCall()
    {
        int[] many = new int[3]; for (int i = 0; i < 1000; i++) { many[(int)OwnerRules.Of(i, 1.3f)]++; Assert.AreEqual(OwnerRules.Of(i, 1.3f), OwnerRules.Of(i, 1.3f)); Assert.AreEqual(OwnerRules.Way.Calls, OwnerRules.Of(i, 0.8f)); }
        foreach (int n in many) Assert.That(n, Is.InRange(200, 480), string.Join(" ", many));
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HeRunsAfterHisCarThenCalls()
    {
        yield return Take(OwnerRules.Way.Chases);
        yield return Until(() => Driving, 9f, "he sits in the car"); Assert.AreEqual(Say.Owner, said[0], "the first word when the door opens");
        var owner = Owner; Assert.IsNotNull(owner, "the owner stands in the street"); Vector3 from = owner.w.pos, at = target.Position;
        float t = 0f, ran = 0f; GameInput.Scripted = () => GameInput.Touch.throttle = 0.25f;
        while (t < 5f) { t += Time.deltaTime; ran = Mathf.Max(ran, Vector3.Dot(owner.w.pos - from, (target.Position - at).normalized)); yield return null; }
        Assert.Contains(Say.Stop, said, "he shouts after it"); Assert.Greater(ran, 4f, $"he ran behind his car, which went {(target.Position - at).magnitude:0.0} m");
        Assert.IsTrue(Driving); Assert.AreEqual(0, Wanted.Stars, "nobody has told the police yet");
        yield return Until(() => Wanted.Stars == 1, 30f, "then he calls them"); Assert.Contains(Say.Call, said);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WithoutRoomAtTheDoorTheOwnerStandsOutsideAsWell()
    {
        yield return Take(OwnerRules.Way.Calls, true); yield return Until(() => Driving, 9f, "he sits in the car");
        Assert.IsNotNull(Owner, "the owner stands in the street"); Assert.Contains(Say.Owner, said); Assert.IsFalse(CarDoorway.DoorCanOpen(player.Car), "the wall is there");
        yield return Until(() => Wanted.Stars == 1, 30f, "he calls them"); Assert.Contains(Say.Call, said);
    }

    /// A car that drives on a free road stops because he walks up to it. quick = its driver is one of those who do not wait.
    [UnityTest, Timeout(60000)]
    public IEnumerator WhoIsQuickAndHasAFreeRoadDrivesOff([Values(true, false)] bool quick)
    {
        yield return Make(14, 0, new Vector3(-70f, 0.05f, -4f)); said.Clear(); Speech.Said += Note; yield return Wait(4f);
        target = null; foreach (var c in traffic.Cars) if (c.use == TrafficCar.Use.Lane && c.agent.why == HoldReason.None && c.agent.v > 5f && c.Length < 6f && !Game.Roads.lanes[c.agent.lane].IsConnector && Game.Roads.lanes[c.agent.lane].length - c.agent.s > 45f) target = c;
        Assert.IsNotNull(target, "nobody drives"); int look = 0; while (OwnerRules.Quick(look) != quick) look++; target.driverLook = look;
        float t = 0f; while (t < 6f && target.agent.v > 0.02f) { t += Time.deltaTime; traffic.HoldStill(target.car); yield return null; }
        var agent = target.agent; Vector3 at = target.Position, door = CarEntry.HandlePlace(target.car); player.BeginOnFoot(new Vector3(door.x, 0.05f, door.z), 0f);
        for (t = 0f; t < 0.4f; t += Time.deltaTime) { traffic.HoldStill(target.car); yield return null; }
        yield return Press(() => GameInput.Touch.enterExit = true); yield return Wait(4f);
        Assert.AreEqual(quick, target.agent == agent && (target.Position - at).magnitude > 8f, $"it went {(target.Position - at).magnitude:0.0} m, he is {player.Now}"); Assert.AreEqual(quick ? PlayerOnFoot.State.Walking : PlayerOnFoot.State.Driving, player.Now);
        Assert.Contains(Say.Owner, said);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator ABlowEndsIt()
    {
        yield return Take(OwnerRules.Way.Fights); yield return Until(() => Driving, 9f, "he sits in the car"); var owner = Owner; var seer = crowd.SeerOf(owner);
        crowd.Hit(owner, new Shot { from = owner.t.position + Vector3.right, point = owner.t.position + Vector3.up, dir = Vector3.left, damage = 24f, push = 60f, byPlayer = true, byHand = true });
        Vector3 at = owner.w.pos; yield return Wait(6f);
        Assert.IsTrue(Driving, "nobody pulls him out"); Assert.IsTrue(!seer.Here || (owner.w.pos - at).magnitude > 6f, "the owner has run away");
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator WhoIsShotAtThePhoneStaysDown()
    {
        yield return Take(OwnerRules.Way.Calls); yield return Until(() => Driving, 9f, "he sits in the car"); var owner = Owner; var seer = crowd.SeerOf(owner);
        yield return Until(() => Witness.On, 20f, "he is going to call the police");
        crowd.Hit(owner, new Shot { from = owner.t.position + Vector3.right, point = owner.t.position + Vector3.up, dir = Vector3.left, damage = 300f, push = 60f, byPlayer = true });
        yield return Wait(4f); Assert.IsFalse(Witness.On, "nobody else has seen it"); float t = 0f;
        while (seer.Here && t < 66f) { t += Time.deltaTime; Assert.IsTrue(owner.w.down && owner.w.state == WalkerState.Fallen, $"he lies there, after {t:0.0} s he is {owner.w.state}"); yield return null; }
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoSitsThereIsPulledOutAndTheOwnerDrivesAway()
    {
        yield return Take(OwnerRules.Way.Fights);
        yield return Until(() => Driving, 9f, "he sits in the car"); var car = player.Car; Vector3 at = car.transform.position;
        yield return Until(() => player.Now == PlayerOnFoot.State.Down, 9f, "he is pulled out and lies on the street"); Assert.Contains(Say.Out, said);
        yield return Until(() => traffic.Find(car) is TrafficCar c && (c.use == TrafficCar.Use.Physics || c.use == TrafficCar.Use.Lane), 9f, "the owner has his car back");
        yield return Until(() => player.Now == PlayerOnFoot.State.Walking, 6f, "he stands up again"); Assert.AreEqual(PlayerMode.OnFoot, Game.Mode);
        yield return Until(() => (car.transform.position - at).magnitude > 15f, 40f, "he drives on"); Assert.AreEqual(0, Wanted.Stars, "he has his car, so he does not call");
        Assert.IsTrue(CarPapers.Of(car).Strange, "the next time it is a theft again");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoDrivesOffAtOnceIsNotPulledOut()
    {
        yield return Take(OwnerRules.Way.Fights); GameInput.Scripted = () => GameInput.Touch.throttle = 0.5f;
        yield return Until(() => Driving, 9f, "he sits in the car"); var car = player.Car;
        yield return Wait(8f); Assert.IsTrue(Driving); Assert.AreSame(car, player.Car); Assert.Less(car.Rig.DoorOpen, 0.02f, "the door is shut");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator WhenTheThiefGetsOutAgainTheOwnerTakesHisCar([Values(OwnerRules.Way.Calls, OwnerRules.Way.Chases)] OwnerRules.Way way)
    {
        yield return Take(way);
        yield return Until(() => Driving, 9f, "he sits in the car"); var car = player.Car;
        yield return Press(() => GameInput.Touch.enterExit = true); yield return Until(() => player.Now == PlayerOnFoot.State.Walking, 9f, "he gets out again");
        player.BeginOnFoot(car.transform.position + car.transform.right * 7f, 0f);
        yield return Until(() => traffic.Find(car) is TrafficCar c && (c.use == TrafficCar.Use.Physics || c.use == TrafficCar.Use.Lane), 20f, "the owner drives away with it");
        yield return Wait(12f); Assert.AreEqual(0, Wanted.Stars, "nobody calls");
    }
}
