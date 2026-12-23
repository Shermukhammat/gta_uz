using UnityEngine;

/// Plain player input for a car: used when nobody set PlayerOnFoot.MakeDriver.
public class SimpleDriver : ICarDriver
{
    float steer;
    public CarInput Read(ICar car, float dt)
    {
        float fast = Mathf.Clamp01(car.SpeedKmh / 120f), goal = GameInput.Steer;
        steer = GameInput.SteerIsAnalog ? goal : Mathf.MoveTowards(steer, goal * Mathf.Lerp(1f, 0.35f, fast), dt * (Mathf.Abs(goal) < 0.01f ? 4.5f : 2.6f));
        return new CarInput { throttle = GameInput.Throttle, brake = GameInput.Brake, steer = steer, handbrake = GameInput.Handbrake, horn = GameInput.Horn };
    }
}

/// Sits in the seat only to bring the car to a stop.
public class StopDriver : ICarDriver
{
    public CarInput Read(ICar car, float dt) =>
        new CarInput { brake = car.ForwardSpeed > 0.8f ? 1f : 0f, throttle = car.ForwardSpeed < -0.8f ? 0.5f : 0f, handbrake = Mathf.Abs(car.ForwardSpeed) < 4f };
}
