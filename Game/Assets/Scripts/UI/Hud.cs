using System;
using UnityEngine;
using UnityEngine.UI;

/// The in-game screen: touch controls for driving and walking, radar, speed, street names, messages.
public class Hud : MonoBehaviour
{
    public ChaseCamera chaseCamera;
    /// Set by the game: may the player get into a car right now?
    public Func<bool> CanEnterCar;
    /// The car within reach is locked: the button shows a lock.
    public Func<bool> CarLocked;
    bool lockShown, doorHere;
    public Action PausePressed, MapPressed, TaxiPressed, PhonePressed, MusicPressed;

    RectTransform safe;
    /// Screen without the notch: other systems hang their own controls in here (JetHud).
    public RectTransform Safe => safe;
    Canvas canvas;
    Image black;
    GameObject drive, walk, info, speedBox;
    TapButton enterButton, lightsButton, engineButton, phoneButton, jumpButton, doorButton, driveDoor, seatButton, lootButton;
    CombatHud combat;
    PartsPanel parts;
    FuelGauge gauge;
    Curtain curtain;
    Text doorText;
    GameObject shifter, clutch;
    bool manual, phoneOut; float tipAt;
    GameObject jobBox;
    Text jobTitle, jobDetail;
    Text speedText, gearText, streetText, toastText, fpsText, gpsText, clockText, dayText;
    Image clockPic; string shownTime; int shownDay; bool moonUp;
    RectTransform rpmFill;
    Image rpmPic;
    CanvasGroup streetGroup, toastGroup;
    int lastSpeed = -1, lastGear = -99, lastGps = -1;
    bool keyWas;
    string street = "";
    float streetTime, toastTime, nextStreet, fpsAcc; int fpsFrames;
    Vector2 free = new Vector2(-1f, -1f);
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
        CrimeHud.Create(info.transform); HotPlateChip.Create(info.transform); Subtitle.Create(safe); WorkRing.Create(safe);
        combat.Armed = MakeRoom; MakeRoom(true);
        parts = PartsPanel.Create(info.transform);
        black = Ui.Pic(Ui.Fill(canvas.transform, "Black"), "white", Color.clear);
        curtain = global::Curtain.Create(transform);
        Toast.Show = ShowToast;
        Settings.Changed += ApplySettings;
        Game.ModeChanged += OnMode;
        Game.PlayerCarChanged += OnCar;
        if (chaseCamera) chaseCamera.FirstPersonChanged += OnView;
        ApplySafeArea(); ApplySettings();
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
        float wide = safe.rect.width;                                            // not the whole screen: the pedals make room for the camera hole too
        SpeedPlace.Find(wide, chaseCamera && chaseCamera.FirstPerson, phoneOut ? HeroPhone.Left(wide) : 0f, out float x, out float size);
        speedBox.transform.localScale = Vector3.one * size;
        ((RectTransform)speedBox.transform).anchoredPosition = new Vector2(x, 26f);
    }

    void OnView(bool inside) => ApplySettings();

    void OnCar(ICar car) => ApplySettings();

    void OnMode(PlayerMode m)
    {
        drive.SetActive(m == PlayerMode.Driving);
        walk.SetActive(m == PlayerMode.OnFoot && !Arrest.Held && !Arrest.Struggles);
        info.SetActive(m != PlayerMode.Menu);
        speedBox.SetActive(m == PlayerMode.Driving);
        phoneButton.gameObject.SetActive(m == PlayerMode.Driving || m == PlayerMode.OnFoot);
        if (m == PlayerMode.Menu) GameInput.Touch.Release();
        else if (tipAt <= 0f && PlayerPrefs.GetInt("tip_phone", 0) == 0) tipAt = Time.unscaledTime + 15f;
    }

    void BuildInfo()
    {
        var t = info.transform;
        Radar.Create(t, () => MapPressed?.Invoke());
        Ui.Round(t, "pause", Ui.TopRight, new Vector2(-84, -84), 104, () => PausePressed?.Invoke(), 0.46f);
        phoneButton = Ui.Round(t, "phone", Ui.TopLeft, new Vector2(378, -200), 104, () => PhonePressed?.Invoke(), 0.56f);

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
        gauge = FuelGauge.Create(box);

        // the time of day, always there; under it the name of the street when it changes
        clockPic = Ui.Icon(t, "sun", new Vector2(348, -46), 34, Ui.Warm); var spot = (RectTransform)clockPic.transform; spot.anchorMin = spot.anchorMax = Ui.TopLeft; spot.anchoredPosition = new Vector2(348, -46);
        clockText = Ui.Label(Ui.Box(t, "Clock", Ui.TopLeft, new Vector2(376, -46), new Vector2(110, 50), new Vector2(0, 0.5f)), "", 42, Color.white, TextAnchor.MiddleLeft, Ui.Skin.title);
        dayText = Ui.Label(Ui.Box(t, "Day", Ui.TopLeft, new Vector2(478, -44), new Vector2(200, 40), new Vector2(0, 0.5f)), "", 28, Ui.Dim, TextAnchor.MiddleLeft);
        var s = Ui.Box(t, "Street", Ui.TopLeft, new Vector2(330, -98), new Vector2(700, 56), new Vector2(0, 0.5f));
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
        Ui.Round(j, "close", Ui.Right, new Vector2(50, 0), 72, () => TaxiPressed?.Invoke(), 0.42f);             // ends the work; it begins on the phone
        jobBox = j.gameObject; jobBox.SetActive(false);
        fpsText = Ui.Label(Ui.Box(t, "Fps", Ui.TopRight, new Vector2(-200, -48), new Vector2(120, 34)), "", 26, Ui.Dim, TextAnchor.MiddleRight);
    }

    void BuildDrive()
    {
        var t = drive.transform;
        Component steer = SteerControl.Create(t), pedals = PedalControl.Create(t), signals = SignalKeys.Create(t);
        shifter = ShifterControl.Create(t).gameObject;
        clutch = ClutchControl.Create(t).gameObject;
        var exit = Ui.Round(t, "exit_car", Ui.TopRight, new Vector2(-84, -330), 112, () => GameInput.Touch.enterExit = true, 0.58f);
        Ui.Round(t, "camera", Ui.TopRight, new Vector2(-84, -206), 96, () => GameInput.Touch.camera = true);
        lightsButton = Ui.Round(t, "lights", Ui.TopRight, new Vector2(-196, -206), 96, () => GameInput.Touch.lights = true);
        engineButton = Ui.Round(t, "engine", Ui.TopRight, new Vector2(-308, -206), 96, () => GameInput.Touch.engine = true);
        var reset = Ui.Round(t, "reset", Ui.TopRight, new Vector2(-196, -84), 88, () => GameInput.Touch.reset = true);
        RadioStrip.Create(t, new Vector2(498, -200), 104).ListPressed = () => MusicPressed?.Invoke();
        RaceHud.Create(t);
        var horn = Ui.Round(t, "horn", Ui.TopRight, new Vector2(-202, -322), 96, null);
        horn.sound = null;
        horn.gameObject.AddComponent<HoldTouch>().Held = on => GameInput.Touch.horn = on;
        TrapKeys.Create(t, steer, pedals, signals, exit, lightsButton, engineButton, reset, horn);
        driveDoor = Ui.Slant(t, "", Ui.Bottom, new Vector2(0, 346), new Vector2(680, 104), () => DoorPressed?.Invoke(), true, "poi_service", 44);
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
        lootButton = Ui.Round(t, "gun_pistol", Ui.BottomRight, new Vector2(-620, 150), 140, () => Loot.Take?.Invoke(), 0.66f); lootButton.on = true;
        Ui.Label(Ui.Box(lootButton.transform, "Name", Ui.Bottom, new Vector2(0, -22), new Vector2(360, 40)), "Qurolni olish", 32, Ui.White);
        lootButton.gameObject.SetActive(false);
        ShowDoor(null, null);
    }

    /// With a gun in the hand the fire button takes the corner, jump and getting in move up and left.
    void MakeRoom(bool armed)
    {
        ((RectTransform)jumpButton.transform).anchoredPosition = armed ? new Vector2(-140, 430) : new Vector2(-170, 170);
        ((RectTransform)jumpButton.transform).sizeDelta = Vector2.one * (armed ? 124f : 158f);
        ((RectTransform)enterButton.transform).anchoredPosition = armed ? new Vector2(-600, 250) : new Vector2(-350, 262);
    }

    /// Button at the door of a shop, on foot and in the car. null = no door here.
    public Action DoorPressed;
    public void ShowDoor(string icon, string name)
    {
        doorHere = icon != null; doorButton.gameObject.SetActive(doorHere); driveDoor.gameObject.SetActive(doorHere && !Work.On);
        if (icon == null) return;
        doorButton.icon.sprite = driveDoor.icon.sprite = Ui.Skin.Get(icon); doorText.text = driveDoor.label.text = name;
    }

    /// Line at the top while working as a taxi. null = hide.
    public void ShowJob(string title, string detail)
    {
        jobBox.SetActive(title != null);
        if (title == null) return;
        jobTitle.text = title; jobDetail.text = detail;
    }

    /// The phone is out of the pocket: its button is lit, the speed moves aside.
    public void PhoneOn(bool on) { phoneOut = phoneButton.on = parts.Blocked = on; if (on) { PlayerPrefs.SetInt("tip_phone", 1); tipAt = 0f; } ApplySettings(); }

    /// Off while a menu covers the screen.
    public bool Visible
    {
        get => canvas.enabled;
        set { if (canvas.enabled == value) return; canvas.enabled = value; if (!value) GameInput.Touch.Release(); }
    }

    /// Black screen that clears quickly: hides jumps of the camera.
    public void Blink() => black.color = Color.black;

    /// A dark screen with a few words, longer than a blink. behind runs when nothing can be seen.
    public void Curtain(string icon, string words, Action behind) => curtain.Fall(icon, words, behind);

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
        if (driveDoor.gameObject.activeSelf != (doorHere && !Work.On)) driveDoor.gameObject.SetActive(doorHere && !Work.On);      // the ring of a work is at the same place
        if (Game.Mode == PlayerMode.OnFoot && walk.activeSelf == (Arrest.Held || Arrest.Struggles)) walk.SetActive(!walk.activeSelf);           // only the button to pull is left
        if (Game.Mode == PlayerMode.OnFoot)
        {
            bool can = CanEnterCar == null || CanEnterCar();
            if (enterButton.gameObject.activeSelf != can) enterButton.gameObject.SetActive(can);
            bool shut = can && CarLocked != null && CarLocked();
            if (shut != lockShown) { lockShown = shut; enterButton.icon.sprite = Ui.Skin.Get(shut ? "lock" : "enter_car"); }
            bool gun = Loot.Near; if (lootButton.gameObject.activeSelf != gun) lootButton.gameObject.SetActive(gun);
            bool seat = !gun && Benches.Instance && Benches.Instance.Near;
            if (seatButton.gameObject.activeSelf != seat) seatButton.gameObject.SetActive(seat);
        }
        if (tipAt > 0f && Time.unscaledTime > tipAt && canvas.enabled && toastTime <= 0f) { tipAt = 0f; PlayerPrefs.SetInt("tip_phone", 1); ShowToast("Telefoningiz radar yonida: musiqa, bank, taksi, evakuator"); }
        Street(dt);
        Clock();
        int g = Radar.Gps.Active && !Autopilot.On ? Mathf.RoundToInt(Radar.Gps.Remaining / 10f) : -1;      // a car that drives itself says it in its own words (TrapKeys)
        if (g != lastGps) { lastGps = g; gpsText.text = g <= 0 ? "" : g >= 100 ? (g / 100f).ToString("0.0") + " km" : g * 10 + " m"; }
    }

    void Clock()
    {
        string now = DayClock.Text;
        if (ReferenceEquals(now, shownTime)) return;                    // a new text every two seconds, in between nothing happens
        shownTime = now; clockText.text = now;
        if (DayClock.Day != shownDay) { shownDay = DayClock.Day; dayText.text = DayClock.Weekday; }
        bool night = DayClock.Hour >= DayLook.Fall || DayClock.Hour < DayLook.Rise;
        if (night == moonUp) return;
        moonUp = night; clockPic.sprite = Ui.Skin.Get(night ? "moon" : "sun"); clockPic.color = night ? Moon : Ui.Warm;
    }
    static readonly Color Moon = new Color(0.78f, 0.87f, 1f);

    void Speed(ICar car)
    {
        int v = Mathf.Clamp(Mathf.RoundToInt(car.SpeedKmh), 0, 399);
        if (v != lastSpeed) { lastSpeed = v; speedText.text = numbers[v]; }
        int gear = car.HandbrakeOn && v < 2 ? -5 : car.Gear;
        if (gear != lastGear)
        {
            lastGear = gear;
            gearText.text = gear == -5 ? "P" : gear < 0 ? "R" : gear == 0 ? "N" : car.Spec && car.Spec.electric ? "D" : numbers[gear];
            gearText.color = gear == -1 ? Ui.Red : gear == -5 ? Ui.Warm : Ui.White;
        }
        float red = car.Spec ? car.Spec.redlineRpm : 6000f, k = car.Spec && car.Spec.electric ? car.Load * 0.77f : Mathf.Clamp01(car.Rpm / red);      // an electric car shows its pull
        rpmFill.localScale = new Vector3(k, 1f, 1f);
        var c = k > 0.92f ? Ui.Red : k > 0.78f ? Ui.Warm : Ui.White;
        if (rpmPic.color != c) rpmPic.color = c;
        bool lit = car.Rig && (car.Rig.LampState & Lamps.Head) != 0;
        lightsButton.on = lit;
        bool key = car.Ignition;
        if (keyWas && !key && car.Driver != null && canvas.enabled && !Autopilot.On && CarPapers.Of(car).wires <= 0f) ShowToast("Dvigatel o‘chdi. Yoqish: shu tugma yoki GAZ");      // at the pump it is off anyway
        keyWas = key; engineButton.on = car.EngineOn;
        gauge.Show(car);
        if (chaseCamera && chaseCamera.free && chaseCamera.Turned && PlayerPrefs.GetInt("tip_view", 0) == 0) { PlayerPrefs.SetInt("tip_view", 1); ShowToast("Orqaga qaytarish: ekranga ikki marta bosing"); }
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
        var now = Ui.Free;
        if (now == free || Screen.width < 10) return;
        free = now;                                                              // also when the phone is turned round: then the hole is on the other side
        safe.anchorMin = new Vector2(now.x, 0f); safe.anchorMax = new Vector2(now.y, 1f);
        safe.offsetMin = safe.offsetMax = Vector2.zero;
        ApplySettings();
    }
}
