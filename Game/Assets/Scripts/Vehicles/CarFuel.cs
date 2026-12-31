using UnityEngine;

/// The fuel in one car. It is used only while the player drives: a car of the city gets its amount when somebody asks for the first time
/// and its driver never has to stop for it. Nothing left = the engine dies, the car rolls out and does not start again (CarController.Dry).
/// The player's own cars share the sheet with their entry in MyCars, so it is saved with them.
public class CarFuel : MonoBehaviour
{
    public FuelSheet sheet = new FuelSheet();
    ICar car;

    /// What it runs on now, how full that store is (0..1), and the minutes of normal driving that are left altogether.
    public Fuel Now { get; private set; }
    public float Level { get; private set; } = 1f;
    public float Rest { get; private set; } = 30f;
    public CarSpec Spec => car.Spec;

    /// Of this car. The first time somebody asks it is filled like a car from the street.
    public static CarFuel Of(ICar car)
    {
        var go = car.transform.gameObject;
        if (go.TryGetComponent<CarFuel>(out var f)) return f;
        f = go.AddComponent<CarFuel>(); f.car = car;
        f.sheet = Fuels.Street(car.Spec, () => Random.value);
        f.Look();
        return f;
    }

    /// This sheet belongs to the car from now on.
    public void Take(FuelSheet from) { sheet = from ?? new FuelSheet(); Look(); }

    void FixedUpdate() => Step(Time.fixedDeltaTime);

    public void Step(float dt)
    {
        if (car == null) return;
        if (car.Driver is PlayerDriver && car.EngineOn) Fuels.Burn(car.Spec, sheet, car.ForwardSpeed, car.Load, dt);
        Look();
    }

    /// After something was filled in or switched: the engine knows at once.
    public void Look()
    {
        var s = car.Spec;
        Now = Fuels.Now(s, sheet); Level = Fuels.Level(s, sheet); Rest = Fuels.Rest(s, sheet);
        if (!(car is CarController c)) return;
        c.Dry = Now == Fuel.None; c.Strength = Fuels.Strength(Now);
    }
}
