using UnityEngine;

/// The way down with a catapult seat and a parachute: rocket, a short fall, and then one glides to where the stick points. Plain numbers, no scene.
public class Chute
{
    public enum Phase { Rocket, Fall, Glide, Down }

    public const float Burns = 0.42f, Opens = 1.15f, Sinks = 5.4f;     // s the rocket burns, s after the start the parachute comes out, m/s down below it
    const float Push = 128f, Unfolds = 1.2f;                          // m/s2 of the rocket, s until it is round

    public Phase Now { get; private set; }
    public Vector3 position, velocity;
    /// Where he looks, degrees.
    public float heading;
    /// 0 = packed, 1 = round.
    public float Open { get; private set; }
    /// How he swings below it, degrees: forwards and to the right.
    public Vector2 Swing { get; private set; }
    /// Seconds since he pulled the handle.
    public float Age { get; private set; }
    Vector3 up; Vector2 swingSpeed;

    public Chute(Vector3 at, Vector3 speed, Vector3 up, float heading) { position = at; velocity = speed; this.up = (up + Vector3.up * 0.35f).normalized; this.heading = heading; if (this.up.y < 0.1f) this.up = new Vector3(this.up.x, 0.1f, this.up.z).normalized; }

    /// way = where he wants to go, in the world, up to 1 long. ground = what is below his feet.
    /// High up he comes down quicker, so that it does not take minutes; near the ground it is soft.
    public static float Falls(float above) => Mathf.Lerp(Sinks, 17f, Mathf.InverseLerp(45f, 260f, above));

    public void Step(float dt, Vector3 way, float ground)
    {
        if (Now == Phase.Down || dt <= 0f) return;
        Age += dt; Vector3 before = velocity; way.y = 0f; way = Vector3.ClampMagnitude(way, 1f);
        if (Now == Phase.Rocket)
        {
            velocity += up * (Push * Mathf.Min(dt, Mathf.Max(0f, Burns - Age + dt))); Air(dt, 0.0022f); velocity.y -= 9.81f * dt;
            if (Age >= Burns) Now = Phase.Fall;
        }
        else
        {
            if (Now == Phase.Fall && Age >= Opens) Now = Phase.Glide;
            if (Now == Phase.Glide) Open = Mathf.MoveTowards(Open, 1f, dt / Unfolds);
            velocity.y -= 9.81f * dt * (1f - Open); Air(dt, 0.0022f);
            if (Open > 0f)
            {
                // The round cloth takes the speed away and then carries him, a little faster ahead when he pulls.
                if (way.magnitude > 0.1f) heading = Mathf.MoveTowardsAngle(heading, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 70f * Open * dt);
                float a = heading * Mathf.Deg2Rad; Vector3 want = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (1.5f + 5.5f * way.magnitude) + Vector3.down * Falls(position.y - ground);
                velocity = Vector3.Lerp(velocity, want, 1f - Mathf.Exp(-2.6f * Open * Open * dt));
            }
        }
        // He hangs below it like a weight on a string.
        Vector3 pull = (velocity - before) / dt; float h = heading * Mathf.Deg2Rad; Vector3 f = new Vector3(Mathf.Sin(h), 0f, Mathf.Cos(h)), r = new Vector3(f.z, 0f, -f.x);
        Vector2 goal = new Vector2(Mathf.Clamp(-Vector3.Dot(pull, f) * 1.6f, -40f, 40f), Mathf.Clamp(-Vector3.Dot(pull, r) * 1.6f, -40f, 40f)) * Open;
        swingSpeed += (goal - Swing) * (6f * dt); swingSpeed *= Mathf.Exp(-1.1f * dt); Swing = Vector2.ClampMagnitude(Swing + swingSpeed * dt * 2.2f, 48f);
        position += velocity * dt;
        if (Now != Phase.Rocket && velocity.y <= 0f && position.y <= ground) { position.y = ground; Now = Phase.Down; }
    }

    void Air(float dt, float k) => velocity -= velocity * Mathf.Min(0.9f, velocity.magnitude * k * dt);
}
