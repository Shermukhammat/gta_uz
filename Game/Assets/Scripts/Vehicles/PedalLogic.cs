using UnityEngine;

/// Turns two pedals into forward, brake, reverse and hold, like the touch pedals of the game:
/// gas drives (or stops the car first when it rolls back), the brake pedal stops the car and then reverses,
/// no pedal at standstill = the car stays where it is, also on a hill.
/// With a manual gearbox they are two plain pedals (StepManual). Plain class, no scene.
public class PedalLogic
{
    const float Slow = 0.6f;              // m/s: counts as standing
    const float ReverseWait = 0.35f;      // s the brake must stay down after a stop before the car backs up
    const float ReverseTop = 10.5f;       // m/s
    const float HillAssist = 2.5f;        // s a manual car is held after a stop, to have time for clutch and gas

    float still, hold = 1f, assist;
    bool pedalWasUp, parked;

    /// New driver, new place or hand-over from traffic. A standing car is held at once, a rolling one is not braked.
    public void Reset(float speed = 0f) { still = 0f; parked = Mathf.Abs(speed) < Slow; hold = parked ? 1f : 0f; assist = 0f; pedalWasUp = true; }

    public CarControls Step(float dt, float gas, float brake, bool handbrake, float speed, bool occupied, AutoGearbox gearbox)
    {
        var c = new CarControls { handbrake = handbrake };
        if (!occupied) { hold = 1f; c.hold = 1f; return c; }

        bool slow = Mathf.Abs(speed) < Slow;
        still = slow ? still + dt : 0f;
        if (brake < 0.05f) pedalWasUp = true; else if (!slow) pedalWasUp = false;
        if (brake > 0.05f) gas = 0f;                                   // both pedals: the brake wins

        if (gas > 0.02f)
        {
            if (speed < -Slow) c.brake = gas;
            else { if (gearbox.Gear < 1) gearbox.Select(1, true); c.throttle = gas; }
        }
        else if (brake > 0.02f)
        {
            if (gearbox.Gear < 0 && speed < Slow) c.throttle = brake * 0.8f * Mathf.Clamp01((ReverseTop + speed) / 2.5f);
            else
            {
                c.brake = brake;
                if (slow && (pedalWasUp || still > ReverseWait)) gearbox.Select(-1, true);
            }
        }

        // With the handbrake on only after standing for a moment: a handbrake turn passes through zero too.
        bool stay = c.throttle <= 0.02f && slow && Mathf.Abs(speed) < 0.45f && (!handbrake || hold > 0f || still > 0.3f);
        hold = Mathf.MoveTowards(hold, stay ? 1f : 0f, dt * 7f);
        c.hold = hold;
        return c;
    }

    /// Manual gearbox: gas is gas, the brake only brakes, reverse comes from the lever. In neutral the car rolls on a hill.
    /// It is held while somebody has just got in, for a moment after a stop, in gear until the engine really pulls, and by a
    /// dead engine in gear. pull = part of its best torque that the engine sends through the clutch.
    public CarControls StepManual(float dt, float gas, float brake, bool handbrake, float speed, bool ownClutch, bool inGear, float pull, bool dead)
    {
        var c = new CarControls { throttle = gas, brake = brake, handbrake = handbrake };
        bool slow = Mathf.Abs(speed) < 0.45f;
        still = slow ? still + dt : 0f;
        if (gas > 0.05f || brake > 0.05f || !slow) parked = false;
        assist = slow && brake > 0.05f ? HillAssist : assist - dt;
        bool wait = parked || assist > 0f || (inGear && (!ownClutch || gas > 0.02f));
        bool stay = slow && (dead || (wait && pull < 0.08f)) && (!handbrake || hold > 0f || still > 0.3f);
        hold = Mathf.MoveTowards(hold, stay ? 1f : 0f, dt * (ownClutch && !stay ? 25f : 7f));      // lets go at once, so a stalling car can buck
        c.hold = hold;
        return c;
    }
}
