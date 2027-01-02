using System;
using UnityEngine;

/// The moving parts on the wings and the tail of a fighter: ailerons, flaps, tail planes, canards, rudders and nozzles follow the stick, and the outer wings and the fins can break
/// off. Cut by Blender/planes/surfaces.py, put together by PlaneBuilder. Standing on the ground all of them are one mesh (rest).
public class JetSurfaces : MonoBehaviour
{
    public enum Kind { Tip, Aileron, Flap, Stab, Canard, Rudder, Nozzle, Fin }
    /// side: 1 right, -1 left, 0 middle. at = the hinge, in the space of what carries it; axis = to the right, or up; under = the part that carries it, -1 = the plane.
    [Serializable] public class Part { public Kind kind; public int side; public Vector3 at, axis = Vector3.right; public int under = -1; }

    public Part[] parts = new Part[0];
    public Transform[] joints = new Transform[0];
    public GameObject rest, moving;

    const float Fast = 110f;                                       // degrees a second
    float[] now = new float[0]; bool[] lost = new bool[0];

    /// An empty object for every part at its hinge, inside what carries it. The shapes hang in them.
    public void Joints(Func<Transform, string, Transform> child)
    {
        moving = child(transform, "Moving").gameObject; joints = new Transform[parts.Length];
        for (int k = 0; k < joints.Length; k++) { var p = parts[k]; joints[k] = child(p.under < 0 ? moving.transform : joints[p.under], p.kind + "" + k); joints[k].localPosition = p.at; }
    }

    void Ready() { if (now.Length == parts.Length) return; now = new float[parts.Length]; lost = new bool[parts.Length]; }

    /// One mesh, or every part by itself.
    public void Wake(bool on) { Ready(); foreach (var l in lost) on |= l; if (rest && rest.activeSelf == on) rest.SetActive(!on); if (moving && moving.activeSelf != on) moving.SetActive(on); }

    public bool Lost(int k) { Ready(); return lost[k]; }
    public int Find(Kind kind, int side) { for (int k = 0; k < parts.Length; k++) if (parts[k].kind == kind && (side == 0 || parts[k].side == side)) return k; return -1; }

    /// Where a part wants to be, degrees. Of flat ones: back edge down. Of upright ones: back edge to the left.
    /// roll 1 = to the right, pull 1 = nose up, yaw 1 = nose to the right, slow 1 = flaps out, brake 1 = everything into the wind.
    public static float Want(Kind kind, int side, float roll, float pull, float yaw, float slow, float brake, bool ground)
    {
        switch (kind)
        {
            case Kind.Aileron: return -side * roll * 20f - 14f * brake + (ground ? 0f : 5f * slow);
            case Kind.Flap: return -side * roll * 9f + 20f * slow * (1f - brake) + 24f * brake;
            case Kind.Stab: return -pull * 14f - side * roll * 7f;
            case Kind.Canard: return ground && brake > 0f ? -42f * brake : pull * 14f - side * roll * 4f;             // on the runway they stand up like a barn door
            case Kind.Nozzle: return -pull * 13f - side * roll * 7f;
            case Kind.Rudder: case Kind.Fin: return -yaw * 14f - side * 17f * brake;
            default: return 0f;
        }
    }

    public void Show(float roll, float pull, float yaw, float slow, float brake, bool ground, float dt)
    {
        Ready();
        for (int k = 0; k < joints.Length; k++)
        {
            var p = parts[k]; if (p.kind == Kind.Tip || p.kind == Kind.Fin && p.axis.y < 0.5f || lost[k]) continue;
            float want = Want(p.kind, p.side, roll, pull, yaw, slow, brake, ground); if (Mathf.Abs(want - now[k]) < 0.01f) continue;
            now[k] = Mathf.MoveTowards(now[k], want, Fast * dt); joints[k].localRotation = Quaternion.AngleAxis(p.axis.y > 0.5f ? now[k] : -now[k], p.axis);
        }
    }

    /// It breaks off and falls, with everything that hangs on it. false = it is gone already.
    public bool Tear(int k, Vector3 speed)
    {
        Ready(); if (k < 0 || lost[k]) return false;
        lost[k] = true; for (int i = k + 1; i < parts.Length; i++) if (parts[i].under >= 0 && lost[parts[i].under]) lost[i] = true;
        Wake(true); JetPiece.Launch(joints[k], speed); return true;
    }

    /// As new.
    public void Whole()
    {
        Ready();
        for (int k = 0; k < joints.Length; k++)
        {
            var p = parts[k]; lost[k] = false; now[k] = 0f; var j = joints[k]; if (!j) continue;
            if (j.TryGetComponent(out JetPiece fell)) { fell.enabled = false; if (Application.isPlaying) Destroy(fell); else DestroyImmediate(fell); }
            j.SetParent(p.under < 0 ? moving.transform : joints[p.under], false); j.localPosition = p.at; j.localRotation = Quaternion.identity; j.localScale = Vector3.one; j.gameObject.SetActive(true);
        }
        Wake(false);
    }

    /// The plane is taken away: its pieces on the ground go with it.
    void OnDestroy() { for (int k = 0; k < joints.Length; k++) if (k < lost.Length && lost[k] && joints[k] && joints[k].parent == null) Destroy(joints[k].gameObject); }
}
