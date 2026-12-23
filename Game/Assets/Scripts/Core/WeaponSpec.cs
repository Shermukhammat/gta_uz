using UnityEngine;

/// One gun type. Assets in Assets/Data/Weapons, made by the weapon builder. Names in the game are plain Uzbek words, no makers.
[CreateAssetMenu(menuName = "UZ/Weapon spec")]
public class WeaponSpec : ScriptableObject
{
    public string id = "pistol";                 // pistol, smg, rifle, shotgun
    public string displayName = "To‘pponcha";
    [TextArea] public string blurb = "";
    public GameObject prefab;                    // grip at the origin, barrel +Z, child transforms Muzzle and LeftHand
    public Sprite icon;                          // side view, white on transparent
    public bool twoHands;
    public int price = 900000, ammoPrice = 60000, ammoPack = 24;      // so'm

    public int magazine = 12, maxAmmo = 120;
    public float damage = 34f;                   // per bullet or pellet, 100 = down
    public int pellets = 1;
    public float perSecond = 4f;
    public bool automatic;
    public float reload = 1.3f;                  // seconds
    public float spread = 1.2f, spreadMoving = 3f;      // degrees
    public float recoil = 1.4f;                  // degrees the view kicks up
    public float range = 70f;
    public float push = 6f;                      // N s per bullet

    public string shotSound = "gun_pistol", reloadSound = "gun_reload_pistol";
}
