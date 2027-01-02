using UnityEngine;

/// Gives the nearest few cars that others drive an engine and a horn. A handful of 3D sources move from car to car. Their
/// engines are the same recordings as the player's, as loops at a few engine speeds (Tools/audio/engines/loops.py).
public class TrafficAudio : MonoBehaviour
{
    public SoundBank bank;
    public int voices = 5;
    public float range = 55f;
    [Range(0f, 1f)] public float engineVolume = 0.8f;

    class Voice { public AudioSource low, high, horn; public ICar car; public SoundBank.EngineSet set; public int step; public float fade, rpm; }
    Voice[] all;
    float nextSort;
    ICar[] near;
    float[] nearDist;

    void Start()
    {
        all = new Voice[voices];
        near = new ICar[voices]; nearDist = new float[voices];
        for (int i = 0; i < voices; i++)
        {
            var h = AudioDirector.NewSource(transform, "TrafficHorn", 1f, 6f, 90f); h.loop = true; h.volume = 0f; h.priority = 90;
            all[i] = new Voice { low = Engine(), high = Engine(), horn = h };
        }
    }

    AudioSource Engine()
    {
        var e = AudioDirector.NewSource(transform, "TrafficEngine", 1f, 4f, range);
        e.loop = true; e.volume = 0f; e.priority = 120; e.dopplerLevel = 0.5f; return e;
    }

    void Update()
    {
        if (!bank || !Game.Focus) return;
        if (Time.time >= nextSort) { nextSort = Time.time + 0.25f; Assign(); }
        float dt = Time.deltaTime;
        foreach (var v in all)
        {
            bool alive = CarRegistry.Alive(v.car);
            v.fade = Mathf.MoveTowards(v.fade, alive && v.car.EngineOn ? 1f : 0f, dt * 4f);
            if (alive)
            {
                Vector3 p = v.car.transform.position;
                v.low.transform.position = p; v.high.transform.position = p; v.horn.transform.position = p;
            }
            if (v.set != null) Engine(v, alive, dt);
            v.horn.volume = Mathf.MoveTowards(v.horn.volume, alive && v.car.Input.horn ? 0.7f : 0f, dt * 12f);
            Gate(v.horn);
        }
    }

    void Engine(Voice v, bool alive, float dt)
    {
        float volume = v.fade * engineVolume, own = 1f;
        if (alive)
        {
            var s = v.car.Spec; own = s ? s.enginePitch : 1f; if (s) volume *= s.EngineLoudness;
            v.rpm = Mathf.Lerp(v.rpm, v.car.Rpm, 1f - Mathf.Exp(-9f * dt));        // a car in the distance changes its gears softly
            if (s && s.electric) volume *= Mathf.Clamp01(v.car.SpeedKmh / 8f);      // no idling
        }
        float r = v.rpm * own; int i = EngineLoops.Step(v.set.rpm, r, v.step, out float up);
        if (i != v.step || !v.low.clip) Change(v, i);
        Play(v.low, volume * Mathf.Sqrt(1f - up), r / v.set.rpm[i]);
        if (v.high.clip) Play(v.high, volume * Mathf.Sqrt(up), r / v.set.rpm[i + 1]); else Play(v.high, 0f, 1f);
    }

    // One step up or down: the loop that both steps need plays on.
    static void Change(Voice v, int i)
    {
        if (v.low.clip && Mathf.Abs(i - v.step) == 1)
        {
            var other = v.low; v.low = v.high; v.high = other;
            var next = i > v.step ? v.high : v.low; int n = i > v.step ? i + 1 : i;
            next.Stop(); next.clip = n < v.set.loops.Length ? v.set.loops[n] : null;
        }
        else
        {
            v.low.Stop(); v.high.Stop(); v.low.clip = v.set.loops[i]; v.high.clip = i + 1 < v.set.loops.Length ? v.set.loops[i + 1] : null;
        }
        v.step = i;
    }

    static void Play(AudioSource s, float volume, float pitch) { s.volume = volume; s.pitch = Mathf.Clamp(pitch, 0.5f, 2f); Gate(s); }

    void Assign()
    {
        Vector3 f = Game.Focus.position;
        for (int i = 0; i < voices; i++) { near[i] = null; nearDist[i] = range * range; }
        var cars = CarRegistry.All;
        for (int c = 0; c < cars.Count; c++)
        {
            var car = cars[c];
            if (car == Game.PlayerCar || !CarRegistry.Alive(car) || car.Driver == null && !car.EngineOn) continue;
            float d = (car.transform.position - f).sqrMagnitude;
            for (int i = 0; i < voices; i++)
            {
                if (d >= nearDist[i]) continue;
                for (int j = voices - 1; j > i; j--) { near[j] = near[j - 1]; nearDist[j] = nearDist[j - 1]; }
                near[i] = car; nearDist[i] = d;
                break;
            }
        }
        // Keep voices on cars that are still near, then hand out the rest.
        foreach (var v in all)
        {
            bool keep = false;
            for (int i = 0; i < voices; i++) if (near[i] != null && near[i] == v.car) { near[i] = null; keep = true; }
            if (!keep) v.car = null;
        }
        foreach (var v in all)
        {
            if (v.car != null || v.fade > 0.05f) continue;                     // a car that drives away fades out first
            for (int i = 0; i < voices; i++)
            {
                if (near[i] == null) continue;
                v.car = near[i]; near[i] = null;
                v.set = bank.Engine(v.car.Spec ? v.car.Spec.engineSound : "");
                if (v.set == null || v.set.loops.Length == 0) { v.car = null; v.set = null; return; }
                v.rpm = v.car.Rpm; v.low.Stop(); v.high.Stop(); v.low.clip = v.high.clip = null;
                v.horn.clip = bank.Pick(v.car.Spec && v.car.Spec.id == "bus" ? "horn_bus" : v.car.Spec && v.car.Spec.size.x < 1.5f ? "horn_small" : "horn_car");
                v.fade = 0f;
                break;
            }
        }
    }

    static void Gate(AudioSource s)
    {
        if (!s.clip) return;
        if (s.volume > 0.004f) { if (!s.isPlaying) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); } }
        else if (s.isPlaying) s.Stop();
    }
}
