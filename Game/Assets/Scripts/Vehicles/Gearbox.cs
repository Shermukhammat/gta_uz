using UnityEngine;

/// The gears of a car, and what the driveline has to know about any gearbox. Plain class, no scene.
public abstract class Gearbox
{
    float[] gears;
    float reverse, final;
    protected float idle, redline, shiftTime;

    public virtual void Setup(CarSpec s)
    {
        gears = s.gears; reverse = s.reverseGear; final = s.finalDrive;
        shiftTime = Mathf.Max(0.08f, s.shiftTime); idle = s.idleRpm; redline = s.redlineRpm;
    }

    public int Count => gears.Length;
    /// Engine turns per wheel turn. 0 = neutral, negative = reverse.
    public float Of(int gear) => gear == 0 ? 0f : gear < 0 ? -reverse * final : gears[Mathf.Min(gear, gears.Length) - 1] * final;

    /// The gear that is in: -1 reverse, 0 neutral, 1.. forward.
    public abstract int Gear { get; }
    public abstract bool Shifting { get; }
    /// The driveline asks this in every inner step: engine turns per wheel turn now, what the engine gets of the driver's
    /// throttle, and how much torque the clutch can hold (Nm, at most strongest). wheelSpeed: driven wheels, rad/s.
    public abstract void Work(EngineModel engine, float wheelSpeed, float pedal, float strongest, float h, out float ratio, out float gas, out float grip);
    /// A gear went in during the last step.
    public bool WentIn { get; protected set; }

    protected static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
}
