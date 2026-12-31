using System;
using UnityEngine;

/// The needles behind the steering wheel. Sits on an own object inside the car that is only switched on in the driver's view (CarRig.SetInside).
public class CabinGauges : MonoBehaviour
{
    [Serializable]
    public class Needle
    {
        public Transform hand;              // points to the top of the dial, turns around its forward axis
        public bool rpm;                    // else km/h
        public float zero, full, top;       // degrees at 0 and at the end of the scale (+ = clockwise), and the number there
        [NonSerialized] public float at;
        public Quaternion rest = Quaternion.identity;
    }

    public Needle[] needles = new Needle[0];
    ICar car;

    void OnEnable()
    {
        car = GetComponentInParent<ICar>();
        foreach (var n in needles) { n.at = Want(n); Turn(n); }
    }

    float Want(Needle n) => car == null || n.top <= 0f ? 0f : Mathf.Clamp(Mathf.Abs(n.rpm ? car.Rpm : car.SpeedKmh) / n.top, 0f, 1.03f);

    void Turn(Needle n) { if (n.hand) n.hand.localRotation = n.rest * Quaternion.Euler(0f, 0f, -Mathf.LerpUnclamped(n.zero, n.full, n.at)); }

    void LateUpdate()
    {
        float k = 1f - Mathf.Exp(-14f * Time.deltaTime);
        for (int i = 0; i < needles.Length; i++) { var n = needles[i]; n.at = Mathf.Lerp(n.at, Want(n), k); Turn(n); }
    }
}
