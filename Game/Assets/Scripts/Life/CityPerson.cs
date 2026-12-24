using UnityEngine;

/// Lets bullets find the person they hit. Added by PedestrianManager to everybody it puts on the street.
public class CityPerson : MonoBehaviour, IHittable
{
    public PedestrianManager.Body body;

    public bool IsDown => body == null || body.w == null || body.w.down;

    public void TakeHit(in Shot shot)
    {
        if (body != null && PedestrianManager.Instance) PedestrianManager.Instance.Hit(body, shot);
    }
}
