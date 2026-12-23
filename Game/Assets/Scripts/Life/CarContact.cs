using UnityEngine;

/// Tells the traffic when one of its cars is touched.
public class CarContact : MonoBehaviour
{
    public TrafficCar owner;
    void OnCollisionEnter(Collision c)
    {
        if (TrafficManager.Instance) TrafficManager.Instance.Touched(owner, c);
    }
}
