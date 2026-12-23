#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

/// Test driver: follows the lanes from where the car stands, slows down for bends, picks a random way at junctions.
/// Used by PlayCapture ("press":"auto") to see and measure real drives through the city.
public class DevAutopilot : ICarDriver
{
    public float maxKmh = 60f;
    readonly RoadNetwork net;
    readonly System.Random dice = new System.Random(7);
    int lane = -1, ahead = -1; float s;
    float stuck;
    public int Stuck { get; private set; }
    public string Street => lane >= 0 ? net.lanes[lane].street : "";

    public DevAutopilot(RoadNetwork n) => net = n;

    Vector3 Point(float d)
    {
        var l = net.lanes[lane];
        if (s + d <= l.length) { l.Sample(s + d, out var p, out _); return p; }
        if (ahead < 0) { l.Sample(l.length, out var e, out var dir); return e + dir * (s + d - l.length); }
        net.lanes[ahead].Sample(s + d - l.length, out var q, out _);
        return q;
    }

    void Choose()
    {
        var next = net.lanes[lane].next;
        ahead = next.Length > 0 ? next[dice.Next(next.Length)] : -1;
    }

    public CarInput Read(ICar car, float dt)
    {
        Vector3 p = car.transform.position, f = car.transform.forward;
        if (lane < 0) { lane = net.NearestLane(p, 60f, out s, f); if (lane < 0) return default; Choose(); }
        net.lanes[lane].Project(p, out s);
        if (s > net.lanes[lane].length - 0.5f && ahead >= 0) { lane = ahead; s = 0f; Choose(); }

        float v = car.ForwardSpeed, look = 5f + Mathf.Abs(v) * 0.55f;
        Vector3 to = Point(look) - p; to.y = 0f;
        float angle = Vector3.SignedAngle(new Vector3(f.x, 0f, f.z), to, Vector3.up);
        float bend = Vector3.Angle(Point(look) - Point(1f), Point(look * 2.2f) - Point(look));
        float want = Mathf.Min(maxKmh, net.lanes[lane].speedKmh, Mathf.Lerp(70f, 17f, Mathf.Clamp01(bend / 45f)));
        float gap = want - v * 3.6f;
        stuck = Mathf.Abs(v) < 0.5f ? stuck + dt : 0f;
        if (stuck > 6f) { stuck = 0f; Stuck++; }
        return new CarInput { steer = Mathf.Clamp(angle / Mathf.Max(8f, car.Spec.maxSteer * 0.8f), -1f, 1f), throttle = gap > 0f ? Mathf.Clamp01(gap / 9f) : 0f, brake = gap < -5f ? Mathf.Clamp01(-gap / 22f) : 0f };
    }
}
#endif
