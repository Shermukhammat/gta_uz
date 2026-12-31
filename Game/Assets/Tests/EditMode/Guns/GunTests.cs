using System;
using System.Globalization;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// Bullets, spread, damage, walls and the hands on the gun, without a scene.
public class GunTests
{
    static readonly string[] Guns = { "pistol", "smg", "shotgun", "rifle" };
    static string F(float v, string f = "F3") => v.ToString(f, CultureInfo.InvariantCulture);

    [Test]
    public void DamageFallsToFortyPercent([ValueSource(nameof(Guns))] string id)
    {
        var w = GunStand.Gun(id);
        Assert.AreEqual(w.damage, Ballistics.Damage(w, 0f), 0.01f);
        Assert.AreEqual(w.damage * 0.7f, Ballistics.Damage(w, w.range * 0.5f), 0.01f);
        Assert.AreEqual(w.damage * 0.4f, Ballistics.Damage(w, w.range), 0.01f);
        Assert.AreEqual(0f, Ballistics.Damage(w, w.range + 0.1f));
    }

    [Test]
    public void SpreadStaysInTheConeAndIsEven([Values(0.4f, 1.2f, 4f)] float degrees)
    {
        UnityEngine.Random.InitState(5);
        Vector3 dir = new Vector3(0.3f, 0.2f, 1f).normalized, sum = Vector3.zero; float most = 0f; int inner = 0; const int n = 4000;
        for (int i = 0; i < n; i++)
        {
            Vector3 d = Ballistics.Scatter(dir, degrees); float a = Vector3.Angle(dir, d);
            most = Mathf.Max(most, a); sum += d; if (a < degrees * 0.5f) inner++;
        }
        Assert.LessOrEqual(most, degrees * 1.01f + 0.03f); Assert.Greater(most, degrees * 0.95f);
        Assert.Less(Vector3.Angle(dir, sum), degrees * 0.05f + 0.02f, "not in the middle");
        Assert.AreEqual(0.25f, inner / (float)n, 0.03f, "a quarter of the bullets in the inner half");
    }

    [Test]
    public void RaisesThenShootsAtItsOwnPace([ValueSource(nameof(Guns))] string id)
    {
        using (var s = new GunStand())
        {
            var w = GunStand.Gun(id); var man = s.Dummy(new Vector3(0f, 0f, 9f));
            Assert.IsNull(s.hold.Muzzle, "empty hands");
            s.hold.Take(w); Assert.IsTrue(s.hold.Busy, "drawing the gun takes a moment"); Assert.IsFalse(s.hold.Shoot(s.person.gameObject, false));
            s.Run(0.6f); Assert.IsFalse(s.hold.Busy); Assert.IsNotNull(s.hold.Muzzle); Assert.IsFalse(s.hold.Shoot(s.person.gameObject, false), "the gun is still down");
            s.Aim(w, new Vector3(0f, 1.2f, 9f));
            int shots = 0; for (float t = 0f; t < 3f; t += GunStand.Dt) { if (s.hold.Shoot(s.person.gameObject, false)) shots++; s.Step(GunStand.Dt); }
            Assert.AreEqual(3f * w.perSecond, shots, 1.2f + w.perSecond * 0.12f, "shots in 3 seconds");
            Assert.Greater(man.hits, shots * w.pellets * 0.5f);                  // the pellets of the shotgun are spread by chance
            Assert.AreEqual(Ballistics.Damage(w, man.last.point.z - s.hold.Muzzle.position.z), man.last.damage, w.damage * 0.03f);
            Assert.AreSame(s.person.gameObject, man.last.shooter); Assert.IsFalse(man.last.byPlayer);
        }
    }

    [Test]
    public void AWallInFrontOfTheGunStopsTheBullet([ValueSource(nameof(Guns))] string id)
    {
        using (var s = new GunStand())
        {
            var w = GunStand.Gun(id); var man = s.Dummy(new Vector3(0f, 0f, 6f));
            var wall = s.Wall(new Vector3(0f, 1f, 3f), new Vector3(4f, 3f, 0.2f));
            s.Aim(w, new Vector3(0f, 1.2f, 6f));
            Assert.IsTrue(s.hold.Shoot(s.person.gameObject, true)); Assert.AreEqual(0, man.hits, "through a wall");
            // So close that the barrel would stick through it.
            wall.transform.position = new Vector3(0f, 1f, 0.42f); wall.GetComponent<BoxCollider>().size = new Vector3(4f, 3f, 0.04f); Physics.SyncTransforms(); s.Run(1f);
            Assert.IsTrue(s.hold.Shoot(s.person.gameObject, true)); Assert.AreEqual(0, man.hits, "the muzzle was behind the wall");
            UnityEngine.Object.DestroyImmediate(wall); s.Run(1f);
            Assert.IsTrue(s.hold.Shoot(s.person.gameObject, true)); Assert.Greater(man.hits, 0);
        }
    }

    [Test]
    public void ChildrenAreNeverHurt()
    {
        using (var s = new GunStand())
        {
            var w = GunStand.Gun("rifle"); var kid = s.Dummy(new Vector3(0f, 0f, 4f)); kid.gameObject.AddComponent<Person>().child = true; var man = s.Dummy(new Vector3(0f, 0f, 8f));
            for (int i = 0; i < 20; i++) Bullets.Fire(new Vector3(0f, 1.2f, 0.5f), Vector3.forward, w, null, true);
            Assert.AreEqual(0, kid.hits); Assert.AreEqual(20, man.hits, "the bullets pass");
        }
    }

    /// Both palms on the gun for all people, up and down, and the barrel on the target.
    [Test]
    public void HandsStayOnTheGun([ValueSource(nameof(Guns))] string id)
    {
        float worstR = 0f, worstL = 0f, worstAim = 0f; string where = "";
        foreach (var who in new[] { "bolta", "aziza", "m_sport", "m_worker", "f_office" })          // everybody in the game who may hold one
            using (var s = new GunStand(who))
            {
                var w = GunStand.Gun(id);
                foreach (float up in new[] { 0f, 40f, -45f })
                    foreach (float yaw in new[] { 0f, 50f, -50f })
                    {
                        Vector3 dir = Quaternion.Euler(-up, yaw, 0f) * Vector3.forward, target = new Vector3(0f, 1.45f, 0f) + dir * 12f;
                        s.Aim(w, target);
                        var m = s.hold.Model; float size = s.person.scale;
                        float l = Vector3.Distance(GunBody.LeftPalm(s.person), m.leftHand.position), r = Vector3.Distance(GunBody.RightPalm(s.person), m.transform.position);
                        if (l > worstL) { worstL = l; where = $"{who} up {up} yaw {yaw}"; }
                        worstR = Mathf.Max(worstR, r / size); worstAim = Mathf.Max(worstAim, Vector3.Angle(m.transform.forward, target - m.muzzle.position));
                    }
            }
        Debug.Log($"[Guns] {id}: left palm off by {F(worstL)} m at most ({where}), right palm {F(worstR)} m from the grip, barrel {F(worstAim, "F1")} degrees off the target");
        Assert.Less(worstL, 0.012f, where); Assert.Less(worstR, 0.03f); Assert.Less(worstAim, 5f);
    }

    [Test]
    public void ShootingMakesNoGarbage([ValueSource(nameof(Guns))] string id)
    {
        using (var s = new GunStand())
        {
            var w = GunStand.Gun(id); s.Dummy(new Vector3(0f, 0f, 9f)); s.Aim(w, new Vector3(0f, 1.2f, 9f));
            s.hold.Shoot(s.person.gameObject, true); s.Run(1f);
            long before = GC.GetAllocatedBytesForCurrentThread(); int shots = 0;
            for (int i = 0; i < 100; i++) { if (s.hold.Shoot(s.person.gameObject, true)) shots++; s.hold.Step(GunStand.Dt); }
            long used = GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Greater(shots, 1); Assert.Less(used, 200, "bytes in 100 frames");
        }
    }
}
