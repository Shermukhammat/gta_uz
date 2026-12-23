#if UNITY_EDITOR
using UnityEngine;

/// Measures the wheels you see, not the physics: is the tyre on the ground, does it turn as fast as the road passes,
/// does it tremble? Used by tests and test scenes, never in builds.
public class WheelCheck
{
    readonly CarController car;
    readonly float[] height = new float[4], heightBefore = new float[4];
    readonly Vector3[] place = new Vector3[4], mark = new Vector3[4];
    int frames;

    public float lowest, highest, tremble, spinLow, spinHigh;      // mm, mm, mm, share of the road speed
    public WheelCheck(CarController car) { this.car = car; Clear(); }
    public void Clear() { lowest = 999f; highest = -999f; tremble = 0f; spinLow = 9f; spinHigh = -9f; }

    /// Clearance of the lowest part of the visible tyre in metres: below 0 = sunk into the ground, above 0 = floating.
    public static float Clearance(CarController car, int i)
    {
        Transform w = car.Rig.wheels[i];
        float r = car.Machine.wheels[i].radius, half = car.spec.tyreWidth * 0.36f, least = 9f;
        Vector3 axle = w.right, down = (axle * Vector3.Dot(Vector3.up, axle) - Vector3.up).normalized, ahead = Vector3.Cross(axle, -down);
        for (int k = -20; k <= 20; k++)                      // fine enough not to miss the edge of a kerb between two points
            for (int j = -1; j <= 1; j += 2)
            {
                float a = k * 3f * Mathf.Deg2Rad;
                Vector3 p = w.position + (down * Mathf.Cos(a) + ahead * Mathf.Sin(a)) * r + axle * (half * j);
                if (Physics.Raycast(p + Vector3.up * 0.4f, Vector3.down, out var hit, 3f, Layers.WheelMask, QueryTriggerInteraction.Ignore)) least = Mathf.Min(least, p.y - hit.point.y);
            }
        return least;
    }

    /// Call once per picture, after the car has posed its wheels.
    public void Look()
    {
        frames++;
        for (int i = 0; i < 4; i++)
        {
            Transform w = car.Rig.wheels[i];
            if (car.Machine.wheels[i].grounded) { float c = Clearance(car, i) * 1000f; lowest = Mathf.Min(lowest, c); highest = Mathf.Max(highest, c); }

            float h = w.localPosition.y * 1000f;
            if (frames > 3) tremble = Mathf.Max(tremble, Mathf.Abs(h - 2f * height[i] + heightBefore[i]));
            heightBefore[i] = height[i]; height[i] = h;

            Vector3 way = w.position - place[i], heading = Vector3.Cross(w.right, Vector3.up).normalized;
            float metres = Vector3.Dot(way, heading);
            if (frames > 3 && Mathf.Abs(metres) > 0.02f && Mathf.Abs(metres) < 0.8f)
            {
                float turned = Vector3.SignedAngle(Vector3.ProjectOnPlane(mark[i], w.right), w.up, w.right) * Mathf.Deg2Rad;
                float share = turned * car.Machine.wheels[i].radius / metres;
                spinLow = Mathf.Min(spinLow, share); spinHigh = Mathf.Max(spinHigh, share);
            }
            place[i] = w.position; mark[i] = w.up;
        }
    }

    public override string ToString() => $"tyre to ground {lowest:F1} .. {highest:F1} mm, tremble {tremble:F2} mm, spin {spinLow:F2} .. {spinHigh:F2} of road speed";
}
#endif
