using UnityEngine;

/// The full sound of the car the player drives: its engine, played from recorded turns (EngineVoice) or calculated for an
/// electric car (ElectricVoice), plus tyres, road, wind, horn, blinker, kerbs and impacts.
public class CarAudio : MonoBehaviour
{
    public SoundBank bank;
    [Range(0f, 1.5f)] public float engineVolume = 1f;
    [Range(0f, 1f)] public float tyreVolume = 0.7f;
    [Range(0f, 1f)] public float roadVolume = 0.5f;
    [HideInInspector] public float duck = 1f;
    [HideInInspector] public bool inside;                  // first person view: less wind and tyre, closer engine

    ICar car;
    EngineSpeaker speaker; readonly EngineShelf shelf = new EngineShelf();
    SoundBank.EngineSet engine; bool motor, change; float trim = 1f;       // the engine this car needs; change: another one is still heard
    EngineSpeaker charger; SoundBank.EngineSet petrol; CarFuel fuel;       // the engine of a hybrid that only charges its battery
    AudioSource oneShot, skid, skidLoose, roll, rollLoose, wind, horn, scrape;
    float loudness = 1f, wheelHit, scrapeAmount;
    bool blinkPhase;
    readonly float[] lastCompression = new float[8];
    string rollId = "roll_asphalt", looseId = "roll_loose", slideId = "skid_loose";    // what the loops play now
    float clod;                                            // s until the next soft knock on open ground

    void Awake()
    {
        oneShot = Src("OneShot", null, false);
        skid = Src("Skid", "skid_asphalt", true); skidLoose = Src("SkidLoose", "skid_loose", true);
        roll = Src("Roll", "roll_asphalt", true); rollLoose = Src("RollLoose", "roll_loose", true);
        wind = Src("Wind", "wind", true); horn = Src("Horn", "horn_car", true); scrape = Src("Scrape", "scrape", true);
        speaker = Src("Engine", null, true).gameObject.AddComponent<EngineSpeaker>();
        charger = Src("Generator", null, true).gameObject.AddComponent<EngineSpeaker>();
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
        if (car == null) return;                           // the engine is switched off in Update, the loops fade out
        car.Impact += OnImpact;
        transform.position = car.transform.position;
        if (bank && skid.clip == null)
        {
            skid.clip = bank.Pick("skid_asphalt"); skidLoose.clip = bank.Pick("skid_loose"); roll.clip = bank.Pick("roll_asphalt");
            rollLoose.clip = bank.Pick("roll_loose"); wind.clip = bank.Pick("wind"); scrape.clip = bank.Pick("scrape");
        }
        var spec = car.Spec;
        fuel = spec && Fuels.Hybrid(spec) ? CarFuel.Of(car) : null;
        Need(spec); loudness = spec ? spec.EngineLoudness : 1f; trim = spec ? spec.enginePitch : 1f;
        string hornId = spec && spec.id == "bus" ? "horn_bus" : spec && spec.size.x < 1.5f ? "horn_small" : "horn_car";
        horn.clip = bank ? bank.Pick(hornId) : null;
        for (int i = 0; i < lastCompression.Length; i++) lastCompression[i] = -1f;
    }

    /// The player comes near this car: its engine is read now, so that it is ready when the door closes.
    public void Expect(ICar next)
    {
        if (car != null || !CarRegistry.Alive(next) || !next.Spec || !bank) return;
        var e = bank.Engine(next.Spec.engineSound);
        if (e != null && e.turns) Read(e);
    }

    // The engine of the next car. Is it another one, the old one fades out first.
    void Need(CarSpec spec)
    {
        var e = bank ? bank.Engine(spec ? spec.engineSound : "") : null; bool ev = e != null && !e.turns;
        if (e == engine && ev == motor && !change) return;
        engine = e; motor = ev; change = true;
    }

    void Read(SoundBank.EngineSet e) { if (!shelf.Has(e.id)) shelf.Want(e.id, (int)e.turns.dataSize, room => Unity.Collections.NativeArray<byte>.Copy(e.turns.GetData<byte>(), room, (int)e.turns.dataSize), Heard); }
    bool Heard(EngineVoice.Bank b) => Plays(speaker, b) || Plays(charger, b);
    static bool Plays(EngineSpeaker s, EngineVoice.Bank b) => b == s.player.voice.Current || s.Playing && b == s.player.voice.Heard;

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        bool active = CarRegistry.Alive(car);
        if (active) transform.position = car.transform.position;
        Engine(active, dt);
        Generator(active && fuel, dt);
        Tyres(active, dt);
        if (active) Blinker();
        Set(horn, active && car.Input.horn ? 0.55f : 0f, 1f, dt * 14f);
        scrapeAmount = Mathf.MoveTowards(scrapeAmount, 0f, dt * 5f);
        Set(scrape, scrapeAmount * 0.35f, 0.9f + 0.2f * scrapeAmount, dt * 8f);
    }

    void Engine(bool active, float dt)
    {
        var p = speaker.player;
        if (change && engine != null)
        {
            p.Hush(dt); speaker.Gate(false, dt);
            if (!motor) { Read(engine); string fault = shelf.Fault(); if (fault != null) Debug.LogError("[Audio] engine " + fault); }
            var next = motor ? null : shelf.Get(engine.id);
            if (!p.Silent || !motor && next == null) return;                   // not ready yet
            if (!motor) p.voice.Use(next);
            p.Electric = motor; change = false;
            p.voice.Size = p.motor.Size = 1f / Mathf.Clamp(trim, 0.5f, 2f);
            p.Jump(active && car.EngineOn && (motor || car.Rpm > 500f), active ? car.Rpm : 0f, inside);
        }
        if (engine == null) return;
        bool run = active && car.EngineOn;
        p.voice.Size = p.motor.Size = 1f / Mathf.Clamp(trim, 0.5f, 2f);
        p.Step(run, active ? car.Rpm : 0f, active ? car.Load : 0f, active ? car.SpeedKmh : 0f, engineVolume * loudness * duck, inside, dt);
        speaker.Gate(run, dt);
    }

    /// The generator of a hybrid: a petrol engine at its own speed under the floor, quieter than one that drives.
    void Generator(bool active, float dt)
    {
        var p = charger.player; bool on = active && fuel.Generator;
        if (active && petrol == null && bank) petrol = bank.Engine(GeneratorSound);
        if (active && petrol != null && petrol.turns && p.voice.Current == null)
        {
            Read(petrol); string fault = shelf.Fault(); if (fault != null) Debug.LogError("[Audio] generator " + fault);
            var b = shelf.Get(petrol.id); if (b == null) return;                // read while he gets in, ready before he presses the button
            p.voice.Use(b); p.voice.Size = 1.06f;
        }
        if (p.voice.Current == null) { charger.Gate(false, dt); return; }
        if (!active && p.Silent) { p.voice.Use(null); return; }      // its room on the shelf is free for the next car
        p.Step(on, active ? fuel.Rpm : 0f, active ? fuel.Work : 0f, 0f, 0.42f * engineVolume * duck, inside, dt);
        charger.Gate(on, dt);
    }
    const string GeneratorSound = "i4_new";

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

    /// Silent loops are stopped and cost nothing.
    static void Gate(AudioSource s)
    {
        if (!s.clip) return;
        if (s.volume > 0.004f) { if (!s.isPlaying) { s.time = Random.value * s.clip.length * 0.9f; s.Play(); } }
        else if (s.isPlaying) s.Stop();
    }
}
