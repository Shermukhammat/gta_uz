using System.Collections.Generic;
using UnityEngine;

/// Runs all traffic lights: keeps the time (SignalClock) and colours the lamp housings the city placed.
/// Ask it with MayGo / MayWalk.
[DefaultExecutionOrder(-200)]
public class SignalController : MonoBehaviour
{
    public static SignalController Instance { get; private set; }

    [Tooltip("Lamp housings further away than this are not updated.")]
    public float showDistance = 260f;

    public SignalClock Clock { get; private set; }

    readonly List<TrafficLightHead> heads = new List<TrafficLightHead>();
    int nextHead;

    void Awake() => Instance = this;
    void OnDestroy() { if (Instance == this) Instance = null; }

    void Start()
    {
        if (!Prepare()) return;
        heads.Clear();
        heads.AddRange(FindObjectsByType<TrafficLightHead>(FindObjectsInactive.Include, FindObjectsSortMode.None));
        foreach (var h in heads) Paint(h);
    }

    /// Makes the clock if there is a road network. Other systems call this in their own Start.
    public bool Prepare()
    {
        if (Clock == null && Game.Roads) Clock = new SignalClock(Game.Roads);
        return Clock != null;
    }

    /// For lamp housings that are created later (streamed parts of the city).
    public void Add(TrafficLightHead head) { if (head && !heads.Contains(head)) heads.Add(head); }

    public bool MayGo(int junction, int group) => Clock == null || Clock.Color(junction, group) == SignalColor.Green;
    public bool MayWalk(int junction, int walkGroup) => Clock == null || Clock.WalkTime(junction, walkGroup) > 0f;

    void FixedUpdate() { if (Clock != null) Clock.Step(Time.fixedDeltaTime); }

    void Update()
    {
        if (Clock == null || heads.Count == 0) return;
        // A few housings per frame: the whole city is painted about four times a second.
        int n = Mathf.Min(heads.Count, 1 + heads.Count / 12);
        for (int i = 0; i < n; i++)
        {
            if (nextHead >= heads.Count) nextHead = 0;
            var h = heads[nextHead++];
            if (!h) { heads.RemoveAt(--nextHead); if (heads.Count == 0) return; continue; }
            if (Game.Focus && (h.transform.position - Game.Focus.position).sqrMagnitude > showDistance * showDistance) continue;
            Paint(h);
        }
    }

    void Paint(TrafficLightHead h) =>
        h.Show(h.forWalkers ? Clock.WalkColor(h.junction, h.group, Time.time) : Clock.Color(h.junction, h.group));
}
