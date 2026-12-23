using UnityEngine;

/// Numbers of one tyre. Made from the CarSpec by CarDynamics.
public struct TyreSpec
{
    public float grip;          // best friction on dry asphalt at the reference load
    public float refLoad;       // N, load where "grip" is exact
    public float loadLoss;      // part of the friction lost when the load doubles
    public float peakAngle;     // tan of the slip angle with the best side grip
    public float peakRatio;     // slip ratio with the best pull
    public float relaxLong;     // metres to roll until the pull has built up
    public float relaxSide;     // metres to roll until the side force has built up
}

/// How a tyre turns slip into grip. Plain maths, no scene.
/// Slip is counted in "peaks": rho = 1 is the slip with the most grip, more than 1 is sliding.
public static class TyreModel
{
    // sin(C * atan(B * rho)): steep at first, best at rho = 1, then a gentle fall so slides can be caught.
    const float FirmC = 1.45f, LooseC = 1.12f;
    static readonly float FirmB = Mathf.Tan(Mathf.PI / (2f * FirmC)), LooseB = Mathf.Tan(Mathf.PI / (2f * LooseC));

    /// Share of the best grip (0..1). On loose ground a sliding tyre digs in and hardly loses grip.
    public static float Curve(float rho, bool loose = false) => loose
        ? Mathf.Sin(LooseC * Mathf.Atan(LooseB * rho))
        : Mathf.Sin(FirmC * Mathf.Atan(FirmB * rho));

    /// Slope of the curve at rho = 0.
    public static float Stiffness(bool loose) => loose ? LooseB * LooseC : FirmB * FirmC;

    /// Loose ground needs more slip for its best grip.
    public static float SlipScale(bool loose) => loose ? 1.9f : 1f;

    /// Friction gets lower as the load grows: this is why weight transfer costs grip.
    public static float Friction(in TyreSpec t, float load)
        => t.grip * Mathf.Clamp(1f - t.loadLoss * (load / t.refLoad - 1f), 0.55f, 1.12f);
}
