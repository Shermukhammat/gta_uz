using UnityEngine;

/// Plays every one-shot sound (Sfx), the city around the player, the menu music and the player's car.
/// One object in the scene. Volumes come from the settings menu.
public class AudioDirector : MonoBehaviour
{
    public SoundBank bank;
    public int voices = 14;
    [Range(0f, 1f)] public float cityVolume = 0.5f;
    public AudioLowPassFilter cabin;          // on the listener: dulls the world when the camera sits inside the car
    public bool Inside { get; set; }
    /// He flies and looks out of the cockpit (JetSound).
    public static bool Cockpit { get; set; }
    /// 0..1: the world sounds far away, as under water (EndScene).
    public static float Dull { get; set; }

    public static float Master { get => PlayerPrefs.GetFloat("vol_master", 1f); set { PlayerPrefs.SetFloat("vol_master", value); AudioListener.volume = value; } }
    public static float Music { get => PlayerPrefs.GetFloat("vol_music", 0.7f); set => PlayerPrefs.SetFloat("vol_music", value); }

    AudioSource[] pool;
    float[] started;
    AudioSource flat, city, music;
    CarAudio playerCar;
    TrafficAudio traffic;
    float duck = 1f, nextLook;

    void Awake()
    {
        AudioListener.volume = Master; Dull = 0f; Cockpit = false;
        pool = new AudioSource[voices];
        started = new float[voices];
        for (int i = 0; i < voices; i++) pool[i] = NewSource(transform, "Voice", 1f, 3f, 90f);
        flat = NewSource(transform, "Interface", 0f, 1f, 10f);
        flat.ignoreListenerPause = true; flat.bypassListenerEffects = true;
        city = NewSource(transform, "City", 0f, 1f, 10f);
        city.loop = true; city.clip = bank ? bank.Pick("ambient_city") : null; city.volume = 0f; city.priority = 40;
        music = NewSource(transform, "Music", 0f, 1f, 10f);
        music.loop = true; music.clip = bank ? bank.menuMusic : null; music.volume = 0f; music.ignoreListenerPause = true; music.bypassListenerEffects = true; music.priority = 0;
        Sfx.At = PlayAt;
        Sfx.Flat = PlayFlat;
        playerCar = new GameObject("PlayerCarAudio").AddComponent<CarAudio>();
        playerCar.transform.SetParent(transform, false);
        playerCar.bank = bank;
        traffic = gameObject.AddComponent<TrafficAudio>();
        traffic.bank = bank;
        gameObject.AddComponent<MusicPlayer>().director = this;
        if (cabin && !cabin.GetComponent<MixGuard>()) cabin.gameObject.AddComponent<MixGuard>();
    }

    void OnEnable()
    {
        Game.PlayerCarChanged += OnCar;
        Game.PausedChanged += OnPaused;
        if (Game.PlayerCar != null) OnCar(Game.PlayerCar);
    }

    void OnDisable()
    {
        Game.PlayerCarChanged -= OnCar;
        Game.PausedChanged -= OnPaused;
    }

    void OnCar(ICar car) { if (playerCar) playerCar.Attach(car); }
    void OnPaused(bool on) => AudioListener.pause = on;

    static AudioDirector here;
    /// A sound for somebody who plays it in his own source (one that goes on and on).
    public static AudioClip Clip(string id) { if (!here) here = FindAnyObjectByType<AudioDirector>(); return here && here.bank ? here.bank.Pick(id) : null; }

    /// One of the running engines of the cars around him, k = 0 is the slowest.
    public static AudioClip Engine(string id, int k)
    {
        if (!here) here = FindAnyObjectByType<AudioDirector>(); var s = here && here.bank ? here.bank.Engine(id) : null;
        return s == null || s.loops == null || s.loops.Length == 0 ? null : s.loops[Mathf.Min(k, s.loops.Length - 1)];
    }

    public static AudioSource NewSource(Transform parent, string name, float spatial, float min, float max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var s = go.AddComponent<AudioSource>();
        s.playOnAwake = false;
        s.spatialBlend = spatial;
        s.minDistance = min; s.maxDistance = max;
        s.rolloffMode = AudioRolloffMode.Logarithmic;
        s.dopplerLevel = 0f;
        return s;
    }

    void PlayAt(string id, Vector3 pos, float volume, float pitch)
    {
        var clip = bank ? bank.Pick(id) : null;
        if (!clip || volume < 0.01f) return;
        int best = 0; float oldest = float.MaxValue;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].isPlaying) { best = i; break; }
            if (started[i] < oldest) { oldest = started[i]; best = i; }
        }
        var s = pool[best];
        s.Stop();
        s.transform.position = pos;
        s.clip = clip; s.volume = Mathf.Clamp01(volume); s.pitch = pitch * Random.Range(0.96f, 1.04f);
        s.Play();
        started[best] = Time.unscaledTime;
        if (id == "crash_heavy") duck = 0.45f;              // big hits push everything else down for a moment
    }

    void PlayFlat(string id, float volume)
    {
        var clip = bank ? bank.Pick(id) : null;
        if (clip) flat.PlayOneShot(clip, volume);
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        duck = Mathf.MoveTowards(duck, 1f, dt * 0.8f);
        bool menu = Game.Mode == PlayerMode.Menu;
        // The city is quiet inside a car and clear on foot.
        bool inside = Inside && Game.Mode == PlayerMode.Driving || Cockpit && Game.Mode == PlayerMode.Flying;
        playerCar.inside = inside;
        if (cabin)
        {
            float open = Mathf.Min(inside ? 3800f : 22000f, Mathf.Lerp(22000f, 380f, Mathf.Sqrt(Dull)));
            cabin.cutoffFrequency = Mathf.MoveTowards(cabin.cutoffFrequency, open, dt * 60000f);
            cabin.enabled = cabin.cutoffFrequency < 21000f;
        }
        float want = menu ? 0.10f : Game.Mode == PlayerMode.OnFoot ? cityVolume : cityVolume * (inside ? 0.2f : 0.35f);
        Fade(city, want * duck, dt * 0.6f);
        Fade(music, menu ? Music : 0f, dt * (menu ? 0.5f : 0.8f));
        playerCar.duck = duck;
        if (Game.Mode == PlayerMode.OnFoot && Game.Focus && Time.unscaledTime >= nextLook) { nextLook = Time.unscaledTime + 0.35f; playerCar.Expect(Beside(Game.Focus.position, 8f)); }
    }

    /// The nearest car that he could get into soon.
    static ICar Beside(Vector3 at, float reach)
    {
        ICar best = null; float near = reach * reach; var cars = CarRegistry.All;
        for (int i = 0; i < cars.Count; i++)
        {
            if (!CarRegistry.Alive(cars[i])) continue;
            float d = (cars[i].transform.position - at).sqrMagnitude; if (d < near) { near = d; best = cars[i]; }
        }
        return best;
    }

    static void Fade(AudioSource s, float target, float step)
    {
        if (!s.clip) return;
        s.volume = Mathf.MoveTowards(s.volume, target, step);
        if (s.volume > 0.001f) { if (!s.isPlaying) s.Play(); }
        else if (s.isPlaying) s.Pause();
    }
}
