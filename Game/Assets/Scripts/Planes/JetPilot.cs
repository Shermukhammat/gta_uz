using UnityEngine;

/// The player and the jets: getting in beside a jet, flying it with the on-screen controls, getting out again, crashing.
[DefaultExecutionOrder(100)]                   // after GameFlow has connected the screen, and after PlayerOnFoot had its turn
public class JetPilot : MonoBehaviour
{
    public Hud hud;
    public PlayerOnFoot player;
    public ChaseCamera chase;
    public Camera cam;
    public float reach = 5f;                   // metres to the body of the jet
    public float border = 2700f;               // the land ends at 3200 m

    public static JetPilot Instance { get; private set; }
    public Jet Now { get; private set; }
    public bool Stunt { get; set; }
    public bool TurningBack { get; private set; }
    public JetInput Input { get; private set; }

    JetHud screen; JetCamera eye; JetSound sound;
    Jet near;
    int boarded;
    float keyGas;
    float wasFar, wasFog;

    void Awake() => Instance = this;

    void Start()
    {
        var before = hud.CanEnterCar;
        hud.CanEnterCar = () => before != null && before() || near;
        screen = JetHud.Create(hud, this);
        eye = cam.gameObject.AddComponent<JetCamera>(); eye.pilot = this; eye.enabled = false;
        screen.Swiped = eye.Orbit; screen.TappedTwice = eye.Behind;
        sound = gameObject.AddComponent<JetSound>(); sound.pilot = this;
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
        if (player.Now != PlayerOnFoot.State.Walking || player.CanEnter) return;
        float best = reach;
        foreach (var j in Jet.All)
        {
            if (!j || j.Broken) continue;
            float d = j.Away(player.transform.position);
            if (d < best && Mathf.Abs(j.transform.position.y - player.transform.position.y) < 6f) { best = d; near = j; }
        }
        if (near && GameInput.EnterExitDown) Board(near);
    }

    public void Board(Jet j)
    {
        near = null; Now = j; boarded = Time.frameCount; j.Crashed -= OnCrash; j.Crashed += OnCrash; Stunt = false; TurningBack = false; keyGas = 0f;
        Sfx.Play("door_close", j.transform.position, 0.9f);
        Arsenal.Away();
        player.Hide();
        j.Take();
        hud.Blink();
        chase.Release();
        wasFar = cam.farClipPlane; wasFog = RenderSettings.fogDensity;
        Game.Fly(j.transform);
        screen.Reset(); screen.gameObject.SetActive(true);
        eye.enabled = true; eye.Settle();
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
        Border(f);
        Input = i;
        if (!Now.Broken) Now.Fly(Time.deltaTime, i);
        if (!Now) return;                                                         // broken in this very step
        // High up one sees further.
        float k = Mathf.InverseLerp(15f, 220f, Now.Height);
        cam.farClipPlane = Mathf.Lerp(wasFar, 3600f, k);
        RenderSettings.fogDensity = Mathf.Lerp(wasFog, wasFog * 0.24f, k);
        if (GameInput.CameraDown) eye.Next();
        if (GameInput.EnterExitDown && !Now.Broken) GetOut();
    }

    void Border(JetFlight f)
    {
        Vector3 p = f.position; p.y = 0f;
        float away = p.magnitude;
        if (!TurningBack && away > border && !f.grounded) { TurningBack = true; Stunt = false; Toast.Say("Chegara! Samolyot ortga qaytmoqda"); }
        else if (TurningBack && (away < border - 250f || f.grounded)) TurningBack = false;
        f.forcedHeading = TurningBack ? Mathf.Atan2(-p.x, -p.z) * Mathf.Rad2Deg : float.NaN;
    }

    void GetOut()
    {
        var f = Now.Flight;
        if (!f.grounded) { Toast.Say("Avval qo‘ning"); return; }
        if (f.Speed > 2.5f) { Toast.Say("Avval to‘xtang"); return; }
        var j = Now;
        hud.Blink();
        Out(j.transform.position - j.transform.right * 3.4f + j.transform.forward * j.length * 0.22f, j.transform.eulerAngles.y - 90f);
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

    void OnCrash(Vector3 at)
    {
        eye.Watch(at);
        screen.gameObject.SetActive(false);
        Health.Hurt(1000f);                                                        // Downfall takes over: clinic, bill, back on foot
    }

    /// Whatever ends the flight (got out, crash, menu) comes through here.
    void OnMode(PlayerMode m)
    {
        if (!Now || m == PlayerMode.Flying) return;
        var j = Now; Now = null;
        screen.gameObject.SetActive(false); eye.enabled = false;
        cam.farClipPlane = wasFar; RenderSettings.fogDensity = wasFog;
        j.Leave();
        if (m == PlayerMode.Menu || !j.Flight.grounded && !j.Broken) j.GoHome();
    }
}
