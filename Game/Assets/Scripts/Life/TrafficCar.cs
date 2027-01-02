using System;
using UnityEngine;

/// One car owned by the TrafficManager, together with the brain that drives it.
public class TrafficCar : ICarDriver
{
    public enum Use : byte { Pool, Lane, Physics, Wreck, Parked, Left }

    public ICar car;
    public GameObject go;
    public Rigidbody body;
    public CarRig rig;
    public CarSpec spec;
    public CarContact contact;
    public Use use = Use.Pool;
    public TrafficAgent agent;
    public int spot = -1;              // parking place
    public int driverLook;             // which person sits inside
    public bool busy;                  // somebody is getting in or out (DoorLife): do not take it away
    public bool parkedNow;             // has just stopped at the kerb by itself
    /// It belongs to somebody else (the police) and only drives along in the traffic: nobody sees it any more, so he gets it back.
    public Action<TrafficCar> home;
    public Person crew;                // who sits at the wheel, null = somebody of the street (driverLook)

    // ---- measurements from the rig
    public float frontZ, rearZ, halfWidth, nose, tail;
    public Quaternion bodyRest;

    // ---- moving parts
    public float spin, lean, pitch, groundFix, nextGround;
    public Lamps steadyLamps;
    public float hornPitch = 1f;

    // ---- crash
    public float shock;                // seconds the driver just stands on the brake
    public float calm;                 // seconds without being touched
    public float lost;                 // seconds without getting back to its lane
    public bool hazard;
    public bool touched;               // something bumped into it in the last physics step, this fast:
    public float hit;
    public float pushed;               // seconds somebody has been pushing it
    public float nextHorn;

    // ---- it drives to a certain place by itself (TrafficErrand)
    public bool errand, nobody;        // it has a goal; nobody sits in it
    public bool goesOn;                // ... and as soon as he is out of the way it drives on
    public Vector3 goal;
    public int astray;                 // how often it has looked for a way from here and found none
    public float shutAt;               // when its door falls shut

    /// 0 = shocked by everything, 1 = nothing upsets this driver.
    public float Nerve => (driverLook % 100) / 100f;

    public TrafficSim sim;
    float steerHelp;

    public Vector3 Position => go.transform.position;
    public float Length => nose + tail;

    public TrafficCar(ICar c, CarSpec s)
    {
        car = c; go = c.transform.gameObject; body = c.Body; rig = c.Rig; spec = s;
        frontZ = (rig.WheelRest(0).z + rig.WheelRest(1).z) * 0.5f;
        rearZ = (rig.WheelRest(2).z + rig.WheelRest(3).z) * 0.5f;
        var b = rig.bounds;
        if (b.size.sqrMagnitude < 1f) b = new Bounds(new Vector3(0f, s ? s.size.y * 0.5f : 0.7f, 0f), s ? s.size : new Vector3(1.66f, 1.4f, 4.4f));
        halfWidth = b.extents.x; nose = b.max.z - frontZ; tail = frontZ - b.min.z;
        bodyRest = rig.body ? rig.body.localRotation : Quaternion.identity;
        contact = go.GetComponent<CarContact>();
        if (!contact) contact = go.AddComponent<CarContact>();
        contact.owner = this;
        hornPitch = UnityEngine.Random.Range(0.9f, 1.12f) * (Length > 6.5f ? 0.72f : 1f);
    }

    /// Input for the real car physics while it is pushed around: follow the lane, brake like the simulation wants. Without a pedal
    /// a standing car holds itself, but gives way to a push (see CarController). The handbrake would lock its wheels.
    public CarInput Read(ICar c, float dt)
    {
        var i = new CarInput();
        float v = c.ForwardSpeed;
        if (agent == null || shock > 0f || use != Use.Physics)
        {
            i.brake = DriverFoot.Brake(v, c.Shoved);
            i.steer = Mathf.Clamp(steerHelp, -1f, 1f);
            return i;
        }
        float more = agent.wantA * 0.6f;
        if (more > 0f) i.throttle = Mathf.Clamp01(more * 0.8f + v * 0.012f);
        else i.brake = Mathf.Min(Mathf.Clamp01(-more * 0.33f), DriverFoot.Brake(v, c.Shoved));

        float max = spec ? spec.maxSteer : 36f, ahead = Mathf.Clamp(v * 0.7f, 4.5f, 14f);
        Vector3 aim = c.transform.InverseTransformPoint(sim.AimPoint(agent, ahead));
        float x = aim.x, z = aim.z - rearZ, d2 = Mathf.Max(4f, x * x + z * z);
        float want = Mathf.Atan(2f * (frontZ - rearZ) * x / d2) * Mathf.Rad2Deg;
        if (z < 0f) want = max * Mathf.Sign(x);
        steerHelp = Mathf.Clamp(steerHelp + (want - c.SteerAngle) / max * 2.5f * dt, -0.5f, 0.5f);
        i.steer = Mathf.Clamp(want / max + steerHelp, -1f, 1f);
        return i;
    }

    public void Fresh()
    {
        spin = UnityEngine.Random.value * 360f; lean = pitch = groundFix = shock = calm = lost = steerHelp = nextGround = hit = pushed = nextHorn = shutAt = 0f; hazard = touched = errand = nobody = goesOn = false; astray = 0;
        if (rig.body) rig.body.localRotation = bodyRest;
    }

    // ---- traffic never needs the full model, it only shows LOD1 and lower -------------------
    LOD[] full, light;
    bool shownFull = true;

    /// The player has this car now. Whoever still knows it as traffic (the driver who climbs out, a scene at its door) must
    /// not take the full model away any more: without it there are no seats, no dashboard and no clear windows.
    public bool taken;

    /// The full model with see-through windows: for a few cars close to the camera and for cars with an open door.
    public bool FullModel => shownFull;

    public void ShowFullModel(bool on)
    {
        if (!rig.lod) return;
        on |= taken;
        if (on == shownFull && full != null) return;
        shownFull = on;
        if (full == null)
        {
            full = rig.lod.GetLODs();
            if (full.Length < 3) { light = full; return; }
            light = new LOD[full.Length - 1];
            Array.Copy(full, 1, light, 0, light.Length);
        }
        if (light == full) return;
        rig.lod.SetLODs(on ? full : light);
        foreach (var r in full[0].renderers)
        {
            if (!r) continue;
            bool also = false;                                       // parts that other LODs use as well stay on
            foreach (var l in light) if (Array.IndexOf(l.renderers, r) >= 0) also = true;
            if (!also) r.enabled = on;
        }
    }
}
