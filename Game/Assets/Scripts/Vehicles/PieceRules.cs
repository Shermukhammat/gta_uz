using UnityEngine;

public enum PieceState : byte { Fixed, Loose, Hanging, Off }

/// How much a part of the body takes before it rattles, hangs and falls, and how it swings. Plain numbers, no scene.
/// "lost" is the speed a crash takes from the car, m/s: about the whole speed at a wall, half of it at a standing car.
/// Values: /research/crash_damage.md of the project files.
public static class PieceRules
{
    public const float From = 3.5f;                  // a bump below this only leaves a dent
    public const float Reach = 0.9f;                 // m: how far from a part a hit still pulls at it
    const float Elsewhere = 0.35f;                   // the same for parts on another side than the one that was hit

    public struct Rule { public float loose, hangs, off, mass; }

    public static Rule Of(CarPart p)
    {
        switch (p)
        {
            case CarPart.BumperF: case CarPart.BumperR: return new Rule { loose = 4.5f, hangs = 7.5f, off = 11f, mass = 5f };
            case CarPart.Hood: return new Rule { loose = 6f, hangs = 11f, off = 18f, mass = 14f };
            case CarPart.Boot: return new Rule { loose = 6f, hangs = 11f, off = 18f, mass = 13f };
            case CarPart.DoorL: case CarPart.DoorR: return new Rule { loose = 8f, hangs = 12f, off = 18f, mass = 25f };
            case CarPart.MirrorL: case CarPart.MirrorR: return new Rule { loose = 99f, hangs = 99f, off = 4f, mass = 1f };
            case CarPart.WindF: return new Rule { loose = 99f, hangs = 99f, off = 18f, mass = 12f };
            default: return new Rule { loose = 99f, hangs = 99f, off = 5f, mass = 1f };      // side and rear windows burst
        }
    }

    public static PieceState State(CarPart p, float stress)
    {
        var r = Of(p);
        return stress >= r.off ? PieceState.Off : stress >= r.hangs ? PieceState.Hanging : stress >= r.loose ? PieceState.Loose : PieceState.Fixed;
    }

    /// Is the part on the side that was hit? into = direction of the push in the space of the car.
    public static bool Faces(CarPart p, Vector3 into)
    {
        bool front = into.z < -0.6f, rear = into.z > 0.6f, left = into.x > 0.6f, right = into.x < -0.6f, top = into.y < -0.7f;
        switch (p)
        {
            case CarPart.BumperF: case CarPart.Hood: return front;
            case CarPart.BumperR: case CarPart.Boot: case CarPart.WindB: return rear;
            case CarPart.WindF: return front || top;
            case CarPart.DoorL: case CarPart.WindL: return left;
            case CarPart.DoorR: case CarPart.WindR: case CarPart.WindDR: return right;
            case CarPart.MirrorL: return left || front;
            case CarPart.MirrorR: return right || front;
            default: return false;
        }
    }

    /// Where a hit counts for this part. The nose of a tall car is hit from the bumper up to the edge of its bonnet, and the middle of that is far below it:
    /// for the bonnet no hit into the nose lies deeper than this.
    public const float UnderTheBonnet = 0.25f;
    public static Vector3 At(CarPart p, Bounds box, Vector3 at) { if (p == CarPart.Hood) at.y = Mathf.Max(at.y, box.min.y - UnderTheBonnet); return at; }

    /// How much one hit adds. before, lost: hardest hit of this crash until now and with this one, so that many contacts
    /// of one crash count like one. distance: from the hit to the box of the part.
    public static float Stress(float before, float lost, float distance, bool faces)
        => Mathf.Max(0f, Mathf.Max(0f, lost - From) - Mathf.Max(0f, before - From)) * Mathf.Clamp01(1f - distance / Reach) * (faces ? 1f : Elsewhere);

    /// What a part has taken after one more crash. had = before it, now = what this crash alone did.
    /// Small knocks do not wear it down for ever: the same knock again and again ends at two to three times its own strength.
    public static float Worn(float had, float now) => now < had * 0.4f ? had : Mathf.Max(had, now) + 0.35f * Mathf.Min(had, now);

    // ------------------------------------------------------------------ how it swings
    /// Most degrees it opens. A bumper ends where its low corner touches the road.
    public static float Widest(CarPart p) => p == CarPart.Hood ? 78f : p == CarPart.Boot ? 80f : p == CarPart.DoorL || p == CarPart.DoorR ? 68f : p == CarPart.WindL ? 66f : 9f;
    /// Degrees it is opened by hand: a bonnet stands on its rod, a boot and a door go as far as they can.
    public static float ByHand(CarPart p, float widest) => p == CarPart.Hood ? Mathf.Min(52f, widest) : widest;
    /// Degrees it stands open when the lock is bent but still holds.
    public static float Ajar(CarPart p) => p == CarPart.Hood ? 3.2f : p == CarPart.Boot ? 4f : p == CarPart.DoorL || p == CarPart.DoorR ? 2.2f : 2.6f;

    /// Does the lid at the back turn around upright hinges, like the back door of an old cross-country car?
    public static bool Sideways(Vector3 axis) => Mathf.Abs(axis.y) > 0.5f;
    /// The sign of its angle, so that it opens away from the car. hinge, center: of the door, in the space of the car.
    public static float SideTurn(Vector3 hinge, Vector3 center) => hinge.x < center.x ? 1f : -1f;
    /// What such a door feels, turned so that Swing can move it as if it were the driver's door.
    public static Vector3 LikeADoor(Vector3 felt, float turn) => new Vector3(felt.z, felt.y, -felt.x * turn);

    const float WindHood = 0.027f, WindDoor = 0.012f, BootSpring = 7f;
    /// A torn off lock lets the bonnet go up at this speed, a hanging bumper is torn off, m/s.
    public const float HoodFlies = 75f / 3.6f, BumperFlies = 60f / 3.6f;

    /// One step of the swing. felt = gravity minus the acceleration of the car, in the space of the car. forward = its speed, m/s.
    /// lay = degrees the closed part points up from its hinge (a tailgate hangs down: -80). noise = -1..1, the wind is never even.
    /// angle, speed in degrees; returns true when it bangs against its stop.
    public static bool Swing(CarPart p, bool hangs, float length, float lay, Vector3 felt, float forward, float noise, float widest, float dt, ref float angle, ref float speed)
    {
        float a = (angle + lay) * Mathf.Deg2Rad, sin = Mathf.Sin(a), cos = Mathf.Cos(a), k = 1.5f / Mathf.Max(0.3f, length), wind = forward * Mathf.Abs(forward), acc;
        switch (p)
        {
            case CarPart.Hood: acc = k * (felt.y * cos - felt.z * sin) + k * WindHood * wind * cos * (0.85f + 0.5f * noise); break;
            case CarPart.Boot: acc = k * (felt.y * cos + felt.z * sin) + k * BootSpring + k * 0.006f * wind * sin * (1f + noise); break;
            case CarPart.DoorL: acc = k * (-felt.x * cos + felt.z * sin) - k * WindDoor * wind * sin * (1f + 0.6f * noise); break;
            case CarPart.DoorR: acc = k * (felt.x * cos + felt.z * sin) - k * WindDoor * wind * sin * (1f + 0.6f * noise); break;
            default: acc = k * -felt.y * cos + k * 0.02f * Mathf.Abs(wind) * noise; break;      // the free end of a bumper falls
        }
        acc *= Mathf.Rad2Deg;
        if (hangs) acc -= speed * (p == CarPart.Boot ? 2.2f : 1.1f);
        else acc = acc * 0.10f - 420f * (angle - Ajar(p)) - 7f * speed;                          // the bent lock holds it like a stiff spring
        speed = Mathf.Clamp(speed + acc * dt, -900f, 900f); angle += speed * dt;
        if (angle < 0f) { angle = 0f; bool bang = speed < -60f; speed = -0.28f * speed; if (speed < 12f) speed = 0f; return bang; }
        if (angle > widest) { angle = widest; bool bang = speed > 90f; speed = -0.3f * speed; if (speed > -12f) speed = 0f; return bang; }
        return false;
    }

    // ------------------------------------------------------------------ dents
    public enum Edge { Wide, Corner, Pole }

    /// The same place is hit again: how deep it is then. A knock much smaller than the first one changes nothing.
    public static float Deeper(float had, float now) => now < had * 0.3f ? had : Mathf.Max(had, now) + 0.3f * Mathf.Min(had, now);

    /// How deep and how wide a hit pushes the metal in, metres.
    public static void Dent(float lost, Edge edge, Vector3 into, out float depth, out float radius)
    {
        depth = 0.026f * Mathf.Max(0f, lost - 1.8f); radius = 0.38f + depth * 2.1f;
        if (edge == Edge.Corner) { depth *= 1.45f; radius = 0.42f + depth * 1.1f; }
        if (edge == Edge.Pole) { depth *= 1.9f; radius = 0.40f + depth * 0.4f; }
        float most = into.y < -0.7f ? 0.18f : Mathf.Abs(into.x) > 0.7f ? 0.22f : 0.45f;            // people sit behind doors and under the roof
        depth = Mathf.Clamp(depth, 0.012f, most);
    }
}
