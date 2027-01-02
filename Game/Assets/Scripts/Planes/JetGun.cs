using UnityEngine;

/// The rounds of the gun of a fighter and when the next one leaves. Only numbers, no scene.
public class JetDrum
{
    public const int Full = 300;
    public const float PerSecond = 15f, Loading = 3f;          // the drum is filled while it stands still this long
    public int Rounds { get; private set; } = Full;
    /// It has just been filled.
    public bool Filled { get; private set; }
    float wait, stood;

    /// How many rounds leave in this step.
    public int Step(float dt, bool held, bool flies, bool stands)
    {
        wait = Mathf.Max(held ? -dt : 0f, wait - dt); Filled = false; stood = stands && Rounds < Full ? stood + dt : 0f;
        if (stood >= Loading) { Rounds = Full; stood = 0f; Filled = true; }
        if (!held || !flies) return 0;
        int n = 0; while (wait <= 0f && Rounds > 0 && n < 3) { Rounds--; n++; wait += 1f / PerSecond; }
        return n;
    }

    public void Fill() => Rounds = Full;
}

/// The gun of a fighter: fires straight ahead along its nose, with the same bullets as every gun of the game (Bullets). Nothing helps with the aim.
public class JetGun : MonoBehaviour
{
    public JetPilot pilot;
    public const float Range = 1100f;

    /// Fighters have one, airliners do not. In the air only.
    public bool Has => pilot.Now && !pilot.Now.Broken && !pilot.Now.numbers.heavy;
    public bool Ready => Has && !pilot.Now.Flight.grounded;
    public bool Fires { get; private set; }

    static WeaponSpec spec;
    Transform muzzle; float heard, told; bool counts, dry; Vector3 end;

    static WeaponSpec Spec
    {
        get
        {
            if (spec) return spec;
            spec = ScriptableObject.CreateInstance<WeaponSpec>(); spec.hideFlags = HideFlags.DontSave; spec.id = "jet"; spec.displayName = "Samolyot to‘pi";
            spec.damage = 70f; spec.perSecond = JetDrum.PerSecond; spec.automatic = true; spec.spread = 0.22f; spec.range = Range; spec.push = 60f; spec.magazine = JetDrum.Full;
            return spec;
        }
    }

    /// Where the real one has it, beside the cockpit or in the root of the wing.
    public static Vector3 Place(string id) => id switch
    {
        "su57" => new Vector3(0.74f, 0.42f, 5.9f), "f22" => new Vector3(1.30f, 0.46f, 3.3f), "f35" => new Vector3(-1.45f, 0.52f, 3.3f), _ => new Vector3(-0.42f, -0.52f, 3.4f)
    };

    void Awake() { muzzle = new GameObject("JetMuzzle").transform; muzzle.SetParent(transform, false); }
    void OnEnable() => Bullets.Flew += Ended;
    void OnDisable() { Bullets.Flew -= Ended; Fires = false; }
    void Ended(Vector3 from, Vector3 to, bool byPlayer) { if (counts) end = to; }

    /// Called once in every step of the flight, after the plane has moved.
    public void Step(float dt, bool held)
    {
        Fires = false; if (!Has) return;
        var j = pilot.Now; var f = j.Flight; int n = j.drum.Step(dt, held, Ready, f.grounded && f.Speed < 1f);
        if (j.drum.Filled) { Sfx.Play2D("gun_reload_rifle", 0.7f); Toast.Say("Samolyot to‘pi o‘qlandi"); }
        if (held && Ready && j.drum.Rounds == 0 && n == 0) { if (!dry) { Sfx.Play2D("gun_empty", 0.8f); Toast.Say("O‘q tugadi: qo‘nib to‘xtang, o‘zi o‘qlanadi"); } dry = true; return; }
        dry = false; if (n == 0) { Fires = held && Ready; return; }
        Fires = true; muzzle.SetPositionAndRotation(j.transform.TransformPoint(Place(j.id)), j.transform.rotation);
        counts = true; for (int k = 0; k < n; k++) Bullets.Fire(muzzle.position, Ballistics.Scatter(muzzle.forward, Spec.spread), Spec, j.gameObject, true);
        counts = false; GunEffects.Flash(muzzle, 2.2f, f.velocity);
        if (Time.time >= heard) { heard = Time.time + 0.2f; Sfx.Play2D("jet_gun", pilot.Seated ? 0.6f : 0.8f); }
        if (Time.time >= told) { told = Time.time + 0.5f; Crime.Report(CrimeKind.ShotsFired, end); }               // whoever is where they come down
    }
}
