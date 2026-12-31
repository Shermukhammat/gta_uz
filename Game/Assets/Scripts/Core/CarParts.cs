using System;
using UnityEngine;

/// What can come off a car in a crash. The numbers are those that Blender/cars/parts.py writes into the vertex colours (A)
/// and that the car shaders read (UZCarDent.hlsl).
public enum CarPart
{
    Rest, BumperF, BumperR, Hood, Boot, DoorL, DoorR, MirrorL, MirrorR,
    WindF, WindB, WindL, WindR, WindDR,      // windscreen, rear window, windows of the back doors left and right, window of the right front door
    Inner,                                   // engine bay, radiator, boot floor: drawn once something in front of them is gone
    Always
}

/// One breakable part of a car model, filled in by CarAssembler. Everything in the space of the car, metres.
[Serializable]
public class CarPiece
{
    public CarPart part;
    public Vector3 center, size;             // the box around it
    public Vector3 hinge, axis;              // what it turns around while it hangs
    public Mesh mesh, glass, lining;         // its own triangles (paint, window, inner side), drawn when it swings or lies on the road. A window without them only breaks.
    public Bounds Box => new Bounds(center, size);
}

/// The damage of one car as it is saved with the garage: Unity's JSON, so only plain fields.
[Serializable]
public class DamageSheet
{
    public float health = 100f, engine = 100f, pull, fold;
    public float[] stress;                   // one number per CarPiece of the model
    public int glass;                        // broken windows, bits of CarPart, bit 5 = the driver's window
    public int bags;                         // airbags that hang out, bits of Bags
    public int wheels;                       // wheels that are gone, bit 0 = front left ... 3 = rear right
    public float[] bent;                     // degrees every wheel leans
    public Vector4 dead, crack;
    public Vector4[] dents;                  // place and radius
    public Vector3[] pushes;                 // where to and how deep
    /// Nothing that anybody could see or feel.
    public bool Clean => health >= 99.5f && engine >= 99.5f && glass == 0 && bags == 0 && wheels == 0 && fold < 0.02f && crack.w <= 0f && dead.x + dead.y + dead.z + dead.w < 0.5f
                      && (dents == null || dents.Length == 0) && (stress == null || Array.TrueForAll(stress, s => s < 0.5f)) && (bent == null || Array.TrueForAll(bent, b => Mathf.Abs(b) <= 1f));
}
