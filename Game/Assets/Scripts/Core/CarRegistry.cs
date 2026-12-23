using System.Collections.Generic;
using UnityEngine;

/// Every active car in the world. Cars add and remove themselves, so nobody has to search the scene.
public static class CarRegistry
{
    static readonly List<ICar> cars = new List<ICar>(64);
    public static IReadOnlyList<ICar> All => cars;

    /// Cars of the player's garage. Traffic must never remove or reuse them.
    public static readonly HashSet<ICar> Kept = new HashSet<ICar>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { cars.Clear(); Kept.Clear(); }

    /// False for null and for cars that Unity has already destroyed.
    public static bool Alive(ICar c) => c as Object != null;

    public static void Add(ICar c) { if (c != null && !cars.Contains(c)) cars.Add(c); }
    public static void Remove(ICar c) => cars.Remove(c);
}
