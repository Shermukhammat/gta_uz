using UnityEngine;

/// The way a car goes from the traffic into the player's hands, without a running game: it drives as a simple model, its driver
/// is shown, the player takes it, the driver climbs out. For the tests and for the pictures of the insides (CarShots, "taken").
public static class TakenCar
{
    public static void Take(CarController car)
    {
        car.Init();
        var home = new GameObject("Traffic of " + car.name) { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var traffic = home.AddComponent<TrafficManager>();
            traffic.Adopt(car);
            var c = traffic.Find(car);
            c.use = TrafficCar.Use.Lane; c.ShowFullModel(false);        // far away
            c.ShowFullModel(true);                                      // SeatedDrivers.Seat: close to the camera
            traffic.Release(car);                                       // PlayerOnFoot.TakeOver
            c.ShowFullModel(false);                                     // SeatedDrivers.Remove: the driver has left
        }
        finally { Object.DestroyImmediate(home); }
    }
}
