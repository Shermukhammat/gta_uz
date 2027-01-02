using UnityEngine;

/// The round of the fuel truck on the apron, seen from above: straight to the plane, a half circle to the left, back on a line beside it, and a second half circle to
/// where it started. Two numbers of one line, so that it always comes home.
public struct TruckLoop
{
    public Vector3 start;             // where it stands, its nose to +x
    public float stop, radius;        // x of the place at the plane; of the half circles

    public TruckLoop(Vector3 start, float stop, float radius) { this.start = start; this.stop = stop; this.radius = radius; }

    /// Metres to the plane, and once round.
    public float There => Mathf.Max(0f, stop - start.x);
    public float Whole => 2f * There + 2f * Mathf.PI * radius;

    /// After so many metres. yaw: 90 = the nose to +x. bend: 1/m, below 0 = to the left.
    public Vector3 At(float s, out float yaw, out float bend)
    {
        float a = There, arc = Mathf.PI * radius; s = Mathf.Clamp(s, 0f, Whole); bend = 0f; yaw = 90f;
        if (s <= a) return start + Vector3.right * s;
        s -= a; if (s < arc) return Round(stop, 0f, s, out yaw, out bend);
        s -= arc; yaw = -90f; if (s <= a) return start + new Vector3(a - s, 0f, 2f * radius);
        return Round(start.x, 180f, s - a, out yaw, out bend);
    }

    Vector3 Round(float x, float turned, float s, out float yaw, out float bend)
    {
        float w = turned + s / radius * Mathf.Rad2Deg, r = w * Mathf.Deg2Rad; yaw = 90f - w; bend = -1f / radius;
        return new Vector3(x + Mathf.Sin(r) * radius, start.y, start.z + radius - Mathf.Cos(r) * radius);
    }

    /// The speed from which it still comes to a stand in time.
    public static float Brakes(float left, float hard) => Mathf.Sqrt(Mathf.Max(0f, 2f * hard * left));
}
