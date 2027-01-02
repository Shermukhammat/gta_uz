using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

/// A real arrest: gripped, thrown down, handcuffed, led to the car. And all the ways out of it.
public class ArrestTests : StreetBench
{
    static readonly Vector3 Place = new Vector3(-30f, 0.05f, 55f);          // on the pavement
    PoliceForce force; int taken; readonly List<string> said = new List<string>(), spoken = new List<string>(); Action<Speech.Line, Vector3> ears; Action caught;

    IEnumerator Town(bool crew = false)
    {
        HotPlates.Forget(); DayClock.Set(12f); taken = 0;
        yield return Make(0, 0, Place, before: () =>
        {
            force = world.AddComponent<PoliceForce>(); if (crew) { force.carSpec = PatrolCar(); force.officer = MakeOfficer().gameObject; }
            Health.Restore(); Wanted.Set(0); said.Clear(); spoken.Clear(); Toast.Show = said.Add; Speech.Said += ears = (l, p) => spoken.Add(l.id); Arrest.Happened += caught = () => taken++;
        });
        traffic.parked = 0; yield return Wait(0.3f);
    }

    /// The real one where there is one, otherwise a box with a back seat.
    CarSpec PatrolCar()
    {
#if UNITY_EDITOR
        var real = UnityEditor.AssetDatabase.LoadAssetAtPath<CarSpec>("Assets/Data/Cars/malibu2.asset");
        if (real && real.prefab && real.prefab.TryGetComponent<CarRig>(out var r) && r.backSeat != Vector3.zero) return real;
#endif
        var s = UnityEngine.Object.Instantiate(catalog[0]); s.id = s.name = "patrol"; s.prefab = BoxCar.Make(s, world.transform).gameObject; s.prefab.SetActive(false);
        s.prefab.GetComponent<CarRig>().backSeat = new Vector3(-0.33f, 0.5f, -0.85f); if (!s.prefab.GetComponent<CarDamage>()) s.prefab.AddComponent<CarDamage>();
        return s;
    }

    [TearDown] public void Quiet() { Toast.Show = null; Speech.Said -= ears; Arrest.Happened -= caught; Wanted.Set(0); Health.Restore(); HotPlates.Forget(); Work.Hide(); Arsenal.Load(null); foreach (var k in new[] { "", ".held", ".mag", ".spare" }) PlayerPrefs.DeleteKey("gun.test_pistol" + k); }

    Officer MakeOfficer()
    {
        var p = MakePerson("officer"); var b = p.gameObject.AddComponent<CharacterController>(); b.height = 1.76f; b.radius = 0.27f; b.center = new Vector3(0f, 0.9f, 0f); b.stepOffset = 0.32f; b.minMoveDistance = 0f;
        var o = p.gameObject.AddComponent<Officer>(); o.person = p; p.gameObject.SetActive(false); return o;
    }

    /// One on foot, this far behind him, after him.
    Officer Send(float away, WeaponSpec gun = null, int stars = 1)
    {
        var o = force.Post(MakeOfficer(), player.transform.position - player.transform.forward * away, gun); Wanted.Set(stars); return o;
    }

    IEnumerator Taps(float often, float seconds, Func<bool> until)
    {
        float t = 0f, next = 0f;
        while (t < seconds && !until()) { GameInput.Touch.resist = t >= next; if (t >= next) next += 1f / often; t += Time.deltaTime; yield return null; }
        GameInput.Touch.resist = false;
    }

    Custody.Stage Now => force.Custody.Now;

    [UnityTest, Timeout(60000)]
    public IEnumerator WhoStandsStillIsHandcuffed()
    {
        yield return Town(); Send(6f); float t = Time.time; Assert.AreEqual(Custody.Stage.None, Now);
        yield return Until(() => Now == Custody.Stage.Hold, 5f, "he has him by the arm"); yield return Wait(0.1f); Assert.IsTrue(Arrest.Held); Assert.IsTrue(Scuffle.On); Assert.IsTrue(Work.On, "the ring"); Assert.AreEqual(0, taken);
        yield return Until(() => Now == Custody.Stage.Down, 4f, "down"); Assert.AreEqual(PersonAction.Fall, player.person.Action);
        yield return Until(() => force.Custody.Cuffed, 7f, "the handcuffs click"); Assert.IsFalse(Scuffle.On, "nothing helps any more"); Assert.Greater(Time.time - t, 5f, "never in a moment"); Assert.AreEqual(0, taken);
        yield return Until(() => taken == 1, 9f, "no car there: a few steps and it is over"); Assert.IsTrue(spoken.Exists(s => s.Contains("floor")), string.Join("|", spoken)); Assert.IsTrue(spoken.Exists(s => s.Contains("cuffs")), string.Join("|", spoken));
        Assert.AreEqual(Custody.Stage.Done, Now);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator HeTearsHimselfFree()
    {
        yield return Town(); var o = Send(4f); yield return Until(() => Now == Custody.Stage.Hold, 5f, "held");
        yield return Taps(6f, 6f, () => !force.Custody.On); Assert.IsFalse(force.Custody.On, "free"); Assert.IsFalse(Arrest.Held); Assert.IsTrue(o.IsDown, "he lies"); Assert.AreEqual(PlayerOnFoot.State.Walking, player.Now); Assert.AreEqual(0, taken);
        yield return Wait(1f); Assert.IsFalse(force.Custody.On, "and has a moment to run"); yield return Until(() => !o.IsDown, 6f, "he gets up again"); yield return Until(() => force.Custody.On, 9f, "and tries it again");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator EvenLyingHeHasALastChance()
    {
        yield return Town(); var o = Send(4f); yield return Until(() => Now == Custody.Stage.Cuff, 9f, "he lies");
        yield return Taps(8f, 4f, () => Now != Custody.Stage.Cuff); Assert.AreEqual(Custody.Stage.Rolls, Now, "he throws him off"); Assert.IsTrue(o.IsDown);
        yield return Until(() => !force.Custody.On, 4f, "he is up again"); Assert.AreEqual(PlayerOnFoot.State.Walking, player.Now); Assert.AreEqual(0, taken);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator BelowThreeStarsNobodyShoots()
    {
        yield return Town(); var gun = Pistol(); player.BeginOnFoot(Place, 0f); var o = Send(18f, gun, 2); o.run = 0f; float whole = Health.Now; yield return Wait(6f);
        Assert.AreEqual(whole, Health.Now); Assert.IsFalse(o.Armed, "the gun stays where it is"); Wanted.Set(3); yield return Wait(1.5f); Assert.IsTrue(o.Armed, "now it is serious");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator BlowsBringHimDownAndHisGunCanBeTaken()
    {
        yield return Town(); var gun = Pistol(); Arsenal.Load(new[] { gun }); Arsenal.Confiscate(); var o = Send(1.9f, gun, 1); o.run = 0f; yield return Wait(0.7f); Assert.IsFalse(Loot.Near);
        int n = 0; while (!o.IsDown && n++ < 9) { o.TakeHit(new Shot { from = player.transform.position, point = o.transform.position + Vector3.up, dir = -player.transform.forward, damage = 30f, byPlayer = true, byHand = true }); yield return Wait(0.5f); }
        Assert.That(n, Is.InRange(3, 6), "some blows"); player.transform.position = o.transform.position + Vector3.right * 1f; yield return Until(() => Loot.Near, 1f, "the button");
        Assert.IsFalse(Arsenal.Owns(gun)); Loot.Take(); Assert.IsTrue(Arsenal.Owns(gun)); Assert.IsNull(o.Loot); yield return null; yield return null; Assert.IsFalse(Loot.Near, "once"); Assert.Contains("Qurol sizda", said);
        Wanted.Set(0); yield return Until(() => !o.IsDown, 14f, "he comes round"); Assert.IsFalse(o.Armed);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator PulledOutOfHisCar()
    {
        yield return Town(); var c = BoxCar.Make(catalog[0]); c.Teleport(Place + Vector3.up * 0.05f, Quaternion.identity); player.BeginInCar(c); yield return Wait(0.5f); var o = Send(7f);
        yield return Until(() => Now == Custody.Stage.Seat, 9f, "at his door"); yield return Until(() => Scuffle.On, 4f, "he tears at him"); Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now);
        yield return Until(() => Now == Custody.Stage.Down, 8f, "out of the car and down"); Assert.AreNotEqual(PlayerOnFoot.State.Driving, player.Now); yield return Until(() => force.Custody.Cuffed, 7f, "handcuffed"); yield return Until(() => taken == 1, 9f, "over");
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator AtTheWheelHeCanHoldOnOrDriveOff()
    {
        yield return Town(); var c = BoxCar.Make(catalog[0]); c.Teleport(Place + Vector3.up * 0.05f, Quaternion.identity); player.BeginInCar(c); yield return Wait(0.5f); var o = Send(7f);
        yield return Until(() => Scuffle.On, 12f, "he tears at him"); yield return Taps(7f, 6f, () => !force.Custody.On); Assert.IsFalse(force.Custody.On); Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now); Assert.IsTrue(o.IsDown);
        yield return Until(() => Scuffle.On, 25f, "again"); GameInput.Touch.throttle = 1f; yield return Until(() => !force.Custody.On, 4f, "gas is an answer too"); GameInput.Touch.throttle = 0f; Assert.AreEqual(PlayerOnFoot.State.Driving, player.Now); Assert.IsFalse(Arrest.Held);
    }

    [UnityTest, Timeout(90000)]
    public IEnumerator IntoTheBackOfThePoliceCar()
    {
        yield return Town(true); var car = force.Park(Place + new Vector3(6f, 0.05f, 9f), Vector3.forward); yield return Wait(0.5f); var o = Send(4f); o.home = car; var at = car.transform.position;
        yield return Until(() => Now == Custody.Stage.Lead, 14f, "on the way to the car"); Assert.AreSame(car, force.Custody.Car); yield return Until(() => Now == Custody.Stage.Door, 20f, "there"); Assert.AreEqual(0, taken);
        yield return Until(() => Now == Custody.Stage.Shut, 7f, "he sits"); yield return null; Vector3 seat = car.transform.TransformPoint(car.car.Rig.backSeat); Assert.Less((player.transform.position + Vector3.up * 0.46f - seat).magnitude, 0.25f);
        yield return Until(() => Now == Custody.Stage.Away, 9f, "the officer drives"); yield return Until(() => taken == 1, 6f, "and the picture goes black"); Assert.Greater((car.transform.position - at).magnitude, 1.5f, "it drives"); Assert.AreSame(car.transform, Arrest.Seen);
        force.Custody.End(); Assert.IsFalse(Arrest.Held); Assert.IsFalse(car.carries);
    }

    [UnityTest, Timeout(60000)]
    public IEnumerator InAHurryItCanBeSkipped()
    {
        yield return Town(); Send(4f); yield return Until(() => force.Custody.Cuffed, 14f, "handcuffed"); force.Custody.Hurry(); Assert.AreEqual(1, taken); yield return Wait(1f); Assert.AreEqual(1, taken);
    }

    static WeaponSpec Pistol() { var w = ScriptableObject.CreateInstance<WeaponSpec>(); w.name = w.id = "test_pistol"; w.magazine = 9; w.reload = 1.5f; w.damage = 10f; return w; }
}
