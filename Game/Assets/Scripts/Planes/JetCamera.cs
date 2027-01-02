using UnityEngine;

/// The view while flying: the main one behind and above the plane, one further away, and one from the pilot's seat. Swipe to look around: the view stays
/// there for a moment and swings back by itself (LookBack, the same rule as in the cars), a double tap brings it back at once. The camera button changes
/// the view at once and says its name.
[DefaultExecutionOrder(200)]
public class JetCamera : MonoBehaviour
{
    public enum View { Near, Far, Seat }
    public JetPilot pilot;
    public View view = View.Near;

    Camera cam;
    Quaternion turn;
    Vector2 orbit; readonly LookBack looked = new LookBack();
    float fov = 60f, back, shake, hang, down;
    Vector3 watch; bool watching;
    Vector3 from, fromLook; float fromFov, coming, takes, stays;
    float nearClip;

    /// A finger is on the free part of the screen (JetHud).
    public bool Finger;

    void Awake() { cam = GetComponent<Camera>(); nearClip = cam.nearClipPlane; }
    void OnDisable() { if (cam) cam.nearClipPlane = nearClip; watching = Finger = false; }

    public void Settle()
    {
        watching = false; looked.Reset(); orbit = Vector2.zero; back = coming = 0f;
        turn = pilot.Now.transform.rotation;
        LateUpdate();
    }

    /// The picture before showed this: the view stays there for a moment (until the plane rolls) and then swings round the plane to its own place.
    public void Arrive(Vector3 pos, Quaternion rot, float fov, float stay, float seconds)
    {
        var t = pilot.Now.transform; stays = stay; takes = seconds; coming = 1f; fromFov = fov;
        from = t.InverseTransformPoint(pos); fromLook = t.InverseTransformPoint(pos + rot * Vector3.forward * Vector3.Distance(pos, t.position));
    }

    static readonly string[] Names = { "asosiy", "uzoqdan", "kabina ichidan" };

    /// The camera button.
    public void Next()
    {
        view = (View)(((int)view + 1) % 3); back = coming = 0f; orbit = Vector2.zero; looked.Reset();
        Toast.Say("Kamera: " + Names[(int)view]);
    }

    /// Back to the normal place of this view.
    public void Behind() => looked.Home();

    /// Finger movement in pixels.
    public void Orbit(Vector2 d)
    {
        float k = 200f / Mathf.Max(1f, Screen.height);
        orbit.x = Mathf.Repeat(orbit.x + d.x * k + 180f, 360f) - 180f; orbit.y = Mathf.Clamp(orbit.y - d.y * k, -50f, 75f);
        if (view == View.Seat) orbit.x = Mathf.Clamp(orbit.x, -140f, 140f);
        looked.Touch();
    }

    const float Nod = 9.5f;                                // degrees he looks down in a cockpit
    float press;

    /// It hit something.
    public void Jolt(float hard) => shake = Mathf.Max(shake, Mathf.Clamp(hard * 0.06f, 0.15f, 1.6f));

    /// The jet is gone: stay and look at the fire.
    public void Watch(Vector3 at) { watching = true; watch = at; }

    void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (watching)
        {
            Vector3 d = transform.position - watch; if (d.magnitude < 26f) transform.position += (d.normalized + Vector3.up * 0.4f) * (9f * dt);
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(watch - transform.position), 1f - Mathf.Exp(-4f * dt));
            return;
        }
        var j = pilot.Now; if (!j) return;
        var f = j.Flight; var t = j.transform;
        orbit = looked.Step(orbit, Finger, f.Speed * 3.6f, Settings.FreeCamera, dt);
        Quaternion look = Quaternion.Euler(orbit.y, orbit.x, 0f);
        float burn = pilot.Input.burner ? 1f : 0f;
        hang = Mathf.Lerp(hang, f.grounded ? 0f : f.Jets * (1f - f.Lift), 1f - Mathf.Exp(-1.6f * dt));           // standing on its jets: higher, to see the place below it
        bool lands = f.Hover && !f.grounded && (pilot.Sinking || pilot.Input.rise < -0.05f);                    // it comes down: he sees the ring on the ground
        down = Mathf.Lerp(down, lands ? Mathf.InverseLerp(0.5f, 5f, j.Height) : 0f, 1f - Mathf.Exp(-(lands ? 1.5f : 1.1f) * dt));
        back = Mathf.Lerp(back, burn, 1f - Mathf.Exp(-2.2f * dt));
        shake = Mathf.Lerp(shake, Tremble(f, burn), 1f - Mathf.Exp(-5f * dt));
        Vector3 jolt = new Vector3(Mathf.PerlinNoise(Time.time * 17f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 19f) - 0.5f, 0f) * shake;

        if (view == View.Seat)
        {
            cam.nearClipPlane = 0.1f; bool room = j.cockpit;
            press = Mathf.Lerp(press, room && !f.grounded ? Mathf.Clamp(f.Load - 1f, -1.5f, 7f) * 0.006f : 0f, 1f - Mathf.Exp(-5f * dt));                    // the turn presses him into his seat
            Quaternion ahead = room ? look * Quaternion.Euler(Nod * Mathf.Cos(Mathf.Clamp(orbit.x, -90f, 90f) * Mathf.Deg2Rad), 0f, 0f) : look;               // his eyes rest between the sky and the screens
            transform.SetPositionAndRotation(j.eye.position + t.rotation * (jolt * 0.02f + Vector3.down * press), t.rotation * ahead);
            fov = room ? 57f + 5f * back : 64f + 6f * back;
        }
        else
        {
            cam.nearClipPlane = 0.5f;
            // Follows the nose with a little delay and leans only partly with the wings, so the turn is seen. In a loop it goes all the way round.
            Quaternion want = pilot.Stunt ? t.rotation : Quaternion.Euler(-f.pitch * 0.85f, f.heading, -f.bank * 0.35f);
            turn = Quaternion.Slerp(turn, want, 1f - Mathf.Exp(-(pilot.Stunt ? 4.5f : 5.5f) * dt));
            float away = j.length * (view == View.Near ? 1.12f : 1.9f) * (1f - 0.1f * down) + 3.5f * back, up = j.length * ((view == View.Near ? 0.27f : 0.5f) + 0.26f * hang + 0.3f * down);
            Quaternion q = turn * look;
            Vector3 middle = t.position + turn * Vector3.up * (j.length * 0.07f);
            Vector3 at = middle + q * new Vector3(0f, up, -away) + turn * jolt * 0.35f; q *= Quaternion.Euler(4f + 9f * hang + 34f * down, 0f, 0f);
            fov = Mathf.Lerp(56f, 68f, Mathf.InverseLerp(30f, 210f, f.Speed)) + 5f * back;
            if (coming > 0f) Swing(t, middle, ref at, ref q, dt);
            if (Physics.Linecast(middle + Vector3.up * 2f, at, out var hit, Layers.CameraMask, QueryTriggerInteraction.Ignore) && hit.collider.name != Jet.Border) at = hit.point + hit.normal * 0.6f;
            transform.SetPositionAndRotation(at, q);
            if (coming > 0f) { cam.fieldOfView = fov; return; }
        }
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-4f * dt));
    }

    /// Slow flight is calm. Only when the wings really let go it trembles a little, and a very little with the afterburner, in the hardest turns and on the runway.
    public static float Tremble(JetFlight f, float burner) =>
        0.1f * burner + (f.grounded ? Mathf.Clamp01(f.Speed / 70f) * 0.18f : 0.2f * Mathf.Clamp01((0.8f - f.Carried) / 0.25f) + 0.12f * Mathf.InverseLerp(5.5f, 8f, f.Load));

    /// On an arc round the plane, always with the plane in the picture.
    void Swing(Transform plane, Vector3 middle, ref Vector3 at, ref Quaternion q, float dt)
    {
        float k = 1f - coming; k = k * k * (3f - 2f * k);
        if (stays > 0f && pilot.Now.Flight.Speed < 0.5f) stays -= dt; else coming = Mathf.MoveTowards(coming, 0f, dt / takes);
        Vector3 a = plane.TransformPoint(from) - middle, b = at - middle, goal = at + q * Vector3.forward * b.magnitude;
        float yaw = Mathf.Atan2(a.x, a.z) * Mathf.Rad2Deg, far = Mathf.Lerp(new Vector2(a.x, a.z).magnitude, new Vector2(b.x, b.z).magnitude, k);
        yaw = (yaw + Mathf.DeltaAngle(yaw, Mathf.Atan2(b.x, b.z) * Mathf.Rad2Deg) * k) * Mathf.Deg2Rad;
        at = middle + new Vector3(Mathf.Sin(yaw) * far, Mathf.Lerp(a.y, b.y, k), Mathf.Cos(yaw) * far);
        q = Quaternion.LookRotation(Vector3.Lerp(plane.TransformPoint(fromLook), goal, k) - at, Vector3.up); fov = Mathf.Lerp(fromFov, fov, k);
    }
}
