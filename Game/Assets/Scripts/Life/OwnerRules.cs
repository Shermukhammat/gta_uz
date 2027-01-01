/// What somebody does who is put out of his car. Only the rules; DoorLife plays them.
public static class OwnerRules
{
    public enum Way : byte { Calls, Chases, Fights }

    public const float Gone = 24f;         // metres: it makes no sense to run after the car any more
    public const float Sprint = 4.4f;      // m/s he runs after it
    public const float Breath = 5.5f;      // seconds he can run like that
    public const float Waits = 7f;         // seconds he stands beside a car that does not move, then he goes and calls
    public const float Grabs = 0.9f;       // seconds after the thief has sat down until he tears the door open

    static int Dice(int look, uint what) { uint n = ((uint)look + what) * 2654435761u; n ^= n >> 15; n = n * 2246822519u >> 8; return (int)(n % 100u); }

    /// Steps on the gas as soon as a stranger pulls at his door, if the road is free.
    public static bool Quick(int look) => Dice(look, 7919u) < 30;

    /// The same person always does the same. Who walks slowly is old: he neither runs nor fights.
    public static Way Of(int look, float pace)
    {
        if (pace < 1.05f) return Way.Calls;
        int k = Dice(look, 0u);
        return k < 32 ? Way.Calls : k < 68 ? Way.Chases : Way.Fights;
    }
}
