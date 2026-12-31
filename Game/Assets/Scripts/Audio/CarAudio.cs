using UnityEngine;

/// The full sound of the car the player drives: engine loops at several revs, with and without throttle,
/// cross-faded by RPM and load, plus tyres, road, wind, horn, blinker, starter, kerbs and impacts.
public class CarAudio : MonoBehaviour
{
    public SoundBank bank;
    [Range(0f, 1f)] public float engineVolume = 0.85f;
    [Range(0f, 1f)] public float tyreVolume = 0.7f;
    [Range(0f, 1f)] public float roadVolume = 0.5f;
    [HideInInspector] public float duck = 1f;
    [HideInInspector] public bool inside;                  // first person view: less wind and tyre, closer engine

    ICar car;
    SoundBank.EngineSet set;
    AudioSource[] on, off;
    AudioSource oneShot, skid, skidLoose, roll, rollLoose, wind, horn, scrape;
    float loudness = 0.5f, load, rpm, engineFade, wheelHit, scrapeAmount;
    bool wasOn, blinkPhase;
    readonly float[] lastCompression = new float[8];
    string rollId = "roll_asphalt", looseId = "roll_loose", slideId = "skid_loose";    // what the loops play now
    float clod;                                            // s until the next soft knock on open ground

    void Awake()
    {
        oneShot = Src("OneShot", null, false);
        skid = Src("Skid", "skid_asphalt", true); skidLoose = Src("SkidLoose", "skid_loose", true);
        roll = Src("Roll", "roll_asphalt", true); rollLoose = Src("RollLoose", "roll_loose", true);
        wind = Src("Wind", "wind", true); horn = Src("Horn", "horn_car", true); scrape = Src("Scrape", "scrape", true);
    }

    AudioSource Src(string name, string id, bool loop)
    {
        // Mostly 2D: the camera sits right behind the car, so distance would only add wobble.
        var s = AudioDirector.NewSource(transform, name, 0.35f, 6f, 60f);
        s.loop = loop; s.priority = 60;
        if (id != null && bank) s.clip = bank.Pick(id);
        s.volume = 0f;
        return s;
    }

    public void Attach(ICar next)
    {
        if (CarRegistry.Alive(car)) car.Impact -= OnImpact;
        car = next;
        if (car == null) { wasOn = false; return; }        // loops fade out in Update
        car.Impact += OnImpact;
        transform.position = car.transform.position;
        if (bank && skid.clip == null)
        {
            skid.clip = bank.Pick("skid_asphalt"); skidLoose.clip = bank.Pick("skid_loose"); roll.clip = bank.Pick("roll_asphalt");
            rollLoose.clip = bank.Pick("roll_loose"); wind.clip = bank.Pick("wind"); scrape.clip = bank.Pick("scrape");
        }
        var spec = car.Spec;
        loudness = spec ? spec.EngineLoudness : 0.5f;
        string hornId = spec && spec.id == "bus" ? "horn_bus" : spec && spec.size.x < 1.5f ? "horn_small" : "horn_car";
        horn.clip = bank ? bank.Pick(hornId) : null;
        BuildEngine(bank ? bank.Engine(spec ? spec.engineSound : "") : null);
        rpm = car.Rpm; load = 0f; wasOn = car.EngineOn; engineFade = wasOn ? 1f : 0f;
        for (int i = 0; i < lastCompression.Length; i++) lastCompression[i] = -1f;
    }

    void BuildEngine(SoundBank.EngineSet s)
    {
        if (set == s) return;
        if (on != null) for (int i = 0; i < on.Length; i++) { Destroy(on[i].gameObject); Destroy(off[i].gameObject); }
        set = s; on = off = null;
        if (s == null) return;
        on = new AudioSource[s.rpm.Length]; off = new AudioSource[s.rpm.Length];
        for (int i = 0; i < s.rpm.Length; i++)
        {
            on[i] = Src("On" + s.rpm[i], null, true); on[i].clip = s.on[i]; on[i].priority = 20;
            off[i] = Src("Off" + s.rpm[i], null, true); off[i].clip = s.off[i]; off[i].priority = 20;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool active = CarRegistry.Alive(car);
        if (active) transform.position = car.transform.position;
        Engine(active, dt);
        Tyres(active, dt);
        if (active) Blinker();
        Set(horn, active && car.Input.horn ? 0.55f : 0f, 1f, dt * 14f);
        scrapeAmount = Mathf.MoveTowards(scrapeAmount, 0f, dt * 5f);
        Set(scrape, scrapeAmount * 0.35f, 0.9f + 0.2f * scrapeAmount, dt * 8f);
    }

    void Engine(bool active, float dt)
    {
        if (set == null) return;
        bool run = active && car.EngineOn;
        if (run != wasOn && active)
        {
            var clip = run ? set.start : set.stop;
            if (clip) oneShot.PlayOneShot(clip, engineVolume * loudness);
            wasOn = run;
        }
        // The starter clip already contains the first second of idling.
        engineFade = Mathf.MoveTowards(engineFade, run ? 1f : 0f, dt * (run ? 0.8f : 4f));
        bool electric = active && car.Spec && car.Spec.electric;
        float targetRpm = active ? Mathf.Max(car.Rpm, set.rpm[0] * (electric ? 0.4f : 0.7f)) : set.rpm[0];
        rpm = Mathf.Lerp(rpm, targetRpm, 1f - Mathf.Exp(-22f * dt));
        load = Mathf.Lerp(load, active ? car.Load : 0f, 1f - Mathf.Exp(-14f * dt));
        float pitchTrim = active && car.Spec ? car.Spec.enginePitch : 1f;
        float r = rpm * pitchTrim, top = set.rpm[set.rpm.Length - 1];
        float gain = engineFade * engineVolume * loudness * duck * (0.42f + 0.33f * load + 0.30f * Mathf.Clamp01(rpm / top));
        if (electric) gain *= Mathf.Clamp01(car.Rpm / 900f);                    // standing still there is nothing to hear
        float wOn = Mathf.Sqrt(load), wOff = Mathf.Sqrt(1f - load);
        for (int i = 0; i < set.rpm.Length; i++)
        {
            float c = set.rpm[i], w;
            if (r <= c) w = i == 0 ? 1f : Mathf.Clamp01((r - set.rpm[i - 1]) / (c - set.rpm[i - 1]));
            else w = i == set.rpm.Length - 1 ? 1f : Mathf.Clamp01((set.rpm[i + 1] - r) / (set.rpm[i + 1] - c));
            w = Mathf.Sqrt(w) * gain;
            float p = Mathf.Clamp(r / c, 0.4f, 2.2f);
            Direct(on[i], w * wOn, p);
            Direct(off[i], w * wOff, p);
        }
    }

    void Tyres(bool active, float dt)
    {
        float hard = 0f, loose = 0f, looseShare = 0f, grounded = 0f, grass = 0f, gravel = 0f, paving = 0f;
        if (active)
        {
            int n = car.WheelCount;
            for (int i = 0; i < n; i++)
            {
                var w = car.GetWheel(i);
                if (w.off) { if (w.grounded) scrapeAmount = Mathf.Max(scrapeAmount, Mathf.Clamp01(car.SpeedKmh / 30f)); lastCompression[i] = -1f; continue; }
                bool isLoose = Surfaces.IsLoose(w.surface);
                if (w.grounded)
                {
                    grounded += 1f / n;
                    if (w.surface == SurfaceType.Grass) grass += 1f / n; else if (w.surface == SurfaceType.Gravel) gravel += 1f / n; else if (w.surface == SurfaceType.Paving) paving += 1f / n;
                    if (isLoose) { loose = Mathf.Max(loose, w.skid); looseShare += 1f / n; } else hard = Mathf.Max(hard, w.skid);
                }
                // A fast jump in suspension travel is a kerb or a bump.
                float jump = lastCompression[i] < 0f ? 0f : (w.compression - lastCompression[i]) / dt;
                lastCompression[i] = w.compression;
                if (jump > 5.5f && Time.time > wheelHit)
                {
                    wheelHit = Time.time + 0.14f;
                    var clip = bank ? bank.Pick(jump > 11f ? "kerb" : "bump") : null;
                    if (clip) oneShot.PlayOneShot(clip, Mathf.Clamp01(jump / 22f) * 0.8f * tyreVolume);
                }
            }
        }
        float v = active ? car.SpeedKmh : 0f, fast = Mathf.Clamp01(v / 110f);
        float slide = Mathf.Clamp01((hard - 0.62f) / 0.38f) * Mathf.Clamp01(v / 14f);
        Set(skid, slide * slide * tyreVolume * 0.34f * Mathf.Clamp01((v - 12f) / 38f), 0.78f + 0.16f * fast + 0.08f * hard, dt * 7f);
        // Every ground has its own sound: grass brushes, gravel crackles, paving stones patter.
        string ground = grass > 0f && grass >= looseShare * 0.5f ? "roll_grass" : gravel > 0f && gravel >= looseShare * 0.5f ? "roll_gravel" : "roll_loose";
        bool onGrass = ground == "roll_grass";
        if (looseShare <= 0f) { ground = looseId; onGrass = looseId == "roll_grass"; }                 // fades out as what it was
        string slideOn = looseShare <= 0f ? slideId : onGrass ? "skid_grass" : "skid_loose";
        Loop(skidLoose, ref slideId, slideOn, Mathf.Clamp01(loose * 1.4f) * Mathf.Clamp01(v / 10f) * tyreVolume * (onGrass ? 0.7f : 0.85f), 0.85f + 0.3f * fast, dt * 7f);
        float rolling = Mathf.Pow(Mathf.Clamp01(v / 130f), 0.8f) * grounded * roadVolume;
        float hardShare = Mathf.Max(0f, grounded - looseShare);
        Loop(roll, ref rollId, hardShare <= 0f ? rollId : paving > hardShare * 0.5f ? "roll_paving" : "roll_asphalt", rolling * (1f - looseShare) * (rollId == "roll_paving" ? 1.35f : 1f), 0.65f + 0.6f * fast, dt * 3f);
        Loop(rollLoose, ref looseId, ground, Mathf.Pow(Mathf.Clamp01(v / 50f), 0.7f) * looseShare * roadVolume * 1.25f, 0.72f + 0.55f * fast, dt * 4f);
        clod -= dt;
        if (looseShare > 0.4f && v > 12f && clod <= 0f)
        {
            clod = Random.Range(0.25f, 0.8f) * Mathf.Lerp(1.4f, 0.6f, fast);
            var c = bank ? bank.Pick("bump") : null;
            if (c) oneShot.PlayOneShot(c, Random.Range(0.06f, 0.16f) * Mathf.Clamp01(v / 40f) * tyreVolume);
        }
        Set(wind, Mathf.Pow(Mathf.Clamp01((v - 35f) / 115f), 1.5f) * (inside ? 0.40f : 0.65f), 0.8f + 0.45f * fast, dt * 2f);
    }

    void Blinker()
    {
        var rig = car.Rig;
        if (!rig) return;
        bool lit = (rig.LampState & (Lamps.Left | Lamps.Right)) != 0;
        if (lit == blinkPhase) return;
        blinkPhase = lit;
        Sfx.Play2D(lit ? "blinker_on" : "blinker_off", 0.35f);
    }

    void OnImpact(CarImpact hit)
    {
        float m = car != null && car.Body ? car.Body.mass : 1000f;
        float dv = hit.impulse / m;                        // speed change in m/s
        if (dv < 0.35f) { scrapeAmount = Mathf.Max(scrapeAmount, Mathf.Clamp01(hit.speed / 9f)); return; }
        Sfx.Play(dv > 4.5f ? "crash_heavy" : "crash_light", hit.point, Mathf.Clamp01(0.25f + dv / 9f));
        if (dv > 8f) Sfx.Play("glass", hit.point, 0.7f);
    }

    /// A loop that can change to another sound: it fades out first, so nothing clicks.
    void Loop(AudioSource s, ref string now, string want, float volume, float pitch, float step)
    {
        if (now != want)
        {
            if (s.volume > 0.02f) { Set(s, 0f, pitch, step * 2f); return; }
            var c = bank ? bank.Pick(want) : null;
            if (c) { s.Stop(); s.clip = c; }
            now = want;
        }
        Set(s, volume, pitch, step);
    }

    static void Set(AudioSource s, float volume, float pitch, float step)
    {
        s.volume = Mathf.MoveTowards(s.volume, volume, step);
        s.pitch = pitch;
        Gate(s);
    }

    static void Direct(AudioSource s, float volume, float pitch) { s.volume = volume; s.pitch = pitch; Gate(s); }

    /// Silent loops are paused, so only two to four engine loops cost anything.
    static void Gate(AudioSource s)
    {
        if (!s.clip) return;
        if (s.volume > 0.004f) { if (!s.isPlaying) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); } }
        else if (s.isPlaying) s.Stop();
    }
}
