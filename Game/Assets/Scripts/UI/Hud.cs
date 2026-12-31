using System;
using UnityEngine;
using UnityEngine.UI;

/// The in-game screen: touch controls for driving and walking, radar, speed, street names, messages.
public class Hud : MonoBehaviour
{
    public ChaseCamera chaseCamera;
    /// Set by the game: may the player get into a car right now?
    public Func<bool> CanEnterCar;
    public Action PausePressed, MapPressed, TaxiPressed;

    RectTransform safe;
    /// Screen without the notch: other systems hang their own controls in here (JetHud).
    public RectTransform Safe => safe;
    Canvas canvas;
    Image black;
    GameObject drive, walk, info, speedBox;
    TapButton enterButton, lightsButton, engineButton, cameraButton, taxiButton, jumpButton, doorButton, seatButton;
    CombatHud combat;
    Text doorText;
    GameObject shifter, clutch;
    bool manual;
    GameObject jobBox, endBox;
    Text jobTitle, jobDetail, endTitle, endDetail;
    Text speedText, gearText, streetText, toastText, fpsText, gpsText;
    RectTransform rpmFill;
    Image rpmPic;
    CanvasGroup streetGroup, toastGroup;
    int lastSpeed = -1, lastGear = -99, lastGps = -1;
    string street = "";
    float streetTime, toastTime, nextStreet, fpsAcc; int fpsFrames;
    Rect lastSafe;
    readonly string[] numbers = new string[400];

    void Awake()
    {
        Ui.EnsureEventSystem();
        for (int i = 0; i < numbers.Length; i++) numbers[i] = i.ToString();
        canvas = Ui.RootCanvas("HudCanvas", 0);
        canvas.transform.SetParent(transform, false);

        // Swipe area for the camera sits behind everything else.
        var orbit = Ui.Fill(canvas.transform, "CameraOrbitPad");
        Ui.Pic(orbit, "white", Color.clear, true);
        orbit.gameObject.AddComponent<CameraOrbitPad>().chaseCamera = chaseCamera;

        Ui.TopShade(canvas.transform, 300, 0.42f);
        safe = Ui.Fill(canvas.transform, "Safe");
        info = Ui.Layer(safe, "Info", true).gameObject;
        drive = Ui.Layer(safe, "Drive", true).gameObject;
        walk = Ui.Layer(safe, "Walk", true).gameObject;
        BuildInfo(); BuildDrive(); BuildWalk();
        combat = CombatHud.Create(info.transform, walk.transform, canvas.transform, chaseCamera);
        combat.Armed = MakeRoom; MakeRoom(true);
        var end = Ui.Fill(canvas.transform, "End"); endBox = end.gameObject;
        Ui.Pic(end, "white", new Color(0.02f, 0.02f, 0.03f, 0.62f), true);
        endTitle = Ui.Label(Ui.Box(end, "Title", Ui.Center, new Vector2(0, 40), new Vector2(1600, 160)), "", 132, Color.white, TextAnchor.MiddleCenter, Ui.Skin.title);
        endDetail = Ui.Label(Ui.Box(end, "Detail", Ui.Center, new Vector2(0, -70), new Vector2(1400, 60)), "", 42, Ui.Dim);
        endBox.SetActive(false);
        black = Ui.Pic(Ui.Fill(canvas.transform, "Black"), "white", Color.clear);
        Toast.Show = ShowToast;
        Settings.Changed += ApplySettings;
        Game.ModeChanged += OnMode;
        Game.PlayerCarChanged += OnCar;
        if (chaseCamera) chaseCamera.FirstPersonChanged += OnView;
        ApplySettings();
        OnMode(Game.Mode);
    }

    void OnDestroy()
    {
        Settings.Changed -= ApplySettings;
        Game.ModeChanged -= OnMode;
        Game.PlayerCarChanged -= OnCar;
        if (chaseCamera) chaseCamera.FirstPersonChanged -= OnView;
    }

    void ApplySettings()
    {
        fpsText.gameObject.SetActive(Settings.ShowFps);
        if (chaseCamera) chaseCamera.free = Settings.FreeCamera;
        var car = Game.PlayerCar;
        manual = false;                       // every car is an automatic
        shifter.SetActive(manual);
        clutch.SetActive(false);
        // On a short screen the speed makes room for the gear lever, in the driver's view for the dashboard.
        float width = ((RectTransform)canvas.transform).rect.width;
        bool tight = manual && width < 2150f, inside = chaseCamera && chaseCamera.FirstPerson;
        speedBox.transform.localScale = Vector3.one * (tight || inside ? 1f : 1.22f);
        ((RectTransform)speedBox.transform).anchoredPosition = new Vector2(inside ? Mathf.Min(-260f, 700f - width * 0.5f) : tight ? -50f : 0f, 26f);
    }

    void OnView(bool inside) => ApplySettings();

    void OnCar(ICar car) => ApplySettings();

    void OnMode(PlayerMode m)
    {
        drive.SetActive(m == PlayerMode.Driving);
        walk.SetActive(m == PlayerMode.OnFoot);
        info.SetActive(m != PlayerMode.Menu);
        speedBox.SetActive(m == PlayerMode.Driving);
        if (m == PlayerMode.Menu) GameInput.Touch.Release();
    }

    void BuildInfo()
    {
        var t = info.transform;
        Radar.Create(t, () => MapPressed?.Invoke());
        Ui.Round(t, "pause", Ui.TopRight, new Vector2(-84, -84), 104, () => PausePressed?.Invoke(), 0.46f);

        // Speed: big number, unit, gear and a thin rev bar.
        var box = Ui.Box(t, "Speed", Ui.Bottom, new Vector2(0, 26), new Vector2(276, 150), new Vector2(0.5f, 0));
        box.localScale = Vector3.one * 1.22f;
        speedBox = box.gameObject;
        Ui.Pic(Ui.Fill(box, "Back"), "panel", new Color(0.02f, 0.035f, 0.05f, 0.45f));
        speedText = Ui.Label(Ui.Box(box, "Number", Ui.Center, new Vector2(-54, 14), new Vector2(200, 100)), "0", 104, Color.white, TextAnchor.MiddleRight, Ui.Skin.title);
        Ui.Label(Ui.Box(box, "Unit", Ui.Center, new Vector2(88, -4), new Vector2(80, 30)), "km/soat", 25, Ui.Dim, TextAnchor.MiddleCenter);
        var gear = Ui.Box(box, "Gear", Ui.Center, new Vector2(88, 36), new Vector2(54, 46));
        Ui.Pic(gear, "chip", new Color(0, 0, 0, 0.45f));
        gearText = Ui.Label(Ui.Fill(gear, "Text"), "N", 36, Ui.White, TextAnchor.MiddleCenter, Ui.Skin.title, false);
        var bar = Ui.Box(box, "Revs", Ui.Bottom, new Vector2(0, 15), new Vector2(236, 9));
        Ui.Pic(bar, "white", new Color(1, 1, 1, 0.16f));
        rpmFill = Ui.Box(bar, "Fill", Ui.Left, Vector2.zero, new Vector2(236, 9), new Vector2(0, 0.5f));
        rpmPic = Ui.Pic(rpmFill, "white", Ui.White);

        var s = Ui.Box(t, "Street", Ui.TopLeft, new Vector2(330, -52), new Vector2(700, 56), new Vector2(0, 0.5f));
        streetGroup = s.gameObject.AddComponent<CanvasGroup>(); streetGroup.alpha = 0;
        streetText = Ui.Label(Ui.Fill(s, "Text"), "", 42, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        gpsText = Ui.Label(Ui.Box(t, "GpsText", Ui.TopLeft, new Vector2(172, -368), new Vector2(200, 34)), "", 28, Ui.Warm);
        // messages have their own canvas: they also show in front of menus and shops
        var front = Ui.RootCanvas("ToastCanvas", 60); front.transform.SetParent(transform, false);
        var m = Ui.Box(front.transform, "Toast", Ui.Top, new Vector2(0, -124), new Vector2(820, 74));
        toastGroup = m.gameObject.AddComponent<CanvasGroup>(); toastGroup.alpha = 0; toastGroup.blocksRaycasts = false;
        Ui.Pic(Ui.Fill(m, "Back"), "panel", Ui.Glass);
        toastText = Ui.Label(Ui.Fill(m, "Text"), "", 34, Color.white);
        var j = Ui.Box(t, "Job", Ui.Top, new Vector2(0, -50), new Vector2(640, 70));
        Ui.Pic(Ui.Fill(j, "Back"), "panel", Ui.GlassDark);
        Ui.Icon(Ui.Box(j, "IconSpot", Ui.Left, new Vector2(42, 0), Vector2.zero), "taxi", Vector2.zero, 46, Ui.Warm);
        jobTitle = Ui.Label(Ui.Box(j, "Title", Ui.Left, new Vector2(80, 1), new Vector2(330, 60), new Vector2(0, 0.5f)), "", 36, Color.white, TextAnchor.MiddleLeft);
        jobDetail = Ui.Label(Ui.Box(j, "Detail", Ui.Right, new Vector2(-24, 1), new Vector2(240, 60), new Vector2(1, 0.5f)), "", 34, Ui.Warm, TextAnchor.MiddleRight);
        jobBox = j.gameObject; jobBox.SetActive(false);
        fpsText = Ui.Label(Ui.Box(t, "Fps", Ui.TopRight, new Vector2(-200, -48), new Vector2(120, 34)), "", 26, Ui.Dim, TextAnchor.MiddleRight);
    }

    void BuildDrive()
    {
        var t = drive.transform;
        SteerControl.Create(t);
        PedalControl.Create(t);
        shifter = ShifterControl.Create(t).gameObject;
        clutch = ClutchControl.Create(t).gameObject;
        Ui.Round(t, "exit_car", Ui.TopRight, new Vector2(-84, -330), 112, () => GameInput.Touch.enterExit = true, 0.58f);
        cameraButton = Ui.Round(t, "camera", Ui.TopRight, new Vector2(-84, -206), 96, () => GameInput.Touch.camera = true);
        lightsButton = Ui.Round(t, "lights", Ui.TopRight, new Vector2(-196, -206), 96, () => GameInput.Touch.lights = true);
        engineButton = Ui.Round(t, "engine", Ui.TopRight, new Vector2(-308, -206), 96, () => GameInput.Touch.engine = true);
        Ui.Round(t, "reset", Ui.TopRight, new Vector2(-196, -84), 88, () => GameInput.Touch.reset = true);
        taxiButton = Ui.Round(t, "taxi", Ui.TopLeft, new Vector2(378, -200), 104, () => TaxiPressed?.Invoke(), 0.62f);
        var horn = Ui.Round(t, "horn", Ui.TopRight, new Vector2(-202, -322), 96, null);
        horn.sound = null;
        horn.gameObject.AddComponent<HoldTouch>().Held = on => GameInput.Touch.horn = on;
    }

    void BuildWalk()
    {
        var t = walk.transform;
        WalkStick.Create(t);
        Ui.Round(t, "camera", Ui.TopRight, new Vector2(-84, -206), 96, () => GameInput.Touch.camera = true);
        jumpButton = Ui.Round(t, "jump", Ui.BottomRight, new Vector2(-170, 170), 158, () => GameInput.Touch.jump = true);
        enterButton = Ui.Round(t, "enter_car", Ui.BottomRight, new Vector2(-350, 262), 158, () => GameInput.Touch.enterExit = true, 0.62f);
        doorButton = Ui.Round(t, "poi_shop", Ui.Bottom, new Vector2(0, 150), 150, () => DoorPressed?.Invoke(), 0.58f);
        doorText = Ui.Label(Ui.Box(doorButton.transform, "Name", Ui.Bottom, new Vector2(0, -34), new Vector2(600, 44)), "", 36, Color.white);
        seatButton = Ui.Round(t, "seat", Ui.BottomRight, new Vector2(-600, 90), 130, () => { if (Benches.Instance) Benches.Instance.Sit(); }, 0.62f);
        seatButton.gameObject.SetActive(false);
        ShowDoor(null, null);
    }

    /// With a gun in the hand the fire button takes the corner, jump and getting in move up and left.
    void MakeRoom(bool armed)
    {
        ((RectTransform)jumpButton.transform).anchoredPosition = armed ? new Vector2(-140, 430) : new Vector2(-170, 170);
        ((RectTransform)jumpButton.transform).sizeDelta = Vector2.one * (armed ? 124f : 158f);
        ((RectTransform)enterButton.transform).anchoredPosition = armed ? new Vector2(-600, 250) : new Vector2(-350, 262);
    }

    /// Button at the door of a shop. null = no door here.
    public Action DoorPressed;
    public void ShowDoor(string icon, string name)
    {
        doorButton.gameObject.SetActive(icon != null);
        if (icon == null) return;
        doorButton.icon.sprite = Ui.Skin.Get(icon); doorText.text = name;
    }

    /// Big words over a dark screen: hurt, caught.
    public void ShowEnd(string title, string detail)
    {
        endBox.SetActive(title != null);
        if (title == null) return;
        endTitle.text = title; endDetail.text = detail;
    }

    /// Line at the top while working as a taxi. null = hide.
    public void ShowJob(string title, string detail)
    {
        jobBox.SetActive(title != null);
        if (title == null) return;
        jobTitle.text = title; jobDetail.text = detail;
    }

    public void TaxiOn(bool on) => taxiButton.on = on;

    /// Off while a menu covers the screen.
    public bool Visible
    {
        get => canvas.enabled;
        set { if (canvas.enabled == value) return; canvas.enabled = value; if (!value) GameInput.Touch.Release(); }
    }

    /// Black screen that clears quickly: hides jumps of the camera.
    public void Blink() => black.color = Color.black;

    void ShowToast(string text) { toastText.text = text; toastTime = 3.2f; }

    void Update()
    {
        ApplySafeArea();
        float dt = Time.unscaledDeltaTime;
        fpsAcc += dt; fpsFrames++;
        if (fpsAcc >= 0.5f)
        {
            if (Settings.ShowFps)       // frames, quality step and how sharp the 3D picture is drawn: tells us what to tune on this phone
                fpsText.text = $"{Mathf.RoundToInt(fpsFrames / fpsAcc)} FPS   {(Quality.Tier == QualityTier.High ? "yuqori" : Quality.Tier == QualityTier.Low ? "past" : "o‘rta")} {Mathf.RoundToInt(100f * SmoothKeeper.Scale)}%";
            fpsAcc = 0f; fpsFrames = 0;
        }
        if (black.color.a > 0f) black.color = new Color(0, 0, 0, Mathf.MoveTowards(black.color.a, 0f, dt * 2.2f));
        toastTime -= dt;
        toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, toastTime > 0f ? 1f : 0f, dt * 4f);
        if (Game.Mode == PlayerMode.Menu) return;

        if (Game.Mode == PlayerMode.Driving && Game.PlayerCar != null) Speed(Game.PlayerCar);
        if (Game.Mode == PlayerMode.OnFoot)
        {
            bool can = CanEnterCar == null || CanEnterCar();
            if (enterButton.gameObject.activeSelf != can) enterButton.gameObject.SetActive(can);
            bool seat = Benches.Instance && Benches.Instance.Near;
            if (seatButton.gameObject.activeSelf != seat) seatButton.gameObject.SetActive(seat);
        }
        Street(dt);
        int g = Radar.Gps.Active ? Mathf.RoundToInt(Radar.Gps.Remaining / 10f) : -1;
        if (g != lastGps) { lastGps = g; gpsText.text = g <= 0 ? "" : g >= 100 ? (g / 100f).ToString("0.0") + " km" : g * 10 + " m"; }
    }

    void Speed(ICar car)
    {
        int v = Mathf.Clamp(Mathf.RoundToInt(car.SpeedKmh), 0, 399);
        if (v != lastSpeed) { lastSpeed = v; speedText.text = numbers[v]; }
        int gear = car.HandbrakeOn && v < 2 ? -5 : car.Gear;
        if (gear != lastGear)
        {
            lastGear = gear;
            gearText.text = gear == -5 ? "P" : gear < 0 ? "R" : gear == 0 ? "N" : numbers[gear];
            gearText.color = gear == -1 ? Ui.Red : gear == -5 ? Ui.Warm : Ui.White;
        }
        float red = car.Spec ? car.Spec.redlineRpm : 6000f, k = Mathf.Clamp01(car.Rpm / red);
        rpmFill.localScale = new Vector3(k, 1f, 1f);
        var c = k > 0.92f ? Ui.Red : k > 0.78f ? Ui.Warm : Ui.White;
        if (rpmPic.color != c) rpmPic.color = c;
        bool lit = car.Rig && (car.Rig.LampState & Lamps.Head) != 0;
        lightsButton.on = lit;
        bool runs = car.Ignition;
        if (engineButton.on && !runs && car.Driver != null) ShowToast("Dvigatel o‘chdi. Yoqish: shu tugma yoki GAZ");
        engineButton.on = runs;
        bool turned = chaseCamera && chaseCamera.Turned;                  // the button brings a turned view back
        if (turned && !cameraButton.on && PlayerPrefs.GetInt("tip_camera", 0) == 0) { PlayerPrefs.SetInt("tip_camera", 1); ShowToast("Orqaga qaytarish: kamera tugmasi"); }
        cameraButton.on = turned;
    }

    /// Street name appears for a moment when it changes, like in the big open world games.
    void Street(float dt)
    {
        streetTime -= dt;
        streetGroup.alpha = Mathf.MoveTowards(streetGroup.alpha, streetTime > 0f ? 1f : 0f, dt * 2f);
        if (Time.unscaledTime < nextStreet || !Game.Roads || !Game.Focus) return;
        nextStreet = Time.unscaledTime + 0.7f;
        int l = Game.Roads.NearestLane(Game.Focus.position, 22f, out _);
        if (l < 0 || Game.Roads.lanes[l].IsConnector) return;
        string s = Game.Roads.lanes[l].street;
        if (string.IsNullOrEmpty(s) || s == street) return;
        street = s; streetText.text = s; streetTime = 3.5f;
    }

    void ApplySafeArea()
    {
        var a = Screen.safeArea;
        if (a == lastSafe || Screen.width < 10) return;
        lastSafe = a;
        safe.anchorMin = new Vector2(a.xMin / Screen.width, 0f);                 // only the sides: notches are there in landscape
        safe.anchorMax = new Vector2(a.xMax / Screen.width, 1f);
        safe.offsetMin = safe.offsetMax = Vector2.zero;
    }
}
