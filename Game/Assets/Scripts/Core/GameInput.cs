using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// One place for all player input. On-screen controls write to GameInput.Touch, keyboard and gamepad are added,
/// and the game reads the merged values. GameRoot calls Poll() once per frame before everything else.
public static class GameInput
{
    // ---- driving
    public static float Steer { get; private set; }            // -1 .. 1, raw
    public static bool SteerIsAnalog { get; private set; }     // wheel, stick or tilt: follow it directly. Buttons / keys: smooth it
    public static float Throttle { get; private set; }
    public static float Brake { get; private set; }
    public static bool Handbrake { get; private set; }
    public static bool Horn { get; private set; }

    // ---- walking
    public static Vector2 Move { get; private set; }           // x right, y forward, length <= 1
    public static bool Run { get; private set; }

    // ---- pressed this frame
    public static bool EnterExitDown { get; private set; }
    public static bool JumpDown { get; private set; }
    public static bool CameraDown { get; private set; }
    public static bool LightsDown { get; private set; }
    public static bool ResetDown { get; private set; }
    public static bool PauseDown { get; private set; }

    /// Written by the on-screen controls. The "press" flags are cleared by Poll().
    public static class Touch
    {
        public static float steer; public static bool steerAnalog;
        public static float throttle, brake;
        public static bool handbrake, horn, run;
        public static Vector2 move;
        public static bool enterExit, jump, camera, lights, reset, pause;

        public static void Release()
        {
            steer = throttle = brake = 0f; steerAnalog = handbrake = horn = run = false; move = Vector2.zero;
        }
    }

    /// Test scripts set this to play inputs through Touch before each Poll.
    public static Action Scripted;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset()
    {
        Touch.Release();
        Scripted = null;
        Steer = Throttle = Brake = 0f; Move = Vector2.zero;
        SteerIsAnalog = Handbrake = Horn = Run = false;
        EnterExitDown = JumpDown = CameraDown = LightsDown = ResetDown = PauseDown = false;
    }

    public static void Poll()
    {
        Scripted?.Invoke();

        float steer = Touch.steer, thr = Touch.throttle, brk = Touch.brake;
        bool analog = Touch.steerAnalog, hand = Touch.handbrake, horn = Touch.horn, run = Touch.run;
        Vector2 move = Touch.move;
        bool enter = Touch.enterExit, jump = Touch.jump, cam = Touch.camera, lights = Touch.lights, reset = Touch.reset, pause = Touch.pause;
        Touch.enterExit = Touch.jump = Touch.camera = Touch.lights = Touch.reset = Touch.pause = false;

#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            Vector2 kv = Vector2.zero;
            if (k.wKey.isPressed || k.upArrowKey.isPressed) kv.y += 1f;
            if (k.sKey.isPressed || k.downArrowKey.isPressed) kv.y -= 1f;
            if (k.aKey.isPressed || k.leftArrowKey.isPressed) kv.x -= 1f;
            if (k.dKey.isPressed || k.rightArrowKey.isPressed) kv.x += 1f;
            if (kv.x != 0f) { steer = kv.x; analog = false; }
            thr = Mathf.Max(thr, kv.y); brk = Mathf.Max(brk, -kv.y);
            if (kv != Vector2.zero) move = kv.normalized;
            hand |= k.spaceKey.isPressed; jump |= k.spaceKey.wasPressedThisFrame;
            run |= k.leftShiftKey.isPressed; horn |= k.hKey.isPressed;
            enter |= k.fKey.wasPressedThisFrame; cam |= k.cKey.wasPressedThisFrame;
            lights |= k.lKey.wasPressedThisFrame; reset |= k.rKey.wasPressedThisFrame;
            pause |= k.escapeKey.wasPressedThisFrame;
        }
        var g = Gamepad.current;
        if (g != null)
        {
            Vector2 ls = g.leftStick.ReadValue();
            if (Mathf.Abs(ls.x) > 0.08f) { steer = ls.x; analog = true; }
            if (ls.sqrMagnitude > 0.02f) move = ls;
            thr = Mathf.Max(thr, g.rightTrigger.ReadValue()); brk = Mathf.Max(brk, g.leftTrigger.ReadValue());
            hand |= g.buttonSouth.isPressed; jump |= g.buttonSouth.wasPressedThisFrame; run |= g.leftStickButton.isPressed;
            enter |= g.buttonNorth.wasPressedThisFrame; cam |= g.rightStickButton.wasPressedThisFrame; horn |= g.leftShoulder.isPressed;
            pause |= g.startButton.wasPressedThisFrame;
        }
#endif
        Steer = Mathf.Clamp(steer, -1f, 1f); SteerIsAnalog = analog;
        Throttle = Mathf.Clamp01(thr); Brake = Mathf.Clamp01(brk);
        Handbrake = hand; Horn = horn; Run = run;
        Move = Vector2.ClampMagnitude(move, 1f);
        EnterExitDown = enter; JumpDown = jump; CameraDown = cam; LightsDown = lights; ResetDown = reset; PauseDown = pause;
    }
}
