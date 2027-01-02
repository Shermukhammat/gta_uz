using UnityEngine;

/// The player and the planes: getting in beside one, flying it with the on-screen controls, getting out again, crashing.
[DefaultExecutionOrder(100)]                   // after GameFlow has connected the screen, and after PlayerOnFoot had its turn
public class JetPilot : MonoBehaviour
{
    public Hud hud;
    public PlayerOnFoot player;
    public ChaseCamera chase;
    public Camera cam;
    public float reach = 5f;                   // metres to the body of the jet
    public float border = 2700f;               // the land ends at 3200 m
    public Material glow;                      // of the ring that shows where it comes down
    public Material cloth;                     // parachute and seat: colours in their corners
    public Material air;                       // mist, trails and wind round a fighter (JetAir)

    public static JetPilot Instance { get; private set; }
    public Jet Now { get; private set; }
    public bool Stunt { get; set; }
    public bool TurningBack { get; private set; }
    public JetInput Input { get; private set; }
    /// The plane flies to a runway and lands by itself. null = he flies.
    public Landing Auto { get; private set; }
    /// The runway that it lands on.
    public Runway Goal { get; private set; }
    /// Standing on its jets it comes down by itself, until it is on the ground or he moves the lever.
    public bool Sinking { get; private set; }
    /// He looks out of the cockpit, or of the cabin of an airliner.
    public bool Seated => eye && eye.enabled && eye.view == JetCamera.View.Seat;

    JetHud screen; JetCamera eye; JetSound sound; JetEntry entry;
    Jet near;
    bool towing;
    int boarded;
    float keyGas, pulled;
    bool stands;
    float wasFar, wasFog;

    void Awake() => Instance = this;

    void Start()
    {
        var before = hud.CanEnterCar;
        hud.CanEnterCar = () => before != null && before() || near;
        screen = JetHud.Create(hud, this);
        eye = cam.gameObject.AddComponent<JetCamera>(); eye.pilot = this; eye.enabled = false;
        screen.Swiped = eye.Orbit; screen.TappedTwice = eye.Behind; screen.Touched = on => eye.Finger = on;
        sound = gameObject.AddComponent<JetSound>(); sound.pilot = this;
        entry = gameObject.AddComponent<JetEntry>(); entry.pilot = this;
        var wash = gameObject.AddComponent<JetWash>(); wash.pilot = this; wash.glow = glow;
        eject = gameObject.AddComponent<JetEject>(); eject.pilot = this; eject.cloth = cloth;
        Gun = gameObject.AddComponent<JetGun>(); Gun.pilot = this;
        var round = new GameObject("Air").AddComponent<JetAir>(); round.transform.SetParent(transform, false); round.pilot = this; round.air = air;
        Game.ModeChanged += OnMode;
    }

    void OnDestroy() { Game.ModeChanged -= OnMode; if (Instance == this) Instance = null; }

    void Update()
    {
        if (Game.Paused) return;
        if (Game.Mode == PlayerMode.OnFoot) Seek();
        else near = null;
        if (Now && Time.frameCount > boarded + 1) Fly();                           // the press that got the player in must not get them out again
    }

    void Seek()
    {
        near = null;
        if (towing || player.Now != PlayerOnFoot.State.Walking || player.CanEnter) return;
        float best = reach;
        foreach (var j in Jet.All)
        {
            if (!j || j.Broken || j.Held) continue;
            float d = j.Away(player.transform.position);
            if (d < best && Mathf.Abs(j.transform.position.y - player.transform.position.y) < 6f) { best = d; near = j; }
        }
        if (near && GameInput.EnterExitDown) Board(near);
    }

    /// Into the cockpit. An airliner at the terminal is towed to the runway first: nobody wants to push back and taxi for five minutes.
    public void Board(Jet j)
    {
        near = null;
        if (entry.In(j)) return;                                                   // he climbs in first
        if (!j.towed || !j.AtHome) { Sit(j); return; }
        towing = true; Sfx.Play("door_close", j.transform.position, 0.9f);
        hud.Curtain("poi_jet", "Samolyot uchish yo‘lagiga chiqmoqda", () =>
        {
            towing = false;
            if (!j || j.Broken || j.Flown || Game.Mode != PlayerMode.OnFoot || Health.Down) return;
            j.Tow(); Sit(j);
        });
    }

    /// At the controls. swing = seconds the view takes from where it is now to its place behind the plane, after it has seen the roof close; 0 = it is there
    /// at once.
    public void Sit(Jet j, float swing = 0f)
    {
        Vector3 seen = cam.transform.position; Quaternion seenTurn = cam.transform.rotation; float seenFov = cam.fieldOfView; if (eye.view == JetCamera.View.Seat) swing = 0f;
        near = null; Now = j; boarded = Time.frameCount; j.Crashed -= OnCrash; j.Crashed += OnCrash; j.Shaken -= OnShaken; j.Shaken += OnShaken; Stunt = false; TurningBack = false; keyGas = pulled = 0f; Auto = null; Goal = null; stands = Sinking = false;
        if (j.Flight.numbers.heavy) Sfx.Play("door_close", j.transform.position, 0.9f); else Sfx.Play2D("canopy", 0.8f);
        Arsenal.Away();
        if (j.roof) { j.roof.Want(false, false); var c = j.cockpit; if (c) player.RideIn(j.transform, j.roof.roof.seat, c.stick, c.plan.stickHold, c.lever, c.plan.leverHold); else player.RideIn(j.transform, j.roof.roof.seat, j.transform, j.roof.ladder.stick, j.transform, j.roof.ladder.lever); } else player.Hide();
        j.Take();
        if (swing <= 0f) hud.Blink();
        chase.Release();
        wasFar = cam.farClipPlane; wasFog = RenderSettings.fogDensity;
        Game.Fly(j.transform);
        screen.Reset(); screen.gameObject.SetActive(true);
        eye.enabled = true; eye.Settle(); player.ShowRider(!Seated, j.cockpit);
        if (swing > 0f) eye.Arrive(seen, seenTurn, seenFov, j.roof ? j.roof.time * 0.8f : 0f, swing);
        Toast.Say(j.title);
    }

    void Fly()
    {
        var f = Now.Flight;
        Vector2 stick = screen.Stick;
        if (GameInput.Move != Vector2.zero) stick = GameInput.Move;                // keyboard, gamepad and test scripts
        if (GameInput.Throttle > 0.05f && GameInput.Move == Vector2.zero) keyGas = GameInput.Throttle;
        var i = new JetInput
        {
            pitch = stick.y, roll = stick.x, stunt = Stunt,
            throttle = Mathf.Max(screen.Throttle, keyGas),
            burner = screen.Burner || GameInput.Run,
            brake = screen.Brake || GameInput.Handbrake || GameInput.Brake > 0.3f && GameInput.Move == Vector2.zero
        };
        if (i.brake) keyGas = 0f;
        if (f.Hover) OnJets(f, ref i);
        if (f.dry) { i.throttle = keyGas = 0f; i.burner = false; if (Auto != null && Auto.Now != Landing.Phase.Roll) ByHand(); }
        bool? legs = null;
        if (Auto != null) legs = ByItself(f, stick, ref i); else Border(f);
        Input = i;
        if (!Now.Broken) Now.Fly(Time.deltaTime, i, legs);
        if (Now && Now.cockpit) Now.cockpit.Steer(i.roll, i.pitch, f.Hover ? f.Jets * (0.6f + 0.3f * i.rise) : i.throttle, i.burner ? 1f : 0f, Time.deltaTime);
        if (!Now) return;                                                         // broken in this very step
        Gun.Step(Time.deltaTime, screen.Shoots || GameInput.Fire);
        string news = Now.tank.News(); if (news != null) { Toast.Say(news); Sfx.Play2D("ui_back"); }
        if (f.Hover != stands) Stands(f, !f.grounded && f.Hover ? "Tezlik past: vertikal rejim yoqildi" : "Oddiy parvoz");
        // High up one sees further.
        float k = Mathf.InverseLerp(15f, 220f, Now.Height);
        cam.farClipPlane = Mathf.Lerp(wasFar, 3600f, k);
        RenderSettings.fogDensity = Mathf.Lerp(wasFog, wasFog * 0.24f, k);
        if (GameInput.CameraDown) { eye.Next(); player.ShowRider(!Seated, Now.cockpit); }
        if (GameInput.EnterExitDown && !Now.Broken) GetOut();
    }

    /// The button "VERTIKAL": stands on its jets, or flies away on its wings.
    public void Vertical()
    {
        if (!Now || Now.Broken) return;
        var f = Now.Flight; if (!f.SetHover(!f.Hover)) return;
        if (Auto != null) { Auto = null; Goal = null; }
        Stands(f, f.Hover ? "Vertikal rejim: o‘ng dastak ko‘taradi va tushiradi" : "Oddiy parvoz");
    }

    /// The lever lifts it now, or is the gas again. In the air it flies on with much gas, whoever switched.
    void Stands(JetFlight f, string say)
    {
        stands = f.Hover; Sinking = false; if (stands) Stunt = false;
        screen.Lifts = stands; keyGas = 0f; screen.Throttle = !stands && !f.grounded ? 0.9f : 0f;
        Toast.Say(say);
    }

    void OnJets(JetFlight f, ref JetInput i)
    {
        i.rise = screen.Rise; i.throttle = keyGas = 0f;
        if (GameInput.Move == Vector2.zero && GameInput.Throttle > 0.05f) i.rise = GameInput.Throttle;                          // test scripts
        if (GameInput.Move == Vector2.zero && GameInput.Brake > 0.05f) { i.rise = -GameInput.Brake; i.brake = screen.Brake; }
        if (Mathf.Abs(i.rise) > 0.1f) Sinking = false;
        if (!Sinking) return;
        i.rise = -1f; if (f.grounded) { Sinking = false; Toast.Say("Qo‘ndingiz"); }
    }

    /// The button "QO‘NISH": straight down when it stands on its jets. Otherwise to the nearest runway, or to the one that is marked on the map. Pressed again, he flies himself.
    public void Land()
    {
        if (!Now || Now.Broken || Now.Flight.grounded) return;
        if (Now.Flight.Hover) { Sinking = !Sinking; return; }
        if (Now.Flight.dry) { Sfx.Play2D("ui_back"); Toast.Say("Dvigatel ishlamayapti: o‘zingiz qo‘ndiring"); return; }
        if (Auto != null) { ByHand(); return; }
        var f = Now.Flight; var r = Runway.For(f, Radar.Gps.Active ? Radar.Gps.Target : (Vector3?)null, out var from, out var to);
        if (!r) return;
        Auto = new Landing(f, from, to); Goal = r; Stunt = TurningBack = false; f.forcedHeading = float.NaN; pulled = 0f;
        Toast.Say("Avtopilot: " + r.title);
    }

    void ByHand() { Auto = null; Goal = null; Toast.Say("Boshqaruv sizda"); }

    /// The autopilot moves the stick, the lever and the wheels. Whoever takes the stick has the plane again.
    bool? ByItself(JetFlight f, Vector2 stick, ref JetInput i)
    {
        pulled = stick.magnitude > 0.45f || i.burner ? pulled + Time.deltaTime : 0f;
        if (pulled > 0.25f) { ByHand(); return null; }
        i = Auto.Step(f);
        screen.Throttle = keyGas = i.throttle;
        bool down = Auto.Wheels;
        if (Auto.Now == Landing.Phase.Done) { Toast.Say("Qo‘ndingiz: " + Goal.title); Auto = null; Goal = null; }
        return down;
    }

    void Border(JetFlight f)
    {
        Vector3 p = f.position; p.y = 0f;
        float away = p.magnitude, border = this.border - f.numbers.early;
        if (!TurningBack && away > border && !f.grounded) { TurningBack = true; Stunt = false; Toast.Say("Chegara! Samolyot ortga qaytmoqda"); }
        else if (TurningBack && (away < border - 250f || f.grounded)) TurningBack = false;
        f.forcedHeading = TurningBack ? Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg : float.NaN;
    }

    void GetOut()
    {
        var f = Now.Flight;
        if (!f.grounded) { Toast.Say("Avval qo‘ning"); return; }
        if (f.Speed > 2.5f) { Toast.Say("Avval to‘xtang"); return; }
        var j = Now; if (!f.Lies && !j.Harm.Burning && entry.Out(j)) return;
        if (!f.numbers.heavy) Sfx.Play("canopy", j.eye.position, 0.9f);
        hud.Blink();
        Out(j.transform.position - j.transform.right * (j.wide + 3.4f) + j.transform.forward * j.length * (f.numbers.heavy ? 0.34f : 0.22f), j.transform.eulerAngles.y - 90f);
    }

    /// He stands here now, beside the jet. It has to be on the ground.
    public void Out(Vector3 at, float yaw)
    {
        if (Physics.Raycast(at + Vector3.up * 4f, Vector3.down, out var hit, 12f, Layers.StaticMask | 1, QueryTriggerInteraction.Ignore)) at = hit.point;
        Sfx.Play("door_open", at, 0.9f);
        player.BeginOnFoot(at, yaw);                                               // Game.Walk: OnMode puts the rest away
    }

    /// The button on the apron of his hangar.
    public void RollIn()
    {
        var h = Hangar.Instance; var j = Now;
        if (!h || !h.Reaches(j)) return;
        if (h.Own(j) == null && MyJets.Full) { Sfx.Play2D("ui_back"); Toast.Say($"Angarda joy yo‘q ({MyJets.All.Count}/{MyJets.Places}). Avval bitta samolyotni soting"); return; }
        hud.Curtain("garage", "Samolyot angarga kiryapti", () => { if (Now == j && h.RollIn(j, out var beside, out float yaw)) Out(beside, yaw); });
    }

    JetEject eject;
    public JetGun Gun { get; private set; }
    /// The handle of the catapult seat. Also from the ground, from a burning plane.
    public void Eject() { if (Now && !Now.Broken && eject) eject.Fire(Now); }
    public JetEject Seat => eject;
    /// Away from a plane that stands still one simply walks.
    public bool CanEject => Now && !Now.Broken && !Now.numbers.heavy && Now.roof && (!Now.Flight.grounded || Now.Flight.Speed > 12f || Now.Harm.Burning);

    void OnShaken(float hard) { if (!Now) return; eye.Jolt(hard); float h = JetHarm.Hurts(hard); if (h > 0f) Health.Hurt(h); }

    void OnCrash(Vector3 at)
    {
        eye.Watch(at); player.Hide();
        screen.gameObject.SetActive(false);
        Health.Hurt(1000f);                                                        // Downfall takes over: clinic, bill, back on foot
    }

    /// Whatever ends the flight (got out, crash, menu) comes through here.
    void OnMode(PlayerMode m)
    {
        if (!Now || m == PlayerMode.Flying) return;
        var j = Now; Now = null; Auto = null; Goal = null;
        screen.gameObject.SetActive(false); eye.enabled = false;
        cam.farClipPlane = wasFar; RenderSettings.fogDensity = wasFog;
        j.Crashed -= OnCrash; j.Shaken -= OnShaken; if (j.Empty && m == PlayerMode.OnFoot) return;              // it flies on without him
        j.Leave();
        if (m == PlayerMode.Menu || !j.Flight.grounded && !j.Broken) j.GoHome();
    }
}
