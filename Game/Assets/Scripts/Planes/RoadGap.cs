using UnityEngine;

/// Where the roads to the airport and the air base leave the ring road: the guard rail, lamps and trees in the way are not drawn.
/// Their colliders are already cut in the scene (AirfieldBuilder).
public class RoadGap : MonoBehaviour
{
    public CityWorld world;
    public int[] copies = new int[0];

    void Start() { if (world && world.data) foreach (int i in copies) if (i < world.data.copies.Length) world.Hide(i, true); }
}
