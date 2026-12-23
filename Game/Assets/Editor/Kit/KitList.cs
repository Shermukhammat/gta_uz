using System;

/// Shape of Assets/Kit/kit_table.json (written by Blender/kit/build.py) and of the public kit.json.
[Serializable] public class KitList { public KitPiece[] items; }

[Serializable]
public class KitPiece
{
    public string name, category;
    public float[] size;            // width, height, depth in metres
    public float weight = 1f;       // how often the city should pick it inside its category
    public string[] zones;
    public string pivot = "middle"; // "middle" = middle of the footprint, "pole" = foot of the pole
    public int layer = 7;
    public float[] far;             // metres from the middle where LOD1, LOD2 and nothing take over
    public bool castShadow = true;
    public KitCollider[] colliders;
    public KitPoint[] points;       // named empty child transforms (car places, doors), +Z = towards the street
    public string signal = "";      // "vehicle" or "walk": gets a TrafficLightHead
}

[Serializable] public class KitPoint { public string name; public float[] p; public float yaw; }

[Serializable]
public class KitCollider
{
    public string kind = "box";     // box, capsule
    public float[] c;               // middle
    public float[] s;               // size, or radius and height for a capsule
    public float yaw, pitch, roll;
    public int layer = -1;          // -1 = layer of the piece
    public int surface = -1;        // SurfaceType, -1 = none
}

[Serializable]
public class KitPublicItem { public string name; public string category; public double[] size; public int[] tris; public double weight; public string[] zones; public string pivot; }
[Serializable]
public class KitPublic { public KitPublicItem[] items; }
