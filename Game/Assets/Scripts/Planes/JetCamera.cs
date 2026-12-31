using UnityEngine;

/// The view while flying: close behind, further behind, or from the pilot's seat. Swipe to look around: the view stays there
/// (Settings.FreeCamera), a double tap brings it back. The camera button changes the view at once and says its name.
[DefaultExecutionOrder(200)]
public class JetCamera : MonoBehaviour
{
    public enum View { Near, Far, Seat }
    public JetPilot pilot;
    public View view = View.Near;

    Camera cam;
    Quaternion turn;
    Vector2 orbit; float touched; bool homing;
    float fov = 60f, back, shake;
    Vector3 watch; bool watching;
    float nearClip;

    void Awake() { cam = GetComponent<Camera>(); nearClip = cam.nearClipPlane; }
    void OnDisable() { if (cam) cam.nearClipPlane = nearClip; watching = false; }

    public void Settle()
    {
        watching = homing = false; orbit = Vector2.zero; back = 0f;
        turn = pilot.Now.transform.rotation;
        LateUpdate();
    }

    static readonly string[] Names = { "yaqindan", "uzoqdan", "kabina ichidan" };

    /// The camera button.
    public void Next()
    {
        view = (View)(((int)view + 1) % 3); back = 0f; orbit = Vector2.zero; homing = false;
        Toast.Say("Kamera: " + Names[(int)view]);
    }

    /// Back to the normal place of this view.
    public void Behind() => homing = true;

    /// Finger movement in pixels.
    public void Orbit(Vector2 d)
    {
        float k = 200f / Mathf.Max(1f, Screen.height);
        orbit.x = Mathf.Repeat(orbit.x + d.x * k + 180f, 360f) - 180f; orbit.y = Mathf.Clamp(orbit.y - d.y * k, -50f, 75f);
        if (view == View.Seat) orbit.x = Mathf.Clamp(orbit.x, -140f, 140f);
        touched = Time.time; homing = false;
    }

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
        bool slipped = orbit.magnitude < 6f && Time.time - touched > 1f;
        if (homing || slipped || !Settings.FreeCamera && Time.time - touched > 1.4f) orbit = Vector2.Lerp(orbit, Vector2.zero, 1f - Mathf.Exp(-(homing ? 7f : 3f) * dt));
        if (homing && orbit.magnitude < 0.5f) homing = false;
        Quaternion look = Quaternion.Euler(orbit.y, orbit.x, 0f);
        float burn = pilot.Input.burner ? 1f : 0f;
        back = Mathf.Lerp(back, burn, 1f - Mathf.Exp(-2.2f * dt));
        shake = Mathf.Lerp(shake, burn * 0.6f + (f.grounded ? Mathf.Clamp01(f.Speed / 70f) * 0.5f : 0f) + (f.Stalling ? 0.7f : 0f), 1f - Mathf.Exp(-5f * dt));
        Vector3 jolt = new Vector3(Mathf.PerlinNoise(Time.time * 17f, 0f) - 0.5f, Mathf.PerlinNoise(0f, Time.time * 19f) - 0.5f, 0f) * shake;

        if (view == View.Seat)
        {
            cam.nearClipPlane = 0.1f;
            transform.SetPositionAndRotation(j.eye.position + t.rotation * jolt * 0.02f, t.rotation * look);
            fov = 64f + 6f * back;
        }
        else
        {
            cam.nearClipPlane = 0.5f;
            // Follows the nose with a little delay and leans only partly with the wings, so the turn is seen. In a loop it goes all the way round.
            Quaternion want = pilot.Stunt ? t.rotation : Quaternion.Euler(-f.pitch * 0.85f, f.heading, -f.bank * 0.35f);
            turn = Quaternion.Slerp(turn, want, 1f - Mathf.Exp(-(pilot.Stunt ? 4.5f : 5.5f) * dt));
            float away = j.length * (view == View.Near ? 1.05f : 1.75f) + 3.5f * back, up = j.length * (view == View.Near ? 0.2f : 0.34f);
            Quaternion q = turn * look;
            Vector3 middle = t.position + turn * Vector3.up * (j.length * 0.07f);
            Vector3 at = middle + q * new Vector3(0f, up, -away) + turn * jolt * 0.35f;
            if (Physics.Linecast(middle + Vector3.up * 2f, at, out var hit, Layers.CameraMask, QueryTriggerInteraction.Ignore) && hit.collider.name != Jet.Border) at = hit.point + hit.normal * 0.6f;
            transform.SetPositionAndRotation(at, q * Quaternion.Euler(4f, 0f, 0f));
            fov = Mathf.Lerp(56f, 68f, Mathf.InverseLerp(30f, 210f, f.Speed)) + 5f * back;
        }
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, 1f - Mathf.Exp(-4f * dt));
    }
}
