using UnityEngine;

/// The plane stands on its jets: its nozzle turns down and the fan behind the cockpit blows down too (F-35). The lever lifts it, the stick moves it over the ground and turns
/// its nose, and who lets go of everything stays where he is. Back on its wings it gathers speed by itself and keeps its height.
public partial class JetFlight
{
    const float Turns = 2.4f;                                                       // s until the doors are open and the nozzle looks down
    const float Forth = 16f, Back = 8f, Up = 9f, Down = 7f;                         // m/s with the stick or the lever at its end
    const float Spin = 50f;                                                         // degrees a second on the spot

    /// He wants to stand in the air.
    public bool Hover { get; private set; }
    /// How far the nozzle is turned down and the doors are open. 1 = the jets carry the whole plane.
    public float Jets { get; private set; }
    /// Out of this it comes down by itself: too slow for its wings, and nothing else carries it.
    public float Carried => Mathf.Clamp01(Lift + Jets);

    float turning;

    /// False = this plane cannot do it.
    public bool SetHover(bool on) { if (!numbers.hovers) return false; Hover = on; return true; }

    /// Nobody sits in it any more.
    public void Close(float dt) { Hover = false; Jets = Mathf.MoveTowards(Jets, 0f, dt / Turns); }

    /// True = this step is flown on the jets. room = free metres before it, the way it moves.
    bool OnJets(float dt, JetInput i, float ground, float highest, float room)
    {
        if (!numbers.hovers) return false;
        if (dead || dry || spins || Lies) { Hover = false; Jets = Mathf.Max(0f, Jets - dt * 1.5f); return false; }
        if (i.burner) Hover = false;
        // Too slow for its wings: before it falls it stands on its jets.
        else if (!Hover && Jets <= 0f && !grounded && Lift < 0.7f && HeightOver(ground) > 8f && !i.stunt) Hover = true;
        if (!Hover && Jets <= 0f) return false;
        Jets = Mathf.MoveTowards(Jets, Hover ? 1f : grounded ? 0f : 1f - Lift, dt / Turns);
        if (!Hover && (grounded || Lift >= 1f)) return false;
        float want = grounded ? 0.3f + 0.15f * Jets + 0.3f * Mathf.Max(0f, i.rise) : Hover ? 0.82f + 0.12f * i.rise : 1f;
        Power = Mathf.MoveTowards(Power, want, dt / numbers.spool); Burner = Mathf.MoveTowards(Burner, i.burner ? 1f : 0f, dt * 2.5f);
        rollSpeed = pitchSpeed = 0f;
        if (grounded) Stand(dt, i); else Hang(dt, i, ground, highest, room);
        return true;
    }

    /// On its wheels, and the jets blow down already.
    void Stand(float dt, JetInput i)
    {
        Vector3 nose = Flat(Forward); float v = Mathf.MoveTowards(Vector3.Dot(velocity, nose), 0f, numbers.brakes * dt);
        velocity = nose * v; turning = 0f; pitch = Mathf.MoveTowards(pitch, 0f, 16f * dt); bank = Mathf.MoveTowards(bank, 0f, 60f * dt);
        if (i.rise > 0.08f && Jets >= 1f && Mathf.Abs(v) < 1f) { grounded = false; velocity.y = 0.3f; }
    }

    void Hang(float dt, JetInput i, float ground, float highest, float room)
    {
        bool back = !float.IsNaN(forcedHeading);                                    // the edge of the world
        if (back) { i.roll = Mathf.Clamp(Mathf.DeltaAngle(heading, forcedHeading) / 25f, -1f, 1f); i.pitch = 1f; }
        Vector3 nose = Flat(Forward), side = new Vector3(nose.z, 0f, -nose.x);
        float v = Vector3.Dot(velocity, nose), slip = Vector3.Dot(velocity, side), h = Mathf.Max(0f, HeightOver(ground)), over = Mathf.Min(h, HeightOver(highest)), fast = Mathf.InverseLerp(15f, 65f, v);

        // Over the ground.
        float want, hard;
        if (Hover)
        {
            want = i.brake ? 0f : i.pitch * (i.pitch > 0f ? Forth : Back);
            if (i.rise < -0.1f) want *= Mathf.Clamp01((h - 0.5f) / 8f);             // he lands: no more rolling
            want = Mathf.Clamp(want, -Mathf.Max(0f, room - 2f) / 1.4f, Mathf.Max(0f, room - 2f) / 1.4f);
            hard = Mathf.Abs(want) > Mathf.Abs(v) && want * v >= 0f ? 5f : Mathf.Lerp(9f, 17f, fast) * (i.brake ? 1.35f : 1f);
            if (Jets < 1f && v > 20f && v < numbers.liftOff * 1.2f) hard = 0f;      // the wings are still needed
        }
        else
        {
            bool free = over > 3f;                                                  // first over what stands there, then away
            want = i.brake ? 0f : free ? numbers.liftOff * 1.3f : Mathf.Min(v, 5f);
            hard = free && !i.brake ? numbers.push * 1.1f + 6f * Burner : 11f;
        }
        v = Mathf.MoveTowards(v, want, hard * dt); slip *= Mathf.Exp(-Mathf.Lerp(3f, 5f, Lift) * dt);

        // Up and down. It climbs by itself over cars, fences and trees; before a house it stops (room).
        float rise, flat = new Vector2(v, slip).magnitude;
        if (Hover)
        {
            rise = i.rise * (i.rise > 0f ? Up : Down);
            float keep = Mathf.Min(4f, flat * 0.25f); if (over < keep && over > -6f) rise = Mathf.Max(rise, Mathf.Min(8f, (keep - over) * 1.5f));
        }
        else rise = over < Low + 2f ? Mathf.Clamp((Low + 4f - over) * 0.9f, 0f, 14f) : i.pitch * Up;
        if (h > ceiling) rise = Mathf.Min(rise, 0f);
        rise = Mathf.Max(rise, -(0.8f + 0.32f * h));                                // every landing is soft
        float held = Carried, pull = Mathf.Lerp(9f, 32f, Mathf.InverseLerp(4f, 14f, rise - velocity.y));           // out of a dive the wings help
        float y = Mathf.MoveTowards(velocity.y, rise, pull * held * dt) - Gravity * (1f - held) * dt;

        // Round, and how it leans: a little on the spot, like an aeroplane as long as it is fast. Level before the wheels touch.
        turning = Mathf.MoveTowards(turning, i.roll * Mathf.Lerp(Spin, numbers.turn, fast), 130f * dt);
        heading = Mathf.Repeat(heading + turning * dt, 360f);
        float level = Mathf.Clamp01((h - 0.5f) / 5f), ease = 1f - Mathf.Exp(-3.5f * dt);
        float nod = Hover ? Mathf.Clamp((v - want) * 0.32f, -5f, 13f) : 6f * Lift;
        bank = Mathf.Lerp(bank, i.roll * Mathf.Lerp(6f, 50f, fast) * level, ease); pitch = Mathf.Lerp(pitch, nod * level, ease);
        velocity = nose * v + side * slip + Vector3.up * y;
    }
}
