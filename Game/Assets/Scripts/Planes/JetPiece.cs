using UnityEngine;

/// A part of a plane that broke off: it tumbles through the air, slows down, hits the ground with sparks, slides and stays there. One ray a frame while it moves, nothing after that.
public class JetPiece : MonoBehaviour
{
    const int Ground = (1 << Layers.Ground) | (1 << Layers.Building) | (1 << Layers.Prop) | 1;
    Vector3 speed, spin, middle, half = Vector3.one * 0.3f; int thin = 1;
    public bool Lies { get; private set; }

    public static JetPiece Launch(Transform part, Vector3 speed)
    {
        part.SetParent(null, true); part.gameObject.SetActive(true);
        var p = part.gameObject.AddComponent<JetPiece>(); p.speed = speed + Random.insideUnitSphere * 4f + Vector3.up * 2f; p.spin = Random.onUnitSphere * Random.Range(120f, 420f);
        if (part.GetComponentInChildren<MeshFilter>(true) is MeshFilter f && f.sharedMesh)
        {
            var b = f.sharedMesh.bounds; p.middle = b.center; p.half = b.extents; p.thin = b.extents.x < b.extents.y && b.extents.x < b.extents.z ? 0 : b.extents.y < b.extents.z ? 1 : 2;
        }
        return p;
    }

    void Update() { if (!Game.Paused) Step(Time.deltaTime); }

    public void Step(float dt)
    {
        if (Lies || dt <= 0f) return;
        speed += Vector3.down * (9.81f * dt); speed -= speed * Mathf.Min(0.9f, speed.magnitude * 0.009f * dt);                // flat and light: it flutters down
        Vector3 was = transform.TransformPoint(middle), go = speed * dt;
        transform.rotation = Quaternion.AngleAxis(spin.magnitude * dt, spin.normalized) * transform.rotation;
        float high = half[thin] + 0.03f;
        if (Physics.Raycast(was, go.normalized, out var hit, go.magnitude + high, Ground, QueryTriggerInteraction.Ignore) && hit.collider.name != Jet.Border)
        {
            float into = -Vector3.Dot(speed, hit.normal); Put(hit.point + hit.normal * high);
            if (into > 2f) { Sfx.Play("crash_light", hit.point, Mathf.Clamp01(0.15f + into * 0.03f), 0.9f); CrashEffects.Sparks(hit.point, speed * 0.5f, 6); }
            speed += hit.normal * (into * 1.22f); Vector3 along = Vector3.ProjectOnPlane(speed, hit.normal); speed -= along * Mathf.Min(1f, 0.25f + 3f * dt); spin *= 0.55f;
            if (speed.magnitude > 2.2f || hit.normal.y < 0.6f) return;
            // It lies flat now, on its broad side.
            Vector3 up = transform.rotation * new Vector3(thin == 0 ? 1f : 0f, thin == 1 ? 1f : 0f, thin == 2 ? 1f : 0f); if (up.y < 0f) up = -up;
            transform.rotation = Quaternion.FromToRotation(up, hit.normal) * transform.rotation; Put(hit.point + hit.normal * high); Lies = true; enabled = false; return;
        }
        Put(was + go);
        if (transform.position.y < -60f) { Lies = true; gameObject.SetActive(false); }
    }

    void Put(Vector3 centre) => transform.position += centre - transform.TransformPoint(middle);
}
