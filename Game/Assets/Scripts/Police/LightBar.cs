using UnityEngine;

/// Red and blue lamps on the roof that take turns. Two lit meshes that are switched on and off, no real lights.
/// On = a chase: quick double flashes. Calm = on patrol: slowly one and then the other, so that everybody sees from far away who is coming.
public class LightBar : MonoBehaviour
{
    public GameObject red, blue;
    public bool On { get; set; }
    public bool Calm { get; set; }

    void Update()
    {
        bool r, b;
        if (On) { float t = Time.time * 2.4f % 1f; r = t < 0.5f && t % 0.17f < 0.11f; b = t >= 0.5f && t % 0.17f < 0.11f; }
        else { float t = Time.time * 0.65f % 1f; r = Calm && t < 0.44f; b = Calm && t >= 0.5f && t < 0.94f; }
        if (red.activeSelf != r) red.SetActive(r);
        if (blue.activeSelf != b) blue.SetActive(b);
    }
}
