using UnityEngine;

/// Facts about one single car in the world, not about the model: its gearbox and whose it is.
public class CarPapers : MonoBehaviour
{
    public bool manual;          // gear lever instead of automatic: only the tests use it
    public bool mine;            // the player's own car (chosen in the menu, bought, or kept in the garage)
    public bool taken;           // not his, but he took it before: getting in again is no new theft

    /// Would he steal it by driving off in it?
    public bool Strange => !mine && !taken;

    /// Another car of the same kind now: it comes out of the pool with a new number.
    public static void Renew(ICar car) { if (car.transform.TryGetComponent<CarPapers>(out var p)) p.mine = p.taken = false; }

    /// Papers of this car. A car seen for the first time is an automatic: the game has no gear levers any more.
    public static CarPapers Of(ICar car)
    {
        var go = car.transform.gameObject;
        if (go.TryGetComponent<CarPapers>(out var p)) return p;
        p = go.AddComponent<CarPapers>();
        return p;
    }
}
