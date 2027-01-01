using System;
using System.Collections.Generic;
using UnityEngine;

/// A driver that does exactly what the test says. steerDegrees is the angle at the front wheels, gear the place of the lever.
public class TestDriver : ICarDriver
{
    public float gas, brake, steerDegrees, clutch;
    public bool handbrake, manual, clutchPedal;
    public int gear;
    public CarInput Read(ICar car, float dt) => new CarInput
    {
        throttle = gas, brake = brake, steer = steerDegrees / car.Spec.maxSteer, handbrake = handbrake,
        manual = manual, gear = gear, clutchPedal = clutchPedal, clutch = clutch
    };
}

/// One car on a test ground, stepped by hand. The ground is endless: a car far from the middle is moved back.
public class DriveBench : IDisposable
{
    public const float Dt = 0.02f;
    public readonly CarController car;
    public readonly CarSpec spec;
    public readonly TestDriver hands = new TestDriver();
    public float time;
    public Vector3 travelled;                      // metres since the start, also over the "endless" ground
    /// More cars on the same ground, stepped together with the first one.
    public readonly List<CarController> others = new List<CarController>();
    /// Called before every step: moves what the test moves by hand.
    public Action each;
    readonly SimulationMode oldMode;
    readonly bool endless;

    /// prefab: the real model instead of a car made of boxes.
    public DriveBench(string id, bool ground = true, SurfaceType surface = SurfaceType.Asphalt, GameObject prefab = null)
    {
        oldMode = Physics.simulationMode;
        Physics.simulationMode = SimulationMode.Script;
        Clean();
        spec = ScriptableObject.CreateInstance<CarSpec>();
        CarSpecLibrary.Fill(spec, id);
        endless = ground;
        if (ground) CarFactory.Ground(2400f, surface);
        car = prefab ? CarFactory.FromPrefab(spec, prefab) : CarFactory.Build(spec);
        car.Driver = hands;
        car.Machine.SetIgnition(true, true);
    }

    static void Clean()
    {
        foreach (var go in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
            if (go.GetComponentInChildren<Collider>(true) || go.GetComponent<CarController>()) UnityEngine.Object.DestroyImmediate(go);
    }

    public void Dispose() { Clean(); Physics.simulationMode = oldMode; Game.ShowMenu(null); }

    public void Place(Vector3 p, float yaw = 0f)
    {
        Physics.SyncTransforms();
        car.Teleport(p, Quaternion.Euler(0f, yaw, 0f));
        travelled = Vector3.zero; time = 0f;
    }

    /// Another car with its middle at this place. driver: null = parked, nobody inside.
    public CarController Add(CarSpec what, Vector3 at, float yaw, ICarDriver driver)
    {
        var turn = Quaternion.Euler(0f, yaw, 0f); var c = CarFactory.Build(what, at, turn);
        c.Teleport(at, turn); c.Driver = driver; others.Add(c);
        return c;
    }

    public void Step()
    {
        Vector3 before = car.Body.position;
        each?.Invoke();
        car.Tick(Dt);
        foreach (var o in others) o.Tick(Dt);
        Physics.Simulate(Dt);
        time += Dt;
        travelled += car.Body.position - before;
        if (!endless || others.Count > 0) return;
        Vector3 p = car.Body.position;
        if (Mathf.Abs(p.x) > 900f || Mathf.Abs(p.z) > 900f) { p.x -= Mathf.Round(p.x / 800f) * 800f; p.z -= Mathf.Round(p.z / 800f) * 800f; car.Body.position = p; car.transform.position = p; }
    }

    public void Run(float seconds, Action each = null)
    {
        int n = Mathf.RoundToInt(seconds / Dt);
        for (int i = 0; i < n; i++) { Step(); each?.Invoke(); }
    }

    /// Rolling at this speed from now on, in the right gear.
    public void SetSpeed(float kmh) => car.Roll(car.transform.forward * (kmh / 3.6f));

    // ---- readings
    public Vector3 Velocity => car.Body.linearVelocity;
    public float Kmh => Velocity.magnitude * 3.6f;
    public float Forward => Vector3.Dot(Velocity, car.Body.rotation * Vector3.forward);
    public float Roll => -Mathf.Asin(Mathf.Clamp((car.Body.rotation * Vector3.right).y, -1f, 1f)) * Mathf.Rad2Deg;
    public float Pitch => Mathf.Asin(Mathf.Clamp((car.Body.rotation * Vector3.forward).y, -1f, 1f)) * Mathf.Rad2Deg;
    public float YawRate => car.Body.angularVelocity.y;
    /// Angle between where the car points and where it goes. Near 0 on a normal road, 90 = sideways.
    public float Drift => Velocity.magnitude < 1.5f ? 0f : Mathf.Atan2(Vector3.Dot(Velocity, car.Body.rotation * Vector3.right), Forward) * Mathf.Rad2Deg;
    public int WheelsUp { get { int n = 0; for (int i = 0; i < 4; i++) if (car.GetWheel(i).load < 1f) n++; return n; } }
}
