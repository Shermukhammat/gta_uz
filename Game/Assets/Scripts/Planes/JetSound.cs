using UnityEngine;

/// Sound of the jet being flown: a deep roar, a turbine whistle and the thunder of the afterburner. Made in code, no files.
public class JetSound : MonoBehaviour
{
    public JetPilot pilot;
    AudioSource roar, whine, burn;
    float power, level;

    void Start()
    {
        roar = Loop("JetRoar", Noise(0.035f, 0.5f, 11)); burn = Loop("JetBurner", Noise(0.012f, 0.85f, 23)); whine = Loop("JetTurbine", Turbine());
    }

    AudioSource Loop(string name, AudioClip c)
    {
        var s = AudioDirector.NewSource(transform, name, 0f, 1f, 10f);
        s.clip = c; s.loop = true; s.volume = 0f; s.priority = 20;
        return s;
    }

    void Update()
    {
        var j = pilot.Now;
        bool on = j && !j.Broken;
        float dt = Time.deltaTime;
        level = Mathf.MoveTowards(level, on ? 1f : 0f, dt * (j && j.Broken ? 6f : 1.2f));
        if (on) power = Mathf.MoveTowards(power, pilot.Input.burner ? 1f : 0.15f + 0.65f * pilot.Input.throttle, dt * 0.7f);
        else if (level <= 0f) power = 0f;
        float speed = on ? Mathf.Clamp01(j.Flight.Speed / 200f) : 0f, fire = on ? j.Fire : 0f;
        Set(roar, level * (0.10f + 0.34f * power + 0.14f * speed), 0.65f + 0.55f * power);
        Set(whine, level * (0.05f + 0.05f * power) * (1f - 0.5f * speed), 0.6f + 0.6f * power);
        Set(burn, level * 0.5f * Mathf.InverseLerp(0.15f, 1f, fire), 0.9f + 0.1f * speed);
    }

    static void Set(AudioSource s, float volume, float pitch)
    {
        s.volume = volume; s.pitch = pitch;
        if (volume > 0.002f) { if (!s.isPlaying) s.Play(); } else if (s.isPlaying) s.Stop();
    }

    const int Rate = 22050;

    /// Filtered noise that repeats without a click. cut: smaller = deeper. wobble: slow swelling.
    static AudioClip Noise(float cut, float gain, int seed)
    {
        int n = Rate * 3, fade = Rate / 2; var r = new System.Random(seed);
        var raw = new float[n + fade]; float a = 0f, b = 0f, top = 0f;
        for (int i = 0; i < raw.Length; i++)
        {
            float w = (float)(r.NextDouble() * 2.0 - 1.0);
            a += (w - a) * cut * 3f; b += (a - b) * cut * 3f; raw[i] = b + a * 0.12f;
        }
        var d = new float[n];
        for (int i = 0; i < n; i++)
        {
            float k = i < fade ? (float)i / fade : 1f;
            d[i] = i < fade ? raw[i] * Mathf.Sqrt(k) + raw[n + i] * Mathf.Sqrt(1f - k) : raw[i];
            top = Mathf.Max(top, Mathf.Abs(d[i]));
        }
        for (int i = 0; i < n; i++) d[i] *= gain / top;
        return Clip("noise", d);
    }

    static AudioClip Turbine()
    {
        int n = Rate * 2; var d = new float[n];
        // Whole numbers of waves in two seconds, so the loop closes.
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate * Mathf.PI * 2f;
            d[i] = (Mathf.Sin(t * 1240f) + 0.5f * Mathf.Sin(t * 1861f + 1f) + 0.3f * Mathf.Sin(t * 2482f + 2f)) * 0.3f * (0.85f + 0.15f * Mathf.Sin(t * 3f));
        }
        return Clip("turbine", d);
    }

    static AudioClip Clip(string name, float[] d) { var c = AudioClip.Create(name, d.Length, 1, Rate, false); c.SetData(d, 0); return c; }
}
