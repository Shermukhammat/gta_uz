using System;
using UnityEngine;

/// The inside of a fighter: the stick and the gas lever follow what the pilot does, and his hands go with them. Made by Blender/planes/cockpit.py, put
/// together by PlaneBuilder. Only the near shape of a plane has it.
public class JetCockpit : MonoBehaviour
{
    /// A screen: its left lower corner and its two sides, in the space of the plane. kind = what it shows (JetScreens).
    [Serializable] public class Screen { public string kind = ""; public Vector3 at, right, up; }
    /// eye = where he looks from, stick and lever = their joints, ...Hold = where a hand lies on each, seen from the joint. middle = the stick stands between his knees.
    [Serializable] public class Plan { public Vector3 eye, stick, stickHold, lever, leverHold; public bool middle; public Screen[] screens = new Screen[0]; public bool There => screens.Length > 0; }

    public Plan plan = new Plan();
    public Transform stick, lever, chair;
    public JetScreens screens;

    public const float Middle = 12f, Side = 9f;                                    // degrees the stick leans: the one at the side moves less
    public const float Shut = -0.085f, Full = 0.065f, Fire = 0.020f;               // metres of the lever from its middle place; with the afterburner it goes on a bit
    float roll, pull, gas = Shut;

    /// The chair went out with him.
    public void Empty(bool on) { if (chair && chair.gameObject.activeSelf == on) chair.gameObject.SetActive(!on); }

    public static Quaternion Lean(float roll, float pull, bool middle) { float k = middle ? Middle : Side; return Quaternion.Euler(-pull * k, 0f, -roll * k); }
    public static float Way(float throttle, float burner) => Mathf.Lerp(Shut, Full, throttle) + Fire * burner;

    public void Steer(float roll, float pull, float throttle, float burner, float dt)
    {
        float soft = 1f - Mathf.Exp(-16f * dt); this.roll = Mathf.Lerp(this.roll, Mathf.Clamp(roll, -1f, 1f), soft); this.pull = Mathf.Lerp(this.pull, Mathf.Clamp(pull, -1f, 1f), soft);
        gas = Mathf.MoveTowards(gas, Way(throttle, burner), 0.5f * dt); Show();
    }

    public void Rest() { roll = pull = 0f; gas = Shut; Show(); }

    void Show()
    {
        if (stick) { stick.localPosition = plan.stick; stick.localRotation = Lean(roll, pull, plan.middle); }
        if (lever) lever.localPosition = plan.lever + Vector3.forward * gas;
    }
}
