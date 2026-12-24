using UnityEngine;

/// Red and blue lamps on the roof that take turns. Two lit meshes that are switched on and off, no real lights.
public class LightBar : MonoBehaviour
{
    public GameObject red, blue;
    public bool On { get; set; }

    void Update()
    {
        float t = Time.time * 2.4f % 1f;
        bool r = On && t < 0.5f && t % 0.17f < 0.11f, b = On && t >= 0.5f && t % 0.17f < 0.11f;
        if (red.activeSelf != r) red.SetActive(r);
        if (blue.activeSelf != b) blue.SetActive(b);
    }
}
