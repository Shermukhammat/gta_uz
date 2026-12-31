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
    public const int Bill = 150000, Fine = 300000;
    bool busy;

    void Awake() { Health.WentDown += Hurt; Arrest.Happened += Caught; }
    void OnDestroy() { Health.WentDown -= Hurt; Arrest.Happened -= Caught; }

    void Hurt() { if (!busy) StartCoroutine(Run("YIQILDINGIZ", "Shifokorlar sizni topdi", PoiType.Hospital, Bill, false)); }
    void Caught() { if (!busy) StartCoroutine(Run("QO‘LGA TUSHDINGIZ", "Jarima to‘landi, qurollar olib qo‘yildi", PoiType.Police, Fine, true)); }

    IEnumerator Run(string title, string detail, PoiType to, int cost, bool takeGuns)
    {
        busy = true;
        Arsenal.Away();
        float t = 0f;
        while (t < 1.1f) { t += Time.unscaledDeltaTime; Time.timeScale = Mathf.Lerp(1f, 0.35f, t); yield return null; }
        hud.ShowEnd(title, detail);
        Sfx.Play2D(takeGuns ? "caught" : "down");
        yield return new WaitForSecondsRealtime(3.2f);
        Time.timeScale = 1f;
        Vector3 place = home.position; float yaw = home.eulerAngles.y;
        if (Nearest(to, out var p)) { place = p.pos; yaw = p.yaw; }
        Before?.Invoke();
        Wallet.Pay(System.Math.Min(cost, Wallet.Money));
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
