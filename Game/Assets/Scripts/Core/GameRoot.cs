using UnityEngine;

/// First script to run every frame: reads input, applies the quality profile, gives systems the road network.
[DefaultExecutionOrder(-1000)]
public class GameRoot : MonoBehaviour
{
    public RoadNetwork roads;

    void Awake()
    {
        Game.Roads = roads;
        if (roads) roads.Prepare();
        Quality.Init();
        Physics.queriesHitTriggers = false;
    }

    void Update()
    {
        GameInput.Poll();
        Game.TrackFocus(Time.deltaTime);
    }
}
