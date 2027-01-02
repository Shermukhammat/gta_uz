using System;
using UnityEngine;

/// A car that knows it is stolen takes the wheel away from him, locks its doors and brings him to the police (PlayerTrapped). This is what
/// everybody else may know about it: the screen, the small map, the shops, the patrols.
public static class Autopilot
{
    /// Drives: on its way, whatever he presses. Stands: it can't go on, the police come to him. There: in front of the police, the doors are open.
    public enum Stage : byte { Off, Drives, Stands, There }

    public static Stage Now { get; private set; }
    public static bool On => Now != Stage.Off;
    /// Its doors are locked: he only gets out by kicking them open.
    public static bool Locked => Now == Stage.Drives || Now == Stage.Stands;
    public static Vector3 Goal { get; private set; }
    /// What is left of the way, in steps of ten metres.
    public static int Metres { get; private set; }
    public static event Action Changed;                          // another stage, or ten metres less

    /// It is worth leaving out what lies between: the screen shows a button for it.
    public const int Long = 250;
    public static bool CanHurry => Now == Stage.Drives && Metres > Long;
    /// He has asked for it (the button TEZROQ).
    public static bool Hurried { get; set; }

    /// The cars that do this, unless they are his own or belong to the police.
    public static bool Guards(ICar car)
    {
        if (!car.Alive() || !car.Spec || car.Spec.id != "tesla") return false;
        var p = CarPapers.Of(car); return !p.mine && !p.police;
    }

    public static void Drive(Vector3 goal, float metres)
    {
        int tens = Mathf.Max(0, Mathf.RoundToInt(metres * 0.1f) * 10); if (Now == Stage.Drives && tens == Metres && goal == Goal) return;
        Now = Stage.Drives; Goal = goal; Metres = tens; Changed?.Invoke();
    }

    public static void Stand() => Set(Stage.Stands);
    public static void Arrive() => Set(Stage.There);
    public static void End() => Set(Stage.Off);

    static void Set(Stage s) { Hurried = false; if (s == Now) return; Now = s; Metres = 0; Changed?.Invoke(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() { Now = Stage.Off; Metres = 0; Hurried = false; Changed = null; }
}
