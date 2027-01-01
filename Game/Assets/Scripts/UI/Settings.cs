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
    /// The camera stays where the player turns it. Off: a moment later it goes back behind the car or the plane by itself.
    public static bool FreeCamera
    {
        get => PlayerPrefs.GetInt("camera_free", 0) == 1;
        set { PlayerPrefs.SetInt("camera_free", value ? 1 : 0); Changed?.Invoke(); }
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
