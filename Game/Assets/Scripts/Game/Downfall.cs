using System;
using System.Collections;
using UnityEngine;

/// What happens when the player goes down or the police catch him: big words, a dark screen, and he starts again
/// at the next clinic or police post with a little less money. Caught: the guns are gone too.
public class Downfall : MonoBehaviour
{
    public PlayerOnFoot player;
    public Hud hud;
    public Transform home;                    // used when the city has no clinic or police post
    /// Called when the screen is dark: end jobs, leave the car.
    public Action Before;
    /// So'm. The fine grows with the stars. Who has less pays what is there, so nobody gets stuck.
    public const int Bill = 1500000, Fine = 1000000, PerStar = 1500000;
    bool busy;

    void Awake() { Health.WentDown += Hurt; Arrest.Happened += Caught; }
    void OnDestroy() { Health.WentDown -= Hurt; Arrest.Happened -= Caught; }

    public static long Costs(bool caught, int stars, long money) => Math.Min(caught ? Fine + (long)PerStar * stars : Bill, money);

    void Hurt() { if (!busy) { long c = Costs(false, 0, Wallet.Money); StartCoroutine(Run("YIQILDINGIZ", "Shifoxona: " + TaxiJob.Som(c), PoiType.Hospital, c, false)); } }
    void Caught() { if (!busy) { long c = Costs(true, Wanted.Stars, Wallet.Money); StartCoroutine(Run("QO‘LGA TUSHDINGIZ", "Jarima: " + TaxiJob.Som(c) + ". Qurollar olib qo‘yildi", PoiType.Police, c, true)); } }

    IEnumerator Run(string title, string detail, PoiType to, long cost, bool takeGuns)
    {
        busy = true;
        Arsenal.Away();
        SlowTime.Locked = true;
        float t = 0f;
        while (t < 1.1f) { t += Time.unscaledDeltaTime; Time.timeScale = Mathf.Lerp(1f, 0.35f, t); yield return null; }
        hud.ShowEnd(title, detail);
        Sfx.Play2D(takeGuns ? "caught" : "down");
        yield return new WaitForSecondsRealtime(3.2f);
        Time.timeScale = 1f; SlowTime.Locked = false;
        Vector3 place = home.position; float yaw = home.eulerAngles.y;
        if (Nearest(to, out var p)) { place = p.pos; yaw = p.yaw; }
        Before?.Invoke();
        Wallet.Pay(Math.Min(cost, Wallet.Money));
        if (takeGuns) Arsenal.Lose();
        Wanted.Set(0); Health.Restore(); Arrest.Set(0f);
        player.BeginOnFoot(place, yaw);
        hud.ShowEnd(null, null); hud.Blink();
        busy = false;
    }

    static bool Nearest(PoiType type, out RoadNetwork.Poi best)
    {
        best = null; float d = float.MaxValue;
        if (!Game.Roads || !Game.Focus) return false;
        foreach (var p in Game.Roads.pois)
        {
            if (p.type != type) continue;
            float away = (p.pos - Game.Focus.position).sqrMagnitude;
            if (away < d) { d = away; best = p; }
        }
        return best != null;
    }
}
