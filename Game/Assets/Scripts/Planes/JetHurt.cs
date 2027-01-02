using UnityEngine;

/// A damaged plane in the air and on its belly.
public partial class JetFlight
{
    public const float Crushes = 30f;                         // m/s down: nothing is left of it
    const float Legs = 16f;                                   // and from here the legs break

    /// Lost lift: -1 = the left outer wing is gone, 1 = the right one.
    public float lame;
    /// No engine any more.
    public bool dead;
    /// No fuel (JetTank).
    public bool dry;
    /// Half a wing is gone: nobody can hold it.
    public bool spins;
    /// Metres from its middle down to its belly.
    public float belly = 1.1f;
    /// It lies on its belly and slides until it stops. It never flies again like this.
    public bool Lies { get; private set; }
    /// How hard the ground just was, m/s. The plane reads it and sets it back.
    public float Bump { get; set; }

    /// The speed at which what is left of its wings carries it.
    float Off => numbers.liftOff * (1f + 0.2f * Mathf.Abs(lame));
    float Foot => Lies || !gearDown ? belly : numbers.stand;

    void Mend() { lame = Bump = 0f; dead = spins = Lies = false; }

    /// The ground took it harder than wheels stand. False = that was the end.
    bool Crash(float low)
    {
        float hard = -velocity.y + Mathf.Max(0f, Mathf.Abs(bank) - 38f) * 0.22f + Mathf.Max(0f, -14f - pitch) * 0.25f;
        if (hard > Crushes) return false;
        Lies = !gearDown || hard > Legs; Bump = Mathf.Max(hard, 1f); grounded = true; forcedHeading = float.NaN; Hover = false; if (Lies) dead = true;
        velocity.y = 0f; velocity *= Lies ? 0.92f : 0.97f; position.y = Mathf.Max(position.y, low);
        return true;
    }

    /// Over and over towards the side without a wing, nose down.
    void Tumble(float dt)
    {
        float side = lame == 0f ? 1f : Mathf.Sign(lame); rollSpeed = Mathf.MoveTowards(rollSpeed, side * 210f, 260f * dt);
        Set(Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Forward, Vector3.down), 0.35f * dt) * Rotation * Quaternion.Euler(-12f * dt, 0f, -rollSpeed * dt));
    }

    /// It was pushed: from now on its nose looks where it goes, as far as a push can turn it.
    public void Bounce(Vector3 v)
    {
        velocity = v; if (v.magnitude < 3f) return;
        Vector3 d = v.normalized; heading += Mathf.Clamp(Mathf.DeltaAngle(heading, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg), -30f, 30f); if (!grounded) pitch = Mathf.MoveTowards(pitch, Mathf.Asin(Mathf.Clamp(d.y, -1f, 1f)) * Mathf.Rad2Deg, 25f);
    }

    /// A wing caught on something: it swings to that side.
    public void Yank(int side, float much) { heading += side * 11f * much; if (!grounded) bank += side * 24f * much; velocity *= 1f - 0.15f * much; }
}
