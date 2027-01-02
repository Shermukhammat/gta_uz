using UnityEngine;

/// A stolen car brings the thief to them by itself (Autopilot): two of them wait there at the kerb beside their car.
public partial class PoliceForce
{
    static readonly float[] Along = { 9f, 6f, 12f, 3f, 15f, 0f, -12f, -16f }, Aside = { 6.4f, 5.4f, 4.2f };
    static readonly Collider[] touch = new Collider[4];
    float nextWait;

    /// The car itself tells them where he is.
    public void Tell(ICar car, Vector3 where, int least)
    {
        if (Game.Mode == PlayerMode.Menu || Health.Down) return;
        if (car.Alive()) Note(CarPapers.Number(car));
        Know(Weight(CrimeKind.StoleCar), where, least, 0.8f);
    }

    /// He will be brought to this place, and looks this way then. left = metres until he is there. Nobody sees them come.
    public void Expect(Vector3 stop, Vector3 way, float left)
    {
        if (Wanted.Stars > 0 || Time.time < nextWait || !carSpec || !carSpec.prefab || !officer) return;
        foreach (var c in cars) if (c && c.waits) return;
        nextWait = Time.time + 0.5f; float d = Flat(stop - Game.Focus.position); if (left > 110f && !ShortFade.Running && Seen(stop, d)) return;
        if (!Place(stop, way, out var at)) { nextWait = Time.time + 3f; return; }
        var car = NewCar(); car.transform.gameObject.SetActive(true); car.car.Simulated = true; car.car.Teleport(at, Quaternion.LookRotation(way));
        Hunt(car, Vector3.zero); car.waits = true; if (car.lights) car.lights.Calm = true;
        StepOut(car); StepOut(car);
    }

    /// Beside the road, with room for a car and, if possible, a free way from there to the car he sits in.
    bool Place(Vector3 stop, Vector3 way, out Vector3 at)
    {
        Vector3 right = new Vector3(way.z, 0f, -way.x), his = stop - way * 2.4f - right * 0.4f; Vector3 size = carSpec.size; Quaternion turn = Quaternion.LookRotation(way);
        for (int pass = 0; pass < 2; pass++)
            foreach (float b in Aside)
                foreach (float a in Along)
                {
                    at = stop + way * a + right * b;
                    if (!Physics.Raycast(at + Vector3.up * 2.5f, Vector3.down, out var floor, 5f, Layers.GroundMask, QueryTriggerInteraction.Ignore) || floor.normal.y < 0.97f) continue;
                    at = floor.point;
                    if (Physics.OverlapBoxNonAlloc(at + Vector3.up * (0.25f + size.y * 0.5f), new Vector3(size.x * 0.5f + 0.15f, size.y * 0.5f, size.z * 0.5f + 0.2f), touch, turn, (1 << Layers.Building) | (1 << Layers.Prop) | (1 << Layers.Car), QueryTriggerInteraction.Ignore) > 0) continue;
                    if (pass == 0 && Physics.Linecast(at + Vector3.up * 1.2f, his + Vector3.up * 1.2f, (1 << Layers.Building) | (1 << Layers.Prop), QueryTriggerInteraction.Ignore)) continue;
                    return true;
                }
        at = default; return false;
    }

    /// He is there, or he got away: now they are like all the others.
    void Dismiss() { if (Autopilot.Now == Autopilot.Stage.Drives) return; foreach (var c in cars) if (c) c.waits = false; }
}
