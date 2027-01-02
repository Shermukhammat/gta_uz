using System;
using UnityEngine;
using Random = UnityEngine.Random;

/// Taxi work in the car the player drives: go to a waiting passenger, stop, drive to the address, get paid.
/// Calm driving brings a tip, hits cost stars. The money is kept between games.
public class TaxiJob : MonoBehaviour
{
    public Material markerMaterial;
    /// Makes a person standing at a place (set by GameFlow from the people system). May be null.
    public Func<Vector3, float, GameObject> MakePassenger;
    public Action<string, string> Show;               // title and detail on the screen, null = hide
    public Action<bool> Changed;

    public bool On => stage != Stage.Off;

    enum Stage { Off, ToClient, GettingIn, Riding, GettingOut, Wait }
    Stage stage;
    float timer, stars, metres, nextText;
    bool doorOpened, doorClosed;
    Vector3 stop, kerb; float kerbYaw;
    string place = "";
    Marker marker;
    GameObject person;
    ICar car;

    public void Toggle() { if (On) End("Taksi rejimi o‘chirildi"); else if (Autopilot.On) Toast.Say("Avval mashinadan chiqing"); else Begin(); }

    void Begin()
    {
        if (Game.Mode != PlayerMode.Driving || !Game.Roads || Autopilot.On) return;
        car = Game.PlayerCar;
        car.Impact += OnHit;
        Radar.Gps.arrive = 0f;
        NextClient();
        Changed?.Invoke(true);
    }

    public void End(string message)
    {
        if (!On) return;
        stage = Stage.Off;
        if (car as UnityEngine.Object) car.Impact -= OnHit;
        car = null;
        Radar.Gps.arrive = 22f; Radar.Gps.Clear();
        if (marker) marker.Show(false);
        if (person) Destroy(person);
        Show?.Invoke(null, null);
        if (message != null) Toast.Say(message);
        Changed?.Invoke(false);
    }

    void NextClient()
    {
        if (!FindKerb(car.transform.position, 140f, 520f)) { End("Yaqin atrofda mijoz yo‘q"); return; }
        if (person) Destroy(person);
        person = MakePassenger?.Invoke(kerb, kerbYaw);
        Aim();
        stage = Stage.ToClient;
    }

    void Aim()
    {
        Radar.Gps.SetTarget(stop);
        if (!marker) marker = Marker.Make(transform, markerMaterial, 2.6f, 1.9f, new Color(1f, 0.72f, 0.18f, 0.85f));
        marker.Put(stop);
        nextText = 0f;
    }

    /// A free place at the right edge of a normal street, some way from p.
    bool FindKerb(Vector3 p, float min, float max)
    {
        var net = Game.Roads;
        for (int i = 0; i < 400; i++)
        {
            var l = net.lanes[Random.Range(0, net.lanes.Length)];
            if (l.IsConnector || l.right >= 0 || l.length < 45f || l.speedKmh > 65f) continue;
            float s = Random.Range(16f, l.length - 18f);
            l.Sample(s, out var on, out var dir);
            float d = (on - p).magnitude;
            if (d < min || d > max) continue;
            SetKerb(l, on, dir);
            return true;
        }
        return false;
    }

    void SetKerb(RoadNetwork.Lane l, Vector3 on, Vector3 dir)
    {
        Vector3 right = Vector3.Cross(Vector3.up, dir).normalized;
        stop = on;
        kerb = on + right * (l.width * 0.5f + 1.5f);
        if (Physics.Raycast(kerb + Vector3.up * 3f, Vector3.down, out var hit, 8f, 1 << Layers.Ground)) kerb = hit.point;
        kerbYaw = Quaternion.LookRotation(-right).eulerAngles.y;
    }

    /// One of the places on the map, not too near and not too far.
    bool FindAddress()
    {
        var net = Game.Roads;
        for (int i = 0; i < 80; i++)
        {
            var p = net.pois[Random.Range(0, net.pois.Length)];
            float d = (p.pos - car.transform.position).magnitude;
            if (p.type == PoiType.BusStop || p.type == PoiType.Hangar || p.type == PoiType.Race || p.type == PoiType.Thieves || d < 380f || d > 1700f) continue;
            int id = net.NearestLane(p.pos, 150f, out float s);
            if (id < 0 || net.lanes[id].IsConnector) continue;
            var l = net.lanes[id];
            while (l.right >= 0) l = net.lanes[l.right];
            l.Sample(Mathf.Clamp(s, 12f, l.length - 12f), out var on, out var dir);
            SetKerb(l, on, dir);
            place = p.name;
            return true;
        }
        return false;
    }

    void OnHit(CarImpact hit)
    {
        if (stage == Stage.Riding && hit.speed > 2f) stars = Mathf.Max(1f, stars - Mathf.Clamp(hit.speed * 0.06f, 0.1f, 1.2f));
    }

    void Update()
    {
        if (!On || Game.Paused) return;
        if (Game.Mode != PlayerMode.Driving || Game.PlayerCar != car || Autopilot.On)
        {
            End(Game.Mode == PlayerMode.Menu ? null : "Buyurtma bekor qilindi");
            return;
        }
        float dt = Time.deltaTime;
        Vector3 d = stop - car.transform.position; d.y = 0f;
        float away = d.magnitude;
        bool here = away < 9f && car.SpeedKmh < 4f;
        if (!Radar.Gps.Active && (stage == Stage.ToClient || stage == Stage.Riding)) Radar.Gps.SetTarget(stop);      // he went to a gas station on the way
        switch (stage)
        {
            case Stage.ToClient:
                Text("Mijoz kutmoqda", away);
                if (here) Enter(Stage.GettingIn, 2.4f);
                break;
            case Stage.GettingIn:
                Doors();
                if (timer < 1.2f && person) { Destroy(person); person = null; }
                if ((timer -= dt) > 0f) break;
                if (!FindAddress()) { End("Mijoz fikridan qaytdi"); break; }
                stars = 5f; metres = 0f; stage = Stage.Riding;
                Aim();
                Toast.Say("Manzil: " + place);
                break;
            case Stage.Riding:
                metres += car.SpeedKmh / 3.6f * dt;
                Text(place, away);
                if (here) Enter(Stage.GettingOut, 2.2f);
                break;
            case Stage.GettingOut:
                Doors();
                if (timer < 1.2f && !person) person = MakePassenger?.Invoke(kerb, kerbYaw + 180f);
                if ((timer -= dt) > 0f) break;
                // Ten times a real ride: the cars have their real prices, a used one is earned with some 25 to 50 rides.
                int pay = Mathf.RoundToInt((400000f + 900f * metres) * (stars > 4.6f ? 1.25f : stars < 3f ? 0.7f : 1f) / 1000f) * 1000;
                Wallet.Add(pay, "Taksi");
                Sfx.Play2D("ui_ok");
                Toast.Say($"+{Som(pay)}   Baho: {stars:0.0}");
                Show?.Invoke("Mijoz qidirilmoqda", Som(Wallet.Money));
                stage = Stage.Wait; timer = 3.5f;
                break;
            case Stage.Wait:
                if ((timer -= dt) <= 0f) NextClient();
                break;
        }
    }

    void Enter(Stage next, float seconds)
    {
        stage = next; timer = seconds; doorOpened = doorClosed = false;
        marker.Show(false);
        Radar.Gps.Clear();
        Show?.Invoke(next == Stage.GettingIn ? "Mijoz o‘tirmoqda" : "Yetib keldik", Som(Wallet.Money));
    }

    void Doors()
    {
        Vector3 p = car.transform.position + car.transform.right * 0.8f;
        if (!doorOpened && timer < 1.9f) { doorOpened = true; Sfx.Play("door_open", p); }
        if (!doorClosed && timer < 0.6f) { doorClosed = true; Sfx.Play("door_close", p); }
    }

    void Text(string title, float away)
    {
        if (Time.unscaledTime < nextText) return;
        nextText = Time.unscaledTime + 0.3f;
        float m = Mathf.Max(Radar.Gps.Remaining, away);
        string far = m >= 1000f ? (m / 1000f).ToString("0.0") + " km" : Mathf.RoundToInt(m / 10f) * 10 + " m";
        Show?.Invoke(title, stage == Stage.Riding ? $"{far}     Baho {stars:0.0}" : far);
    }

    public static string Som(long v) => Wallet.Som(v);
}
