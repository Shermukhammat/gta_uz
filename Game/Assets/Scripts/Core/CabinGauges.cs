using System;
using UnityEngine;

/// The needles behind the steering wheel, and the speed in figures on the display that some cars have there. Sits on an own object inside the car that is only switched on in the driver's view (CarRig.SetInside).
public class CabinGauges : MonoBehaviour
{
    [Serializable]
    public class Needle
    {
        public Transform hand;              // points to the top of the dial, turns around its forward axis
        public bool rpm;                    // else km/h
        public float zero, full, top;       // degrees at 0 and at the end of the scale (+ = clockwise), and the number there
        [NonSerialized] public float at;
        public Quaternion rest = Quaternion.identity;
        public float figures;               // > 0: not a needle but the speed in figures this high (metres), three places around the hand's middle
        [NonSerialized] public Mesh mesh;
        [NonSerialized] public int shown;
    }

    // the strip of figures 0-9 in cabin_albedo.png (atlas.py, "digits"): left edge, width of one figure, top and bottom, in pixels of 1024. The place after the 9 is empty.
    const float StripX = 4f, StripStep = 26f, StripTop = 4f, StripBottom = 44f, Pixel = 1f / 1024f;
    static readonly Vector2[] uv = new Vector2[12];

    public Needle[] needles = new Needle[0];
    ICar car;

    void OnEnable()
    {
        car = GetComponentInParent<ICar>();
        foreach (var n in needles) { if (n.figures > 0f) { if (!n.mesh) Build(n); n.shown = -1; Show(n); } else { n.at = Want(n); Turn(n); } }
    }

    void OnDestroy() { foreach (var n in needles) if (n.mesh) Destroy(n.mesh); }

    static void Build(Needle n)
    {
        float h = n.figures * .5f, w = n.figures * StripStep / (StripBottom - StripTop);
        var v = new Vector3[12]; var c = new Color32[12]; var up = new Vector3[12]; var t = new int[18];
        for (int i = 0; i < 3; i++)
        {
            float x = (i - 1.5f) * w; int k = i * 4;
            v[k] = new Vector3(x, -h); v[k + 1] = new Vector3(x, h); v[k + 2] = new Vector3(x + w, h); v[k + 3] = new Vector3(x + w, -h);
            for (int j = 0; j < 4; j++) { c[k + j] = new Color32(255, 0, 8, 255); up[k + j] = Vector3.back; }
            t[i * 6] = k; t[i * 6 + 1] = k + 1; t[i * 6 + 2] = k + 2; t[i * 6 + 3] = k; t[i * 6 + 4] = k + 2; t[i * 6 + 5] = k + 3;
        }
        n.mesh = new Mesh { name = "Figures", vertices = v, normals = up, colors32 = c, uv = uv, triangles = t };
        n.mesh.MarkDynamic();
        if (n.hand) n.hand.GetComponent<MeshFilter>().sharedMesh = n.mesh;
    }

    void Show(Needle n)
    {
        int speed = car == null ? 0 : Mathf.Min(999, Mathf.RoundToInt(Mathf.Abs(car.SpeedKmh)));
        if (speed == n.shown) return;
        n.shown = speed;
        Place(speed); n.mesh.uv = uv;
    }

    /// Picture coordinates of the three places for this speed: 7 = empty, empty, 7.
    public static Vector2[] Place(int speed)
    {
        for (int i = 2, rest = speed; i >= 0; i--, rest /= 10)
        {
            int d = rest > 0 || i == 2 ? rest % 10 : 10;
            float x0 = (StripX + d * StripStep) * Pixel, x1 = (StripX + (d + 1) * StripStep) * Pixel, y0 = 1f - StripBottom * Pixel, y1 = 1f - StripTop * Pixel;
            uv[i * 4] = new Vector2(x0, y0); uv[i * 4 + 1] = new Vector2(x0, y1); uv[i * 4 + 2] = new Vector2(x1, y1); uv[i * 4 + 3] = new Vector2(x1, y0);
        }
        return uv;
    }

    float Want(Needle n) => car == null || n.top <= 0f ? 0f : Mathf.Clamp(Mathf.Abs(n.rpm ? car.Rpm : car.SpeedKmh) / n.top, 0f, 1.03f);

    void Turn(Needle n) { if (n.hand) n.hand.localRotation = n.rest * Quaternion.Euler(0f, 0f, -Mathf.LerpUnclamped(n.zero, n.full, n.at)); }

    void LateUpdate()
    {
        float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
        for (int i = 0; i < needles.Length; i++)
        {
            var n = needles[i];
            if (n.figures > 0f) { Show(n); continue; }
            n.at = Mathf.Lerp(n.at, Want(n), k); Turn(n);
        }
    }
}
