#if UNITY_EDITOR
using UnityEngine;

/// Puts the player into a car as soon as the scene starts. For test scenes without the game flow, never in builds.
/// Enter/exit swaps between the car and a simple walking dummy, to try the camera. Jump = manual gearbox, lever one gear up.
/// Logs [CAM] lines: how much the car trembles in the picture (mm per frame), which must stay near zero at a steady speed.
[DefaultExecutionOrder(300)]
public class TestDrive : MonoBehaviour
{
    public CarController car;
    public ChaseCamera view;
    public Transform walker;
    public CarController traffic;              // drives straight on at 25 km/h without own physics
    public float startKmh;

    readonly PlayerDriver player = new PlayerDriver();
    WheelCheck wheels;
    Vector3 last, before;
    float worst, sum, nextLog;
    int frames;

    void Start()
    {
        car.Driver = player;
        Game.Drive(car);
        view.FirstPersonChanged += on => Debug.Log($"[VIEW] first person {(on ? "on" : "off")}, {(view.OnFoot ? "on foot" : "in the car")}");
        view.Follow(car.transform, false);
        wheels = new WheelCheck(car);
        if (traffic) { traffic.Driver = new Passive(); traffic.Simulated = false; traffic.Impact += i => Debug.Log($"[CRASH] traffic car hit at {i.speed:F1} m/s, {i.impulse:F0} Ns; player {car.SpeedKmh:F0} km/h, other {traffic.SpeedKmh:F0} km/h"); }
        if (startKmh > 0f) { car.Body.linearVelocity = car.transform.forward * (startKmh / 3.6f); car.Machine.MatchSpeed(startKmh / 3.6f); }
    }

    class Passive : ICarDriver { public CarInput Read(ICar c, float dt) => new CarInput { brake = 0.3f }; }

    void FixedUpdate()
    {
        if (traffic && !traffic.Simulated) traffic.Body.MovePosition(traffic.Body.position + traffic.transform.forward * (25f / 3.6f * Time.fixedDeltaTime));
    }

    void Update()
    {
        if (GameInput.PauseDown)                    // tries Release() and the glide back from a menu camera
        {
            if (view.Following) { view.Release(); view.transform.SetPositionAndRotation(car.transform.position + new Vector3(9f, 5f, 12f), Quaternion.Euler(18f, 215f, 0f)); }
            else view.Follow(car.transform, false);
        }
        if (walker && GameInput.EnterExitDown)
        {
            if (Game.Mode == PlayerMode.Driving)
            {
                car.Driver = null;
                walker.position = car.transform.TransformPoint(car.Rig.driverDoor);
                Game.Walk(walker); view.Follow(walker, true);
            }
            else { car.Driver = player; Game.Drive(car); view.Follow(car.transform, false); }
        }
        if (GameInput.JumpDown && Game.Mode == PlayerMode.Driving)
        {
            player.manual = true; GameInput.TopGear = car.spec.gears.Length; GameInput.SetGear(GameInput.Gear + 1);
        }
        if (walker && Game.Mode == PlayerMode.OnFoot)
        {
            Vector3 way = Quaternion.Euler(0f, view.transform.eulerAngles.y, 0f) * new Vector3(GameInput.Move.x, 0f, GameInput.Move.y);
            walker.position += way * ((GameInput.Run ? 5f : 1.6f) * Time.deltaTime);
            if (way.sqrMagnitude > 0.01f) walker.rotation = Quaternion.LookRotation(way);
        }
    }

    void LateUpdate()
    {
        wheels.Look();
        if (Game.Mode != PlayerMode.Driving) return;
        Vector3 now = view.transform.InverseTransformPoint(car.transform.position);
        float tremble = (now - 2f * last + before).magnitude * 1000f;
        before = last; last = now;
        if (++frames < 5) return;
        worst = Mathf.Max(worst, tremble); sum += tremble;
        if (Time.time < nextLog) return;
        nextLog = Time.time + 1f;
        Debug.Log($"[CAM] t={Time.time:F1} kmh={car.SpeedKmh:F0} tremble avg {sum / Mathf.Max(1, frames - 4):F2} worst {worst:F2} mm, {frames - 4} frames");
        Debug.Log($"[WHEEL] t={Time.time:F1} kmh={car.SpeedKmh:F0} {wheels}, steer L {car.Machine.wheels[0].steer:F1} R {car.Machine.wheels[1].steer:F1}");
        wheels.Clear();
        worst = sum = 0f; frames = 4;
    }
}
#endif
