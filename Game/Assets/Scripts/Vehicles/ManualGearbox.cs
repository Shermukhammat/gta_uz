using UnityEngine;

/// A gearbox shifted by the driver. Either the car works the clutch by itself, like a quick human foot, or the driver has a
/// clutch pedal and has to do it right. A gear that does not fit the speed grinds and stays out: the gearbox is in neutral
/// until the lever is moved or the gear fits. Plain class, no scene.
public class ManualGearbox : Gearbox
{
    /// Clutch pedal: below BiteHigh it starts to hold, at BiteLow it holds fully.
    public const float BiteHigh = 0.55f, BiteLow = 0.25f;
    const float MostRevs = 1.10f;                             // of the redline: what a driver may force on the engine
    const float ReverseBelow = 5f / 3.6f, ForwardAbove = -8f / 3.6f;      // m/s
    const float FootDown = 0.06f;                             // s to press the clutch
    const float SynchroTime = 0.12f;                          // s from gate to gate with an own clutch pedal
    const float PassNeutral = 0.5f;                           // s: a lever on its way from one gear to the next

    int gear, lever, before;
    float timer, length, foot = 1f, pedal, speed, wheelRpm, inNeutral = 9f;
    bool own, isIn, locked, refused;

    public override int Gear => gear;
    public override bool Shifting => timer > 0f;

    /// A gear ground and stayed out during the last step.
    public bool Ground { get; private set; }
    /// The lever is at a gear that does not go in.
    public bool Refused => refused;
    /// The engine is free to run or to start: neutral, clutch pressed, or a clutch that the car works by itself.
    public bool Open => gear == 0 || !own || pedal >= BiteHigh;

    /// This gear at once, without a change (spawn, switching over from the automatic).
    public void Put(int g)
    {
        gear = lever = Mathf.Clamp(g, -1, Count);
        timer = 0f; foot = 1f; pedal = 0f; inNeutral = 9f; locked = refused = false; WentIn = Ground = false;
    }

    /// want = place of the lever. ownFoot: the driver works the clutch, clutch = his pedal, 1 = pressed.
    /// wheelRpm: turns of the driven wheels as the road sees them, negative when rolling back.
    public void Step(float dt, int want, bool ownFoot, float clutch, float forwardSpeed, float roadRpm)
    {
        WentIn = Ground = false;
        speed = forwardSpeed; wheelRpm = roadRpm; inNeutral += dt;
        if (ownFoot != own) { own = ownFoot; timer = 0f; foot = 1f; }
        pedal = own ? Mathf.MoveTowards(pedal, Mathf.Clamp01(clutch), dt * 15f) : 0f;

        want = Mathf.Clamp(want, -1, Count);
        if (want != lever) { lever = want; refused = false; if (lever != gear || timer > 0f) Begin(); }
        else if (refused && timer <= 0f && (!own || pedal >= BiteHigh) && Fits(lever)) Begin();      // still pushed against the gate: now it slips in

        if (timer <= 0f) { foot = 1f; return; }
        timer = Mathf.Max(0f, timer - dt);
        float done = 1f - timer / length;
        if (own)
        {
            if (timer > 0f) return;
            if (pedal >= BiteHigh && Fits(lever)) GoIn(); else Refuse();
        }
        else if (!isIn)
        {
            foot = Mathf.Max(0f, foot - dt / FootDown);
            if (foot <= 0f) gear = 0;
            if (done >= 0.5f) { if (Fits(lever)) GoIn(); else Refuse(); }
        }
        else foot = Smooth((done - 0.5f) * 2f);
    }

    void Begin()
    {
        bool neverLeft = timer > 0f && !isIn;                 // another gear while the lever was still on its way
        if (lever == 0)
        {
            if (gear != 0) { before = gear; inNeutral = 0f; }
            gear = 0; timer = 0f; foot = 1f; refused = locked = false;
            return;
        }
        if (!neverLeft && (gear != 0 || inNeutral > PassNeutral)) before = gear;
        refused = false; isIn = false; locked = false;
        if (own)
        {
            gear = 0;
            if (pedal < BiteHigh) { Refuse(); return; }
            timer = length = SynchroTime;
        }
        else if (!neverLeft) timer = length = Mathf.Clamp(shiftTime, 0.26f, shiftTime > 0.5f ? 0.38f : 0.35f);
    }

    void GoIn() { gear = lever; isIn = WentIn = true; locked = false; }

    void Refuse() { gear = 0; timer = 0f; foot = 1f; refused = Ground = true; }

    /// Would the engine survive this gear at this speed? Reverse goes in only near standstill.
    bool Fits(int g) => g == 0 || (g < 0 ? speed < ReverseBelow : speed > ForwardAbove) && Mathf.Abs(wheelRpm * Of(g)) < redline * MostRevs;

    public override void Work(EngineModel engine, float wheelSpeed, float pedalGas, float strongest, float h, out float ratio, out float gas, out float grip)
    {
        ratio = Of(gear); gas = pedalGas;
        // The car's own foot lifts for a higher gear, also while the lever passes neutral. For a lower gear the driver's gas
        // lets the revs rise in between.
        if (!own && timer > 0f && before > 0 && Mathf.Abs(Of(lever)) < Mathf.Abs(Of(before))) gas *= Smooth((1f - timer / length - 0.6f) / 0.4f);
        else if (!own && gear == 0 && lever == 0 && inNeutral < PassNeutral && speed > 2f) gas = 0f;
        grip = strongest * Share(engine.Rpm, wheelSpeed * ratio * EngineModel.ToRpm, gas);
    }

    /// How firmly the clutch holds, 0 .. 1. Revs of the engine and of the gearbox behind the clutch.
    float Share(float engineRpm, float gearboxRpm, float gas)
    {
        if (gear == 0) return 0f;
        if (own) return Smooth((BiteHigh - pedal) / (BiteHigh - BiteLow));

        // Closed as long as the engine can take it. With gas it is allowed to labour, without gas the clutch opens near idle.
        float least = idle * (gas > 0.02f ? 0.72f : 1.02f);
        if (locked && gearboxRpm > least) return foot;
        locked = false;
        if (gas <= 0.02f && gearboxRpm < least) return 0f;
        // Pulling away: slips, with fewer revs the higher the gear.
        float top = redline - idle, start = gear < 2 ? idle + 0.02f * redline : idle * (gear == 2 ? 0.95f : 0.9f);
        float end = gear < 2 ? idle + 0.38f * top : gear == 2 ? idle + 0.2f * top : idle * 1.4f;
        if (foot >= 1f && Mathf.Abs(engineRpm - gearboxRpm) < 60f && gearboxRpm > least * 1.15f) locked = true;
        return foot * Smooth((Mathf.Max(engineRpm, gearboxRpm) - start) / (end - start));
    }
}
