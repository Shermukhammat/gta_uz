using UnityEngine;

/// Passes the old on-screen buttons to GameInput. Goes away together with the old HUD.
[DefaultExecutionOrder(-1100)]
public class LegacyTouch : MonoBehaviour
{
    public CarController car;

    static float On(TouchButton b) => b && b.IsPressed ? 1f : 0f;

    void Update()
    {
        GameInput.Touch.steer = On(car.rightButton) - On(car.leftButton);
        GameInput.Touch.steerAnalog = false;
        GameInput.Touch.throttle = On(car.gasButton);
        GameInput.Touch.brake = On(car.brakeButton);
        GameInput.Touch.handbrake = On(car.handbrakeButton) > 0f;
    }
}
