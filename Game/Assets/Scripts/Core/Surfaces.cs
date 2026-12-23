using System.Collections.Generic;
using UnityEngine;

public enum SurfaceType : byte { Asphalt, Concrete, Paving, Dirt, Grass, Gravel, Water, Metal }

/// Put next to a collider to say what it is made of. No component = asphalt.
[DisallowMultipleComponent]
public class Surface : MonoBehaviour
{
    public SurfaceType type = SurfaceType.Asphalt;
}

/// Surface lookup and numbers shared by tyres, sounds, dust and footsteps.
public static class Surfaces
{
    static readonly Dictionary<Collider, SurfaceType> cache = new Dictionary<Collider, SurfaceType>(512);

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Clear() => cache.Clear();

    public static SurfaceType Of(Collider c)
    {
        if (!c) return SurfaceType.Asphalt;
        if (cache.TryGetValue(c, out var t)) return t;
        var s = c.GetComponent<Surface>();
        t = s ? s.type : SurfaceType.Asphalt;
        cache[c] = t;
        return t;
    }

    /// Tyre grip compared with dry asphalt.
    public static float Grip(SurfaceType t)
    {
        switch (t)
        {
            case SurfaceType.Concrete: return 0.97f;
            case SurfaceType.Paving: return 0.92f;
            case SurfaceType.Dirt: return 0.66f;
            case SurfaceType.Grass: return 0.55f;
            case SurfaceType.Gravel: return 0.62f;
            case SurfaceType.Water: return 0.35f;
            case SurfaceType.Metal: return 0.75f;
            default: return 1f;
        }
    }

    /// Rolling resistance coefficient.
    public static float Rolling(SurfaceType t)
    {
        switch (t)
        {
            case SurfaceType.Paving: return 0.016f;
            case SurfaceType.Dirt: return 0.045f;
            case SurfaceType.Grass: return 0.07f;
            case SurfaceType.Gravel: return 0.05f;
            case SurfaceType.Water: return 0.12f;
            default: return 0.013f;
        }
    }

    /// Height of the small bumps felt by the suspension, in metres.
    public static float Bumps(SurfaceType t)
    {
        switch (t)
        {
            case SurfaceType.Asphalt: return 0.0015f;
            case SurfaceType.Concrete: return 0.002f;
            case SurfaceType.Paving: return 0.005f;
            case SurfaceType.Dirt: return 0.016f;
            case SurfaceType.Grass: return 0.02f;
            case SurfaceType.Gravel: return 0.014f;
            default: return 0.002f;
        }
    }

    public static bool IsLoose(SurfaceType t) =>
        t == SurfaceType.Dirt || t == SurfaceType.Grass || t == SurfaceType.Gravel;
}
