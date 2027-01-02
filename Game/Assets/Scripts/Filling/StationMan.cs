using UnityEngine;

/// The man of a gas station. He waits between the pumps of the station the player is near to and fills propane and methane: nobody does that for himself.
/// Shots, blows and cars that come at him drive him away like everybody on the street. Then the station has nobody until the player has been away.
public class StationMan : IFiller
{
    const string Who = "m_worker"; const int Look = 1;

    public readonly Stations.Station of;
    /// Where he waits: on the kerb between two pumps, his face to the lanes.
    public readonly FuelPlan.Place home;
    PedestrianManager.Body body;
    float wait; int did;

    StationMan(Stations.Station s)
    {
        of = s; home = new FuelPlan.Place(s.at + Quaternion.Euler(0f, s.yaw, 0f) * new Vector3(-Stations.PumpX, 0f, Stations.PumpZ), s.yaw + 90f);
    }

    StationMan(FuelPlan.Place waits) { home = waits; }

    /// null = nobody can come now: the player would see him appear.
    public static StationMan Come(Stations.Station s) => Come(new StationMan(s), FuelPlan.Kerb);
    /// Somebody who works at another place.
    public static StationMan Come(FuelPlan.Place waits) => Come(new StationMan(waits), 0f);

    static StationMan Come(StationMan m, float high)
    {
        var people = PedestrianManager.Instance; if (!people) return null;
        Person kind = null; foreach (var p in people.prefabs) if (p && p.name == Who) kind = p;
        if (!kind) return null;
        m.body = people.Hire(kind, Look, m.home.at, Quaternion.Euler(0f, m.home.yaw, 0f) * Vector3.forward);
        if (m.body == null) return null;
        m.body.t.position = OnGround(m.home.at, m.home.at.y + high, 1f, out _); return m;
    }

    public bool Here => body != null && body.held && body.person;
    public Person person => body.person;
    public void Leave() { if (Here && PedestrianManager.Instance) PedestrianManager.Instance.Vanish(body); body = null; }

    /// Nothing to do: he looks about.
    public void Wait(float dt)
    {
        if ((wait -= dt) > 0f) return;
        person.Do(did++ % 3 == 1 ? PersonAction.LookAround : PersonAction.Idle, 0.4f); wait = 6f + did * 2.3f % 5f;
    }

    public Vector3 At => body.t.position;
    public float Yaw => body.t.eulerAngles.y;
    public float Size => person.scale;
    public bool Out(float dt) => true;
    public bool In(float dt) => true;

    public void Stand(Vector3 at, float yaw, float speed, float dt)
    {
        body.t.SetPositionAndRotation(OnGround(at, body.t.position.y, dt, out _), Quaternion.Euler(0f, yaw, 0f));
        person.Walk(speed, dt); wait = 0f;
    }

    public void Halt() => person.Halt();

    /// A plan only knows flat ground: the kerb of the pumps is found here. now = the height he has, he steps up and down softly.
    public static Vector3 OnGround(Vector3 at, float now, float dt, out Collider on)
    {
        bool hit = Physics.Raycast(new Vector3(at.x, at.y + 1f, at.z), Vector3.down, out var h, 1.7f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore);
        on = hit ? h.collider : null; at.y = Mathf.MoveTowards(now, hit ? h.point.y : at.y, 1.5f * dt); return at;
    }
}
