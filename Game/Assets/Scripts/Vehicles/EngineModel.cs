using UnityEngine;

/// Petrol or diesel engine: torque curve, idle control, rev limiter, engine braking, start, stall and stop. Or an electric motor.
/// Speed is in rad/s inside, rpm outside. Plain class, no scene.
public class EngineModel
{
    public const float ToRpm = 60f / (2f * Mathf.PI);
    const int Step = 100;                          // rpm between two table entries
    const float CutTime = 0.055f;                  // s without spark each time it hits the limiter: the stutter
    const float BatteryTakes = 36.3f;              // W an electric car can put back into its battery, for each kg it weighs: a heavy one has a large battery
    const float LightFoot = 0.22f;                 // pedal of an electric car at which it neither pulls nor brakes

    float[] table;                                 // full-throttle torque
    float idle, redline, inertia, brakeAtRedline, most;
    float startTime, cut, sinceCut = 9f;
    /// Seconds the starter motor turns the engine, and seconds the engine then needs to run by itself.
    public const float Crank = 0.62f, Flare = 0.38f;

    public float Speed { get; private set; }       // rad/s
    public float Rpm => Speed * ToRpm;
    public bool On { get; private set; }
    /// On the limiter now or a moment ago.
    public bool Limiting => sinceCut < 0.15f;
    /// The starter motor is turning it.
    public bool Starting => startTime > 0f;
    public float Load { get; private set; }        // 0..1, 0 = pulled along by the car
    public float Inertia => inertia;
    public float MaxTorque { get; private set; }
    public float Idle => idle;
    public float Redline => redline;
    /// An electric motor: it stands still with the car, needs no starter, turns both ways, and gives power back when the foot comes off.
    public bool Electric { get; private set; }
    /// Nm with which an electric motor brakes the car right now.
    public float Back { get; private set; }

    public void Setup(CarSpec s)
    {
        Electric = s.electric; most = BatteryTakes * s.mass;
        idle = Electric ? 0f : s.idleRpm; redline = s.redlineRpm; inertia = Mathf.Max(0.02f, s.engineInertia); brakeAtRedline = s.engineBrake;
        table = new float[Mathf.CeilToInt(redline * 1.2f / Step) + 2];
        MaxTorque = 1f;
        for (int i = 0; i < table.Length; i++)
        {
            table[i] = Mathf.Max(0f, s.torque.Evaluate(i * Step));
            MaxTorque = Mathf.Max(MaxTorque, table[i]);
        }
    }

    /// Torque with the pedal down (Nm).
    public float FullTorque(float rpm)
    {
        float f = Mathf.Clamp(rpm / Step, 0f, table.Length - 1.001f);
        int i = (int)f;
        return table[i] + (table[i + 1] - table[i]) * (f - i);
    }

    /// Friction and pumping losses with the pedal up (Nm). They grow fast with the revs: a low gear at speed brakes hard.
    public float Drag(float rpm)
    {
        if (Electric) return GiveBack(rpm);
        float k = Mathf.Clamp(rpm / redline, 0f, 1.3f);
        return brakeAtRedline * (0.26f + 0.18f * k + 0.56f * k * k);
    }

    public void SetOn(bool on, bool instantly)
    {
        if (on == On && !instantly) return;
        On = on; cut = 0f; startTime = on && !instantly && !Electric ? Crank + Flare : 0f;
        if (instantly && !Electric) Speed = on ? idle / ToRpm : 0f;
    }

    /// Braking of an electric motor: the same at every town speed, less on a fast road because the battery takes only so much, and it
    /// fades out just before the car stands.
    float GiveBack(float rpm) => Mathf.Min(brakeAtRedline, most * ToRpm / Mathf.Max(rpm, 1f)) * Mathf.Clamp01((rpm - 90f) / 600f);

    float Motor(float throttle)
    {
        float rpm = Rpm, fast = Mathf.Abs(rpm);
        Load = On ? throttle : 0f;
        Back = On ? GiveBack(fast) * (1f - Mathf.Clamp01(throttle / LightFoot)) : 0f;
        return (On ? throttle * FullTorque(fast) : 0f) - Mathf.Sign(rpm) * Back - Mathf.Clamp(rpm * 0.02f, -1.5f, 1.5f);
    }

    /// The rolling car has turned a dead engine fast enough: it runs again.
    public void Catch() { On = true; cut = startTime = 0f; }

    /// Used when a moving car is handed over to the physics.
    public void MatchRpm(float rpm) => Speed = Mathf.Clamp(rpm, On ? idle : 0f, redline) / ToRpm;

    /// Torque at the flywheel before the clutch. throttle 0..1.
    public float Torque(float throttle, float h)
    {
        if (Electric) return Motor(throttle);
        float rpm = Rpm, drag = Drag(rpm);
        if (!On) { Load = 0f; return rpm > 1f ? -drag * 1.8f : 0f; }
        if (startTime > 0f)
        {
            // starter motor turns it to 250 rpm, then the engine catches and flares a little above idle
            startTime -= h; Load = 0.25f;
            return startTime > Flare ? (250f - rpm) * inertia * 0.95f : FullTorque(rpm) * (rpm < idle * 1.3f ? 0.55f : 0f) - drag;
        }
        if (rpm > redline * 1.01f && cut <= 0f) cut = CutTime;
        bool dead = cut > 0f;
        if (dead) { cut -= h; sinceCut = 0f; throttle = 0f; } else sinceCut += h;

        float full = FullTorque(rpm);
        // The idle control has only a little air to give, and far below idle the engine hardly fires any more.
        float keepIdle = Mathf.Clamp(drag / (full + drag) + (idle - rpm) / 220f, 0f, 0.5f);
        if (rpm > idle * 1.25f) keepIdle = 0f;
        float t = Mathf.Max(throttle, keepIdle), weak = Mathf.Clamp01(rpm / (idle * 0.62f));
        Load = dead ? 0f : throttle;
        return t * (full * weak * weak + drag) - drag;
    }

    public void Turn(float torque, float h)
    {
        Speed += torque / inertia * h;
        if (!Electric && Speed < 0f) Speed = 0f;
    }
}
