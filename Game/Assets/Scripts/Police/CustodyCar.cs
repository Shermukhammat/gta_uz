using UnityEngine;

/// What a police car has behind its front seats: a moulded plastic bench, bars before the windows, and another lining on the left rear door, through which
/// the caught one is put in. The two meshes come from Blender/cars/police.py, in the space of the car.
public class CustodyCar : MonoBehaviour
{
    ICar car; CarPieces pieces; Transform door; MeshRenderer back, lining; Renderer near; Vector3 hinge, axis; float shown = -1f;

    public static CustodyCar On(ICar car, Mesh inside, Mesh door)
    {
        if (!inside || !door || !car.Rig || car.Rig.cabinRenderers == null || car.Rig.cabinRenderers.Length == 0 || !car.Rig.cabinRenderers[0]) return null;
        var c = car.transform.gameObject.AddComponent<CustodyCar>(); c.car = car; c.Build(inside, door); return c;
    }

    void Build(Mesh inside, Mesh doorMesh)
    {
        near = car.Rig.cabinRenderers[0]; Transform on = car.Rig.body ? car.Rig.body : car.transform;
        back = Piece("Custody bench", inside, on); lining = Piece("Custody door", doorMesh, on); door = lining.transform;
        pieces = GetComponent<CarPieces>(); axis = Vector3.up;
        foreach (var p in car.Rig.pieces) if (p.part == CarPart.WindL) { hinge = p.hinge; axis = p.axis; }
        if (pieces) pieces.Stripped |= 1 << (int)CarPart.WindL;
    }

    MeshRenderer Piece(string name, Mesh mesh, Transform on)
    {
        var g = new GameObject(name) { layer = near.gameObject.layer }; g.transform.SetParent(on, false);
        g.transform.SetPositionAndRotation(car.transform.position, car.transform.rotation);
        g.AddComponent<MeshFilter>().sharedMesh = mesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = near.sharedMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return r;
    }

    void LateUpdate()
    {
        var cam = Camera.main;      // near by always: whether the cabin was drawn is only known a picture later
        bool see = near && near.enabled && near.gameObject.activeInHierarchy && (near.isVisible || cam && (cam.transform.position - near.transform.position).sqrMagnitude < 14f * 14f);
        if (back.enabled != see) back.enabled = lining.enabled = see;
        float a = pieces ? pieces.Angle(CarPart.WindL) : 0f; if (a == shown) return;
        shown = a; var r = Quaternion.AngleAxis(a, axis); door.localRotation = r; door.localPosition = hinge - r * hinge;
    }

    // ------------------------------------------------------------------ places, in the space of the car
    /// Where the caught one waits, where he stands in the open door, and where he sits.
    public static Vector3 Waits(ICar c) => new Vector3(Edge(c) - 0.62f, 0f, c.Rig.backSeat.z - 0.98f);
    public static Vector3 Opens(ICar c) => new Vector3(Edge(c) - 0.52f, 0f, c.Rig.backSeat.z - 0.42f);
    public static Vector3 Doorway(ICar c, float size) => new Vector3(c.Rig.backSeat.x - 0.78f * size, 0f, c.Rig.backSeat.z);
    static float Edge(ICar c) => c.Rig.bounds.center.x - c.Rig.bounds.extents.x;
    public static bool Fits(ICar c) => c.Alive() && c.Rig && c.Rig.backSeat != Vector3.zero && c.transform.up.y > 0.9f;
}
