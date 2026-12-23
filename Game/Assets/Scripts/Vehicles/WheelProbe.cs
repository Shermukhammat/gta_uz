using UnityEngine;

/// Where the wheels look for ground. The game uses Physics.Raycast, tests may use plain maths.
public interface IRoad
{
    bool Ray(Vector3 origin, Vector3 direction, float length, out float distance, out Vector3 normal, out SurfaceType surface);
}

/// What one wheel stands on in this physics step.
public struct WheelContact
{
    public bool hit;
    public Vector3 point, normal;     // the plane the tyre stands on
    public float climb;               // tan of the angle to an edge the tyre rolls over (kerb): + in front, - behind
    public SurfaceType surface;
    public float grip, rolling;       // from Surfaces
    public bool loose;
}

/// The edge of a kerb or another small step.
public struct StepEdge
{
    public bool known;
    public Vector3 point, top, wall;         // on the edge; normals of the upper surface and of the face below it
    public SurfaceType surface;
}

/// The last edges one wheel saw in front and behind. They stay known until the wheel has rolled over them, so they cannot
/// get lost between two rays.
public struct SeenEdges { public StepEdge front, back; }

/// Finds the ground under a round tyre with a few rays along the tyre, so it rolls up a kerb instead of jumping onto it.
/// Two rays under the edges of the tyre (half on a kerb = standing on the kerb), one in front, one behind, and one more
/// for the face of a step. Walls (steps higher than the tyre can climb) are left to the body colliders.
/// One object per car, no garbage.
public class WheelProbe
{
    const float Above = 0.20f;               // rays start this far above the highest wheel position (a hard landing presses the car low)
    const float SteepestGround = 0.34f;      // up-part of the normal: about 70 degrees
    const float HighestStep = 0.7f;          // part of the radius
    const float Shallowest = 0.2f;           // a kerb met more sideways than this (about 78 degrees) is not in front of the wheel
    static readonly float[] Parts = { 0.94f, 0.72f, 0.5f, 0.25f };

    readonly IRoad road;
    Vector3 rest, up, forward, axle, top;
    float radius, half, down, droop, ground, slope, best, see;
    WheelContact c;
    // last ray
    float x, dist, drop;                     // drop: how much deeper than the ground below the wheel would be there
    Vector3 n, face;
    SurfaceType s;

    public WheelProbe(IRoad road) => this.road = road;

    /// restCentre = wheel centre with the suspension at rest, heading = where the wheel points, seen = memory of this wheel.
    /// Returns the wheel height above rest that the ground asks for.
    public float Find(Vector3 restCentre, Vector3 carUp, Vector3 heading, float tyreRadius, float tyreWidth, float bump, float droopTravel, ref SeenEdges seen, out WheelContact contact)
    {
        rest = restCentre; up = carUp; forward = heading; axle = Vector3.Cross(carUp, heading); radius = tyreRadius; droop = droopTravel;
        half = tyreWidth * 0.38f;
        see = radius + tyreWidth * 0.5f;                                   // a little further than the tyre reaches: a kerb met at an angle is seen in time
        down = bump + Above; top = rest + up * down;
        c = default; best = float.NegativeInfinity; ground = down + droop + radius; slope = 0f;

        face = Vector3.zero;
        bool mid = Under(Vector3.zero, out Vector3 p);
        // A tilted car looks at the face of a kerb while the tyre stands on its edge: the ground is just beside it.
        if (!mid && face.sqrMagnitude > 0f) mid = Under(Vector3.ProjectOnPlane(face, up).normalized * (0.3f * radius), out p);
        if (mid)
        {
            // Tyre on a plane: the centre is one radius away from it.
            best = (radius - Vector3.Dot(rest - p, n)) / Vector3.Dot(up, n);
            c.point = p; c.normal = n; c.surface = s; c.hit = true;
            ground = dist; slope = Vector3.Dot(n, forward) / Vector3.Dot(n, up);
        }
        WheelContact under = c;
        Look(1f, under, ref seen.front);
        Look(-1f, under, ref seen.back);
        if (seen.front.known) RollOver(ref seen.front);
        if (seen.back.known) RollOver(ref seen.back);

        if (!c.hit || best <= -droop) { contact = default; return -droop; }
        c.grip = Surfaces.Grip(c.surface); c.rolling = Surfaces.Rolling(c.surface); c.loose = Surfaces.IsLoose(c.surface);
        contact = c;
        return best;
    }

    /// Straight below the wheel, at both edges of the tyre. Leaves distance, normal and surface in dist, n, s,
    /// and the normal of a steep face it ran into in face.
    bool Under(Vector3 shift, out Vector3 point)
    {
        float length = down + droop + radius;
        Vector3 toEdge = axle * half;
        bool left = road.Ray(top + shift - toEdge, -up, length, out float dl, out Vector3 nl, out SurfaceType sl);
        bool right = road.Ray(top + shift + toEdge, -up, length, out float dr, out Vector3 nr, out SurfaceType sr);
        if (left && Vector3.Dot(nl, up) <= SteepestGround) { left = false; face = nl; }
        if (right && Vector3.Dot(nr, up) <= SteepestGround) { right = false; face = nr; }
        if (left && right && Mathf.Abs(dr - dl - 2f * Vector3.Dot(toEdge, nl) / Vector3.Dot(up, nl)) < 0.012f)
        {
            dist = (dl + dr) * 0.5f; n = (nl + nr).normalized; s = sl; point = top + shift - up * dist;         // one flat piece of ground
            return true;
        }
        // Different heights: the tyre stands on the higher one, unless that is too high to be a kerb.
        bool useLeft = left && (!right || (dl < dr) == (Mathf.Abs(dl - dr) <= HighestStep * radius));
        dist = useLeft ? dl : dr; n = useLeft ? nl : nr; s = useLeft ? sl : sr;
        point = top + shift + (useLeft ? -toEdge : toEdge) - up * dist;
        return left || right;
    }

    /// Looks at one side of the wheel centre (side +1 = in front).
    void Look(float side, in WheelContact under, ref StepEdge edge)
    {
        Vector3 far = top + forward * (see * side);
        bool found = Sample(see * side);
        if (!found) drop = 0.1f;                                           // nothing in reach there: a drop too
        if (under.hit && Mathf.Abs(drop) < 0.008f) return;                 // goes on like below the wheel: that answer is already exact
        if (under.hit && drop > 0f)
        {
            // Lower than here: remember the edge the wheel is about to roll down from.
            if (drop > 0.03f) Face(under.point, under.normal, under.surface, far, -side, see, drop, ref edge);
            return;
        }
        if (!found) return;
        Vector3 hit = far - up * dist;
        float back = 0.15f * radius;                                       // starts a little on the other side, never inside the step
        if (Face(hit, n, s, top - forward * (side * back), side, back + see, under.hit ? -drop : 0.1f, ref edge)) return;
        for (int i = 0; i < Parts.Length; i++) if (Sample(Parts[i] * side * radius)) Take(Parts[i] * side);      // a slope or something round
    }

    /// Finds the face below a step with one ray along the upper surface, a little below it.
    bool Face(Vector3 onTop, Vector3 normal, SurfaceType surface, Vector3 from, float side, float length, float high, ref StepEdge edge)
    {
        float deep = Mathf.Min(0.04f, high * 0.5f);
        Vector3 along = (forward - normal * Vector3.Dot(forward, normal)).normalized * side;
        from -= up * (Vector3.Dot(from - onTop, normal) / Vector3.Dot(up, normal)) + normal * deep;
        if (!road.Ray(from, along, length, out float away, out Vector3 wall, out _)) return false;
        if (-Vector3.Dot(wall, along) < Shallowest || Mathf.Abs(Vector3.Dot(wall, normal)) > 0.6f) return false;
        edge = new StepEdge { known = true, point = from + along * away + normal * deep, top = normal, wall = wall, surface = surface };
        return true;
    }

    /// The round tyre on the edge of a step: it touches exactly the edge and rolls over it without cutting in.
    void RollOver(ref StepEdge e)
    {
        Vector3 line = Vector3.Cross(e.top, e.wall).normalized, d = e.point - rest;
        float across = Vector3.Dot(line, axle);
        if (Mathf.Abs(across) < Shallowest) { e.known = false; return; }
        float slide = -Vector3.Dot(d, axle) / across;                      // to where the edge crosses the middle of the tyre
        d += line * slide;
        float ahead = Vector3.Dot(d, forward), high = Vector3.Dot(d, up);
        if (Mathf.Abs(slide) > 0.8f || Mathf.Abs(ahead) > radius * 2f || ground + ahead * slope - down + high > HighestStep * radius) { e.known = false; return; }

        // Met at an angle, one side of the tyre arrives first.
        float early = half * Mathf.Abs(Vector3.Dot(axle, e.wall)) / Mathf.Max(Shallowest, Mathf.Abs(Vector3.Dot(forward, e.wall)));
        float offset = Mathf.MoveTowards(ahead, 0f, early) / radius;
        if (Mathf.Abs(offset) >= 1f) return;
        x = high + radius * Mathf.Sqrt(1f - offset * offset); n = e.top; s = e.surface;
        Take(offset);
    }

    /// One ray this far (m) in front of or behind the centre. x = wheel height at which the round tyre just touches that point.
    bool Sample(float ahead)
    {
        if (!road.Ray(top + forward * ahead, -up, down + droop + radius, out dist, out n, out s)) return false;
        drop = dist - ground - ahead * slope;
        if (Vector3.Dot(n, up) < SteepestGround || -drop > HighestStep * radius) return false;
        x = down - dist + Mathf.Sqrt(Mathf.Max(0f, radius * radius - ahead * ahead));
        return true;
    }

    /// Uses the last answer when it asks for a higher wheel. offset = where the tyre touches, in radii from the centre.
    void Take(float offset)
    {
        if (x <= best + 0.002f) return;
        best = x;
        c.hit = true; c.normal = n; c.surface = s;
        c.point = rest + up * x - n * radius;
        float edge = Mathf.Asin(offset) + Mathf.Asin(Mathf.Clamp(Vector3.Dot(n, forward), -1f, 1f));
        c.climb = Mathf.Abs(edge) < 0.12f ? 0f : Mathf.Tan(Mathf.Clamp(edge, -0.9f, 0.9f));
    }
}
