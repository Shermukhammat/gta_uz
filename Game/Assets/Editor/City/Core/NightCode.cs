using UnityEngine;

/// The numbers of windows and signs in the corner colours of the kit (three lowest bits of red, green and blue): written by Blender/kit/windows.py,
/// read by KitBuilding.shader. Here only what the city builder and the tests need of them.
public static class NightCode
{
    public const int Home = 1, Office = 2, Shop = 3, Sign = 4, Lamp = 5, Far = 6, Merged = 7;

    public static int Kind(Color32 c) => c.b & 7;
    public static int Number(Color32 c) => (c.r & 7) + ((c.g & 7) << 3);

    /// The number of a house, 0 to 63, from the place where it stands (UzHouse in UZLight.hlsl).
    public static int Of(Vector2 foot) { float v = foot.x * 0.1371f + foot.y * 0.2917f; return Mathf.FloorToInt((v - Mathf.Floor(v)) * 64f) & 63; }

    /// A far house loses its own place when it is merged with others: its number moves into its corners.
    public static Color32 House(Color32 c, Vector2 foot)
    {
        if (Kind(c) != Far) return c;
        int n = Of(foot);
        return new Color32((byte)((c.r & ~7) | (n & 7)), (byte)((c.g & ~7) | (n >> 3)), (byte)((c.b & ~7) | Merged), c.a);
    }
}
