using System;
using UnityEngine;

public enum PlayerMode { Menu, OnFoot, Driving, Flying }

/// Who and where the player is. Systems listen to the events instead of searching the scene.
public static class Game
{
    public static PlayerMode Mode { get; private set; } = PlayerMode.Menu;
    public static ICar PlayerCar { get; private set; }          // the car being driven, else null
    /// The thing the world lives around: the driven car, the walking player, or the menu camera.
    public static Transform Focus { get; private set; }
    public static Vector3 FocusVelocity { get; private set; }
    public static bool Paused { get; private set; }
    public static RoadNetwork Roads { get; set; }

    public static event Action<PlayerMode> ModeChanged;
    public static event Action<ICar> PlayerCarChanged;
    public static event Action<bool> PausedChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        Mode = PlayerMode.Menu; PlayerCar = null; Focus = null; Paused = false; Roads = null;
        ModeChanged = null; PlayerCarChanged = null; PausedChanged = null;
        Time.timeScale = 1f;
    }

    public static void Drive(ICar car)
    {
        PlayerCar = car; Focus = car.transform; Mode = PlayerMode.Driving;
        PlayerCarChanged?.Invoke(car); ModeChanged?.Invoke(Mode);
    }

    public static void Walk(Transform person)
    {
        PlayerCar = null; Focus = person; Mode = PlayerMode.OnFoot;
        PlayerCarChanged?.Invoke(null); ModeChanged?.Invoke(Mode);
    }

    public static void Fly(Transform jet)
    {
        PlayerCar = null; Focus = jet; Mode = PlayerMode.Flying;
        PlayerCarChanged?.Invoke(null); ModeChanged?.Invoke(Mode);
    }

    public static void ShowMenu(Transform focus)
    {
        PlayerCar = null; Focus = focus; Mode = PlayerMode.Menu;
        PlayerCarChanged?.Invoke(null); ModeChanged?.Invoke(Mode);
    }

    public static void SetPaused(bool on)
    {
        if (on == Paused) return;
        Paused = on; Time.timeScale = on ? 0f : 1f; PausedChanged?.Invoke(on);
    }

    static Vector3 lastPos;
    internal static void TrackFocus(float dt)
    {
        if (!Focus || dt <= 0f) return;
        Vector3 p = Focus.position;
        Vector3 v = (p - lastPos) / dt;
        FocusVelocity = v.sqrMagnitude < 100f * 100f ? Vector3.Lerp(FocusVelocity, v, 0.2f) : Vector3.zero;
        lastPos = p;
    }
}
