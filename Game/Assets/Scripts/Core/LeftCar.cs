using UnityEngine;

/// The car that he has got out of without switching it off: its engine goes on and so does its radio. It is switched off when he takes another
/// one or goes so far away that he can't see or hear it any more, so that no car of his burns its fuel somewhere in the city for ever.
public static class LeftCar
{
    const float Gone = 90f;
    static ICar car;

    /// null = there is none, or its engine is off by now.
    public static ICar Now => car.Alive() && car.Ignition ? car : null;

    public static void Leave(ICar c) { if (c != car) SwitchOff(); car = c; }

    /// From the eyes of whoever walks there. next = the car he sits in now or climbs into.
    public static void Tick(Vector3 from, ICar next)
    {
        if (car == null) return;
        if (!car.Alive() || !car.Ignition) { car = null; return; }
        if (next == car) { if (Game.PlayerCar == car) car = null; return; }                  // he is back in it
        if (next != null || (car.transform.position - from).sqrMagnitude > Gone * Gone) SwitchOff();
    }

    public static void SwitchOff() { if (car.Alive() && car.Driver == null) car.Ignition = false; car = null; }

    const float Shut = 0.42f, ShutDull = 0.85f, Open = 1f, OpenDull = 0.05f, Near = 2f, Far = 42f;

    /// What his radio sounds like at this distance from the car. open = its widest open door, 0 to 1: a hand's breadth lets most of it out already.
    public static (float loud, float dull) Radio(float metres, float open)
    {
        float gone = Mathf.Clamp01(1f - (metres - Near) / (Far - Near)), air = Mathf.Sqrt(Mathf.Clamp01(open));
        return (gone * gone * Mathf.Lerp(Shut, Open, air), Mathf.Lerp(ShutDull, OpenDull, air));
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    public static void Forget() => car = null;
}
