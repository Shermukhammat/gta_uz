using UnityEngine;

/// Put next to a collider to say what it is made of. No component = asphalt.
/// Must stay in a file of its own name: a scene saves a component by its file, and the phone cannot load one it does not find.
[DisallowMultipleComponent]
public class Surface : MonoBehaviour
{
    public SurfaceType type = SurfaceType.Asphalt;
}
