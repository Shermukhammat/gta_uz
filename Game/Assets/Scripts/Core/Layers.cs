/// Physics layers (names are set in ProjectSettings/TagManager.asset).
public static class Layers
{
    public const int Ground = 6;     // roads, pavements, grass, floors: things you drive or walk on
    public const int Building = 7;   // walls, buildings, fences: static things you crash into
    public const int Car = 8;        // every car body
    public const int Ped = 9;        // NPC people
    public const int Prop = 10;      // poles, bins, benches, trees
    public const int Player = 11;    // the player on foot
    public const int Debris = 12;    // parts of cars on the road: they touch the ground and buildings only; cars kick them aside by code (CarDebris)

    public const int GroundMask = 1 << Ground;
    public const int StaticMask = (1 << Ground) | (1 << Building) | (1 << Prop);
    /// What wheels can stand on.
    public const int WheelMask = (1 << Ground) | (1 << Building) | (1 << Prop) | (1 << 0);
    /// What the camera must not go through.
    public const int CameraMask = (1 << Ground) | (1 << Building) | (1 << 0);
}
