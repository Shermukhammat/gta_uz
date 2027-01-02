using System.Collections.Generic;
using UnityEngine;

/// Police cars on patrol. They drive in the normal traffic (TrafficManager.Join), slowly blinking on the roof, and read number plates: a stolen car
/// that they know (HotPlates) is recognised after a moment in their sight, and then the patrol itself comes after him.
public partial class PoliceForce
{
    [Tooltip("Police cars drive about in the traffic.")]
    public bool patrols;
    const float ReadFar = 38f;

    readonly List<PoliceCar> beat = new List<PoliceCar>(2);              // on patrol now
    readonly List<string> numbers = new List<string>(2);                 // of the cars that the caller tells them about
    LaneRoute rules; RoadNetwork rulesOf;                                // ways for somebody who keeps to the rules
    float nextPatrol = -1f, blindUntil;
    string warned;

    public int Patrols => beat.Count;
    /// The next one comes now. For tests and films.
    public void PatrolNow() => nextPatrol = 0f;

    /// Officers sit in this car: nobody gets into it.
    public static bool Manned(ICar car) => car.transform.TryGetComponent<PoliceCar>(out var p) && p.enabled && p.aboard > 0;

    void Start()
    {
        if (!patrols || !carSpec || !carSpec.prefab || !Game.Roads) return;
        var c = NewCar(); c.enabled = false; c.gameObject.SetActive(false); spareCars.Add(c);          // made while the game loads, not in the middle of a drive
    }

    void Note(string number) { if (number != null && !numbers.Contains(number)) numbers.Add(number); }

    /// They see him in a car. When it is not his they know its number from now on.
    static void Recognise(ICar car)
    {
        if (!car.Alive()) return;
        string n = CarPapers.Number(car);
        if (!HotPlates.Hot(n) && (!CarPapers.Of(car).mine || MyCars.Stolen(n))) HotPlates.Told(n);
    }

    /// An officer at the wheel, for whoever looks in from near.
    static void AtTheWheel(PoliceCar c, bool on)
    {
        var all = SeatedDrivers.Instance; var s = c.street; if (!all || s == null) return;
        if (on) { s.use = TrafficCar.Use.Physics; if (!all.more.Contains(s)) all.more.Add(s); return; }
        if (!all.more.Remove(s)) return;
        s.use = TrafficCar.Use.Left; all.Drop(s.car); s.ShowFullModel(true);
    }

    void Beat(float dt, bool hunt)
    {
        var mine = Game.Mode == PlayerMode.Driving ? Game.PlayerCar : null; string number = mine.Alive() ? CarPapers.Number(mine) : null;
        bool hot = number != null && HotPlates.Hot(number) && !Autopilot.On;                 // it brings him to them anyway
        HotPlates.Here = hot ? number : null;
        if (hot && !hunt && warned != number) { warned = number; Toast.Say("Mashina raqami qidiruvda: yashirin garajga boring"); }

        float read = 0f; PoliceCar reader = null;
        void Look(PoliceCar c) { float r = Reads(c, mine); if (r > read) { read = r; reader = c; } }
        for (int i = beat.Count - 1; i >= 0; i--)
        {
            var c = beat[i];
            if (!c || !c.car.Alive()) { beat.RemoveAt(i); continue; }
            if (c.street.use == TrafficCar.Use.Left) { beat.RemoveAt(i); c.enabled = false; continue; }             // blown up: the traffic keeps it until nobody looks
            if (hunt && c.street.use != TrafficCar.Use.Wreck && Flat(c.transform.position - Game.Focus.position) < 170f) { Join(c); continue; }
            if (hot && c.street.use == TrafficCar.Use.Lane) Look(c);
        }
        if (hot && !hunt && Time.time > blindUntil) foreach (var c in cars) if (c.goingHome) Look(c);
        HotPlates.Look = hunt ? 0f : read > 0f ? HotPlates.Look + read * dt : HotPlates.Look - 0.3f * dt;
        if (HotPlates.Look >= 1f && reader) { Toast.Say("Posbonlar mashina raqamini tanidi"); Know(Weight(CrimeKind.StoleCar), Game.Focus.position, 1, 0.8f); HotPlates.Look = 0f; if (beat.Contains(reader)) Join(reader); }

        Squad.Cars.Clear();
        foreach (var c in beat) Squad.Cars.Add(c.transform);
        foreach (var c in cars) if (c.aboard > 0) Squad.Cars.Add(c.transform);

        if (!patrols) return;
        if (nextPatrol < 0f) nextPatrol = Time.time + Random.Range(40f, 90f);
        if (hunt) { nextPatrol = Mathf.Max(nextPatrol, Time.time + 30f); return; }
        if (beat.Count + cars.Count + officers.Count > 0 || Time.time < nextPatrol || Game.Mode != PlayerMode.Driving && Game.Mode != PlayerMode.OnFoot) return;
        nextPatrol = Time.time + (!SendPatrol() ? 2f : hot ? Random.Range(60f, 110f) : Random.Range(130f, 220f));
    }

    /// How quickly this car reads the number of his: 1 = in a second. 0 = it does not see it.
    static float Reads(PoliceCar c, ICar his)
    {
        if (!his.Alive()) return 0f;
        Vector3 to = c.transform.position - his.transform.position; float d = Flat(to);
        if (d > ReadFar || Mathf.Abs(to.y) > 6f) return 0f;
        float ends = Mathf.Abs(Vector3.Dot(to, his.transform.forward)) / Mathf.Max(0.1f, d);                     // from the side there is nothing to read
        if (ends < 0.35f || Physics.Linecast(c.transform.position + Vector3.up * 1.3f, his.transform.position + Vector3.up * 1.0f, 1 << Layers.Building, QueryTriggerInteraction.Ignore)) return 0f;
        return Mathf.Lerp(1.1f, 0.35f, d / ReadFar) * Mathf.InverseLerp(0.2f, 0.8f, ends);
    }

    /// From the traffic into the chase.
    void Join(PoliceCar c)
    {
        float v = c.street.agent != null ? c.street.agent.v : c.car.ForwardSpeed;
        beat.Remove(c); if (TrafficManager.Instance) TrafficManager.Instance.Release(c.car);
        c.street.taken = false; Hunt(c, c.transform.forward * v); nextCar = Mathf.Max(nextCar, Time.time + 4f);
    }

    /// The traffic gives it back: nobody sees it any more.
    void Home(TrafficCar t) { if (!t.go || !t.go.TryGetComponent<PoliceCar>(out var c)) return; beat.Remove(c); Store(c); }

    /// A police car in the traffic, out of sight, that will pass him on its way.
    bool SendPatrol()
    {
        var streets = TrafficManager.Instance; var net = Game.Roads;
        if (!streets || streets.Sim == null || !carSpec || !carSpec.prefab) return false;
        if (rulesOf != net) { rules = new LaneRoute(net) { room = 45f }; rulesOf = net; }
        Vector3 goal = Game.Focus.position + Vector3.ClampMagnitude(Game.FocusVelocity * 7f, 110f);
        net.LanesNear(goal, 210f, lanes);
        for (int t = 0, tried = 0; t < 40 && tried < 5 && lanes.Count > 0; t++)
        {
            var l = net.lanes[lanes[Random.Range(0, lanes.Count)]];
            if (l.IsConnector || l.next.Length == 0 || l.length < 24f) continue;
            float s = Random.Range(7f, l.length - 9f); l.Sample(s, out var p, out _);
            float d = Flat(p - Game.Focus.position);
            if (d < 90f || d > 230f || !Clear(p) || Seen(p, d) && d < 190f) continue;
            tried++;
            float m = PoliceCar.Route(rules, net, l.id, s, goal, way);
            if (m < 60f || m > 480f) continue;
            var c = NewCar(); c.street.driverLook = Random.Range(0, 1000);
            if (!streets.Join(c.street, l.id, s)) { Store(c); continue; }
            streets.Sim.Send(c.street.agent, way);
            c.Patrol(); beat.Add(c);
            return true;
        }
        return false;
    }
}
