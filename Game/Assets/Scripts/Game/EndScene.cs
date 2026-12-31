using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// The picture at the end of a life or of a chase. The clock slows down and the camera leaves the player and rises. Then, with one beat, the world turns
/// into a print in the colours of the logo and the big word comes (EndWord): the sun in it goes down, or the lamps of the police turn.
/// Downfall starts it and ends it when the screen is dark. Everything runs on real time.
[DefaultExecutionOrder(210)]                                // after ChaseCamera
public class EndScene : MonoBehaviour
{
    public const float Beat = 1.05f;                        // real seconds until the word comes
    const float Stay = 4.1f, Fade = 0.55f, Slow = 0.2f, Hurry = 1.1f;

    /// From the first moment until the player stands somewhere else. The controls and the pause menu are away.
    public static bool Playing => now;
    static EndScene now;
    /// Above 0: a film without a window (PlayCapture), every picture counts as this many seconds.
    public static float FilmStep;

    Camera cam; UniversalAdditionalCameraData data; bool postBefore;
    Transform subject; float up;
    float t, dark, yaw, pitch, far, yawTo, pitchTo, farTo, fov, printed = -1f, roll;
    Vector3 focus; Quaternion first;
    bool caught, cut;
    EndWord word;
    Volume volume; ColorAdjustments adjust; ColorCurves curves; Color[] ink; readonly TextureCurve[] curve = new TextureCurve[3]; bool hdr;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Clear() { now = null; FilmStep = 0f; }

    /// The screen is black: the player can be moved.
    public bool Dark => dark >= 1f;

    /// who = the person, the car or the jet it is about. text = the line under the word.
    public static EndScene Begin(ChaseCamera chase, Transform who, bool caught, string text)
    {
        if (now) Destroy(now.gameObject);
        now = new GameObject("EndScene").AddComponent<EndScene>();
        now.Set(chase, who, caught, text);
        return now;
    }

    void Set(ChaseCamera chase, Transform who, bool police, string text)
    {
        caught = police; subject = who;
        cam = chase ? chase.GetComponent<Camera>() : Camera.main;
        bool inHead = chase && chase.FirstPerson, big = who && who.GetComponent<ICar>() != null, jet = Game.Mode == PlayerMode.Flying;
        if (chase) chase.Release();
        SlowTime.Locked = true;
        up = big ? 0.6f : jet ? 1f : caught ? 1.15f : 0.35f;
        focus = Focus();

        Vector3 off = cam.transform.position - focus;
        if (inHead || off.sqrMagnitude < 1f) { off = who ? who.rotation * new Vector3(0.9f, 0.9f, big ? -5f : -2.6f) : new Vector3(0f, 1f, -4f); cut = true; }
        far = off.magnitude; yaw = Mathf.Atan2(off.x, off.z) * Mathf.Rad2Deg; pitch = Mathf.Asin(off.y / far) * Mathf.Rad2Deg;
        fov = cam.fieldOfView; first = cam.transform.rotation;
        // Down: up over him, like leaving. Caught: low and around to his face.
        float side = Random.value < 0.5f ? -1f : 1f;
        if (caught)
        {
            float front = who ? Mathf.DeltaAngle(yaw, who.eulerAngles.y + 28f * side) : 60f * side;
            yawTo = yaw + Mathf.Clamp(front, -115f, 115f); pitchTo = big ? 13f : 7f; farTo = big ? 6.6f : 3.5f; roll = -3f * side;
        }
        else { yawTo = yaw + 42f * side; pitchTo = 58f; farTo = jet ? 26f : big ? 10.5f : 6.2f; roll = -9f * side; }

        cam.nearClipPlane = 0.15f;                          // was closer inside a head; ChaseCamera sets it again
        data = cam.GetUniversalAdditionalCameraData(); postBefore = data.renderPostProcessing; data.renderPostProcessing = true;      // the print is made by the colour table of the camera
        MakePrint();
        word = EndWord.Make(caught, text);
        Sfx.Play2D(caught ? "end_caught" : "end_down");
    }

    Vector3 Focus() => subject ? subject.position + Vector3.up * up : focus;

    static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

    void LateUpdate()
    {
        if (now != this) return;                            // finished in this frame: the camera belongs to somebody else again
        float dt = FilmStep > 0f ? FilmStep : Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        t += dt;
        Time.timeScale = Mathf.Lerp(1f, Slow, Smooth(t / 0.45f));
        AudioDirector.Dull = Mathf.Clamp01(t / 0.7f);
        if (word.Tapped && t > Beat + Hurry && t < Beat + Stay) t = Beat + Stay;
        dark = Mathf.Clamp01((t - Beat - Stay) / Fade);
        Print(Mathf.Clamp01((t - Beat + 0.02f) / 0.1f));
        word.Show(t - Beat, Stay, dark);
        Fly(dt);
    }

    void Fly(float dt)
    {
        focus = Vector3.Lerp(focus, Focus(), 1f - Mathf.Exp(-9f * dt));
        float s = 1f - Mathf.Exp(-1.55f * t), a = Mathf.Lerp(yaw, yawTo, s) + (yawTo > yaw ? 3f : -3f) * t, p = Mathf.Lerp(pitch, pitchTo, s), d = Mathf.Lerp(far, farTo, s) + 0.32f * t;
        Vector3 way = Quaternion.Euler(-p, a, 0f) * Vector3.forward;
        if (Physics.SphereCast(focus, 0.28f, way, out var hit, d, Layers.CameraMask, QueryTriggerInteraction.Ignore) && !(subject && hit.transform.IsChildOf(subject))) d = Mathf.Max(0.9f, hit.distance);
        // The word lies over the lower half: the player belongs above it.
        Quaternion look = Quaternion.LookRotation(-way) * Quaternion.Euler(Mathf.Lerp(0f, caught ? 7f : 9.5f, s), 0f, 0f) * Quaternion.Euler(0f, 0f, roll * s);
        cam.transform.SetPositionAndRotation(focus + way * d, cut ? look : Quaternion.Slerp(first, look, Smooth(t / 0.7f)));
        cam.fieldOfView = Mathf.Lerp(fov, 50f, s);
    }

    // ------------------------------------------------------------------ the print
    static Color Hex(int c) => new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f).linear;
    // from black to white, evenly spaced as the eye sees them
    static readonly int[] Sunset = { 0x0e0519, 0x1c0b3a, 0x43186e, 0x97297f, 0xea3a78, 0xff7440, 0xffc270, 0xffeeb8 };
    static readonly int[] Siren = { 0x05030f, 0x100828, 0x1a1a5e, 0x28409e, 0x4a78d8, 0x86b0f2, 0xc6dcff, 0xfff4dc };

    void MakePrint()
    {
        var from = caught ? Siren : Sunset; ink = new Color[from.Length];
        for (int i = 0; i < from.Length; i++) ink[i] = Hex(from[i]);
        hdr = UniversalRenderPipeline.asset && UniversalRenderPipeline.asset.colorGradingMode == ColorGradingMode.HighDynamicRange;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        adjust = profile.Add<ColorAdjustments>(); curves = profile.Add<ColorCurves>();
        for (int c = 0; c < 3; c++)
        {
            var keys = new Keyframe[Keys];
            for (int i = 0; i < Keys; i++) { float x = Place(i); keys[i] = new Keyframe(x, x, 1f, 1f); }
            curve[c] = new TextureCurve(keys, 0f, false, new Vector2(0f, 1f));
        }
        curves.red.Override(curve[0]); curves.green.Override(curve[1]); curves.blue.Override(curve[2]);
        adjust.saturation.Override(0f); adjust.contrast.Override(0f);
        volume = gameObject.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 60f; volume.weight = 1f; volume.sharedProfile = profile;
    }

    /// Colour of the print for a grey of this brightness (linear), channel by channel.
    public static Color Ink(Color[] ink, float light)
    {
        float x = Mathf.Clamp01(Mathf.LinearToGammaSpace(light)) * (ink.Length - 1); int i = Mathf.Min((int)x, ink.Length - 2);
        return Color.Lerp(ink[i], ink[i + 1], x - i);
    }

    /// k 0 = the picture as it is (it only loses some of its colour while the clock slows down), 1 = the print.
    void Print(float k)
    {
        float start = Smooth(t / Beat);
        adjust.saturation.value = Mathf.Lerp(-45f * start, -100f, k); adjust.contrast.value = Mathf.Lerp(14f * start, 16f, k);
        if (k == printed) return;
        printed = k;
        for (int c = 0; c < 3; c++)
        {
            float x = Place(0), y = Mathf.Lerp(x, Value(x, c), k), slope = 0f;
            for (int i = 0; i < Keys; i++)                  // straight lines from key to key
            {
                float last = slope, x1 = i < Keys - 1 ? Place(i + 1) : x, y1 = i < Keys - 1 ? Mathf.Lerp(x1, Value(x1, c), k) : y;
                slope = i < Keys - 1 ? (y1 - y) / (x1 - x) : slope;
                curve[c].MoveKey(i, new Keyframe(x, y, last, slope));
                x = x1; y = y1;
            }
        }
    }

    const int Keys = 18;
    /// Close together in the dark, where the eye sees more.
    static float Place(int i) { float x = i / (Keys - 1f); return x * x; }

    /// With a high dynamic range table the curves work on x / (1 + x).
    float Value(float x, int channel)
    {
        if (!hdr) return Ink(ink, x)[channel];
        var c = Ink(ink, x < 0.999f ? x / (1f - x) : 1f);
        return c[channel] / (1f + Mathf.Max(c.r, Mathf.Max(c.g, c.b)));
    }

    /// Everything back to normal. The screen stays black for a moment (Hud.Blink).
    public void Finish()
    {
        if (now == this) now = null;
        Time.timeScale = 1f; SlowTime.Locked = false; AudioDirector.Dull = 0f;
        if (data) data.renderPostProcessing = postBefore;
        if (word) Destroy(word.gameObject);
        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (now == this) { now = null; Time.timeScale = 1f; SlowTime.Locked = false; AudioDirector.Dull = 0f; }
        if (volume && volume.sharedProfile) { foreach (var c in volume.sharedProfile.components) Destroy(c); Destroy(volume.sharedProfile); }
    }
}
