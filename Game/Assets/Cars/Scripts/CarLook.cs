using UnityEngine;

/// What makes two cars of the same model different: the number on the plates and how dusty the car is.
/// Sits next to CarRig on every car prefab. A new car gets a number of its own; call Set to choose one (Plates).
[RequireComponent(typeof(CarRig))]
public class CarLook : MonoBehaviour
{
    [Range(0f, 1f)] public float dustMin = 0.10f, dustMax = 0.38f;

    /// Without spaces: 01A274KB.
    public string Number { get; private set; }
    public float Dust { get; private set; }

    static readonly int NumberId = Shader.PropertyToID("_Number");
    static readonly int DirtId = Shader.PropertyToID("_Dirt");
    static MaterialPropertyBlock mpb;

    void Awake() { if (Number == null) Renew(); }
    void OnDestroy() => Plates.Free(Number);

    /// Another car now: a number that nobody else has, other dust.
    public void Renew() { Plates.Free(Number); Number = null; Set(Plates.New(), Random.Range(dustMin, dustMax)); }

    public void Set(string number) => Set(number, Dust);

    public void Set(string number, float dust)
    {
        if (number != Number) { Plates.Free(Number); Plates.Take(number); }
        Number = number; Dust = dust;
        var rs = GetComponent<CarRig>().paintRenderers;
        if (rs == null) return;
        if (mpb == null) mpb = new MaterialPropertyBlock();
        Vector4 code = Plates.Code(number);
        foreach (var r in rs)
        {
            if (!r) continue;
            r.GetPropertyBlock(mpb);        // keeps paint and lamps set by CarRig
            mpb.SetVector(NumberId, code);
            mpb.SetFloat(DirtId, dust);
            r.SetPropertyBlock(mpb);
        }
    }

    public static CarLook Of(ICar car) => car as Object ? car.transform.GetComponent<CarLook>() : null;
}
