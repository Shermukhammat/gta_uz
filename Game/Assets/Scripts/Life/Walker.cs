using System.Collections.Generic;
using UnityEngine;

public enum WalkerState : byte { Walk, WaitToCross, Cross, Stand, Errand, Dodge, Fallen, GetUp }
public enum StandStyle : byte { Idle, LookAround, Phone, Chat, WaitBus, Wave }

/// One NPC person. Plain data, moved by CrowdSim.
public class Walker
{
    public int index;
    public bool active;

    // ---- character
    public float pace = 1.3f;           // m/s when relaxed
    public float keepRight = 0.5f;      // where on the pavement, metres right of the middle
    public float phase;                 // random number, 0..100
    public bool careful = true;         // waits for a big gap at zebras without lights

    // ---- where
    public int from = -1, to = -1;      // walk nodes
    public float at;                    // metres along the way from -> to
    public int crosswalk = -1;          // the one it crosses or waits for
    public Vector3 pos, dir = Vector3.forward;   // feet, facing
    public float speed;                 // m/s along dir (Dodge, Fallen: along push)
    public float side;                  // extra sideways step to pass somebody

    // ---- what
    public WalkerState state;
    public StandStyle stand;
    public float timer;                 // seconds left in this state
    public float hurry;                 // seconds it still runs (fright, light turning red)
    public Vector3 look;                // Stand: point to face
    public Vector3 push;                // Dodge, Fallen: velocity over the ground
    public bool fellForward;
    public bool down;                   // Fallen for good: does not get up again
    public float stagger;               // seconds it still reels from a blow
    public float nextStop;              // seconds until it feels like standing somewhere
    public float carry;                 // time not yet simulated (far people are updated less often)

    // ---- an errand: a way of its own, for example to a parked car
    public readonly List<Vector3> path = new List<Vector3>(8);
    public int step;                    // next point of the path
    public bool arrived;                // stands at the end of it

    public float sprint;                // m/s while in a hurry on an errand, 0 = the usual run
    public bool OnRoad => state == WalkerState.Cross || state == WalkerState.Errand || (state == WalkerState.Stand && path.Count > 0) || (state >= WalkerState.Dodge && (crosswalk >= 0 || path.Count > 0));

    public void Clear()
    {
        active = false; from = to = crosswalk = -1; at = speed = side = timer = hurry = carry = sprint = 0f;
        state = WalkerState.Walk; stand = StandStyle.Idle; push = Vector3.zero; down = false; stagger = 0f; nextStop = 30f;
        path.Clear(); step = 0; arrived = false;
    }
}
