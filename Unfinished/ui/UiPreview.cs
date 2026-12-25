#if UNITY_EDITOR
using System;
using UnityEngine;

/// Fake car and a page flipper to photograph the interface without the rest of the game (editor only).
public class UiPreview : MonoBehaviour, ICar, ICarDriver
{
    public Hud hud;
    public Menus menus;
    public CarSpec spec;
    float t; int step = -1;

    public Rigidbody Body => null;
    public CarSpec Spec => spec;
    public CarRig Rig => null;
    public ICarDriver Driver { get => this; set { } }
    public CarInput Input => default;
    public float SpeedKmh => 87f;
    public float ForwardSpeed => 24f;
    public float Rpm => 4300f;
    public float Load => 0.7f;
    public int Gear => 3;
    public bool Shifting => false;
    public bool EngineOn => true;
    public bool HandbrakeOn => false;
    public float SteerAngle => 0f;
    public int WheelCount => 4;
    public WheelState GetWheel(int i) => new WheelState { grounded = true };
    public event Action<CarImpact> Impact { add { } remove { } }
    public void Teleport(Vector3 p, Quaternion r) { }
    public bool Simulated { get; set; }
    public CarInput Read(ICar car, float dt) => default;

    void Update()
    {
        t += Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.deltaTime;
        int s = Mathf.FloorToInt(t / 1.5f);
        if (s == step) return;
        step = s;
        switch (s)
        {
            case 0: Game.ShowMenu(transform); menus.ShowHome(); break;
            case 1: menus.SendMessage("GoCars"); break;
            case 2: menus.SendMessage("GoSettings"); break;
            case 3: menus.Hide(); Settings.Steer = SteerMode.Buttons; Game.Drive(this); Toast.Say("Manzilga yetib keldingiz"); break;
            case 4: Settings.Steer = SteerMode.Wheel; break;
            case 5: Game.Walk(transform); break;
            case 6: menus.ShowPause(); break;
            case 7: Game.SetPaused(false); menus.ShowMap(); break;
        }
    }
}
#endif
