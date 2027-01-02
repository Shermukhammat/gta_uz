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

    /// Why the generator of a hybrid went out by itself. Who tells the driver sets it back.
    public enum Halt : byte { None, Full, Empty }
    public Halt Stopped { get; set; }
    public bool Generator => sheet.generator;
    /// Its engine turns at its own speed, whatever the wheels do: this is heard.
    public float Rpm { get; private set; }
    public float Work { get; private set; }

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
        if (sheet.generator)
        {
            if (!(car.Driver is PlayerDriver) || !car.Ignition) sheet.generator = false;
            else { Fuels.Generate(car.Spec, sheet, dt); if (!sheet.generator) Stopped = Fuels.Left(car.Spec, sheet, Fuel.Petrol) <= 0f ? Halt.Empty : Halt.Full; }
        }
        float hard = sheet.generator ? Mathf.Clamp01(Mathf.Max(car.Load * 0.8f, 1f - Fuels.Share(car.Spec, sheet, Fuel.Power) * 4f)) : 0f;
        Work = Mathf.MoveTowards(Work, sheet.generator ? 0.35f + 0.45f * hard : 0f, dt * 0.8f);
        Rpm = Mathf.MoveTowards(Rpm, sheet.generator ? 1750f + 850f * hard : 0f, dt * (sheet.generator && Rpm > 1700f ? 450f : 1500f));
        if ((car.Driver is PlayerDriver || car.Driver == null) && car.EngineOn) Fuels.Burn(car.Spec, sheet, car.ForwardSpeed, car.Load, dt);
        Look();
    }

    /// The button of a hybrid: its petrol engine on or off. Returns what the driver is told.
    public string Toggle()
    {
        var s = car.Spec; Stopped = Halt.None;
        if (sheet.generator) { sheet.generator = false; Look(); return "Generator o‘chirildi"; }
        if (!Fuels.Hybrid(s)) return null;
        if (Fuels.Left(s, sheet, Fuel.Petrol) <= 0f) return "Benzin tugagan: generator ishlamaydi";
        if (Fuels.Share(s, sheet, Fuel.Power) > 0.98f) return "Batareya to‘la, generator kerak emas";
        if (!car.Ignition) car.Ignition = true;
        if (!car.Ignition) return "Avval mashinani yoqing";
        sheet.generator = true; Look(); return "Generator yoqildi: benzin batareyani zaryadlaydi";
    }

    /// After something was filled in or switched: the engine knows at once.
    public void Look()
    {
        var s = car.Spec;
        Now = Fuels.Now(s, sheet); Level = Fuels.Level(s, sheet); Rest = Fuels.Rest(s, sheet);
        if (!(car is CarController c)) return;
        c.Dry = Now == Fuel.None; c.Strength = Fuels.Strength(s, sheet);
    }
}
