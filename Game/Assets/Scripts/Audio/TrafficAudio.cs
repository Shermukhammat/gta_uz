using UnityEngine;

/// Gives the nearest few NPC cars an engine and a horn. A handful of 3D sources move from car to car.
public class TrafficAudio : MonoBehaviour
{
    public SoundBank bank;
    public int voices = 5;
    public float range = 45f;

    class Voice { public AudioSource engine, horn; public ICar car; public SoundBank.EngineSet set; public int layer; public float fade; }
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
            var e = AudioDirector.NewSource(transform, "TrafficEngine", 1f, 4f, range); e.loop = true; e.volume = 0f; e.priority = 120; e.dopplerLevel = 0.5f;
            var h = AudioDirector.NewSource(transform, "TrafficHorn", 1f, 6f, 90f); h.loop = true; h.volume = 0f; h.priority = 90;
            all[i] = new Voice { engine = e, horn = h };
        }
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
                v.engine.transform.position = p; v.horn.transform.position = p;
                float r = Mathf.Max(v.car.Rpm, 700f);
                v.engine.pitch = Mathf.Clamp(r / v.set.rpm[v.layer], 0.5f, 2f);
            }
            float speed = alive ? v.car.SpeedKmh : 0f;
            v.engine.volume = v.fade * (0.35f + 0.35f * Mathf.Clamp01(speed / 60f)) * (alive && v.car.Spec ? 0.08f + v.car.Spec.EngineLoudness : 0.5f);
            if (alive && v.car.Spec && v.car.Spec.electric) v.engine.volume *= Mathf.Clamp01(speed / 8f);      // no idling
            Gate(v.engine);
            v.horn.volume = Mathf.MoveTowards(v.horn.volume, alive && v.car.Input.horn ? 0.7f : 0f, dt * 12f);
            Gate(v.horn);
        }
    }

    void Assign()
    {
        Vector3 f = Game.Focus.position;
        for (int i = 0; i < voices; i++) { near[i] = null; nearDist[i] = range * range; }
        var cars = CarRegistry.All;
        for (int c = 0; c < cars.Count; c++)
        {
            var car = cars[c];
            if (car == Game.PlayerCar || !CarRegistry.Alive(car) || car.Driver == null) continue;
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
            if (v.car != null) continue;
            for (int i = 0; i < voices; i++)
            {
                if (near[i] == null) continue;
                v.car = near[i]; near[i] = null;
                v.set = bank.Engine(v.car.Spec ? v.car.Spec.engineSound : "");
                if (v.set == null) { v.car = null; return; }
                v.layer = Mathf.Min(1, v.set.rpm.Length - 1);
                v.engine.clip = v.set.off[v.layer];
                v.horn.clip = bank.Pick(v.car.Spec && v.car.Spec.id == "bus" ? "horn_bus" : v.car.Spec && v.car.Spec.size.x < 1.5f ? "horn_small" : "horn_car");
                v.fade = 0f;
                break;
            }
        }
    }

    static void Gate(AudioSource s)
    {
        if (!s.clip) return;
        if (s.volume > 0.004f) { if (!s.isPlaying) s.Play(); }
        else if (s.isPlaying) s.Stop();
    }
}
