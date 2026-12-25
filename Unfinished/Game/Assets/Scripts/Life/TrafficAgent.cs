using UnityEngine;

/// A car leaving its lane for a place at the kerb, or coming back from there.
public enum KerbMove : byte { None, In, Done, Wait, Out }

public enum HoldReason : byte { None, Traffic, Light, Junction, Zebra, ExitFull, Obstacle, RoadEnd }

/// One NPC driver and the place of the car on the road. Plain data, moved by TrafficSim.
/// Positions along a lane are those of the front axle.
public class TrafficAgent
{
    public int index;
    public bool active;

    // ---- the car, metres
    public float halfWidth = 0.83f;
    public float wheelbase = 2.5f;
    public float nose = 0.85f;          // front axle to front bumper
    public float tail = 3.4f;           // front axle to rear bumper
    public float Length => nose + tail;

    // ---- the driver
    public float speedFactor = 1f;      // times the street limit
    public float headway = 1.3f;        // seconds to the car in front
    public float accel = 1.7f, brake = 2.1f;
    public float gap = 2f;              // metres left when standing in a queue
    public float reaction = 0.6f;       // seconds until the first car leaves at green
    public float patience = 5f;         // seconds before the horn
    public float bias;                  // likes to drive this far right of the lane centre
    public bool polite = true;          // stops for people waiting at a zebra without lights
    public float phase;                 // random number, 0..100

    // ---- where
    public int lane, from = -1;         // lane under the front axle, lane it came from
    public float s;
    public readonly int[] route = new int[6];
    public int routeCount;
    public float v, a, wantA;
    public float offset, offsetSpeed, swerve;   // metres to the right of the lane centre
    public int oldLane = -1;            // lane that is being left during a lane change
    public Vector3 front, dir;          // front axle on the road, unit heading of the body
    public float rearY;                 // road height under the rear axle
    public float steer;                 // front wheels against the body, degrees, + right

    // ---- junction
    public int connector = -1;          // the way across the next junction, or the one it is on
    public float u;                     // front axle along that connector, negative before it
    public int committed = -1;          // connector it will cross whatever the light does now
    public bool entered, held;          // past the stop line / waiting at it
    public float arrive;                // when it came to a stop there
    public float goDelay;

    // ---- mood
    public HoldReason why;
    public float stopped;               // seconds standing still
    public float blocked;               // seconds blocked by the player, a person or a wreck
    public float nextHonk;
    public int turn;                    // indicator: -1 left, 1 right
    public float changeCheck;
    public bool atRoadEnd;
    public float hold;                  // seconds it must stand still (somebody opens the door)

    // ---- something stands in the way: back up a little, then around it over a free part of the road
    public float blockGap, blockLat, blockHalf, blockLong;      // bumper to it, its place across the lane, half its width, half its length
    public Vector3 blockPos;
    public float back;                  // metres it still backs up
    public float ready;                 // seconds it waits there for a free moment
    public float around, aroundLeft;    // sideways place in the lane while it passes, metres until it is past
    public bool Detour => aroundLeft > 0f;

    // ---- parking
    public KerbMove kerb;
    public int kerbLane;                // the place: its lane,
    public float kerbS, kerbX;          // metres along it (front axle), metres right of its centre
    public bool AtKerbLane => kerb != KerbMove.None && lane == kerbLane;
    public float kerbFrom;              // sideways place in the lane when it began to turn in
    public float kerbTime;              // seconds it has been waiting for a gap

    /// true = real physics drives the car, the simulation only follows it (see TrafficSim.Follow).
    public bool physical;

    public void Clear()
    {
        active = false; physical = false;
        lane = 0; from = oldLane = connector = committed = -1; s = 0f; routeCount = 0;
        v = a = wantA = offset = offsetSpeed = swerve = u = 0f;
        entered = held = atRoadEnd = false; arrive = goDelay = stopped = blocked = nextHonk = changeCheck = 0f;
        turn = 0; why = HoldReason.None; steer = hold = 0f; kerb = KerbMove.None; kerbLane = -1; kerbS = kerbX = kerbTime = kerbFrom = 0f;
        back = ready = around = aroundLeft = 0f; blockGap = 1e6f;
    }
}
