using UnityEngine;

/// Upright ring of light on the ground: "come here". Bright at the bottom, fading upwards. Close to the camera it is faint: when his car stands in it,
/// its wall would lie like a curtain between the camera and the car.
public class Marker : MonoBehaviour
{
    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static MaterialPropertyBlock block; static Camera eye;
    MeshRenderer look; float radius, seen = -1f;

    /// How much of the light is seen, 0 to 1. metres = from the camera to the middle of the ring. Small rings at doors cover little and stay brighter.
    public static float Seen(float radius, float metres)
    {
        float least = Mathf.Lerp(0.6f, 0.13f, Mathf.InverseLerp(0.6f, 2.6f, radius));
        return Mathf.Lerp(least, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 15f, metres - radius)));
    }

    public static Marker Make(Transform parent, Material material, float radius, float height, Color colour)
    {
        const int n = 40;
        var v = new Vector3[(n + 1) * 2]; var c = new Color[v.Length]; var uv = new Vector2[v.Length]; var t = new int[n * 6];
        var top = colour; top.a = 0f;
        for (int i = 0; i <= n; i++)
        {
            float a = i * Mathf.PI * 2f / n;
            var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
            v[i * 2] = p; v[i * 2 + 1] = p + Vector3.up * height;
            c[i * 2] = colour; c[i * 2 + 1] = top;
            if (i == n) break;
            int k = i * 2, q = i * 6;
            t[q] = k; t[q + 1] = k + 1; t[q + 2] = k + 2; t[q + 3] = k + 2; t[q + 4] = k + 1; t[q + 5] = k + 3;
        }
        var m = new Mesh { name = "Marker", vertices = v, colors = c, uv = uv, triangles = t };
        m.RecalculateBounds();
        var go = new GameObject("Marker");
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        var r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
        var mark = go.AddComponent<Marker>(); mark.look = r; mark.radius = radius; return mark;
    }

    public void Put(Vector3 p) { transform.position = p + Vector3.up * 0.05f; Show(true); }
    public void Show(bool on) { if (gameObject.activeSelf != on) gameObject.SetActive(on); }

    void Update()
    {
        float s = 1f + 0.05f * Mathf.Sin(Time.time * 3f);
        transform.localScale = new Vector3(s, 1f, s);
        if (!look) return;
        if (!eye || !eye.isActiveAndEnabled) eye = Camera.main; if (!eye) return;
        float a = Seen(radius, Vector3.Distance(eye.transform.position, transform.position)); if (Mathf.Abs(a - seen) < 0.01f) return;
        seen = a; if (block == null) block = new MaterialPropertyBlock();
        block.SetColor(BaseColor, new Color(1f, 1f, 1f, a)); look.SetPropertyBlock(block);
    }
}
