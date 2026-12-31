using System;
using UnityEngine;

/// Fire-and-forget sounds. Anyone may call these; the audio system plays them (silent when it is missing).
/// ids: door_open door_close horn step_hard step_soft step_grass jump land crash_light crash_heavy glass
///      scrape kerb bump ui_tap ui_back enter_car engine_start engine_stop airbag ears
public static class Sfx
{
    public static Action<string, Vector3, float, float> At;   // id, position, volume, pitch
    public static Action<string, float> Flat;                 // id, volume (not in the 3D world: menus)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { At = null; Flat = null; }

    public static void Play(string id, Vector3 position, float volume = 1f, float pitch = 1f) => At?.Invoke(id, position, volume, pitch);
    public static void Play2D(string id, float volume = 1f) => Flat?.Invoke(id, volume);
}

/// Short messages on the screen.
public static class Toast
{
    public static Action<string> Show;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() => Show = null;
    public static void Say(string text) => Show?.Invoke(text);
}
