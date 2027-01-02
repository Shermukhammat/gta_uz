using UnityEngine;

/// Facts about one single car in the world, not about the model: its gearbox, whose it is, and how it is kept from thieves.
public class CarPapers : MonoBehaviour
{
    public enum Howl : byte { None, Horn, Siren }

    public bool manual;          // gear lever instead of automatic: only the tests use it
    public bool mine;            // the player's own car (chosen in the menu, bought, or kept in the garage)
    public bool taken;           // not his, but he took it before: getting in again is no new theft
    public bool police;          // a car of the police: everybody knows it, no paint hides it
    public bool locked;          // nobody opens it without its key: he has to break a window
    public float wires;          // seconds of work under the steering wheel until the engine runs without the key
    public Howl alarm;           // what howls when somebody breaks in or bumps into it

    /// Would he steal it by driving off in it?
    public bool Strange => !mine && !taken;
    /// The alarm waits for a thief.
    public bool Armed => locked && alarm != Howl.None;

    /// Another car of the same kind now: it comes out of the pool with a new number.
    public static void Renew(ICar car) { if (car.transform.TryGetComponent<CarPapers>(out var p)) { p.mine = p.taken = false; p.number = null; p.Unlock(); } }

    /// What its plates say. (Cars without plates have a number too: the police ask for it.)
    public static string Number(ICar car)
    {
        var look = CarLook.Of(car); if (look && !string.IsNullOrEmpty(look.Number)) return look.Number;
        var p = Of(car); return p.number ??= Plates.New();
    }
    public static void SetNumber(ICar car, string n) { var look = CarLook.Of(car); if (look) look.Set(n); else Of(car).number = n; }
    [System.NonSerialized] string number;

    /// Papers of this car. A car seen for the first time is an automatic: the game has no gear levers any more.
    public static CarPapers Of(ICar car)
    {
        var go = car.transform.gameObject;
        if (go.TryGetComponent<CarPapers>(out var p)) return p;
        p = go.AddComponent<CarPapers>();
        return p;
    }

    /// Somebody has parked it. a and b are dice from 0 to 1. One in seven forgets to lock it and leaves the key inside. Newer cars blow their horn when
    /// somebody breaks in, of the old ones every second has a siren.
    public static void Lock(ICar car, float a, float b)
    {
        var p = Of(car); p.Unlock();
        if (p.mine || a >= 0.86f || !car.Rig || !car.Rig.door) return;
        p.locked = true; p.wires = Work(car.Spec);
        p.alarm = Young(car.Spec) ? Howl.Horn : b < 0.45f ? Howl.Siren : Howl.None;
    }

    /// With the key.
    public void Unlock() { locked = false; wires = 0f; alarm = Howl.None; }

    /// Central locking that beeps, and an alarm from the factory.
    public static bool Young(CarSpec s) => s && s.airbags > 0;

    /// Seconds from sitting down until the engine of such a car runs without its key.
    public static float Work(CarSpec s) => s && s.electric && s.tank <= 0f ? 4f : Young(s) ? 3.2f : 2.2f;
}
