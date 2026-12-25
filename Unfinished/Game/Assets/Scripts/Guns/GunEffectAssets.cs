using UnityEngine;

/// Materials for flash, sparks, dust, marks and shells. Saved in Assets/Guns/Resources/GunEffects.asset by GunEffectBuilder,
/// so the shaders are always part of the phone build and nobody has to fill in links.
public class GunEffectAssets : ScriptableObject
{
    public Material glow, puff, mark, shell;

    static GunEffectAssets loaded;
    public static GunEffectAssets Get() => loaded ? loaded : loaded = Resources.Load<GunEffectAssets>("GunEffects");
}
