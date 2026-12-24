using UnityEngine;

/// Materials for marks, smoke and shadows. Saved in Assets/Data/Cars/Resources/CarEffects.asset by CarEffectBuilder,
/// so the shaders are always part of the phone build and nobody has to fill in links.
public class CarEffectAssets : ScriptableObject
{
    public Material skid, smoke, shadow, fire;

    static CarEffectAssets loaded;
    public static CarEffectAssets Get() => loaded ? loaded : loaded = Resources.Load<CarEffectAssets>("CarEffects");
}
