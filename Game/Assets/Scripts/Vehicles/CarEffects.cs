using System.Collections.Generic;
using UnityEngine;

/// Tyre marks, tyre smoke and dust of all cars near the player. One object for the whole scene, made by the first car.
/// One mesh for the marks and one particle system for smoke, dust and spray, so two draw calls in total.
[DefaultExecutionOrder(50)]
public class CarEffects : MonoBehaviour
{
    const float Far = 85f;                          // metres from the player: no effects beyond

    static CarEffects instance;

    class CarTracks
    {
        public readonly SkidMarks.Track[] marks = new SkidMarks.Track[4];
        public readonly float[] due = new float[4];
        public int seen;
    }

    readonly Dictionary<ICar, CarTracks> tracks = new Dictionary<ICar, CarTracks>(32);
    readonly List<ICar> gone = new List<ICar>(8);
    SkidMarks marks;
    ParticleSystem puffs;
    ParticleSystem.EmitParams puff;
    int tick;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => instance = null;

    /// Called by every car; makes the shared object once.
    public static void Wake()
    {
        if (instance || !Application.isPlaying) return;
        var assets = CarEffectAssets.Get();
        if (!assets) { Debug.LogWarning("[Cars] CarEffects.asset is missing, run CarEffectBuilder.BuildAll"); return; }
        instance = new GameObject("CarEffects").AddComponent<CarEffects>();
        instance.Setup(assets);
    }

    void Setup(CarEffectAssets assets)
    {
        var m = new GameObject("SkidMarks"); m.transform.SetParent(transform, false);
        marks = m.AddComponent<SkidMarks>();
        marks.Setup(assets.skid);

        var p = new GameObject("Smoke"); p.transform.SetParent(transform, false);
        p.SetActive(false);
        puffs = p.AddComponent<ParticleSystem>();
        var main = puffs.main;
        main.playOnAwake = true; main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startSpeed = 0f; main.gravityModifier = -0.02f;       // smoke rises slowly
        main.scalingMode = ParticleSystemScalingMode.Local;
        var emission = puffs.emission; emission.enabled = false;
        var shape = puffs.shape; shape.enabled = false;
        var size = puffs.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.22f, 2.2f, 2.2f), new Keyframe(0.35f, 0.66f, 0.9f, 0.9f), new Keyframe(1f, 1f, 0.3f, 0.3f)));
        var fade = puffs.colorOverLifetime; fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.55f, 0.4f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;
        var slow = puffs.limitVelocityOverLifetime; slow.enabled = true; slow.dampen = 0.09f; slow.limit = 0.4f;
        var turn = puffs.rotationOverLifetime; turn.enabled = true; turn.z = new ParticleSystem.MinMaxCurve(-0.5f, 0.5f);
        var r = p.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = assets.smoke; r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        r.sortMode = ParticleSystemSortMode.None; r.maxParticleSize = 0.7f;
        p.SetActive(true);
        ApplyQuality();
        Quality.Changed += ApplyQuality;
    }

    void OnDestroy() => Quality.Changed -= ApplyQuality;

    void ApplyQuality()
    {
        var main = puffs.main;
        main.maxParticles = Quality.Tier == QualityTier.Low ? 45 : Quality.Tier == QualityTier.Medium ? 90 : 150;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 focus = Game.Focus ? Game.Focus.position : Vector3.zero;
        tick++;
        var cars = CarRegistry.All;
        for (int i = 0; i < cars.Count; i++)
        {
            if (!(cars[i] is CarController car) || !car || !car.Simulated || car.SpeedKmh < 0.5f && !Spinning(car)) continue;
            if (Game.Focus && (car.transform.position - focus).sqrMagnitude > Far * Far) continue;
            if (!tracks.TryGetValue(car, out var t)) tracks[car] = t = new CarTracks();
            t.seen = tick;
            for (int w = 0; w < 4; w++) Tyre(car, car.Machine.wheels[w], ref t.marks[w], ref t.due[w], dt);
        }
        if (tick % 250 == 0) Forget();
    }

    static bool Spinning(CarController car)
    {
        var w = car.Machine.wheels;
        for (int i = 0; i < 4; i++) if (w[i].driven && Mathf.Abs(w[i].speed) > 3f) return true;
        return false;
    }

    void Forget()
    {
        gone.Clear();
        foreach (var kv in tracks) if (kv.Value.seen < tick - 200) gone.Add(kv.Key);
        for (int i = 0; i < gone.Count; i++) tracks.Remove(gone[i]);
    }

    void Tyre(CarController car, Wheel w, ref SkidMarks.Track mark, ref float due, float dt)
    {
        if (!w.grounded || w.load < w.spring.load * 0.12f) { mark.on = false; return; }
        var ground = w.contact.surface;
        bool loose = w.contact.loose;
        float speed = car.SpeedKmh / 3.6f, heavy = Mathf.Clamp01(w.load / w.spring.load);

        // Marks: rubber on hard ground, a pressed track on soft ground.
        float dark = loose ? 0.22f + 0.5f * w.skid : Mathf.Clamp01((w.skid - 0.12f) * 1.15f) * (w.off ? 0.5f : 0.8f);
        if (ground == SurfaceType.Water || dark * heavy < 0.05f) mark.on = false;
        else
        {
            Color32 c = w.off && !loose ? Scratch : MarkColor(ground);
            c.a = (byte)(255f * dark * heavy);
            marks.Draw(ref mark, w.patch, w.contact.normal, w.off ? 0.035f : car.spec.tyreWidth * 0.95f, c);
        }

        // Smoke from sliding rubber, dust and spray from loose or wet ground.
        float amount;
        if (ground == SurfaceType.Water) amount = Mathf.Clamp01((speed - 2f) / 10f) * 16f;
        else if (loose) amount = (w.front ? 0.35f : 1f) * Mathf.Clamp01((speed - 3f) / 14f) * 7f + w.skid * Mathf.Clamp01(w.slideSpeed / 5f) * 16f;
        else amount = w.off ? 0f : Mathf.Clamp01((w.skid - 0.5f) * 2f) * Mathf.Clamp01((w.slideSpeed - 3f) / 8f) * 20f;
        due += amount * heavy * dt;
        if (due < 1f) return;
        due = Mathf.Min(due - 1f, 1f);
        Puff(car, w, ground, loose, amount);
    }

    void Puff(CarController car, Wheel w, SurfaceType ground, bool loose, float amount)
    {
        Vector3 v = car.Body.linearVelocity, f = car.transform.forward;
        float spin = Mathf.Clamp(w.speed * w.rolling - w.vLong, -8f, 8f);         // a spinning wheel throws backwards
        Color c = PuffColor(ground);
        float big = Mathf.Clamp01(amount / 18f) * (car.spec.wheelRadius / 0.3f);
        c.a *= 0.6f + 0.4f * big;
        puff.position = w.patch + Vector3.up * 0.28f + Random.insideUnitSphere * 0.12f;
        puff.velocity = v * 0.22f - f * (spin * 0.28f) + new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(0.7f, 1.3f), Random.Range(-0.5f, 0.5f));
        puff.startSize = Mathf.Lerp(1.3f, 2.7f, big) * Random.Range(0.8f, 1.2f);
        puff.startLifetime = Mathf.Lerp(0.8f, 1.7f, big) * Random.Range(0.8f, 1.2f) * (ground == SurfaceType.Water ? 0.45f : 1f);
        puff.startColor = c;
        puff.rotation = Random.Range(0f, 360f);
        puffs.Emit(puff, 1);
    }

    static readonly Color32 Scratch = new Color32(168, 166, 160, 255);        // bare metal on asphalt

    static Color32 MarkColor(SurfaceType s)
    {
        switch (s)
        {
            case SurfaceType.Dirt: return new Color32(62, 46, 32, 255);
            case SurfaceType.Grass: return new Color32(58, 50, 30, 255);
            case SurfaceType.Gravel: return new Color32(70, 64, 56, 255);
            default: return new Color32(12, 12, 13, 255);
        }
    }

    static Color PuffColor(SurfaceType s)
    {
        switch (s)
        {
            case SurfaceType.Dirt: return new Color(0.66f, 0.54f, 0.40f, 0.36f);
            case SurfaceType.Grass: return new Color(0.50f, 0.47f, 0.34f, 0.24f);
            case SurfaceType.Gravel: return new Color(0.68f, 0.63f, 0.56f, 0.34f);
            case SurfaceType.Water: return new Color(0.85f, 0.90f, 0.95f, 0.30f);
            default: return new Color(0.88f, 0.88f, 0.90f, 0.26f);
        }
    }
}
