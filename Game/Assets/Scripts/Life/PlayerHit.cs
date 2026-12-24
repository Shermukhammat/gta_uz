using UnityEngine;

/// The player on foot can be hit too. Sits on the Player object.
public class PlayerHit : MonoBehaviour, IHittable
{
    [Tooltip("Part of a bullet's damage the player takes. Low, so that a mistake is not the end.")]
    public float share = 0.28f;

    public bool IsDown => Health.Down;

    public void TakeHit(in Shot shot)
    {
        if (shot.byPlayer || Health.Down) return;
        Health.Hurt(shot.damage * share);
    }
}
