using UnityEngine;

public enum DriveType { FrontWheel, RearWheel, AllWheel }

/// Everything that makes one car model different from another. One asset per car in Assets/Data/Cars.
[CreateAssetMenu(menuName = "UZ/Car spec")]
public class CarSpec : ScriptableObject
{
    [Header("Identity")]
    public string id = "nexia2";              // file and prefab name, never shown
    public string brand = "";                 // invented make, shown small above the name
    public string displayName = "Legenda 2";    // shown in the game
    [TextArea] public string blurb = "";      // one line for the car menu
    public GameObject prefab;                 // Assets/Prefabs/Cars/<id>.prefab
    public Color[] paints = { new Color(0.86f, 0.87f, 0.86f) };
    [Range(0f, 1f)] public float trafficShare = 0.1f;   // how common it is on the street
    public bool playable = true;
    public int price;                         // so'm in the showroom, 0 = belongs to everybody
    [Range(0f, 1f)] public float manualShare = 0.5f;    // how many of them in the city have a gear lever, 1 = never built as automatic

    [Header("Body")]
    public float mass = 1025f;                // kg with driver
    public Vector3 size = new Vector3(1.66f, 1.39f, 4.52f);   // width, height, length
    public float wheelbase = 2.52f;
    public float trackFront = 1.40f, trackRear = 1.406f;
    public float cogHeight = 0.52f;
    [Range(0.3f, 0.7f)] public float frontWeight = 0.60f;
    public float dragCd = 0.34f;
    public float frontalArea = 1.95f;         // m^2

    [Header("Engine")]
    public bool electric;                     // a motor instead: pulls from standstill, one gear, no idling. engineBrake = Nm it brakes with, foot off
    public float idleRpm = 850f;
    public float redlineRpm = 6200f;
    public AnimationCurve torque = new AnimationCurve(new Keyframe(800, 85), new Keyframe(3200, 123), new Keyframe(5400, 104), new Keyframe(6400, 70));   // Nm at full throttle
    public float engineInertia = 0.14f;       // kg m^2
    public float engineBrake = 28f;           // Nm at redline, foot off the gas
    public float limiter;                     // km/h at which the electronics take the gas away, 0 = it goes as fast as it can

    [Header("Gearbox")]
    public DriveType drive = DriveType.FrontWheel;
    public float[] gears = { 3.545f, 1.952f, 1.276f, 0.892f, 0.707f };
    public float reverseGear = 3.333f;
    public float finalDrive = 3.944f;
    public float shiftTime = 0.28f;
    [Range(0.7f, 1f)] public float efficiency = 0.9f;

    [Header("Tyres")]
    public float wheelRadius = 0.288f;
    public float tyreWidth = 0.175f;
    public float grip = 0.92f;                // peak friction on dry asphalt

    [Header("Suspension")]
    public float travel = 0.17f;              // m, bump to droop
    public float frequencyFront = 1.35f, frequencyRear = 1.45f;   // Hz
    [Range(0.1f, 1f)] public float damping = 0.34f;
    public float antiRollFront = 9000f, antiRollRear = 5000f;     // N/m

    [Header("Steering and brakes")]
    public float maxSteer = 36f;              // degrees at the wheel
    public float brakeForce = 9200f;          // N in total, pedal down
    [Range(0.4f, 0.85f)] public float brakeFront = 0.68f;
    public float handbrakeForce = 3600f;      // N on the rear axle
    public bool abs = false;
    public bool electricBrake;                // the parking brake is a button with a P that lets go by itself when he drives off, otherwise a hand lever

    [Header("Fuel")]
    public float tank = 50f;                  // l, 0 = it has none
    public float thirst = 7.3f;               // l for 100 km, town and road together
    public string grade = "AI-92";            // what the pump has to give: AI-92, AI-95, Dizel
    public float battery;                     // kWh it drives with, 0 = none. With a tank as well it is a hybrid
    public float draw = 15f;                  // kWh for 100 km
    [Range(0f, 1f)] public float gasShare;    // how many of them in the city run on gas, 0 = it cannot be fitted
    [Range(0f, 1f)] public float methaneShare = 0.6f;   // of those: on methane, the others on propane

    [Header("Safety")]
    public int airbags;                       // 0 = none, 2 = in front of driver and passenger, 6 = also along the side windows (CrashHarm)

    [Header("Sound")]
    public string engineSound = "i4_new";     // Assets/Audio/Engine/<name>.bytes and <name>_loop_*, "ev" = a motor
    [Range(0.7f, 1.4f)] public float enginePitch = 1f;      // above 1 a smaller engine and a brighter sound

    /// How loud this car is, 1 = as its engine was recorded (old engines and small ones are louder by themselves, a motor is quiet).
    public float EngineLoudness => id switch
    {
        "nexia1" or "vaz2104" or "bus" => 1.10f,
        "f90" => 1.08f,
        "tico" or "matiz" or "damas" or "labo" => 1.05f,
        "tracker" or "onix" or "malibu2" or "equinox" or "k5" => 0.92f,
        _ => 1f
    };
}
