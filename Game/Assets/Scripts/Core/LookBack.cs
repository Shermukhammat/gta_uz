using UnityEngine;

/// How the view behind a car or a plane finds its way back after the player has turned it with his finger. It stays as long as the finger is on the screen
/// and a moment longer, then it swings back behind the vehicle: it starts gently, ends gently and never jumps. That happens only while the vehicle moves,
/// standing still he looks around as long as he likes. With the free view (Settings.FreeCamera) it stays also while driving and only a thumb that slipped is
/// forgiven. Home() brings it back at once (double tap).
public class LookBack
{
    public const float Hold = 1.6f;              // seconds after the finger has left the screen
    public const float DrivesOff = 0.8f;         // seconds after driving off, when he had looked around before
    public const float Moves = 5f;               // km/h
    public const float Slip = 7f;                // degrees
    const float Calm = 3.1f, Quick = 6.5f;       // stiffness of the swing, 1/s

    float waited; Vector2 speed; bool calmly;
    public bool Homing { get; private set; }

    /// The player turns the view right now.
    public void Touch() { waited = 0f; speed = Vector2.zero; Homing = false; }
    /// Goes back now. calm: as gently as after driving off.
    public void Home(bool calm = false) { Homing = true; calmly = calm; }
    public void Reset() { Touch(); waited = Hold; }

    /// turned: degrees to the side and up or down, away from the normal place of the view. Returns where the view is now.
    public Vector2 Step(Vector2 turned, bool finger, float kmh, bool free, float dt)
    {
        if (finger) { Touch(); return turned; }
        bool moves = kmh > Moves; waited = moves ? waited + dt : Mathf.Min(waited + dt, Hold - DrivesOff);
        bool slip = free && !Homing, back = Homing || moves && waited > Hold && (!free || Mathf.Abs(turned.x) < Slip);
        if (!back || dt <= 0f) { if (!back) speed = Vector2.zero; return turned; }
        float w = Homing && !calmly ? Quick : Calm;
        turned.x = Swing(turned.x, ref speed.x, w, dt); if (!slip) turned.y = Swing(turned.y, ref speed.y, w, dt);
        if (Mathf.Abs(turned.x) + (slip ? 0f : Mathf.Abs(turned.y)) > 0.15f || speed.magnitude > 1f) return turned;
        Homing = false; speed = Vector2.zero; return slip ? new Vector2(0f, turned.y) : Vector2.zero;
    }

    /// A spring that never swings past its rest: exact for any length of a picture.
    public static float Swing(float x, ref float v, float w, float dt)
    {
        float j = v + w * x, e = Mathf.Exp(-w * dt);
        v = (v - w * j * dt) * e; return (x + j * dt) * e;
    }
}
