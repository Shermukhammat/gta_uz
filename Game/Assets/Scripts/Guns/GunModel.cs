using UnityEngine;

public enum GunKind : byte { Pistol, Smg, Shotgun, Rifle }

/// The parts of one gun and the places the hands need. Filled in by WeaponBuilder. Grip at the origin, barrel +Z, metres.
public class GunModel : MonoBehaviour
{
    public GunKind kind;
    [Header("Parts")]
    public Transform muzzle;
    public Transform leftHand;          // palm of the left hand: +Z = to the knuckles, +Y = out of the palm
    public Transform eject;             // empty shells fly along its +X
    public Transform slide;             // slide, bolt or pump, may be missing
    public Transform magazine;          // may be missing (shotgun: tube)
    public Renderer[] renderers = new Renderer[0];

    [Header("Places in gun space")]
    public Vector3 sight = new Vector3(0f, 0.06f, -0.03f);       // rear sight
    public Vector3 butt = new Vector3(0f, 0f, -0.3f);            // middle of the end of the stock
    public Vector3 slideBack = new Vector3(0f, 0f, -0.035f);     // how far the slide goes
    public Vector3 magazineOut = new Vector3(0f, -0.14f, 0f);    // how the magazine leaves the gun
    public Vector3 magazineHold = new Vector3(0f, -0.1f, 0f);    // where the left hand takes it (shotgun: where shells go in)
    public Vector3 chargeHold = new Vector3(0f, 0.05f, -0.03f);  // where the left hand pulls the slide or bolt

    Vector3 slideRest, magazineRest; Quaternion magazineTurn;
    bool known;

    void Awake() => Know();

    void Know()
    {
        if (known) return;
        known = true;
        if (slide) slideRest = slide.localPosition;
        if (magazine) { magazineRest = magazine.localPosition; magazineTurn = magazine.localRotation; }
    }

    /// 0 = closed, 1 = all the way back.
    public void SetSlide(float back)
    {
        Know();
        if (slide) slide.localPosition = slideRest + slideBack * back;
    }

    /// 0 = in the gun, 1 = pulled out in its own direction.
    public void SetMagazine(float outside, bool visible)
    {
        Know();
        if (!magazine) return;
        magazine.localPosition = magazineRest + magazineOut * outside; magazine.localRotation = magazineTurn;
        Show(magazine, visible);
    }

    /// The magazine in a hand: moved and turned with it.
    public void CarryMagazine(Vector3 position, Quaternion rotation)
    {
        Know();
        if (!magazine) return;
        magazine.SetPositionAndRotation(position, rotation);
        Show(magazine, true);
    }

    /// Place and turn of the magazine inside the gun, gun space.
    public Vector3 MagazinePlace { get { Know(); return magazineRest; } }

    static void Show(Transform part, bool on) { if (part.gameObject.activeSelf != on) part.gameObject.SetActive(on); }
}
