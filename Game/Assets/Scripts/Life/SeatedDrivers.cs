using System.Collections.Generic;
using UnityEngine;

/// Shows people behind the wheel of the few traffic cars closest to the camera. Only these cars use the full model with
/// see-through windows, all others have dark glass, so nobody notices that they are empty.
[DefaultExecutionOrder(-70)]
public class SeatedDrivers : MonoBehaviour
{
    public static SeatedDrivers Instance { get; private set; }

    [Tooltip("How many cars show their driver. -1 = from the quality level.")]
    public int most = -1;
    [Tooltip("Up to this distance, metres. Matches the first LOD of the cars.")]
    public float distance = 13f;

    /// Cars that somebody drives although they do not belong to the traffic: the police on a chase.
    public readonly List<TrafficCar> more = new List<TrafficCar>(4);

    class Driver { public Person person, kind; public HandReach hands; public TrafficCar car; }

    readonly List<Driver> shown = new List<Driver>(4), spare = new List<Driver>(8);
    Transform home;
    Camera cam;
    float next;

    int Most => most >= 0 ? most : Quality.Tier == QualityTier.Low ? 1 : Quality.Tier == QualityTier.Medium ? 2 : 3;

    void Awake()
    {
        Instance = this;
        home = new GameObject("Drivers").transform; home.SetParent(transform, false);
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public static bool Shows(ICar car)
    {
        if (Instance) foreach (var d in Instance.shown) if (d.car.car == car) return true;
        return false;
    }

    static bool HasDriver(TrafficCar c) => !c.nobody && (c.use == TrafficCar.Use.Lane || c.use == TrafficCar.Use.Physics || c.use == TrafficCar.Use.Wreck);

    void Update()
    {
        if (Time.time < next) return;
        next = Time.time + 0.2f;
        var traffic = TrafficManager.Instance;
        if (!cam) cam = Camera.main;
        if (!traffic || !cam) return;
        float far = distance * Mathf.Clamp(QualitySettings.lodBias, 0.6f, 1.3f);
        Vector3 eye = cam.transform.position, look = cam.transform.forward;

        for (int i = shown.Count - 1; i >= 0; i--)
        {
            var c = shown[i].car;
            if (!c.go || !c.go.activeInHierarchy || !(HasDriver(c) || c.busy) || (c.Position - eye).sqrMagnitude > (far + 3f) * (far + 3f)) Remove(i);
        }
        if (shown.Count >= Most) return;
        TrafficCar best = null; float bestD = far * far; int of = traffic.Cars.Count;
        for (int i = 0; i < of + more.Count; i++)
        {
            var c = i < of ? traffic.Cars[i] : more[i - of];
            if (!c.go || !HasDriver(c) || Shows(c.car) || (c.car == Game.PlayerCar)) continue;
            Vector3 r = c.Position - eye;
            float d = r.sqrMagnitude;
            if (Vector3.Dot(r, look) < -2f) d *= 4f;                     // behind the camera: only when nothing else is close
            if (d < bestD) { bestD = d; best = c; }
        }
        if (best != null) Seat(best);
    }

    /// Puts the driver of this car on the seat now.
    public void Seat(TrafficCar c)
    {
        var people = PedestrianManager.Instance;
        if (!people || Shows(c.car) || !c.rig) return;
        if (shown.Count >= Most + 1) Remove(0);
        var kind = c.crew ? c.crew : people.KindOf(c.driverLook);
        if (!kind) return;
        Driver d = null;
        for (int i = 0; i < spare.Count; i++) if (spare[i].kind == kind) { d = spare[i]; spare.RemoveAt(i); break; }
        if (d == null)
        {
            if (spare.Count > 5) { Destroy(spare[0].person.gameObject); spare.RemoveAt(0); }
            var p = Instantiate(kind, home); p.name = "Driver " + kind.name;
            if (p.capsule) p.capsule.enabled = false;
            if (p.TryGetComponent<Officer>(out var o)) { o.enabled = false; if (p.TryGetComponent<CharacterController>(out var b)) b.enabled = false; }      // he only sits
            d = new Driver { person = p, kind = kind, hands = HandReach.Of(p) };
        }
        d.car = c;
        var t = d.person.transform; var on = c.rig.body ? c.rig.body : c.go.transform;
        d.person.gameObject.SetActive(true);
        d.person.SetLook(c.driverLook);
        t.SetParent(on, true);
        t.SetPositionAndRotation(c.go.transform.TransformPoint(c.rig.driverSeat - Vector3.up * (d.person.seatHip * d.person.scale)), c.go.transform.rotation);
        d.person.Do(PersonAction.Sit, 0f, (c.driverLook % 40) * 0.1f);
        d.hands.Drive(c.rig.steeringWheel, 0.02f);
        c.ShowFullModel(true);
        shown.Add(d);
    }

    /// The driver leaves the picture: the car is taken away, or somebody else shows him.
    public void Drop(ICar car)
    {
        for (int i = shown.Count - 1; i >= 0; i--) if (shown[i].car.car == car) Remove(i);
    }

    void Remove(int i)
    {
        var d = shown[i]; shown.RemoveAt(i);
        d.hands.LetAll(0f);
        if (d.car.go && HasDriver(d.car) && !d.car.busy) d.car.ShowFullModel(false);
        d.car = null;
        if (!d.person) return;                                            // was destroyed together with its car
        d.person.transform.SetParent(home, false);
        d.person.gameObject.SetActive(false);
        spare.Add(d);
    }
}
