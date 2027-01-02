using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Runs the game: start menu in the living city, the cars on the page of the garage and the showroom, driving, walking, pause and rescue.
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
    public StreetRace race;
    public WeaponSpec[] guns = new WeaponSpec[0];      // in the order of the shop

    Transform heroStand, stage, stand;        // stand = where the car of the page stands: menuSpot, or the stage in front of a showroom
    readonly PlayerDriver driver = new PlayerDriver();
    ICar car;                                 // the car on the page
    OwnCar shown;                             // which one of his that is, null = a new one
    HeroPhone phone;
    ICar came; OwnCar cameOwn;                // the car he sat in when he opened the page in the city
    Vector3 backAt; float backYaw;            // where he stands again when he had none
    float helpless;
    RoadNetwork.Poi yard; float walks;        // the thieves' yard while their page is open, and how fast the camera of the pages walks around elsewhere

    void Start()
    {
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        heroStand = new GameObject("HeroStand").transform;
        stand = menuSpot;
        Arsenal.Load(guns);
        player.SetHero(Settings.Hero);
        player.MakeDriver = () => { driver.Rest(); return driver; };
        player.chaseCamera = chase;
        menus.OwnPreview = ShowOwn;
        menus.NewPreview = ShowNew;
        menus.Bought = o => { home.Take(o, car); shown = o; };
        menus.DroveOff = DriveOff;
        menus.LeftCars = LeaveCars;
        menus.StartPressed = StartGame;
        menus.ToMenuPressed = ToMenu;
        menus.HeroPreview = ShowHero;
        menus.Turned = d => menuCamera.Turn(d);
        hud.PausePressed = menus.ShowPause;
        hud.MapPressed = menus.ShowMap;
        hud.CanEnterCar = () => player.CanEnter;
        hud.CarLocked = () => player.Locked;
        hud.TaxiPressed = Work;
        taxi.Show = hud.ShowJob;
        phone = HeroPhone.Create(transform);
        hud.PhonePressed = phone.Toggle; hud.MusicPressed = phone.ShowMusic;
        phone.Changed += () => hud.PhoneOn(phone.Open);
        phone.MapPressed = menus.ShowMap; phone.TaxiPressed = Work; phone.TaxiOn = () => taxi.On;
        phone.Curtain = hud.Curtain; phone.HomeAt = () => home.door ? home.door.position : menuSpot.position;
        phone.PutHero = (at, yaw) => { player.BeginOnFoot(at, yaw); var q = Quaternion.Euler(0f, yaw, 0f); chase.Arrive(at + q * new Vector3(0f, 2.2f, -4f), Quaternion.Euler(12f, yaw, 0f), 0f); };
        if (doors)
        {
            doors.Opened = p => { if (p.type == PoiType.GunShop) menus.ShowGuns(); else if (p.type == PoiType.Garage) EnterGarage(); else if (p.type == PoiType.Repair) menus.ShowWorkshop(Game.PlayerCar); else if (p.type == PoiType.Hangar) menus.ShowHangar(); else if (p.type == PoiType.Race) menus.ShowRace(Races.At(p)); else if (p.type == PoiType.Thieves) EnterThieves(p); else EnterShowroom(p); };
            doors.Pumps = s => menus.ShowPump(s, Game.PlayerCar);
        }
        if (race)
        {
            race.hands = driver; race.Arrived = o => { menus.ShowRaceEnd(o); chase.Present(155f, 4f, 2.6f); };
            menus.RaceStarts = Race; menus.RaceLeft = LeaveRace; menus.NightWanted = Evening;
        }
        walks = menuCamera.speed; menus.ThievesBuy = SellToThieves; menus.ThievesMask = NewNumber; menus.ThievesLeft = LeaveYard;
        if (downfall) downfall.Before = () => { if (race) race.Clear(); if (menus.Covers) menus.Hide(); taxi.End(null); LoseCar(); if (PoliceForce.Instance) PoliceForce.Instance.Quiet(); };
        home.Rested = () => { Health.Restore(); DayClock.Skip(DayClock.Sleep(DayClock.Hour)); hud.Blink(); Toast.Say($"Uxladingiz, soat {DayClock.Text}. O‘yin saqlandi"); };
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

    // ------------------------------------------------------------------ the car on the page
    /// One of his cars. It comes from its place in the garage and goes back there when he looks at another one.
    void ShowOwn(OwnCar o)
    {
        if (o == null) return;
        if (shown != o || !car.Alive()) { ClearStand(); car = home.Bring(o, stand.position, stand.rotation); shown = o; }
        Look();
    }

    /// A new car of the shop.
    void ShowNew(CarSpec spec, Color paint, string number)
    {
        if (shown != null || !car.Alive() || car.Spec != spec)
        {
            ClearStand();
            car = Instantiate(spec.prefab, stand.position, stand.rotation).GetComponent<ICar>();
            car.transform.name = "New " + spec.id;
            car.Teleport(stand.position, stand.rotation);
            CarPapers.Of(car).mine = true;
        }
        if (car.Rig) car.Rig.SetPaint(paint);
        var look = CarLook.Of(car);
        if (look && look.Number != number) look.Set(number);
        Look();
    }

    void Look()
    {
        if (!car.Alive()) return;
        if (!menus.OnHeroPage) menuCamera.target = car.transform;
        menuCamera.distance = 3.6f + car.Spec.size.z * 0.62f; menuCamera.half = car.Spec.size.z * 0.45f;
    }

    void ClearStand()
    {
        if (shown != null) home.SendHome(shown);
        else if (car.Alive()) Destroy(car.transform.gameObject);
        car = null; shown = null;
    }

    // ------------------------------------------------------------------ menu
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

    void ToMenu()
    {
        if (race) race.Clear();
        taxi.End(null);
        LeaveCar();
        Radar.Gps.Clear();
        ClearStand(); came = null; cameOwn = null;
        stand = menuSpot;
        Wanted.Set(0); Health.Restore();
        if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(menuSpot.position, 9f, true);
        home.Refresh(menuSpot.position);
        OpenPage();
        menus.ShowHome();
    }

    /// They caught him or brought him to the hospital: the car stays where it is, one from the street belongs to the city again.
    void LoseCar()
    {
        var c = Game.Mode == PlayerMode.Driving ? Game.PlayerCar : null; if (!c.Alive()) return;
        c.Driver = null; if (home.Own(c) == null && TrafficManager.Instance) TrafficManager.Instance.Adopt(c);
    }

    /// He is out of sight. His own car waits where it stands, one from the street belongs to the city again.
    ICar LeaveCar()
    {
        var c = Game.Mode == PlayerMode.Driving ? Game.PlayerCar : null;
        player.Hide();
        if (c.Alive() && home.Own(c) == null && TrafficManager.Instance) TrafficManager.Instance.Adopt(c);
        return c;
    }

    void OpenPage()
    {
        chase.Release();
        menuCamera.enabled = true;
        Game.ShowMenu(stand);
    }

    // ------------------------------------------------------------------ garage and showroom
    /// The desk in his garage: his cars come to the yard in front of the house, one after the other.
    public void EnterGarage()
    {
        var d = home.desk ? home.desk : menuSpot;
        Enter(menuSpot.position, menuSpot.rotation, 5f, d.position, d.eulerAngles.y);
        menus.ShowGarage(cameOwn);
    }

    /// The door of the showroom: the same page, with new cars on the showroom's own place.
    public void EnterShowroom(RoadNetwork.Poi p)
    {
        Vector3 at = Spot(p, out float yaw);
        Enter(at, Quaternion.Euler(0f, yaw, 0f), 3f, p.pos, p.yaw);
        menus.ShowShowroom();
    }

    void Enter(Vector3 p, Quaternion q, float radius, Vector3 back, float yaw)
    {
        if (race) race.Clear();
        taxi.End(null);
        came = LeaveCar(); cameOwn = home.Own(came); backAt = back; backYaw = yaw;
        if (!stage) stage = new GameObject("Stage").transform;
        stage.SetPositionAndRotation(p, q);
        stand = stage;
        home.Stage(p, radius);
        OpenPage();
        hud.Blink();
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

    /// Out of the page and on with what he did before, in the car he came with if it is still his.
    void LeaveCars()
    {
        ClearStand();
        home.PutBack(null);
        menuCamera.enabled = false;
        var c = cameOwn != null ? home.Of(cameOwn) : came;
        came = null; cameOwn = null;
        if (c.Alive()) Drive(c); else player.BeginOnFoot(backAt, backYaw);
        hud.Blink();
    }

    // ------------------------------------------------------------------ thieves' garage
    /// He stopped in their yard. The camera looks over his car into the open garage.
    void EnterThieves(RoadNetwork.Poi p)
    {
        var c = Game.PlayerCar; var answer = Thieves.Takes(c);
        if (answer != Thieves.Answer.Yes) { Sfx.Play2D("ui_back"); Toast.Say(Thieves.Words(answer)); return; }
        yard = p; driver.hold = true;
        chase.Release();
        menuCamera.target = c.transform; menuCamera.distance = 3.6f + c.Spec.size.z * 0.62f; menuCamera.half = c.Spec.size.z * 0.45f;
        menuCamera.angle = p.yaw + 205f - c.transform.eulerAngles.y; menuCamera.aside = 0f; menuCamera.speed = 0f; menuCamera.enabled = true;
        menus.ShowThieves(c);
    }

    void LeaveYard()
    {
        yard = null; driver.hold = false; menuCamera.speed = walks;
        if (Game.Mode == PlayerMode.Menu) return;
        menuCamera.enabled = false;
        if (Game.PlayerCar.Alive()) { chase.Follow(Game.PlayerCar.transform, false); chase.Behind(); }
    }

    bool StillThere(ICar c) => yard != null && c.Alive() && c == Game.PlayerCar && !Health.Down;

    /// Dark for a moment: they drive it in, and he stands in the yard with the money.
    void SellToThieves(ICar c) => hud.Curtain("poi_thief", "Mashina garajga kirdi", () =>
    {
        if (!StillThere(c)) { LeaveYard(); return; }
        taxi.End(null);
        string name = c.Spec.displayName; float yaw = yard.yaw; Vector3 at = CarDoorway.ExitPlace(c);
        player.Hide(); phone.PutHero(at, yaw); LeaveYard();
        long som = Thieves.Sell(c); if (som <= 0) return;
        Sfx.Play2D("cash"); Toast.Say($"{name} sotildi: +{Wallet.Som(som)}");
    });

    /// Two hours of work on his car. It stands with its nose to the street afterwards.
    void NewNumber(ICar c, Color paint) => hud.Curtain("poi_thief", "Raqam va rang almashtirilmoqda", () =>
    {
        if (!StillThere(c)) { LeaveYard(); return; }
        taxi.End(null);
        var deal = Thieves.Mask(c, paint); bool done = deal == Thieves.Deal.Kept || deal == Thieves.Deal.Done;
        if (done && Alone(c, yard.pos)) c.Teleport(yard.pos, Quaternion.Euler(0f, yard.yaw, 0f));
        LeaveYard(); if (!done) return;
        DayClock.Skip(2f); Sfx.Play2D("wrench");
        Toast.Say("Yangi raqam " + Plates.Pretty(CarPapers.Number(c)) + (deal == Thieves.Deal.Kept ? ". Mashina endi sizniki" : ". Garaj to‘la, mashina ko‘chada qoladi"));
    });

    /// No other car within a car's length of this place.
    static bool Alone(ICar me, Vector3 at)
    {
        foreach (var c in CarRegistry.All) if (c != me && c.Alive() && (c.transform.position - at).sqrMagnitude < 36f) return false;
        return true;
    }

    // ------------------------------------------------------------------ street races
    /// Dark for a moment, and everybody stands at the line.
    void Race(RacePlan p)
    {
        taxi.End(null);
        hud.Curtain("poi_race", p.name, () =>
        {
            if (!race.Begin(p, Curtain.Rolls + Curtain.Light)) { string no = StreetRace.NoStart(p); if (no != null) Toast.Say(no); return; }
            chase.Behind();
        });
    }

    /// The results are read: on through the city in his own hands, or to the line once more.
    void LeaveRace(bool again)
    {
        var p = race.Plan; chase.Behind();
        if (!again) { race.Leave(null); return; }
        hud.Curtain("poi_race", p.name, () => { race.Leave(null); if (race.Begin(p, Curtain.Rolls + Curtain.Light)) return; string no = StreetRace.NoStart(p); if (no != null) Toast.Say(no); });
    }

    /// He waits at the line until they race.
    void Evening()
    {
        hud.Curtain("moon", "Kechani kutyapsiz", () => { DayClock.Skip(Mathf.Repeat(Races.From + 0.25f - DayClock.Hour, 24f)); Toast.Say($"Soat {DayClock.Text}. Poygachilar yig‘ildi"); });
    }

    void Work() { if (StreetRace.Busy) Toast.Say("Avval poygani tugating"); else taxi.Toggle(); }

    // ------------------------------------------------------------------ play
    /// He gets into this car of his on the page and drives away with it.
    void DriveOff(OwnCar o)
    {
        ShowOwn(o);
        var c = car; car = null; shown = null; came = null; cameOwn = null;
        home.PutBack(c);
        menuCamera.enabled = false;
        Drive(c);
        hud.Blink();
    }

    void Drive(ICar c) { player.BeginInCar(c); chase.Follow(c.transform, false); }

    void StartGame()
    {
        DriveOff(MyCars.Now);
        bool first = PlayerPrefs.GetInt("been_here", 0) == 0;
        Toast.Say(first ? $"Toshkentga xush kelibsiz! Garajingizga {MyCars.Places} ta mashina sig‘adi" : "Toshkentga xush kelibsiz!");
        PlayerPrefs.SetInt("been_here", 1);
    }

    void Update()
    {
        if (Health.Now < 100f && !Health.Down && Time.time - Health.LastHit > 7f) Health.Heal(TownHelp.Recovers(Health.Now, Time.deltaTime));
        hud.Visible = !menus.Covers && yard == null && !EndScene.Playing && !Fuelling.Playing && !JetEntry.Playing;
        menuCamera.aside = menus.OnCarsPage || menus.OnHeroPage || yard != null ? 0f : 1.6f;
        menuCamera.lookHeight = menus.OnHeroPage ? 1.02f : 0.62f;
        if (menus.OnHeroPage) { menuCamera.distance = 3.4f; menuCamera.half = 0.3f; }
        if (phone.Open && (menus.Covers || EndScene.Playing || Fuelling.Playing || JetEntry.Playing || Health.Down)) phone.Close(true);
        if (GameInput.PauseDown && !EndScene.Playing) { if (phone.Open) phone.Back(); else menus.Back(); }
        if (Game.Mode != PlayerMode.Driving || Game.Paused || Game.PlayerCar == null) { helpless = 0f; return; }

        var c = Game.PlayerCar;
        if (Health.Down || c.Driver == null) { helpless = 0f; return; }          // blown up: Downfall takes over
        bool flipped = c.transform.up.y < 0.35f && c.SpeedKmh < 6f;
        bool fell = Game.Roads && c.transform.position.y < Game.Roads.bounds.min.y - 12f;
        helpless = flipped ? helpless + Time.deltaTime : 0f;
        if (GameInput.ResetDown && !Autopilot.On || fell || helpless > 3.5f) Rescue(c);
    }

    /// Puts the car back on the nearest street, facing along it.
    void Rescue(ICar c)
    {
        helpless = 0f;
        if (race && race.PutBack()) { hud.Blink(); return; }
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

    System.DateTime leftAt; bool asked;                // when the game was covered; by Android's question about the music files

    void OnApplicationPause(bool away)
    {
        // Phones cover a game for a blink while somebody plays: the two finger tool of Infinix, a panel, a dialog. Then the game just
        // goes on. The pause menu only waits for a player who has really been away.
        if (away) { leftAt = System.DateTime.UtcNow; asked = Songs.State == Songs.Look.Asking; DayClock.Save(); PlayerPrefs.Save(); return; }
        if (leftAt == default) return;
        double seconds = (System.DateTime.UtcNow - leftAt).TotalSeconds;
        leftAt = default;
        Debug.Log($"[AWAY] {seconds:F2} s");
        if (seconds > 2.5 && !(asked && seconds < 60) && Game.Mode != PlayerMode.Menu && !Game.Paused && !EndScene.Playing) menus.ShowPause();
    }
}
