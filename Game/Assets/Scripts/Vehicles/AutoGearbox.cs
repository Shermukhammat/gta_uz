using UnityEngine;

/// A normal automatic: early shifts with a light foot, full revs with the pedal down, kick-down, engine braking before a
/// corner, no hunting. It shifts under power. Up: the next gear takes over with a slipping clutch, its pull glides from the
/// old level to the new one while the engine is led down to the new speed. Down: the engine revs up first, then the lower
/// gear takes over. Plain class, no scene.
public class AutoGearbox : Gearbox
{
    const float TakeOver = 0.14f;                  // s until the lower gear pulls fully after a shift down

    float sinceShift, hill, mood, limitTime, lowTime, biteStart, biteEnd;
    float shift = -1f, pullBefore, soft = 1f, softFrom;           // s since the shift began (-1 = none), Nm, 0..1, Nm
    int from, target = 1;
    bool downshift, sound, direct, light = true, kick;             // kick: the pedal has just been floored
    /// Part of the rev range used with the pedal on the floor. The player's gas button is always on the floor, so his car
    /// shifts a little earlier: the engine is heard working, but does not scream to the limit in every gear.
    public float top = 0.97f;

    /// During a shift this is the new gear.
    public override int Gear => target;
    public override bool Shifting => shift >= 0f;

    public override void Setup(CarSpec s)
    {
        base.Setup(s);
        direct = s.electric;
        biteStart = idle + 0.02f * redline; biteEnd = idle + 0.38f * (redline - idle);
        Select(1);
    }

    public override void Work(EngineModel engine, float wheelSpeed, float pedal, float strongest, float h, out float ratio, out float gas, out float grip)
    {
        ratio = Of(target); gas = pedal;
        if (direct) { grip = strongest; return; }                 // an electric motor always turns with the wheels
        // Like a torque converter: bites as the revs rise, lets go near idle.
        grip = strongest * Smooth((engine.Rpm - biteStart) / (biteEnd - biteStart));
        if (soft < 1f) { soft = Mathf.Min(1f, soft + h / TakeOver); grip = Mathf.Min(grip, Mathf.Lerp(softFrom, strongest, soft * soft)); }
        if (shift < 0f) return;

        float now = engine.Speed, aim = wheelSpeed * ratio, full = engine.FullTorque(engine.Rpm), drag = engine.Drag(engine.Rpm);
        if (shift == 0f) pullBefore = Mathf.Max(0f, pedal * (full + drag) - drag);
        shift += h;
        bool there = downshift ? now >= aim * 0.985f : now <= aim * 1.01f;
        if (there || aim * EngineModel.ToRpm < idle * 1.15f || shift > shiftTime * 3f)
        {
            shift = -1f; sinceShift = 0f; sound = true;
            if (downshift) { soft = 0f; softFrom = strongest * 0.12f; grip = Mathf.Min(grip, softFrom); }
            return;
        }

        float left = Mathf.Max(shiftTime - shift, 0.05f), turn = (aim - now) / left * engine.Inertia;       // Nm that lead the engine there in time
        if (downshift)
        {
            // The old gear still pulls a little while the engine frees itself and revs up.
            ratio = Of(from);
            grip = Mathf.Min(grip, 0.4f * Mathf.Max(0f, pedal * (full + drag) - drag));
            gas = Mathf.Max(pedal, Mathf.Clamp01((grip + turn + drag) / (full + drag)));
            return;
        }
        // Same pull at the wheels as in the old gear, gliding to what the engine gives in the new one.
        float aimRpm = aim * EngineModel.ToRpm, dragThen = engine.Drag(aimRpm), then = Mathf.Max(0f, pedal * (engine.FullTorque(aimRpm) + dragThen) - dragThen);
        grip = Mathf.Min(strongest, Mathf.Lerp(pullBefore * Of(from) / ratio, then, Smooth(shift / shiftTime)));
        gas = Mathf.Clamp((grip + turn + drag) / (full + drag), 0f, pedal);
    }

    /// Puts a gear in at once (spawn, hand-over, forward / reverse at standstill).
    public void Select(int gear, bool heard = false)
    {
        from = target = Mathf.Clamp(gear, -1, Count);
        shift = -1f; soft = 1f; sinceShift = 0f; downshift = false; limitTime = hill = lowTime = 0f; sound = heard;
    }

    /// Best gear for driving along at this wheel speed.
    public int GearFor(float wheelRpm, float throttle)
    {
        for (int g = 1; g < Count; g++) if (wheelRpm * Of(g) < UpAt(throttle) * 0.92f) return g;
        return Count;
    }

    /// Engine speed for the next gear: a light foot shifts early, a heavy one uses the whole range.
    public float UpAt(float throttle)
    {
        float t = Mathf.Clamp01((throttle - 0.2f) / 0.75f);
        return Mathf.Lerp(idle + 0.34f * (redline - idle), redline * top, t * t * (3f - 2f * t));
    }

    /// wheelRpm: turns of the driven wheels as the road sees them (from the car speed, not from a spinning wheel).
    /// hold: sliding or cornering hard, so leave the gear alone.
    public void Step(float dt, float wheelRpm, float throttle, float brake, bool hold, bool limiting)
    {
        WentIn = sound; sound = false;
        sinceShift += dt;
        hill = Mathf.Max(0f, hill - dt);
        limitTime = limiting ? limitTime + dt : 0f;
        // What the driver has in mind: up with the pedal, slowly down after it. Phone pedals are on or off, so the gears
        // must not follow every tap.
        mood = Mathf.MoveTowards(mood, throttle, dt * (throttle > mood ? 4f : 0.42f));
        if (throttle < 0.5f) { light = true; kick = false; } else if (throttle > 0.8f && light) { light = false; kick = true; }

        if (Shifting) return;
        if (target < 1) return;

        float rpm = wheelRpm * Of(target), up = UpAt(mood);

        // up
        if (target < Count)
        {
            bool go = rpm > up && sinceShift > 0.35f && brake < 0.05f && (!hold || rpm > Mathf.Min(redline * 0.86f, redline * top * 1.12f));     // no shift in the middle of a bend, unless it screams
            if (throttle < 0.05f && mood > 0.3f) go = false;                      // just let go: keep the engine braking
            if (hill > 0f && throttle > 0.5f && rpm < redline * (top - 0.01f)) go = false;
            if (limitTime > 0.7f || rpm > redline * 1.03f) go = true;             // on the limiter for too long
            if (go) { Begin(target + 1, false); return; }
        }

        // down
        if (target > 1 && sinceShift > (kick ? 0.05f : throttle > 0.8f ? 0.45f : 0.7f) && !hold)
        {
            float low = Mathf.Lerp(idle + 0.12f * (redline - idle), idle + 0.36f * (redline - idle), brake);
            float room = brake > 0.05f ? redline * 0.72f : UpAt(throttle) * 0.88f;
            float want = UpAt(throttle) * Mathf.Lerp(0.55f, 0.84f, throttle);
            int g = target;
            while (g > 1)
            {
                float after = wheelRpm * Of(g - 1);
                if (after > room || !(wheelRpm * Of(g) < low || (throttle > 0.05f && after < want))) break;
                g--;
                if (throttle < 0.8f) break;                       // only a kick-down skips gears
            }
            lowTime = g != target ? lowTime + dt : 0f;
            if (lowTime > 0.09f)                                  // not for the short dip in speed when hitting something
            {
                if (throttle > 0.6f && !downshift && sinceShift < 4f) hill = 4f;   // went up and lost speed: a hill, stay down
                Begin(g, true);
            }
        }
    }

    void Begin(int gear, bool down) { from = target; target = gear; downshift = down; shift = 0f; soft = 1f; limitTime = lowTime = 0f; if (down) kick = false; }
}
