using NUnit.Framework;
using UnityEngine;

/// The button "QO‘NISH": from wherever the plane is, it comes down on a runway and stops there.
public class LandingTests
{
    // The ends of the real runways (AirfieldBuilder, HangarBuilder).
    static readonly (string name, Vector3 a, Vector3 b, float half)[] Strips =
    {
        ("airport", new Vector3(-350f, 3f, -1320f), new Vector3(750f, 3f, -1320f), 22.5f),
        ("base", new Vector3(1420f, 5f, -390f), new Vector3(1420f, 5f, 710f), 22.5f),
        ("own", new Vector3(-1237f, 4f, 900f), new Vector3(-1237f, 4f, 0f), 15f)
    };
    static JetNumbers Plane(string id) => id == "liner" ? JetNumbers.Liner(5f) : id == "f35" ? new JetNumbers { stand = 1.94f, top = 195f, rollRate = 125f } : new JetNumbers { stand = 2.35f };

    class Run { public JetFlight f; public Landing l; public float time, far, down, low = 9999f, bank; public bool broken, onLine; }

    static Run Fly(string id, Vector3 from, float heading, float speed, (string name, Vector3 a, Vector3 b, float half) strip, float most = 260f)
    {
        var f = new JetFlight(Plane(id)); f.Place(from, heading); f.grounded = false; f.gearDown = false; f.velocity = f.Forward * speed;
        bool back = Landing.Way(f, strip.b, strip.a) < Landing.Way(f, strip.a, strip.b);
        var r = new Run { f = f, l = back ? new Landing(f, strip.b, strip.a) : new Landing(f, strip.a, strip.b) };
        const float Dt = 0.02f; float ground = strip.a.y;
        while (r.time < most && r.l.Now != Landing.Phase.Done)
        {
            var i = r.l.Step(f); f.gearDown = r.l.Wheels;
            float was = f.velocity.y; bool air = !f.grounded;
            if (!f.Step(Dt, i, ground)) { r.broken = true; break; }
            if (air && f.grounded) { r.down = -was; r.bank = Mathf.Abs(f.bank); }
            r.time += Dt; r.far = Mathf.Max(r.far, new Vector2(f.position.x, f.position.z).magnitude);
            if (r.l.Now == Landing.Phase.Toward) r.low = Mathf.Min(r.low, f.HeightOver(ground));
        }
        return r;
    }

    static void Check(string what, Run r, (string name, Vector3 a, Vector3 b, float half) s)
    {
        Assert.IsFalse(r.broken, what + ": broken at " + r.f.position);
        Assert.AreEqual(Landing.Phase.Done, r.l.Now, what + ": after " + r.time + " s still " + r.l.Now + " at " + r.f.position);
        Vector3 d = (s.b - s.a).normalized; float along = Vector3.Dot(r.f.position - s.a, d), off = Vector3.Cross(d, r.f.position - s.a).y, len = Vector3.Distance(s.a, s.b);
        Assert.Less(Mathf.Abs(off), s.half * 0.5f, what + ": beside the middle");
        Assert.Greater(along, 15f, what + ": before the runway"); Assert.Less(along, len - 15f, what + ": over the end");
        Assert.Less(r.down, 4.5f, what + ": hard, m/s down"); Assert.Less(r.bank, 9f, what + ": leaning");
    }

    [TestCase("f35", "airport")] [TestCase("f35", "base")] [TestCase("f35", "own")]
    [TestCase("su57", "airport")] [TestCase("su57", "base")] [TestCase("su57", "own")]
    [TestCase("liner", "airport")] [TestCase("liner", "base")] [TestCase("liner", "own")]
    public void FromEverywhere(string id, string strip)
    {
        var s = System.Array.Find(Strips, x => x.name == strip); float worst = 0f, far = 0f; string slowest = ""; int n = 0, again = 0;
        foreach (float x in new[] { -1700f, -600f, 650f, 1750f })
            foreach (float z in new[] { -1350f, -450f, 500f, 1350f })
                for (int k = 0; k < 4; k++)
                {
                    float high = new[] { 60f, 180f, 420f, 1200f }[(n + k) % 4], speed = (n + k) % 3 == 0 ? Plane(id).top * 0.95f : Plane(id).liftOff * 1.3f; n++;
                    string what = $"{id} to {strip} from ({x}, {high}, {z}) heading {k * 90}";
                    var r = Fly(id, new Vector3(x, high, z), k * 90f, speed, s);
                    Check(what, r, s);
                    again += r.l.Rounds; if (r.l.Rounds == 0) Assert.Greater(r.low, 24f, what + ": low over the city");
                    far = Mathf.Max(far, r.far); if (r.time > worst) { worst = r.time; slowest = what; }
                }
        System.Console.WriteLine($"{id} {strip}: {n} landings, slowest {worst:F0} s ({slowest}), furthest {far:F0} m from the middle of the city, {again} tried again");
        Assert.Less(worst, id == "liner" ? 210f : 110f, slowest); Assert.Less(far, id == "liner" ? 3700f : 2950f); Assert.Less(again, 4);
    }

    /// He is on the line already, perhaps a little beside it and much too high: straight down, without a round over the city.
    [TestCase("f35")] [TestCase("su57")] [TestCase("liner")]
    public void StraightInFromTheLine(string id)
    {
        foreach (var s in Strips)
            foreach (float back in new[] { 1500f, 1900f, 2600f })
                foreach (float high in new[] { 70f, 140f, 230f })
                    foreach (float off in new[] { -60f, 0f, 90f })
                        foreach (float turn in new[] { -12f, 0f, 8f })
                        {
                            Vector3 d = (s.b - s.a).normalized, r = Vector3.Cross(Vector3.up, d);
                            var o = Fly(id, s.a - d * back + r * off + Vector3.up * high, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg + turn, Plane(id).liftOff * 1.45f, s);
                            string what = $"{id} to {s.name}, {back} m before it, {high} m high, {off} m beside, turned by {turn}";
                            Check(what, o, s); Assert.AreEqual(0, o.l.Rounds, what + ": tried again"); Assert.Less(o.time, back / 55f + 35f, what + ": took a detour");
                        }
    }

    [Test] public void ComesDownTheLineAndFlattensOut()
    {
        var f = new JetFlight(Plane("liner")); f.Place(Vector3.zero, 0f);
        var l = new Landing(f, Strips[0].a, Strips[0].b); float was = l.Path(l.gate);
        Assert.Greater(was, 60f); Assert.Less(was, 130f);
        for (float s = l.gate - 10f; s >= 0f; s -= 10f) { float h = l.Path(s); Assert.Less(h, was + 1e-3f); Assert.Less(was - h, 1.05f); was = h; }
        Assert.AreEqual(0f, l.Path(0f), 1e-3f); Assert.Less(l.Path(50f), 2.5f);
    }

    [Test] public void TakesTheNearerEnd()
    {
        var s = Strips[0]; var f = new JetFlight(Plane("f35")); f.Place(new Vector3(-2400f, 200f, -1300f), 90f);
        Assert.Less(Landing.Way(f, s.a, s.b), Landing.Way(f, s.b, s.a));
        f.Place(new Vector3(2400f, 200f, -1300f), 270f);
        Assert.Less(Landing.Way(f, s.b, s.a), Landing.Way(f, s.a, s.b));
    }
}
