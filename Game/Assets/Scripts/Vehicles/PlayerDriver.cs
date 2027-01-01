using UnityEngine;

/// The player behind the wheel: turns GameInput into calm hands and feet.
/// Buttons and keys are on or off, so steering goes through SteeringHelp and the pedals are pressed like a foot would.
/// Gives no input while the game is paused or the player is not driving.
/// Manual gearbox: the wanted gear is the place of the lever, GameInput.Gear; GameInput.Clutch is the clutch pedal.
public class PlayerDriver : ICarDriver
{
    /// Steering sensitivity from the settings menu, 1 = normal.
    public float sensitivity = 1f;
    /// The player changes gears himself. With clutchPedal he also works the clutch, without it the car does.
    public bool manual, clutchPedal;

    /// The car waits at a start line whatever he presses; with the gas the engine runs up, out of gear.
    public bool hold;
    /// Somebody else drives for a while, for example on the way out of a race. He takes over again when this is null.
    public ICarDriver auto;

    public readonly SteeringHelp steering = new SteeringHelp();
    public readonly ParkingBrake parking = new ParkingBrake();
    readonly PedalFoot foot = new PedalFoot();

    /// Hands and feet off everything, before he takes the wheel of another car.
    public void Rest() { steering.Reset(); foot.Reset(); parking.Off(); hold = false; auto = null; }

    public CarInput Read(ICar car, float dt)
    {
        if (auto != null) { steering.Reset(); foot.Reset(); parking.Off(); return auto.Read(car, dt); }
        var spec = car.Spec;
        var lever = new CarInput { manual = manual, gear = manual ? Mathf.Clamp(GameInput.Gear, -1, spec.gears.Length) : 0, clutchPedal = manual && clutchPedal, clutch = GameInput.Clutch };
        if (Game.Paused || Game.Mode != PlayerMode.Driving) { steering.Reset(); foot.Reset(); lever.clutch = 1f; lever.handbrake = parking.On; return lever; }

        if (hold) { steering.Reset(); foot.Step(car.Spec.electric ? 0f : GameInput.Throttle, 0f, 0f, 0f, dt); return new CarInput { manual = true, gear = 0, throttle = foot.Gas, brake = 1f, handbrake = true, horn = GameInput.Horn }; }

        bool loose = false; float driveSlip = 0f;
        for (int i = 0; i < car.WheelCount; i++)
        {
            var w = car.GetWheel(i);
            if (!w.grounded) continue;
            if (i < 2) loose |= Surfaces.IsLoose(w.surface);
            driveSlip = Mathf.Max(driveSlip, w.slipRatio);
        }

        // Where the two axles really go, seen from the car.
        Quaternion r = car.Body.rotation;
        float side = Vector3.Dot(car.Body.linearVelocity, r * Vector3.right), turn = Vector3.Dot(car.Body.angularVelocity, r * Vector3.up);
        float toRear = spec.wheelbase * spec.frontWeight, toFront = spec.wheelbase - toRear;
        float speed = car.ForwardSpeed, pace = Mathf.Max(1.5f, Mathf.Abs(speed));
        parking.Step(spec.electricBrake, GameInput.Handbrake, GameInput.Throttle, speed, dt);
        var view = new SteerView
        {
            speed = speed,
            frontDrift = Mathf.Atan2(side + turn * toFront, pace) * Mathf.Rad2Deg, rearDrift = Mathf.Atan2(side - turn * toRear, pace) * Mathf.Rad2Deg,
            wheelbase = spec.wheelbase, maxSteer = spec.maxSteer, grip = spec.grip * CarDynamics.HelpFor(spec), bestSlip = CarDynamics.FrontBestSlip,
            handbrake = parking.Pulls, loose = loose
        };
        steering.sensitivity = sensitivity;
        float angle = steering.Step(GameInput.Steer, GameInput.SteerIsAnalog, view, dt);
        foot.Step(GameInput.Throttle, GameInput.Brake, speed, loose ? driveSlip * 0.55f : driveSlip, dt);
        lever.throttle = foot.Gas; lever.brake = foot.Brake; lever.steer = angle / spec.maxSteer;
        lever.handbrake = parking.Pulls; lever.horn = GameInput.Horn;
        return lever;
    }
}
