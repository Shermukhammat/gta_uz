using UnityEngine;

/// Where the speed and the fuel stand at the lower edge: right of the car, so that the whole car is seen, and never on a pedal, the steering or the
/// hero's phone. In the driver's view further left, where they leave the dashboard free. Everything counts from the left edge of the free part of
/// the screen (Ui.Free), in which the pedals and the steering hang too.
public static class SpeedPlace
{
    /// From the middle of the speed to its left edge and to the right edge of the fuel beside it, at size one.
    public const float Left = 138f, Right = 258f;
    /// How far the steering reaches from the left edge and the brake pedal from the right one.
    public const float Steering = 493f, Brake = 535f;
    /// What a thumb may touch around the pedals. The fuel ends where this begins, so that a tap on it never brakes.
    public const float Pedals = Brake + Air;
    const float Gap = 18f, Air = 36f, Biggest = 1.22f, Least = 0.7f, Beside = 360f;

    /// wide = the free part of the screen, phone = where the hero's phone begins in it, or 0 while it is in his pocket. x counts from the middle of the free part.
    public static void Find(float wide, bool inside, float phone, out float x, out float size)
    {
        float from = Steering + Gap, to = wide - Pedals;
        if (phone > 0f) to = Mathf.Min(to, phone - Gap);
        size = Mathf.Clamp((to - from) / (Left + Right), Least, inside ? 1f : Biggest);
        float most = to - Right * size;                                     // the fuel ends before the pedal or the phone
        x = Mathf.Min(most, inside ? from + Left : wide * 0.5f + Beside) - wide * 0.5f;
    }
}
