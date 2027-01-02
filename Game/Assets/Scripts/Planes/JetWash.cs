using UnityEngine;

/// The ground below a plane that stands on its jets: a ring of light shows where it will stand, red when there is no room for it. Near the ground dust flies and people run away.
[DefaultExecutionOrder(110)]                   // after the pilot moved the plane
public class JetWash : MonoBehaviour
{
    public JetPilot pilot;
    public Material glow;                      // the light of the rings (GameBuilder)

    public const float Reach = 14f;            // so many metres high the air still moves the dust
    const float Wall = 1.1f;

    Marker free, taken;
    SurfaceType ground; float look, scare, due;

    /// How hard the air hits the ground: 0..1. open = the nozzle looks down, power = of the engine.
    public static float Blows(float open, float power, float height) => open * Mathf.Clamp01(power) * Mathf.Clamp01(1f - Mathf.Max(0f, height) / Reach);

    void LateUpdate()
    {
        var j = pilot.Now; var f = j && !j.Broken ? j.Flight : null;
        Ring(j, f != null && f.Hover && !f.grounded && j.Height > 0.5f && j.Height < 150f);
        if (f == null || f.Jets < 0.25f || Game.Paused) return;
        float k = Blows(f.Jets, f.Power, j.Height); if (k < 0.03f) return;
        Vector3 below = j.transform.position; below.y = j.Ground;
        if (Time.time >= look)
        {
            look = Time.time + 0.3f;
            ground = Physics.Raycast(j.transform.position, Vector3.down, out var hit, Reach + 8f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore) ? Surfaces.Of(hit.collider) : SurfaceType.Asphalt;
        }
        if (Time.time >= scare) { scare = Time.time + 0.5f; if (PedestrianManager.Instance) PedestrianManager.Instance.Frighten(below, 8f + 14f * k); }
        due += (Quality.Tier == QualityTier.Low ? 13f : 26f) * Mathf.Lerp(0.35f, 1f, k) * Time.deltaTime;
        for (; due >= 1f; due -= 1f) Dust(j, below, k);
    }

    /// Two jets hit the ground: that of the fan in front, that of the nozzle behind. From there the dust runs away to all sides.
    void Dust(Jet j, Vector3 below, float k)
    {
        bool front = Random.value < 0.45f; float a = Random.value * Mathf.PI * 2f, r = Random.Range(1.2f, 3.4f);
        Vector3 out_ = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)), nose = j.transform.forward; nose.y = 0f;
        Vector3 at = below + nose * (j.length * (front ? 0.16f : -0.27f)) + out_ * r + Vector3.up * 0.25f;
        CrashEffects.Dust(at, out_ * (Random.Range(5f, 11f) * (0.4f + 0.6f * k)) + Vector3.up * Random.Range(0.3f, 1.4f), Random.Range(1.8f, 3.6f) * (0.7f + 0.3f * k), Random.Range(0.7f, 1.4f), Colour(ground, k));
    }

    static Color Colour(SurfaceType s, float k)
    {
        Color c = s switch
        {
            SurfaceType.Dirt => new Color(0.60f, 0.51f, 0.39f, 0.42f), SurfaceType.Gravel => new Color(0.64f, 0.58f, 0.49f, 0.38f), SurfaceType.Grass => new Color(0.56f, 0.53f, 0.41f, 0.26f),
            SurfaceType.Water => new Color(0.90f, 0.95f, 1f, 0.34f), _ => new Color(0.70f, 0.67f, 0.62f, 0.20f)
        };
        c.a *= 0.35f + 0.65f * k; return c;
    }

    void Ring(Jet j, bool on)
    {
        if (on && !free) { free = Make("Place", j.length, new Color(0.35f, 1f, 0.55f, 0.85f)); taken = Make("NoPlace", j.length, new Color(1f, 0.20f, 0.13f, 0.95f)); }
        if (!free) return;
        bool good = on && j.Clear;
        if (on) { Vector3 p = j.transform.position; p.y = j.Ground; (good ? free : taken).Put(p); }
        free.Show(good); taken.Show(on && !good);
    }

    /// As big as the plane, so it is seen around it from above.
    Marker Make(string name, float length, Color colour) { var m = Marker.Make(transform, glow, length * 0.54f, Wall, colour); m.name = name; return m; }

    void OnDisable() { if (free) { free.Show(false); taken.Show(false); } }
}
