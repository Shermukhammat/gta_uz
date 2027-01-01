using UnityEngine;

/// When a lamp of a car breaks. Each corner goes out alone: front left, front right, rear left, rear right. Plain numbers, no scene.
/// Places are in the space of the car, "lost" is the speed a crash takes from it, m/s, as in PieceRules.
public static class LampRules
{
    const float WideNeeds = 5f, SharpNeeds = 3f;         // m/s: a flat hit is soft for the glass, a pole or a corner goes right into it
    const float WideReach = 0.6f, SharpReach = 0.15f;    // m beside the hit that get its full strength; one metre further nothing is left
    static readonly Vector3 Glass = new Vector3(0.30f, 0.17f, 0.50f);      // half size of a lamp for a bullet; long, because bullets stop at the simple boxes of the car

    /// Which of the four the lamp belongs to.
    public static int Corner(Vector3 lamp) => (lamp.z > 0f ? 0 : 2) + (lamp.x > 0f ? 1 : 0);

    /// Does a crash at this place break the lamp?
    public static bool Breaks(Vector3 lamp, Vector3 at, float lost, PieceRules.Edge edge)
    {
        bool wide = edge == PieceRules.Edge.Wide;
        float away = new Vector2(lamp.x - at.x, lamp.z - at.z).magnitude - (wide ? WideReach : SharpReach);
        return lost * Mathf.Clamp01(1f - Mathf.Max(0f, away)) >= (wide ? WideNeeds : SharpNeeds);
    }

    /// Does a bullet, a fist or a foot hit the glass? wide = m that the blow is wider than a bullet.
    public static bool Struck(Vector3 lamp, Vector3 at, float wide = 0f)
    {
        Vector3 d = at - lamp;
        d = new Vector3(d.x / (Glass.x + wide), d.y / (Glass.y + wide), d.z / (Glass.z + wide));
        return d.sqrMagnitude < 1f;
    }
}
