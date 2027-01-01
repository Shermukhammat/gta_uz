using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// Fingers on the big map, and how its marks make room for each other.
public class MapTests
{
    class Hand
    {
        public readonly MapTouch map = new MapTouch(); public Vector2 moved, tapped, twice, around; public float zoomed = 1f; public int taps, doubles;
        public Hand(bool mark = false)
        {
            map.Moved = d => moved += d; map.Zoomed = (f, at) => { zoomed *= f; around = at; }; map.Tapped = p => { taps++; tapped = p; }; map.Twice = p => { doubles++; twice = p; }; map.OnMark = p => mark;
        }
        public void Press(float x, float y, float rolls, float now, float held = 0.08f, int id = 0)
        {
            map.Down(id, new Vector2(x, y), now); for (int i = 1; i <= 4; i++) map.Drag(id, new Vector2(x + rolls * i / 4f, y)); map.Up(id, now + held);
        }
    }

    /// A thumb on a phone rolls a little while it presses. That is still a tap, and the map stays where it is.
    [Test]
    public void AThumbThatRollsALittleTaps()
    {
        var h = new Hand(true); h.Press(500f, 300f, 26f, 1f);
        Assert.AreEqual(1, h.taps); Assert.AreEqual(new Vector2(500f, 300f), h.tapped); Assert.AreEqual(Vector2.zero, h.moved);
        h.Press(500f, 300f, 10f, 3f, 0.9f); Assert.AreEqual(2, h.taps, "a slow press is one too");
    }

    [Test]
    public void APullMovesTheMap()
    {
        var h = new Hand(true); h.Press(500f, 300f, 160f, 1f, 0.3f); h.map.Step(1.6f, 0.02f);
        Assert.AreEqual(0, h.taps); Assert.GreaterOrEqual(h.moved.x, 120f); Assert.AreEqual(0f, h.moved.y, 1e-3f);
    }

    [Test]
    public void TwoFingersPinchAndDoNotTap()
    {
        var h = new Hand(true); h.map.Down(0, new Vector2(400f, 500f), 1f); h.map.Down(1, new Vector2(600f, 500f), 1.05f);
        for (int i = 1; i <= 10; i++) { h.map.Drag(0, new Vector2(400f - 10f * i, 500f)); h.map.Drag(1, new Vector2(600f + 10f * i, 500f)); }
        h.map.Up(1, 1.4f); h.map.Up(0, 1.45f); h.map.Step(2f, 0.02f);
        Assert.AreEqual(2f, h.zoomed, 0.03f, "twice as far apart = twice as large"); Assert.AreEqual(500f, h.around.x, 11f); Assert.AreEqual(0, h.taps); Assert.Less(h.moved.magnitude, 1f);
    }

    /// Beside the marks the first tap waits for a second one: two quick taps make the map larger and choose nothing.
    [Test]
    public void TwoQuickTapsMakeItLarger()
    {
        var h = new Hand(); h.Press(700f, 400f, 4f, 1f); Assert.AreEqual(0, h.taps, "it waits"); h.Press(712f, 396f, 4f, 1.2f); h.map.Step(2f, 0.02f);
        Assert.AreEqual(1, h.doubles); Assert.AreEqual(0, h.taps);
        h.Press(700f, 400f, 4f, 5f); h.map.Step(5.2f, 0.02f); Assert.AreEqual(0, h.taps); h.map.Step(5.45f, 0.02f); Assert.AreEqual(1, h.taps, "nothing came after it"); Assert.AreEqual(1, h.doubles);
    }

    [Test]
    public void AMarkAnswersAtOnce() { var h = new Hand(true); h.Press(700f, 400f, 4f, 1f); Assert.AreEqual(1, h.taps); }

    /// The map was closed with a finger on it: that finger must not count the next time.
    [Test]
    public void AFingerThatIsLostDoesNotStay()
    {
        var h = new Hand(true); h.map.Down(3, new Vector2(100f, 100f), 1f); h.map.Clear();
        h.Press(500f, 300f, 200f, 4f); Assert.AreEqual(1f, h.zoomed); Assert.Greater(h.moved.x, 150f);
    }

    /// After a quick pull the map glides on and comes to rest.
    [Test]
    public void AQuickPullGlidesOn()
    {
        var h = new Hand(true); h.map.Down(0, Vector2.zero, 1f); float t = 1f;
        for (int i = 1; i <= 6; i++) { t += 0.02f; h.map.Step(t, 0.02f); h.map.Drag(0, new Vector2(30f * i, 0f)); }
        h.map.Up(0, t); float at = h.moved.x; for (int i = 0; i < 15; i++) { t += 0.02f; h.map.Step(t, 0.02f); }
        Assert.Greater(h.moved.x, at + 60f); for (int i = 0; i < 100; i++) { t += 0.02f; h.map.Step(t, 0.02f); }
        at = h.moved.x; h.map.Step(t + 0.02f, 0.02f); Assert.AreEqual(at, h.moved.x, 0.01f); Assert.Less(at, 600f);
    }

    // ------------------------------------------------------------------ marks
    static MapMarks.Mark M(float x, float y, int rank, float name = 120f) => new MapMarks.Mark { at = new Vector2(x, y), rank = rank, name = name };

    [Test]
    public void TheMoreImportantMarkStaysTheOtherOneBecomesADot()
    {
        var m = new List<MapMarks.Mark> { M(0f, 0f, 5), M(30f, 0f, 1), M(300f, 0f, 5) };
        MapMarks.Arrange(m, 1f);
        Assert.IsFalse(m[0].large); Assert.IsTrue(m[1].large); Assert.IsTrue(m[2].large, "it has room");
        MapMarks.Arrange(m, 4f); Assert.IsTrue(m[0].large, "closer up there is room for both");
    }

    [Test]
    public void NamesKeepClearOfMarksAndOfEachOther()
    {
        var r = new System.Random(4); var m = new List<MapMarks.Mark>(); for (int i = 0; i < 90; i++) m.Add(M((float)r.NextDouble() * 1800f, (float)r.NextDouble() * 1000f, i % 9, 80f + 15f * (i % 12)));
        MapMarks.Arrange(m, 1f); int names = 0, large = 0;
        for (int i = 0; i < m.Count; i++)
        {
            if (m[i].large) large++; if (!m[i].named) continue; names++; Assert.IsTrue(m[i].large, "a dot has no name"); var a = MapMarks.NameOf(m[i], 1f);
            for (int k = 0; k < m.Count; k++)
            {
                if (k == i) continue;
                if (m[k].named) Assert.IsFalse(a.Overlaps(MapMarks.NameOf(m[k], 1f)), "two names lie on each other");
                if (m[k].large) Assert.IsFalse(a.Overlaps(MapMarks.DiscOf(m[k], 1f)), "a mark covers a name");
            }
        }
        Assert.Greater(large, 45); Assert.Greater(names, 20);
    }

    /// A finger needs about a centimetre: the nearest mark within that reach is meant, a dot as well.
    [Test]
    public void AFingerFindsTheNearestMark()
    {
        var m = new List<MapMarks.Mark> { M(0f, 0f, 1), M(100f, 0f, 2), M(140f, 0f, 1) };
        Assert.AreEqual(0, MapMarks.Hit(m, new Vector2(-50f, 20f), 1f)); Assert.AreEqual(1, MapMarks.Hit(m, new Vector2(110f, 30f), 1f)); Assert.AreEqual(-1, MapMarks.Hit(m, new Vector2(0f, 120f), 1f));
        Assert.AreEqual(0, MapMarks.Hit(m, new Vector2(20f, 0f), 2f), "40 points from it at this size");
    }

    // ------------------------------------------------------------------ what the view may show
    static readonly Rect town = Rect.MinMaxRect(-1300f, -1460f, 1560f, 1024f); static readonly Vector2 view = new Vector2(1716f, 1080f), centre = new Vector2(0f, 46f);

    [Test]
    public void LittleEmptyLandIsSeenAroundTheCity([Values(0.62f, 1.3f, 2.4f)] float zoom, [Values(-1100f, 200f, 1180f)] float x, [Values(-1080f, 0f, 900f)] float y)
    {
        Vector2 m = MapPage.Within(new Vector2(x, y), view, zoom, town, centre);
        float left = m.x + (-view.x * 0.5f - centre.x) / zoom, right = m.x + (view.x * 0.5f - centre.x) / zoom, top = m.y + (view.y * 0.5f - centre.y) / zoom, low = m.y + (-view.y * 0.5f - centre.y) / zoom;
        Assert.GreaterOrEqual(left, town.xMin - 61f / zoom); Assert.LessOrEqual(right, town.xMax + 61f / zoom);
        Assert.LessOrEqual(top, town.yMax + 61f / zoom); Assert.GreaterOrEqual(low, town.yMin - 201f / zoom);
        // and the place itself is still seen, not under the card
        Assert.That(x, Is.InRange(left, right)); Assert.That(y, Is.InRange(low + 180f / zoom, top));
    }

    [Test]
    public void ASmallMapStandsInTheMiddle()
    {
        Vector2 m = MapPage.Within(new Vector2(-1100f, 450f), new Vector2(1716f, 1080f), 0.3f, town, centre);
        Assert.AreEqual(town.center.x, m.x, 1f);
    }
}
