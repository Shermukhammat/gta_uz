using UnityEngine;

/// Everything that is seen of a shot: flash, tracer, empty shell, dust, sparks and marks. One object for the whole scene,
/// made with the first shot. Five particle systems with ready materials, so at most five draw calls.
public class GunEffects : MonoBehaviour
{
    /// From a plane one sees farther, and everything has to be larger.
    static bool High => Game.Mode == PlayerMode.Flying;
    static float Far => High ? 1400f : 120f;
    static GunEffects instance;

    ParticleSystem glow, puff, bits, trace, marks;
    ParticleSystem.EmitParams p;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => instance = null;

    static bool Wake()
    {
        if (instance) return true;
        if (!Application.isPlaying) return false;
        var a = CarEffectAssets.Get();
        if (!a || !a.fire) return false;
        instance = new GameObject("GunEffects").AddComponent<GunEffects>();
        instance.glow = instance.Make("Glow", a.fire, 40, 0f);
        instance.puff = instance.Make("Puff", a.smoke, 60, -0.03f);
        instance.bits = instance.Make("Bits", a.smoke, 80, 1f);
        instance.trace = instance.Make("Trace", a.fire, 24, 0f);
        var r = instance.trace.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 0f; r.velocityScale = 0.011f;
        instance.marks = instance.Make("Marks", a.smoke, 70, 0f);
        instance.marks.GetComponent<ParticleSystemRenderer>().alignment = ParticleSystemRenderSpace.World;
        return true;
    }

    ParticleSystem Make(string name, Material m, int most, float gravity)
    {
        var g = new GameObject(name); g.transform.SetParent(transform, false); g.SetActive(false);
        var s = g.AddComponent<ParticleSystem>();
        var main = s.main;
        main.loop = true; main.playOnAwake = true; main.startSpeed = 0f; main.gravityModifier = gravity; main.maxParticles = most;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var e = s.emission; e.enabled = false;
        var shape = s.shape; shape.enabled = false;
        var fade = s.colorOverLifetime; fade.enabled = true;
        var c = new Gradient();
        c.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, name == "Puff" ? 0.1f : 0.7f), new GradientAlphaKey(0f, 1f) });
        fade.color = c;
        if (name == "Puff") { var size = s.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1f)); }
        var r = g.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        g.SetActive(true);
        return s;
    }

    static float R(float a, float b) => Random.Range(a, b);
    static bool Near(Vector3 at) => !Game.Focus || (Game.Focus.position - at).sqrMagnitude < Far * Far;

    void Emit(ParticleSystem s, Vector3 at, Vector3 speed, float size, float life, Color c)
    {
        p.position = at; p.velocity = speed; p.startSize = size; p.startLifetime = life; p.startColor = c; p.rotation3D = new Vector3(0f, 0f, R(0f, 360f));
        s.Emit(p, 1);
    }

    /// carried = how fast the gun itself moves
    public static void Flash(Transform muzzle, float size, Vector3 carried = default)
    {
        if (!muzzle || !Near(muzzle.position) || !Wake()) return;
        Vector3 at = muzzle.position, f = muzzle.forward;
        instance.Emit(instance.glow, at + f * 0.05f, carried, 0.34f * size, 0.05f, new Color(1f, 0.85f, 0.55f, 1f));
        for (int i = 1; i < 4; i++) instance.Emit(instance.glow, at + f * (0.07f * i * size), carried + f * 1.5f, 0.2f * size / i, 0.045f, new Color(1f, 0.66f, 0.28f, 1f));
        instance.Emit(instance.puff, at + f * 0.12f, carried * 0.8f + f * R(0.6f, 1.2f) + Vector3.up * 0.3f, 0.4f * size, R(0.35f, 0.6f), new Color(0.75f, 0.75f, 0.75f, 0.22f));
    }

    public static void Tracer(Vector3 from, Vector3 to)
    {
        Vector3 way = to - from; float d = way.magnitude;
        if (d < 6f || !Near(from) || !Wake()) return;
        float fast = High ? 1000f : 260f;
        instance.Emit(instance.trace, from + way / d * 2f, way / d * fast, High ? 0.16f : 0.035f, Mathf.Clamp((d - 2f) / fast, 0.02f, High ? 1.2f : 0.4f), new Color(1f, 0.85f, 0.5f, 0.7f));
    }

    public static void Shell(Transform eject, GunKind kind, Vector3 speed)
    {
        if (!eject || !Near(eject.position) || !Wake()) return;
        bool big = kind == GunKind.Shotgun;
        instance.Emit(instance.bits, eject.position, Vector3.ClampMagnitude(speed, 8f) + eject.right * R(1.4f, 2.2f) + Vector3.up * R(1.2f, 2f), big ? 0.055f : 0.03f, 0.8f, big ? new Color(0.6f, 0.12f, 0.08f, 1f) : new Color(0.85f, 0.65f, 0.25f, 1f));
        if (Physics.Raycast(eject.position, Vector3.down, out var hit, 3f, Layers.StaticMask, QueryTriggerInteraction.Ignore)) Sfx.Play("gun_shell", hit.point, 0.25f);
    }

    public static void Hit(HitKind kind, SurfaceType ground, Vector3 point, Vector3 normal, Vector3 dir, Transform moving)
    {
        bool soft = kind == HitKind.Person || kind == HitKind.Earth || kind == HitKind.Tyre, metal = kind == HitKind.Car || kind == HitKind.Metal;
        Sfx.Play(soft ? "hit_soft" : metal ? "hit_metal" : "hit_hard", point, 0.7f);
        if (!Near(point) || !Wake()) return;
        var x = instance; float k = High ? 6f : 1f;
        if (kind == HitKind.Person)
        {
            for (int i = 0; i < 5; i++) x.Emit(x.bits, point, normal * R(0.3f, 1f) + Random.insideUnitSphere * 0.7f, R(0.02f, 0.045f), R(0.25f, 0.45f), new Color(0.32f, 0.03f, 0.03f, 0.9f));
            return;
        }
        if (metal)
            for (int i = 0; i < 6; i++) x.Emit(x.glow, point, normal * R(1f, 3f) + Random.insideUnitSphere * 2.5f, R(0.03f, 0.06f) * k, R(0.08f, 0.22f), new Color(1f, 0.75f, 0.35f, 1f));
        else
        {
            Color dust = kind == HitKind.Earth ? new Color(0.36f, 0.29f, 0.2f, 0.5f) : kind == HitKind.Water ? new Color(0.85f, 0.9f, 0.95f, 0.5f) : new Color(0.68f, 0.65f, 0.6f, 0.45f);
            for (int i = 0; i < 2; i++) x.Emit(x.puff, point + normal * 0.05f, (normal * R(0.5f, 1.3f) + Vector3.up * 0.2f) * k, R(0.3f, 0.6f) * k, R(0.4f, 0.8f) * (High ? 2f : 1f), dust);
            for (int i = 0; i < 4; i++) x.Emit(x.bits, point, normal * R(1f, 2.5f) + Random.insideUnitSphere, R(0.02f, 0.05f), R(0.3f, 0.6f), new Color(dust.r * 0.7f, dust.g * 0.7f, dust.b * 0.7f, 1f));
        }
        if (moving || kind == HitKind.Water || kind == HitKind.Glass) return;                     // marks do not travel with cars
        x.p.position = point + normal * 0.012f; x.p.velocity = Vector3.zero; x.p.startSize = R(0.09f, 0.13f); x.p.startLifetime = 25f;
        x.p.startColor = new Color(0.05f, 0.045f, 0.04f, 0.9f); x.p.rotation3D = Quaternion.LookRotation(-normal).eulerAngles;
        x.marks.Emit(x.p, 1);
    }
}
