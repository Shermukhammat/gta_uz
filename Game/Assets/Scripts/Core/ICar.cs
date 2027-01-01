using System;
using UnityEngine;

/// What a driver (player, traffic, test script) asks the car to do.
public struct CarInput
{
    public float throttle;    // 0..1
    public float brake;       // 0..1 (from standstill the brake pedal reverses, like the touch pedals)
    public float steer;       // -1 left .. 1 right
    public bool handbrake;
    public bool horn;

    public bool manual;       // the driver changes gears himself (false = automatic gearbox)
    public int gear;          // wanted gear when manual: -1 reverse, 0 neutral, 1.. forward
    public bool clutchPedal;  // the driver works the clutch too, letting it go too fast stalls the engine (false = the car does it)
    public float clutch;      // clutch pedal 0..1, 1 = pressed
}

public interface ICarDriver
{
    CarInput Read(ICar car, float dt);
}

/// A driver who gets the same help as the player: more grip, and a car that turns where its front wheels point.
public interface IHelpedDriver : ICarDriver
{
    float Help { get; }       // 0 = like a real car .. 1 = as much as the player
    float Asked { get; }      // where he turns the front wheels, degrees
}

public struct WheelState
{
    public bool grounded;
    public Vector3 point, normal;     // contact, world space
    public SurfaceType surface;
    public float load;                // N
    public float slipRatio;           // along the tyre
    public float slipAngle;           // radians, across the tyre
    public float skid;                // 0 = rolling, 1 = fully sliding; drives marks, smoke and squeal
    public float compression;         // 0 = fully extended, 1 = bump stop
    public float angularVelocity;     // rad/s
    public bool off;                  // torn off: metal grinds over the road here
}

public struct CarImpact
{
    public Vector3 point, normal;
    public float impulse;             // N s
    public float speed;               // closing speed, m/s
    public Collider other;
}

/// Read-only view of a car for HUD, audio, effects, traffic and the player on foot.
/// Wheel order everywhere: 0 front-left, 1 front-right, 2 rear-left, 3 rear-right.
public interface ICar
{
    Transform transform { get; }
    Rigidbody Body { get; }
    CarSpec Spec { get; }
    CarRig Rig { get; }

    /// null = nobody inside: engine off, parking brake on.
    ICarDriver Driver { get; set; }
    /// The key: turned on by itself when somebody gets in, off when he gets out. In between it can be switched.
    bool Ignition { get; set; }
    CarInput Input { get; }           // what the driver asked for in the last physics step

    float SpeedKmh { get; }           // always >= 0
    float ForwardSpeed { get; }       // m/s, negative in reverse
    float Rpm { get; }
    float Load { get; }               // engine load 0..1 (0 = overrun)
    int Gear { get; }                 // -1 reverse, 0 neutral, 1.. forward
    bool Shifting { get; }
    bool EngineOn { get; }
    bool HandbrakeOn { get; }
    float SteerAngle { get; }         // front wheels, degrees, + = right

    int WheelCount { get; }
    WheelState GetWheel(int i);

    event Action<CarImpact> Impact;

    /// Puts the car upright on the ground at this place, stopped.
    void Teleport(Vector3 position, Quaternion rotation);

    /// Seconds for which this car still slides because something outside pushed it: another car, a wall, a blast. 0 = on its own.
    float Shoved { get; }

    /// false = no own physics (kinematic body moved by traffic code, wheels posed through CarRig).
    bool Simulated { get; set; }
}
