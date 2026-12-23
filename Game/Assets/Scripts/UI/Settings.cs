using System;
using UnityEngine;

public enum SteerMode { Buttons, Wheel, Tilt }

/// Player choices that are not graphics or volume. Saved on the phone.
public static class Settings
{
    public static event Action Changed;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset() => Changed = null;

    public static SteerMode Steer
    {
        get => (SteerMode)PlayerPrefs.GetInt("steer_mode", 0);
        set { PlayerPrefs.SetInt("steer_mode", (int)value); Changed?.Invoke(); }
    }
    public static float SteerSensitivity
    {
        get => PlayerPrefs.GetFloat("steer_sens", 1f);
        set { PlayerPrefs.SetFloat("steer_sens", value); Changed?.Invoke(); }
    }
    public static bool ShowFps
    {
        get => PlayerPrefs.GetInt("show_fps", 0) == 1;
        set { PlayerPrefs.SetInt("show_fps", value ? 1 : 0); Changed?.Invoke(); }
    }
    /// Gearbox the player wants in this car: false = automatic, true = manual.
    public static bool IsManual(string car) => PlayerPrefs.GetInt("manual_" + car, 0) == 1;
    public static void SetManual(string car, bool on) { PlayerPrefs.SetInt("manual_" + car, on ? 1 : 0); Changed?.Invoke(); }
    /// For players who do not want to change gears at all, also not in a manual car from the street.
    public static bool AlwaysAutomatic
    {
        get => PlayerPrefs.GetInt("always_auto", 0) == 1;
        set { PlayerPrefs.SetInt("always_auto", value ? 1 : 0); Changed?.Invoke(); }
    }
    /// The player also works the clutch (manual gearbox only).
    public static bool ClutchPedal
    {
        get => PlayerPrefs.GetInt("clutch_pedal", 0) == 1;
        set { PlayerPrefs.SetInt("clutch_pedal", value ? 1 : 0); Changed?.Invoke(); }
    }
    public static string CarId
    {
        get => PlayerPrefs.GetString("car", "nexia2");
        set => PlayerPrefs.SetString("car", value);
    }
    /// 0 = Bolta, 1 = Aziza.
    public static int Hero
    {
        get => PlayerPrefs.GetInt("hero", 0);
        set => PlayerPrefs.SetInt("hero", value);
    }
    public static int PaintOf(string car) => PlayerPrefs.GetInt("paint_" + car, 0);
    public static void SetPaint(string car, int i) => PlayerPrefs.SetInt("paint_" + car, i);
}
