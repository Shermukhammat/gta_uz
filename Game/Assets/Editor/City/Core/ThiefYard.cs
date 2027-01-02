using UnityEngine;

/// What is solid of the thieves' garage, in the space of its model: x to the right, y up, z out to the yard, the floor in the middle door is the origin.
/// The same measures stand in Blender/kit/thieves.py. The left and the right garage are shut, one can walk into the middle one.
public static class ThiefYard
{
    public readonly struct Box
    {
        public readonly Vector3 middle, size; public readonly float yaw;
        public Box(Vector3 middle, Vector3 size, float yaw) { this.middle = middle; this.size = size; this.yaw = yaw; }
    }
    static Box B(float x0, float y0, float z0, float x1, float y1, float z1) => new Box(new Vector3(x0 + x1, y0 + y1, z0 + z1) * 0.5f, new Vector3(x1 - x0, y1 - y0, z1 - z0), 0f);

    /// Floor and apron, down into the ground.
    public const float Left = -5.45f, Right = 5.45f, Back = -6.5f, Front = 2.3f, Deep = 0.5f;
    public static readonly Box Floor = B(Left, -Deep, Back, Right, 0f, Front);

    /// Walls, roofs and the open leaves of the door.
    public static readonly Box[] Steel =
    {
        B(-5.30f, -Deep, -6.24f, -1.70f, 2.62f, -0.14f), B(1.90f, -Deep, -6.06f, 5.30f, 2.50f, -0.26f),                          // the red and the green one
        B(-1.75f, 0f, -6.40f, -1.68f, 2.60f, 0.03f), B(1.88f, 0f, -6.40f, 1.95f, 2.60f, 0.03f), B(-1.75f, -Deep, -6.50f, 1.95f, 2.60f, -6.33f),   // walls of the blue one
        B(-1.85f, 2.53f, -6.46f, 2.05f, 3.02f, 0.16f),                                                                       // its roof
        new Box(new Vector3(2.055f, 1.225f, 0.857f), new Vector3(0.08f, 2.45f, 1.71f), 16f), new Box(new Vector3(-1.724f, 1.225f, 0.884f), new Vector3(0.08f, 2.45f, 1.71f), -7f),
    };

    /// What stands in it and in front of it.
    public static readonly Box[] Things =
    {
        B(-1.43f, 0f, -6.33f, 1.63f, 0.88f, -5.71f), B(-1.66f, 0f, -5.33f, -1.16f, 0.92f, -4.43f), B(-1.51f, 0f, -3.56f, -1.13f, 0.70f, -2.64f),   // bench, red cabinet, compressor
        B(1.46f, 0f, -5.10f, 1.88f, 1.99f, -2.80f), B(1.13f, 0f, -1.88f, 1.79f, 0.84f, -1.22f),                                 // shelf, tyres
        B(-5.18f, 0f, 0.22f, -4.52f, 1.04f, 0.88f), B(-4.45f, 0f, 0.15f, -3.79f, 0.63f, 0.81f), B(4.62f, 0f, 0.09f, 5.28f, 0.84f, 0.75f),         // stacks of tyres outside
        B(1.91f, 0f, 0.21f, 2.49f, 0.90f, 0.79f), B(4.71f, 0f, 0.96f, 5.29f, 0.88f, 1.54f),                                     // barrels
        B(2.55f, 0f, -0.10f, 3.55f, 0.95f, 0.40f), B(-3.33f, 0f, 0.18f, -2.67f, 0.60f, 0.64f),                                  // leaning tyres
    };

    /// Does this thing of the city stand where the garage is built? p in the space of the model.
    public static bool InWay(Vector3 p) => p.x > Left - 0.45f && p.x < Right + 0.45f && p.z > Back - 0.45f && p.z < Front + 0.3f;
}
