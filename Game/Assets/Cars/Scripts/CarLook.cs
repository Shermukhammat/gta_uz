using UnityEngine;

/// Small differences between cars of the same model: the number plate and how dusty the car is.
/// Sits next to CarRig on every car prefab. Random by default; set `plate` or call Set to choose.
[RequireComponent(typeof(CarRig))]
public class CarLook : MonoBehaviour
{
    public int plates = 12;                 // numbers in the car texture
    public int plate = -1;                  // -1 = random
    [Range(0f, 1f)] public float dustMin = 0.10f, dustMax = 0.38f;

    static readonly int PlateId = Shader.PropertyToID("_Plate");
    static readonly int DirtId = Shader.PropertyToID("_Dirt");
    static MaterialPropertyBlock mpb;

    void Awake() => Set(plate >= 0 ? plate : Random.Range(0, Mathf.Max(1, plates)), Random.Range(dustMin, dustMax));

    public void Set(int plateNumber, float dust)
    {
        var rs = GetComponent<CarRig>().paintRenderers;
        if (rs == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        foreach (var r in rs)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb);        // keeps paint and lamps set by CarRig
            mpb.SetFloat(PlateId, plateNumber);
            mpb.SetFloat(DirtId, dust);
            r.SetPropertyBlock(mpb);
        }
    }
}
