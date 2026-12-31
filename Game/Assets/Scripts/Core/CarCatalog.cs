using UnityEngine;

/// All cars of the game in menu order (Assets/Data/CarCatalog.asset).
public class CarCatalog : ScriptableObject
{
    /// The car everybody starts with. It costs nothing the first time and always comes back.
    public const string First = "nexia2";
    public CarSpec[] cars = new CarSpec[0];

    public CarSpec Find(string id)
    {
        foreach (var c in cars) if (c && c.id == id) return c;
        foreach (var c in cars) if (c && c.playable) return c;
        return null;
    }

    /// Next playable car in the list, wrapping around.
    public CarSpec Step(CarSpec from, int dir)
    {
        int n = cars.Length, i = Mathf.Max(0, System.Array.IndexOf(cars, from));
        for (int k = 0; k < n; k++)
        {
            i = (i + dir + n) % n;
            if (cars[i] && cars[i].playable && cars[i].prefab) return cars[i];
        }
        return from;
    }
}
