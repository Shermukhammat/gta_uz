/// The brake foot of a driver in the traffic who wants to stand still or was just hit.
public static class DriverFoot
{
    /// speed = m/s forwards, shoved = seconds since something pushed his car (ICar.Shoved). Pushed from outside he is thrown about
    /// and does not stand on the pedal with all his strength: the other car can shove him on, but not as if he were on ice.
    public static float Brake(float speed, float shoved) => speed < 0.6f && speed > -0.6f ? 0f : shoved > 0f ? 0.25f : 0.65f;
}
