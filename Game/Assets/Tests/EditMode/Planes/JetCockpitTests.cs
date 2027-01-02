using System.Linq;
using NUnit.Framework;
using UnityEngine;

/// The inside of the fighters: where things are, how stick and lever move, what the screens draw.
public class JetCockpitTests
{
    static readonly string[] Ids = { "j10", "su57", "f22", "f35" };

    [Test]
    public void EverythingIsWithinReachAndInSight([ValueSource(nameof(Ids))] string id)
    {
        var i = PlaneInfo.Read(id); var c = i.cockpit; Assert.IsTrue(c.There); Vector3 hips = i.roof.seat, right = hips + new Vector3(0.19f, 0.41f, -0.12f), left = hips + new Vector3(-0.19f, 0.41f, -0.12f);
        foreach (float roll in new[] { -1f, 0f, 1f }) foreach (float pull in new[] { -1f, 0f, 1f })
        { Vector3 h = c.stick + JetCockpit.Lean(roll, pull, c.middle) * c.stickHold; Assert.Less(Vector3.Distance(h, right), 0.62f, $"stick {roll} {pull}"); Assert.Greater(Vector3.Distance(h, right), 0.2f); }
        foreach (float gas in new[] { JetCockpit.Shut, JetCockpit.Full + JetCockpit.Fire }) { Vector3 h = c.lever + c.leverHold + Vector3.forward * gas; Assert.Less(Vector3.Distance(h, left), 0.64f, $"lever {gas}"); Assert.Less(h.x, 0f); }
        Assert.Less(Vector3.Distance(i.ladder.stick, c.stick + c.stickHold), 0.01f); Assert.Less(Vector3.Distance(i.ladder.lever, c.lever + c.leverHold + Vector3.forward * JetCockpit.Shut), 0.01f);
        Assert.AreEqual(1, c.screens.Count(s => s.kind == "hud")); Assert.GreaterOrEqual(c.screens.Length, 3);
        foreach (var s in c.screens)
        {
            Vector3 middle = s.at + (s.right + s.up) * 0.5f - c.eye; Assert.Greater(middle.z, 0.3f, s.kind); Assert.Less(Vector3.Dot(s.right, s.up), 1e-3f); Assert.Greater(s.right.x, 0f);
            Assert.Less(Vector3.Dot(Vector3.Cross(s.right, s.up).normalized, middle.normalized), -0.5f + 1.5f); Assert.Less(Vector3.Angle(middle, Vector3.forward), 62f, s.kind + " is in sight");
        }
    }

    [Test]
    public void TheStickFollowsAndTheLeverGoesForwardWithTheGas()
    {
        Vector3 up = Vector3.up; Assert.Greater((JetCockpit.Lean(1f, 0f, true) * up).x, 0.1f, "to the right"); Assert.Less((JetCockpit.Lean(0f, 1f, true) * up).z, -0.1f, "pulled to him"); Assert.Less((JetCockpit.Lean(1f, 0f, false) * up).x, (JetCockpit.Lean(1f, 0f, true) * up).x);
        Assert.AreEqual(JetCockpit.Shut, JetCockpit.Way(0f, 0f), 1e-5f); Assert.Greater(JetCockpit.Way(1f, 1f), JetCockpit.Way(1f, 0f));
    }

    static ScreenInk Page(float w, float h) { var k = new ScreenInk(); k.Clear(); k.Page(Vector3.zero, Vector3.right * w * 0.001f, Vector3.up * h * 0.001f); return k; }
    static void Inside(ScreenInk k, float w, float h, string what) { foreach (var p in k.Points) { Assert.That(p.x, Is.InRange(-0.0035f, w * 0.001f + 0.0035f), what); Assert.That(p.y, Is.InRange(-0.0035f, h * 0.001f + 0.0035f), what); } }

    [Test]
    public void NothingIsDrawnBesideThePage()
    {
        var k = Page(100f, 60f); var c = new Color32(255, 255, 255, 255); k.Box(-20f, -20f, 300f, 300f, c); Inside(k, 100f, 60f, "box"); k.Line(-50f, 30f, 150f, 30f, 1f, c); k.Line(0f, -50f, 100f, 500f, 1f, c); Inside(k, 100f, 60f, "line");
        for (int a = 0; a < 360; a += 15) { float s = Mathf.Sin(a * Mathf.Deg2Rad), q = Mathf.Cos(a * Mathf.Deg2Rad); k.Half(0f, 0f, 100f, 60f, 50f + a * 0.3f - 50f, 30f, s, q, c); } Inside(k, 100f, 60f, "half");
        int n = k.Quads; k.Line(-50f, -5f, 150f, -5f, 1f, c); Assert.AreEqual(n, k.Quads);
    }

    [Test]
    public void EverySignThatIsUsedExists() { foreach (char c in "0123456789.:/+%'-ABCDEFGHIJKLMNOPQRSTUVWXYZ") Assert.IsTrue(ScreenInk.Knows(c), c.ToString()); }

    [Test]
    public void AllPagesDrawInEveryAttitude([ValueSource(nameof(Ids))] string id)
    {
        var plan = PlaneInfo.Read(id).cockpit; var k = new ScreenInk(); int most = 0;
        for (int a = -180; a <= 180; a += 20) for (int p = -80; p <= 80; p += 20)
        {
            var q = Quaternion.Inverse(Quaternion.Euler(-p, 0f, -a));
            var f = new JetScreens.Facts { speed = 850f, height = 1200f, pitch = p, bank = a, heading = a + 180, load = 3.2f, power = 0.9f, burner = 1f, fuel = 0.3f, minutes = 5f, litres = 2400f, hull = 0.5f, burning = true, turnsWheels = true, ahead = q * Vector3.forward, sky = q * Vector3.up, goes = Vector3.forward, mark = new Vector3(900f, 0f, -700f), hour = 15.5f };
            JetScreens.Panel(k, plan, f); most = Mathf.Max(most, k.Quads); foreach (var v in k.Points) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z));
            k.Clear(); foreach (var s in plan.screens) if (s.kind == "hud") JetScreens.Glass(k, s, plan.eye, f); Assert.Greater(k.Quads, 8);
        }
        Assert.Less(most, 2600, "quads");
    }

    [Test]
    public void TheHorizonOnTheGlassLiesOnTheHorizon([ValueSource(nameof(Ids))] string id)
    {
        var plan = PlaneInfo.Read(id).cockpit; var s = plan.screens.First(x => x.kind == "hud"); Vector3 way = new Vector3(0.05f, -0.06f, 1f); Assert.IsTrue(JetScreens.Through(s, plan.eye, way, out float x0, out float y0));
        Vector3 at = s.at + s.right.normalized * x0 * 0.001f + s.up.normalized * y0 * 0.001f; Assert.Less(Vector3.Angle(at - plan.eye, way), 0.05f); Assert.IsFalse(JetScreens.Through(s, plan.eye, Vector3.back, out _, out _));
    }
}
