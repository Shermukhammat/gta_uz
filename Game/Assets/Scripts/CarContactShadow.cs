using UnityEngine;

/// Soft dark "ambient occlusion" patch under the car so it sits on the ground.
/// One transparent sprite, so it costs almost nothing compared with real AO.
/// It stays flat on the ground, turns with the car and fades when the car is in the air.
public class CarContactShadow : MonoBehaviour
{
    public Vector2 size = new Vector2(2.05f, 4.5f);   // metres (width, length)
    [Range(0f, 1f)] public float strength = 0.6f;
    public float fadeHeight = 1.2f;                  // fully gone this high above ground

    Transform blob;
    SpriteRenderer sr;
    const int GroundMask = ~(1 << 2);                // ignore the car (Ignore Raycast layer)

    void Start()
    {
        const int W = 64, H = 128;
        var sprite = HudArt.Make(W, H, (x, y) =>
        {
            // rounded-rect distance, blurred edge
            float d = HudArt.RoundRect(x, y, W * 0.5f, H * 0.5f, W * 0.30f, H * 0.36f, W * 0.22f);
            float a = Mathf.Clamp01(1f - (d + W * 0.08f) / (W * 0.22f));
            a = a * a * (3f - 2f * a);                // smoothstep
            return new Color(0f, 0f, 0f, a);
        });

        var go = new GameObject("ContactShadow");
        blob = go.transform;
        sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;
        sr.sortingOrder = -10;
        blob.localScale = new Vector3(size.x / (W / 100f), size.y / (H / 100f), 1f);
    }

    void LateUpdate()
    {
        if (!blob) return;
        Vector3 p = transform.position;
        float yaw = transform.eulerAngles.y;
        float a = 0f;
        if (Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var hit, 6f, GroundMask, QueryTriggerInteraction.Ignore))
        {
            float h = Mathf.Max(0f, p.y - hit.point.y);
            a = strength * Mathf.Clamp01(1f - h / fadeHeight);
            blob.SetPositionAndRotation(hit.point + hit.normal * 0.02f,
                Quaternion.LookRotation(-hit.normal, Quaternion.Euler(0, yaw, 0) * Vector3.forward));
        }
        sr.color = new Color(1, 1, 1, a);
        sr.enabled = a > 0.01f;
    }

    void OnDestroy()
    {
        if (blob) Destroy(blob.gameObject);
    }
}
