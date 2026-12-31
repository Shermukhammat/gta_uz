using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Runs the game: start menu in the living city, the chosen car, driving, walking, pause and rescue.
public class GameFlow : MonoBehaviour
{
    public CarCatalog catalog;
    public Hud hud;
    public Menus menus;
    public Camera cam;
    public ChaseCamera chase;
    public MenuCamera menuCamera;
    public PlayerOnFoot player;
    public TaxiJob taxi;
    public HomeGarage home;
    public AudioDirector sound;
    public Transform menuSpot;                // the car stands here in the menu, the game starts here
    public ShopDoors doors;
    public Downfall downfall;
    public WeaponSpec[] guns = new WeaponSpec[0];      // in the order of the shop

    Transform heroStand, stand;               // stand = where the car in the menu or in the showroom stands
    RoadNetwork.Poi showroom;                 // the showroom the player is in, else null
    readonly PlayerDriver driver = new PlayerDriver();
    ICar car;                                 // the player's own car
    float helpless;

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        heroStand = new GameObject("HeroStand").transform;
        stand = menuSpot;
        Arsenal.Load(guns);
        player.SetHero(Settings.Hero);
        player.MakeDriver = () => { driver.Rest(); return driver; };
        player.chaseCamera = chase;
        menus.CarPreview = ShowCar;
        menus.StartPressed = StartGame;
        menus.ToMenuPressed = ToMenu;
        menus.HeroPreview = ShowHero;
        menus.Turned = d => menuCamera.Turn(d);
        hud.PausePressed = menus.ShowPause;
        hud.MapPressed = menus.ShowMap;
        hud.CanEnterCar = () => player.CanEnter;
        hud.TaxiPressed = taxi.Toggle;
        taxi.Show = hud.ShowJob;
        taxi.Changed = hud.TaxiOn;
        menus.DroveOff = _ => { showroom = null; StartGame(); };
        menus.LeftShowroom = LeaveShowroom;
        if (doors) doors.Opened = p => { if (p.type == PoiType.GunShop) menus.ShowGuns(); else EnterShowroom(p); };
        if (downfall) downfall.Before = () => { taxi.End(null); if (Game.Mode == PlayerMode.Driving) Game.PlayerCar.Driver = null; };
        if (home) home.Rested = () => { Health.Restore(); hud.Blink(); Toast.Say("Dam oldingiz. O‘yin saqlandi"); };
        chase.FirstPersonChanged += on => { if (sound) sound.Inside = on; };
        Quality.Changed += ApplyQuality;
        Settings.Changed += ApplySettings;
        Game.PlayerCarChanged += OnPlayerCar;
        ApplyQuality(); ApplySettings();
        ToMenu();
    }

    void OnDestroy()
    {
        Quality.Changed -= ApplyQuality;
        Settings.Changed -= ApplySettings;
        Game.PlayerCarChanged -= OnPlayerCar;
    }

    void ApplyQuality() => cam.GetUniversalAdditionalCameraData().renderPostProcessing = Quality.Now.postFx;

    void ApplySettings()
    {
        driver.sensitivity = Settings.SteerSensitivity;
    }

    /// The hero sits in another car: say which one it is.
    void OnPlayerCar(ICar c)
    {
        ApplySettings();
        if (c == null) return;
        if (!CarPapers.Of(c).mine) Toast.Say(c.Spec.displayName);
    }

    // ------------------------------------------------------------------ menu
    void ShowCar(CarSpec spec, int paint)
    {
        if (car as Object == null || car.Spec != spec)
        {
            RemoveCar();
            Vector3 p = stand.position;
            if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(p, showroom == null ? 9f : 3f);
            car = Instantiate(spec.prefab, p, stand.rotation).GetComponent<ICar>();
            car.transform.name = "PlayerCar " + spec.id;
            car.Teleport(p, stand.rotation);
        }
        var papers = CarPapers.Of(car);
        papers.mine = true;
        string number = MyCars.Plate(spec);
        if (CarLook.Of(car) is CarLook look && look && look.Number != number && !Plates.Taken(number)) look.Set(number);      // taken: the same car also stands in the garage
        if (spec.paints.Length > 0 && car.Rig) car.Rig.SetPaint(spec.paints[Mathf.Clamp(paint, 0, spec.paints.Length - 1)]);
        if (!menus.OnHeroPage) menuCamera.target = car.transform;
        menuCamera.distance = 3.6f + spec.size.z * 0.62f;
        if (Game.Mode == PlayerMode.Menu) Game.ShowMenu(car.transform);
    }

    /// Hero page of the menu: the person stands beside the car. -1 = back to the car.
    void ShowHero(int i)
    {
        if (i < 0) { player.SetHero(Settings.Hero); player.Hide(); menuCamera.target = car?.transform; return; }
        Vector3 at = menuSpot.position + menuSpot.right * -2.6f + menuSpot.forward * 1.2f;
        if (Physics.Raycast(at + Vector3.up * 2f, Vector3.down, out var hit, 5f, 1 << Layers.Ground)) at = hit.point;
        player.SetHero(i);
        player.Pose(at, menuSpot.eulerAngles.y);
        heroStand.SetPositionAndRotation(at, menuSpot.rotation);
        menuCamera.target = heroStand;
        menuCamera.angle = 180f;
    }

    void RemoveCar()
    {
        if (car as Object != null)
        {
            if (CarRegistry.Kept.Contains(car)) car.Driver = null;          // it lives in the garage now
            else Destroy(car.transform.gameObject);
        }
        car = null;
    }

    void ToMenu()
    {
        taxi.End(null);
        player.Hide();
        Radar.Gps.Clear();
        RemoveCar();
        stand = menuSpot; showroom = null;
        Wanted.Set(0); Health.Restore();
        if (home) home.Refresh();
        ShowCar(menus.Current, Settings.PaintOf(menus.Current.id));
        chase.Release();
        menuCamera.enabled = true;
        Game.ShowMenu(car.transform);
        menus.ShowHome();
    }

    // ------------------------------------------------------------------ showroom
    /// The door of the showroom: the car page of the menu, with the car on the showroom's own place.
    public void EnterShowroom(RoadNetwork.Poi p)
    {
        showroom = p;
        if (stand == menuSpot) stand = new GameObject("ShowroomStand").transform;
        stand.SetPositionAndRotation(Spot(p, out float yaw), Quaternion.Euler(0f, yaw, 0f));
        player.Hide();
        car = null;                                    // the car he came with stays outside
        chase.Release();
        menuCamera.enabled = true;
        Game.ShowMenu(stand);
        hud.Blink();
        menus.ShowShowroom();
    }

    /// The free place in front of the showroom: the nearest parking place, else beside the street door.
    static Vector3 Spot(RoadNetwork.Poi p, out float yaw)
    {
        yaw = p.yaw + 90f;
        Vector3 best = p.pos + Quaternion.Euler(0f, p.yaw, 0f) * new Vector3(4.5f, 0f, 3.5f); float d = 30f;
        if (Game.Roads) foreach (var s in Game.Roads.parking)
        {
            float away = Vector3.Distance(s.pos, p.pos);
            if (away < d) { d = away; best = s.pos; yaw = s.yaw; }
        }
        return best;
    }

    void LeaveShowroom()
    {
        var p = showroom; showroom = null;
        RemoveCar();
        menuCamera.enabled = false;
        player.BeginOnFoot(p.pos, p.yaw);
        hud.Blink();
    }

    // ------------------------------------------------------------------ play
    void StartGame()
    {
        menuCamera.enabled = false;
        if (!MyCars.Has(car.Spec)) ShowCar(FirstOwned(), 0);        // looked at a car he does not own yet
        player.BeginInCar(car);
        chase.Follow(car.transform, false);
        Toast.Say(PlayerPrefs.GetInt("been_here", 0) == 0 ? "Toshkentga xush kelibsiz! Garajingizga 3 ta mashina sig‘adi" : "Toshkentga xush kelibsiz!");
        PlayerPrefs.SetInt("been_here", 1);
    }

    CarSpec FirstOwned()
    {
        foreach (var c in catalog.cars) if (c && c.prefab && c.playable && MyCars.Has(c)) return c;
        return catalog.cars[0];
    }

    void Update()
    {
        if (Health.Now < 100f && !Health.Down && Time.time - Health.LastHit > 7f) Health.Heal(TownHelp.Recovers(Health.Now, Time.deltaTime));
        hud.Visible = !menus.Covers && !EndScene.Playing;
        menuCamera.aside = menus.OnCarsPage || menus.OnHeroPage ? 0f : 1.6f;
        menuCamera.lookHeight = menus.OnHeroPage ? 1.02f : 0.62f;
        if (menus.OnHeroPage) menuCamera.distance = 3.4f;
        if (GameInput.PauseDown && !EndScene.Playing) menus.Back();
        if (Game.Mode != PlayerMode.Driving || Game.Paused || Game.PlayerCar == null) { helpless = 0f; return; }

        var c = Game.PlayerCar;
        if (Health.Down || c.Driver == null) { helpless = 0f; return; }          // blown up: Downfall takes over
        bool flipped = c.transform.up.y < 0.35f && c.SpeedKmh < 6f;
        bool fell = Game.Roads && c.transform.position.y < Game.Roads.bounds.min.y - 12f;
        helpless = flipped ? helpless + Time.deltaTime : 0f;
        if (GameInput.ResetDown || fell || helpless > 3.5f) Rescue(c);
    }

    /// Puts the car back on the nearest street, facing along it.
    void Rescue(ICar c)
    {
        helpless = 0f;
        Vector3 p = c.transform.position, heading = c.transform.forward;
        heading.y = 0f; heading = heading.sqrMagnitude > 0.01f ? heading.normalized : Vector3.forward;
        Quaternion r = menuSpot.rotation;
        float s = 0f;
        int lane = Game.Roads ? Game.Roads.NearestLane(p, 400f, out s, heading) : -1;
        if (lane >= 0)
        {
            Game.Roads.lanes[lane].Sample(s, out p, out var dir);
            r = Quaternion.LookRotation(dir);
        }
        else p = menuSpot.position;
        if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(p, 9f);
        c.Teleport(p, r);
        hud.Blink();
    }

    System.DateTime leftAt;

    void OnApplicationPause(bool away)
    {
        // Phones cover a game for a blink while somebody plays: the two finger tool of Infinix, a panel, a dialog. Then the game just
        // goes on. The pause menu only waits for a player who has really been away.
        if (away) { leftAt = System.DateTime.UtcNow; PlayerPrefs.Save(); return; }
        if (leftAt == default) return;
        double seconds = (System.DateTime.UtcNow - leftAt).TotalSeconds;
        leftAt = default;
        Debug.Log($"[AWAY] {seconds:F2} s");
        if (seconds > 2.5 && Game.Mode != PlayerMode.Menu && !Game.Paused && !EndScene.Playing) menus.ShowPause();
    }
}
