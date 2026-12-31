using System;
using System.Collections;
using UnityEngine;

/// What happens when the player goes down or the police catch him: the end scene (EndScene), and then he stands in front of the next hospital or
/// police station with a little less money. Caught: the guns stay with the police, who sell them back (PublicDoors).
public class Downfall : MonoBehaviour
{
    public PlayerOnFoot player;
    public Hud hud;
    public ChaseCamera chase;
    public Transform home;                    // used when the city has no hospital or police station
    /// Called when the screen is dark: end jobs, leave the car.
    public Action Before;
    /// So'm. The fine grows with the stars. Who has less pays what is there, so nobody gets stuck.
    public const int Bill = 1500000, Fine = 1000000, PerStar = 1500000;
    const float Arrival = 3.2f;               // s the camera takes from the front of the building to the player
    bool busy;

    void Awake() { Health.WentDown += Hurt; Arrest.Happened += Caught; }
    void OnDestroy() { Health.WentDown -= Hurt; Arrest.Happened -= Caught; }

    public static long Costs(bool caught, int stars, long money) => Math.Min(caught ? Fine + (long)PerStar * stars : Bill, money);

    /// The line under the big word.
    public static string Words(bool caught, long cost, bool armed)
    {
        if (cost <= 0) return caught ? "Pulingiz yo‘q: ogohlantirib qo‘yib yuborishdi" : "Pulingiz yo‘q: shifokorlar bepul davoladi";
        return (caught ? "Jarima: " : "Shifoxona: ") + TaxiJob.Som(cost) + (armed ? ". Qurollar politsiyada qoldi" : "");
    }

    void Hurt() => Begin(false);
    void Caught() => Begin(true);
    void Begin(bool caught) { if (!busy && Game.Mode != PlayerMode.Menu) StartCoroutine(Run(caught)); }

    IEnumerator Run(bool caught)
    {
        busy = true;
        long cost = Costs(caught, Wanted.Stars, Wallet.Money);
        bool armed = caught && Arsenal.Any;
        Arsenal.Away();
        var scene = EndScene.Begin(chase, Game.Focus, caught, Words(caught, cost, armed));
        while (scene && !scene.Dark) yield return null;

        Vector3 place = home.position; float yaw = home.eulerAngles.y;
        if (Nearest(caught ? PoiType.Police : PoiType.Hospital, out var p)) { yaw = p.yaw; place = InFront(p.pos, yaw, 1.6f); }
        Before?.Invoke();
        Wallet.Pay(Math.Min(cost, Wallet.Money));
        if (caught) Arsenal.Confiscate();
        Wanted.Set(0); Health.Restore(); Arrest.Set(0f);
        // The building first, with its sign, then around the player to the place behind him.
        var turn = Quaternion.Euler(0f, yaw, 0f);
        Vector3 eye = place + Vector3.up * 1.6f, from = eye + turn * new Vector3(3.4f, 1.9f, 8.5f);
        if (Physics.Linecast(eye, from, out var hit, Layers.CameraMask, QueryTriggerInteraction.Ignore)) from = Vector3.Lerp(eye, hit.point, 0.85f);
        chase.Arrive(from, Quaternion.LookRotation(eye + Vector3.up * 0.9f - from), Arrival);
        player.BeginOnFoot(place, yaw);
        if (scene) scene.Finish();
        hud.Blink();
        busy = false;
    }

    /// A little away from the door, if nothing stands there.
    static Vector3 InFront(Vector3 door, float yaw, float metres)
    {
        Vector3 to = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        return Physics.SphereCast(door + Vector3.up, 0.35f, to, out _, metres + 0.3f, Layers.CameraMask, QueryTriggerInteraction.Ignore) ? door : door + to * metres;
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
