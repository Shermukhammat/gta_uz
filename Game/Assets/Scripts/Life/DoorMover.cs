using UnityEngine;

/// Swings the driver's door of a car, plays its sounds and knows where its handle is. Sits on the car, sleeps when nothing moves.
public class DoorMover : MonoBehaviour
{
    CarRig rig;
    float from, to, t = 1f, seconds = 1f, give;
    bool measured;

    /// Closed door in the space of the car: rear edge, side of the body, and points a hand can hold (in the space of the door).
    public float EdgeZ { get; private set; }
    public float SideX { get; private set; }
    public float HingeZ { get; private set; }
    public Vector3 Handle { get; private set; }
    public Vector3 Pull { get; private set; }
    public Vector3 Edge { get; private set; }

    public Transform Door => rig ? rig.door : null;
    public bool Busy => t < 1f;
    public float Open => rig ? rig.DoorOpen : 0f;
    /// It is open or on its way there.
    public bool Opens => t < 1f ? to > 0f : Open > 0.02f && give <= 0f;

    public static DoorMover Of(ICar car)
    {
        var d = car.transform.GetComponent<DoorMover>();
        if (!d) { d = car.transform.gameObject.AddComponent<DoorMover>(); d.enabled = false; }
        d.Measure(car.Rig);
        return d;
    }

    /// Can this car be opened by hand? Buses and cars without a moving door cannot.
    public static bool Has(ICar car) => car != null && car.Rig && car.Rig.door;

    void Measure(CarRig r)
    {
        if (measured) return;
        measured = true; rig = r;
        SideX = r.bounds.center.x - r.bounds.extents.x;
        EdgeZ = r.driverSeat.z - 0.32f; HingeZ = EdgeZ + 1.02f;
        if (!r.door) return;
        float was = r.DoorOpen;
        if (was > 0f) r.SetDoor(0f);
        HingeZ = r.transform.InverseTransformPoint(r.door.position).z;
        float back = float.MaxValue, low = float.MaxValue, high = float.MinValue;
        foreach (var f in r.door.GetComponentsInChildren<MeshFilter>(true))
        {
            if (!f.sharedMesh) continue;
            var b = f.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) * 2 - 1, (i & 2) - 1, (i & 4) / 2 - 1));
                Vector3 p = r.transform.InverseTransformPoint(f.transform.TransformPoint(c));
                back = Mathf.Min(back, p.z); low = Mathf.Min(low, p.y); high = Mathf.Max(high, p.y);
            }
        }
        if (back < HingeZ - 0.5f) EdgeZ = back;
        float belt = high > low ? Mathf.Lerp(low, high, 0.56f) : 0.85f;                     // handles sit just below the window
        Handle = InDoor(new Vector3(SideX - 0.02f, belt, EdgeZ + 0.15f));
        Pull = InDoor(new Vector3(SideX + 0.14f, belt - 0.16f, Mathf.Lerp(EdgeZ, HingeZ, 0.42f)));
        Edge = InDoor(new Vector3(SideX - 0.02f, belt + 0.10f, EdgeZ + 0.05f));
        if (was > 0f) r.SetDoor(was);
    }

    Vector3 InDoor(Vector3 car) => rig.door.InverseTransformPoint(rig.transform.TransformPoint(car));

    /// 1 = open, 0 = closed.
    public void Move(float goal, float time)
    {
        if (!rig || (Mathf.Approximately(goal, to) && t < 1f) || Mathf.Approximately(goal, Open)) return;
        if (goal > Open && Open < 0.02f) Sfx.Play("door_open", Where(), 0.9f);
        from = Open; to = goal; t = 0f; seconds = Mathf.Max(0.05f, time);
        enabled = true;
    }

    /// Somebody kicks it from inside while it is locked: it gives a little and springs back.
    public void Give(float most) { if (!rig || !rig.door || Busy || Opens) return; give = Mathf.Max(give, most); rig.SetDoor(give); enabled = true; }

    public void ShutNow() { t = 1f; to = give = 0f; if (rig && rig.door) rig.SetDoor(0f); enabled = false; }

    Vector3 Where() => rig.door ? rig.door.position : rig.transform.TransformPoint(new Vector3(SideX, 0.8f, 0f));

    void Update()
    {
        if (t >= 1f)
        {
            if (give > 0f) { give = Mathf.MoveTowards(give, 0f, Time.deltaTime * 0.55f); rig.SetDoor(give); }
            enabled = give > 0f; return;
        }
        give = 0f; t = Mathf.Min(1f, t + Time.deltaTime / seconds);
        // Opening slows down at the stop, closing gets faster and ends with a clap.
        float k = to > from ? 1f - (1f - t) * (1f - t) * (1f - 0.35f * (1f - t)) : t * t * (3f - 2f * t) * 0.55f + t * t * 0.45f;
        rig.SetDoor(Mathf.Lerp(from, to, k));
        if (t >= 1f && to <= 0f) Sfx.Play("door_close", Where(), 0.95f);
    }
}
