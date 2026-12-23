using System.Collections.Generic;
using UnityEngine;

/// Every active car in the world. Cars add and remove themselves, so nobody has to search the scene.
public static class CarRegistry
{
    static readonly List<ICar> cars = new List<ICar>(64);
    public static IReadOnlyList<ICar> All => cars;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => cars.Clear();

    public static void Add(ICar c) { if (c != null && !cars.Contains(c)) cars.Add(c); }
    public static void Remove(ICar c) => cars.Remove(c);
}
