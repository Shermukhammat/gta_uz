using UnityEngine;

/// Sparks, splinters, engine smoke, flames and explosions of all cars. One object for the scene, made when first needed.
/// Three particle systems, so at most three draw calls however many cars burn.
[DefaultExecutionOrder(60)]
public class CrashEffects : MonoBehaviour
{
    const float Far = 160f;

    static CrashEffects instance;
    ParticleSystem smoke, fire, bits;
    ParticleSystem.EmitParams p;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => instance = null;

    public static bool Wake()
    {
        if (instance) return true;
        if (!Application.isPlaying) return false;
        var a = CarEffectAssets.Get();
        if (!a || !a.fire) { Debug.LogWarning("[Cars] CarEffects.asset has no fire, run CarEffectBuilder.BuildAll"); return false; }
        instance = new GameObject("CrashEffects").AddComponent<CrashEffects>();
        instance.smoke = instance.Make("Smoke", a.smoke, -0.10f, 0.35f, 1f);
        instance.fire = instance.Make("Fire", a.fire, -0.25f, 0.45f, 0.35f);
        instance.bits = instance.Make("Bits", a.smoke, 1.1f, 1f, 0.8f);
        instance.ApplyQuality();
        Quality.Changed += instance.ApplyQuality;
        return true;
    }

    void OnDestroy() => Quality.Changed -= ApplyQuality;

    void ApplyQuality()
    {
        int k = Quality.Tier == QualityTier.Low ? 1 : Quality.Tier == QualityTier.Medium ? 2 : 3;
        Most(smoke, 70 * k); Most(fire, 60 * k); Most(bits, 50 * k);
    }
    static void Most(ParticleSystem s, int n) { var m = s.main; m.maxParticles = n; }

    /// from, to = size at birth and at the end, as a part of the start size.
    ParticleSystem Make(string name, Material mat, float gravity, float from, float to)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false); g.SetActive(false);
        var s = g.AddComponent<ParticleSystem>();
        var main = s.main;
        main.playOnAwake = true; main.loop = true; main.startSpeed = 0f; main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = s.emission; e.enabled = false;
        var shape = s.shape; shape.enabled = false;
        var size = s.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
        var fade = s.colorOverLifetime; fade.enabled = true;
        var c = new Gradient();
        c.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(gravity > 0f ? 1f : 0f, 0f), new GradientAlphaKey(1f, 0.1f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
        fade.color = c;
        if (gravity < 0f)
        {
            var slow = s.limitVelocityOverLifetime; slow.enabled = true; slow.dampen = 0.08f; slow.limit = 1.3f;
            var turn = s.rotationOverLifetime; turn.enabled = true; turn.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.8f);
        }
        var r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat; r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; r.maxParticleSize = 1.2f;
        g.SetActive(true);
        return s;
    }

    static bool Near(Vector3 at) => !Game.Focus || (Game.Focus.position - at).sqrMagnitude < Far * Far;
    static float R(float a, float b) => Random.Range(a, b);

    void Emit(ParticleSystem s, Vector3 at, Vector3 speed, float size, float life, Color c)
    {
        p.position = at; p.velocity = speed; p.startSize = size; p.startLifetime = life; p.startColor = c; p.rotation = R(0f, 360f);
        s.Emit(p, 1);
    }

    // ------------------------------------------------------------------ one-time things
    /// Metal hits something. lost = speed the crash took, m/s.
    public static void Crash(Vector3 at, Vector3 normal, float lost)
    {
        if (!Near(at) || !Wake()) return;
        float k = Mathf.Clamp01((lost - 1.5f) / 12f);
        for (int i = 0, n = 4 + (int)(18 * k); i < n; i++)                                          // sparks
            instance.Emit(instance.fire, at + Random.insideUnitSphere * 0.2f, normal * R(0.5f, 3f) + Random.insideUnitSphere * (3f + 6f * k), R(0.05f, 0.13f), R(0.15f, 0.45f), new Color(1f, 0.75f, 0.35f, 1f));
        for (int i = 0, n = 3 + (int)(18 * k); i < n; i++)                                          // glass and plastic
        {
            float g = Random.value < 0.4f ? 0.8f : R(0.03f, 0.2f);
            instance.Emit(instance.bits, at + Random.insideUnitSphere * 0.3f, normal * R(0f, 2.5f) + Random.insideUnitSphere * (2f + 4f * k) + Vector3.up * R(1f, 3.5f), R(0.05f, 0.14f), R(0.6f, 1.2f), new Color(g, g, g, 1f));
        }
        for (int i = 0, n = 1 + (int)(4 * k); i < n; i++)                                           // dust
            instance.Emit(instance.smoke, at + Random.insideUnitSphere * 0.4f, normal * R(0.3f, 1.2f) + Vector3.up * R(0.2f, 0.8f), R(1f, 2f), R(0.6f, 1.3f), new Color(0.6f, 0.57f, 0.52f, 0.28f));
    }

    /// A window bursts: small bright cubes that keep the speed of the car and fall straight down. size = of the window, out = its outer side.
    public static void Glass(Vector3 at, Quaternion turn, Vector3 size, Vector3 speed, Vector3 out_)
    {
        if (!Near(at) || !Wake()) return;
        for (int i = 0; i < 26; i++)
        {
            Vector3 p = at + turn * new Vector3(R(-0.5f, 0.5f) * size.x, R(-0.5f, 0.5f) * size.y, R(-0.5f, 0.5f) * size.z);
            float g = R(0.65f, 1f);
            instance.Emit(instance.bits, p, speed * 0.75f + out_ * R(-0.4f, 1.6f) + Random.insideUnitSphere * 1.3f + Vector3.up * R(-0.2f, 0.9f), R(0.018f, 0.045f), R(0.7f, 1.3f), new Color(g * 0.86f, g * 0.97f, g, 0.95f));
        }
    }

    /// The white powder of an airbag.
    public static void Powder(Vector3 at, Vector3 speed, int count)
    {
        if (!Near(at) || !Wake()) return;
        for (int i = 0; i < count; i++)
            instance.Emit(instance.smoke, at + Random.insideUnitSphere * 0.16f, speed * 0.6f + Random.insideUnitSphere * 0.7f + Vector3.up * 0.15f, R(0.18f, 0.42f), R(0.5f, 1.3f), new Color(0.92f, 0.92f, 0.9f, R(0.10f, 0.22f)));
    }

    /// One cloud of dust.
    public static void Dust(Vector3 at, Vector3 speed, float size, float life, Color c)
    {
        if (Near(at) && Wake()) instance.Emit(instance.smoke, at, speed, size, life, c);
    }

    /// One tongue of fire.
    public static void Flames(Vector3 at, Vector3 speed, float size, float life)
    {
        if (Near(at) && Wake()) instance.Emit(instance.fire, at, speed, size, life, new Color(1f, R(0.34f, 0.62f), 0.12f, 0.8f));
    }

    /// Metal on the road: a few sparks that fly along with the speed.
    public static void Sparks(Vector3 at, Vector3 speed, int count)
    {
        if (!Near(at) || !Wake()) return;
        for (int i = 0; i < count; i++)
            instance.Emit(instance.fire, at + Random.insideUnitSphere * 0.05f, speed * R(0.5f, 1f) + Random.insideUnitSphere * 1.6f + Vector3.up * R(0.3f, 1.8f), R(0.03f, 0.08f), R(0.15f, 0.4f), new Color(1f, 0.75f, 0.35f, 1f));
    }

    /// Wood or leaves, when a tree or a pole breaks.
    public static void Splinters(Vector3 at, bool leaves)
    {
        if (!Near(at) || !Wake()) return;
        for (int i = 0; i < 16; i++)
            instance.Emit(instance.bits, at + Random.insideUnitSphere * 0.4f + Vector3.up * R(0f, leaves ? 3f : 0.6f), Random.insideUnitSphere * 3f + Vector3.up * R(0f, 2.5f), R(0.07f, 0.2f), R(0.7f, 1.4f),
                leaves && i % 3 != 0 ? new Color(0.16f, R(0.26f, 0.38f), 0.09f, 1f) : new Color(0.34f, 0.25f, 0.16f, 1f));
    }

    /// big: 1 = a car with petrol.
    public static void Explosion(Vector3 at, float big = 1f)
    {
        float far = Mathf.Sqrt(big);
        Sfx.Play("explosion", at, 1f, 1f / far);
        if (!Near(at) || !Wake()) return;
        var x = instance;
        x.Emit(x.fire, at + Vector3.up, Vector3.zero, 13f * big, 0.22f, new Color(1f, 0.82f, 0.5f, 1f));                    // flash
        for (int i = 0; i < 26 * big; i++)
        {
            Vector3 d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y);
            x.Emit(x.fire, at + d * (0.9f * big), d * (R(3f, 10f) * big) + Vector3.up * 1.5f, R(2.2f, 4.6f) * far, R(0.45f, 1.1f) * far, new Color(1f, R(0.32f, 0.6f), 0.12f, 0.95f));
        }
        for (int i = 0; i < 22 * big; i++)
        {
            Vector3 d = Random.insideUnitSphere; d.y = Mathf.Abs(d.y);
            float g = R(0.04f, 0.12f);
            x.Emit(x.smoke, at + d * (1.4f * big), d * (R(1.5f, 6f) * far) + Vector3.up * (R(1f, 3.5f) * big), R(3f, 6f) * far, R(1.8f, 4f), new Color(g, g, g, 0.8f));
        }
        for (int i = 0; i < 30; i++)
            x.Emit(x.bits, at, Random.insideUnitSphere * 9f + Vector3.up * R(3f, 8f), R(0.1f, 0.3f), R(0.9f, 1.9f), new Color(0.05f, 0.05f, 0.05f, 1f));
        for (int i = 0; i < 14; i++)
            x.Emit(x.fire, at, Random.insideUnitSphere * 14f + Vector3.up * 4f, R(0.12f, 0.25f), R(0.4f, 0.9f), new Color(1f, 0.7f, 0.3f, 1f));
    }

    // ------------------------------------------------------------------ smoking and burning cars
    void Update()
    {
        float dt = Time.deltaTime;
        for (int i = CarDamage.Active.Count - 1; i >= 0; i--)
        {
            var d = CarDamage.Active[i];
            if (!d) { CarDamage.Active.RemoveAt(i); continue; }
            if (!Near(d.transform.position)) continue;
            var c = d.Car; var t = d.transform;
            var b = c.Rig ? c.Rig.bounds : new Bounds(new Vector3(0f, 0.7f, 0f), new Vector3(1.7f, 1.4f, 4.4f));
            Vector3 engine = new Vector3(0f, b.max.y * 0.62f, b.max.z - 0.75f), v = c.Body.linearVelocity;
            if (d.Steam > 0f && !d.Burning && !d.Exploded)                                      // the radiator: white, quick, gone after a metre or two
            {
                float much = Mathf.Clamp01(d.Steam / 12f);
                if (Random.value < 11f * much * dt)
                    Emit(smoke, t.TransformPoint(new Vector3(R(-0.35f, 0.35f), b.max.y * 0.42f, b.max.z - R(0.15f, 0.45f))), v * 0.4f + new Vector3(R(-0.4f, 0.4f), R(1.6f, 2.8f), R(-0.4f, 0.4f)), R(0.9f, 1.5f), R(0.7f, 1.3f), new Color(0.93f, 0.95f, 0.97f, 0.30f * much));
                if (d.Engine >= CarDamage.SmokeAt) continue;
            }
            bool flames = d.Burning || (d.Exploded && d.Since < 16f);
            float grey, dark, perSecond, size;
            if (d.Exploded) { float left = 1f - d.Since / 45f; grey = 0.05f; dark = 0.55f * left; perSecond = 9f * left; size = 3.2f; }
            else if (d.Burning) { grey = 0.05f; dark = 0.6f; perSecond = 12f; size = 2.6f; }
            else if (d.Engine < CarDamage.DarkAt) { grey = 0.13f; dark = 0.45f; perSecond = 9f; size = 1.9f; }
            else { grey = 0.75f; dark = 0.26f; perSecond = 6f; size = 1.4f; }

            d.smokeDue += perSecond * dt;
            while (d.smokeDue >= 1f)
            {
                d.smokeDue -= 1f;
                Vector3 at = t.TransformPoint(engine + new Vector3(R(-0.35f, 0.35f), 0f, R(-0.3f, 0.3f)));
                Emit(smoke, at + Vector3.up * (flames ? 0.7f : 0f), v * 0.35f + new Vector3(R(-0.3f, 0.3f), R(1.2f, 2.2f), R(-0.3f, 0.3f)), size * R(0.8f, 1.2f), R(1.4f, 2.6f), new Color(grey, grey, grey, dark));
            }
            if (!flames) continue;
            d.fireDue += (d.Exploded ? 30f * (1f - d.Since / 16f) : 24f) * dt;
            while (d.fireDue >= 1f)
            {
                d.fireDue -= 1f;
                Vector3 at = d.Exploded ? new Vector3(R(-0.6f, 0.6f), b.max.y * R(0.45f, 0.75f), R(b.min.z + 0.5f, b.max.z - 0.5f)) : engine + new Vector3(R(-0.5f, 0.5f), R(-0.15f, 0.05f), R(-0.45f, 0.4f));
                Emit(fire, t.TransformPoint(at), v * 0.7f + Vector3.up * R(0.9f, 2.2f), R(0.6f, 1.25f), R(0.3f, 0.65f), new Color(1f, R(0.34f, 0.62f), 0.12f, 0.8f));
            }
            d.soundDue -= dt;
            if (d.soundDue <= 0f) { d.soundDue = 2.6f; Sfx.Play("fire", t.position, 0.8f); }
        }
    }
}
