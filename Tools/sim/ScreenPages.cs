// sim.sh ui <folder> <page> [page ...]: builds screens of the game with the real city, cars and money and writes down what stands where.
// Tools/ui/look.py draws it. A page is a name and after slashes how it stands: phone.music/drive/21.5   drive/stars3   cars   map   settings
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.UI;

public static class ScreenPages
{
    static string Data(string path) => File.ReadAllText(Application.dataPath + "/" + path);
    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    /// One screen for a test. Close() afterwards.
    public static void Open(string word) { Debug.lines.Clear(); Play.Enter(); Make(word.Split('/')); if (Play.Broken != null) throw new Exception($"{word}: {Play.Broken}"); }
    public static void Close() { Play.Leave(); Forget(); Screen.width = 2436; Screen.notchLeft = Screen.notchRight = 0; }

    public static int Run(string[] a)
    {
        Directory.CreateDirectory(a[0]); int bad = 0;
        foreach (var word in a.Skip(1))
        {
            Debug.lines.Clear(); Play.Enter();
            try { Make(word.Split('/')); File.WriteAllText($"{a[0]}/{word.Replace('/', '_')}.json", Screens.Write()); if (Play.Broken != null) { bad++; Console.WriteLine($"{word}: {Play.Broken}"); } else Console.WriteLine(word); }
            catch (Exception e) { bad++; Console.WriteLine($"{word}: {e}"); }
            foreach (var l in Debug.lines) if (l.StartsWith("error") || l.StartsWith("exception")) Console.WriteLine("  " + l);
            Play.Leave(); Forget();
        }
        return bad;
    }

    // ---------------------------------------------------------------- the game around the screen
    static UiSkin skin; static RoadNetwork roads, town; static CarCatalog catalog;

    public static UiSkin Skin()
    {
        if (skin is object) return skin;
        skin = ScriptableObject.CreateInstance<UiSkin>();
        skin.atlas = new Texture2D("UI/ui_atlas.png"); skin.rects = new TextAsset(Data("UI/ui_atlas.txt")); skin.logoStacked = new Texture2D("UI/Brand/logo_stacked.png"); skin.jets = new Texture2D("UI/jets.png");
        skin.text = new Font("UI/Fonts/BarlowCondensed-Medium.ttf"); skin.bold = new Font("UI/Fonts/BarlowCondensed-SemiBold.ttf"); skin.title = new Font("UI/Fonts/BarlowCondensed-ExtraBoldItalic.ttf");
        skin.radarMap = new Texture2D("World/radar.png"); skin.radarWorld = new Rect(-1024, -1024, 2048, 2048); skin.credits = Data("UI/credits.txt");
        return skin;
    }

    /// The streets and places of the city, read from the text of its file.
    public static RoadNetwork Roads()
    {
        if (roads is object) return roads;
        roads = ScriptableObject.CreateInstance<RoadNetwork>();
        var lanes = new List<RoadNetwork.Lane>(); var junctions = new List<RoadNetwork.Junction>(); var parking = new List<RoadNetwork.ParkingSpot>(); var pois = new List<RoadNetwork.Poi>(); var points = new List<Vector3>();
        string part = ""; RoadNetwork.Lane lane = null; RoadNetwork.ParkingSpot spot = null; RoadNetwork.Poi poi = null;
        Vector3 V(string l) { var m = Regex.Match(l, @"x: ([^,]+), y: ([^,]+), z: ([^}]+)}"); return new Vector3(F(m.Groups[1].Value), F(m.Groups[2].Value), F(m.Groups[3].Value)); }
        string Word(string l) { string w = l.Substring(l.IndexOf(": ") + 2).Trim(); return w.StartsWith("\"") ? Regex.Unescape(w.Trim('"')) : w.Trim('\''); }
        int[] Ints(string h) => Enumerable.Range(0, h.Length / 8).Select(i => BitConverter.ToInt32(Convert.FromHexString(h.Substring(8 * i, 8)))).ToArray();
        var phases = new List<RoadNetwork.SignalPhase>(); var walk = new List<RoadNetwork.WalkNode>(); var cross = new List<RoadNetwork.Crosswalk>();
        void Phases() { if (junctions.Count > 0) junctions[junctions.Count - 1].phases = phases.ToArray(); phases.Clear(); }
        void Done() { if (lane != null) { lane.points = points.ToArray(); lanes.Add(lane); } lane = null; points.Clear(); if (phases.Count > 0) Phases(); }
        foreach (var raw in File.ReadLines(Application.dataPath + "/Data/City/Roads.asset"))
        {
            string l = raw.TrimEnd();
            if (l.Length > 3 && l[0] == ' ' && l[2] != ' ' && l[2] != '-') { Done(); part = l.Trim().Split(':')[0]; continue; }
            switch (part)
            {
                case "lanes":
                    if (l.StartsWith("  - id:")) { Done(); lane = new RoadNetwork.Lane { id = lanes.Count }; }
                    else if (l.StartsWith("    - {")) points.Add(V(l));
                    else if (l.StartsWith("    width:")) lane.width = F(Word(l)); else if (l.StartsWith("    speedKmh:")) lane.speedKmh = F(Word(l));
                    else if (l.StartsWith("    next:")) { string h = l.Substring(9).Trim(); lane.next = Ints(h); }
                    else if (l.StartsWith("    left:")) lane.left = int.Parse(Word(l)); else if (l.StartsWith("    right:")) lane.right = int.Parse(Word(l)); else if (l.StartsWith("    junction:")) lane.junction = int.Parse(Word(l)); else if (l.StartsWith("    street: ")) lane.street = Word(l);
                    else if (l.StartsWith("    group:")) lane.group = int.Parse(Word(l)); else if (l.StartsWith("    turn:")) lane.turn = (TurnType)int.Parse(Word(l));
                    break;
                case "parking": if (l.StartsWith("  - pos:")) parking.Add(spot = new RoadNetwork.ParkingSpot { pos = V(l) }); else if (l.StartsWith("    yaw:")) spot.yaw = F(Word(l)); break;
                case "junctions":
                    if (l.StartsWith("  - id:")) { Phases(); junctions.Add(new RoadNetwork.Junction { id = junctions.Count }); } else if (l.StartsWith("    center:")) junctions[junctions.Count - 1].center = V(l); else if (l.StartsWith("    radius:")) junctions[junctions.Count - 1].radius = F(Word(l));
                    else if (l.StartsWith("    - green:")) phases.Add(new RoadNetwork.SignalPhase { green = Ints(l.Substring(12).Trim()) }); else if (l.StartsWith("      walk:")) phases[phases.Count - 1].walk = Ints(l.Substring(11).Trim()); else if (l.StartsWith("      seconds:")) phases[phases.Count - 1].seconds = F(Word(l));
                    break;
                case "walk": if (l.StartsWith("  - pos:")) walk.Add(new RoadNetwork.WalkNode { pos = V(l) }); else if (l.StartsWith("    links:")) walk[walk.Count - 1].links = Ints(l.Substring(10).Trim()); else if (l.StartsWith("    width:")) walk[walk.Count - 1].width = F(Word(l)); break;
                case "crosswalks":
                    if (l.StartsWith("  - a:")) cross.Add(new RoadNetwork.Crosswalk { a = int.Parse(Word(l)) }); else if (l.StartsWith("    b:")) cross[cross.Count - 1].b = int.Parse(Word(l));
                    else if (l.StartsWith("    junction:")) cross[cross.Count - 1].junction = int.Parse(Word(l)); else if (l.StartsWith("    walkGroup:")) cross[cross.Count - 1].walkGroup = int.Parse(Word(l)); break;
                case "pois":
                    if (l.StartsWith("  - name:")) pois.Add(poi = new RoadNetwork.Poi { name = Word(l) }); else if (l.StartsWith("    type:")) poi.type = (PoiType)int.Parse(Word(l));
                    else if (l.StartsWith("    pos:")) poi.pos = V(l); else if (l.StartsWith("    yaw:")) poi.yaw = F(Word(l)); break;
            }
        }
        Done(); roads.lanes = lanes.ToArray(); roads.junctions = junctions.ToArray(); roads.walk = walk.ToArray(); roads.crosswalks = cross.ToArray(); roads.parking = parking.ToArray(); roads.pois = pois.ToArray();
        foreach (var l in roads.lanes) l.Prepare();
        if (!pois.Any(p => p.type == PoiType.Race)) roads.pois = pois.Concat(Races.Places(roads)).ToArray();       // CityPlaces does that when the scene is built
        return roads;
    }

    /// The same with everything that is only added when the scene is built: gun shops, showrooms, stations, races, his hangar.
    static RoadNetwork Town()
    {
        if (town is object) return town;
        town = UnityEngine.Object.Instantiate(Roads()); CityPlaces.Prepare(town);
        if (!town.pois.Any(p => p.type == PoiType.Hangar)) town.pois = town.pois.Append(new RoadNetwork.Poi { name = Garages.Hangar.name, type = PoiType.Hangar, pos = new Vector3(-1100f, 0f, 450f), yaw = 90f }).ToArray();
        return town;
    }

    /// The cars of the shop with the names and prices that are written in GameBuilder.cs.
    static CarCatalog Cars()
    {
        string text = Data("Editor/Game/GameBuilder.cs"); catalog = ScriptableObject.CreateInstance<CarCatalog>(); var all = new List<CarSpec>();
        foreach (Match id in Regex.Matches(Regex.Match(text, "Order = {([^}]*)}").Groups[1].Value, "\"(\\w+)\""))
        {
            var s = (CarSpec)Assets.Load($"Assets/Data/Cars/{id.Groups[1].Value}.asset", typeof(CarSpec)); if (!s) continue;
            s.id = id.Groups[1].Value; var n = Regex.Match(text, "\\[\"" + s.id + "\"\\] = \\(\"([^\"]*)\", \"([^\"]*)\", (\\d+)\\)");
            if (n.Success) { s.displayName = n.Groups[1].Value; s.brand = n.Groups[2].Value; s.price = int.Parse(n.Groups[3].Value) * 1000; }
            s.playable = true; if (!s.prefab) s.prefab = (GameObject)Assets.Load($"Assets/Prefabs/Cars/{s.id}.prefab", typeof(GameObject)); all.Add(s);
        }
        catalog.cars = all.ToArray(); return catalog;
    }

    static void Forget()
    {
        PlayerPrefs.DeleteAll(); MyCars.Forget(); Ledger.Forget(); Songs.Reset(); PhoneOrders.Reset(); HotPlates.Forget(); Thieves.Forget(); Autopilot.End(); Squad.Cars.Clear(); Wanted.Set(0); Health.Restore(); Radar.Gps.Clear(); CarRegistry.Kept.Clear(); Game.ShowMenu(null); Toast.Show = null; Ui.Skin = null;
    }

    public static void Frames(int n) { for (int i = 0; i < n; i++) Play.Frame(); }

    /// A phone that gives no songs: it was not allowed, there are none, it still looks or it still asks. The word stands last in the name of the page.
    class NoMusic : IMusicBox
    {
        public string kind; public bool Allowed => kind == "empty" || kind == "reading"; public void Ask(Action<bool> answer) { if (kind == "refused") answer(false); } public void Read() { }
        public List<Song> Found => kind == "empty" ? new List<Song>() : null; public void Play(Song s) { } public void Pause() { } public void Resume() { } public void Stop() { } public MusicState State => MusicState.None; public float Position => 0f; public void Sound(float a, float b, float c) { } public void Settings() { }
    }

    /// Listens to the music in his car or from his pocket (MusicPlayer without its sound).
    class Ears : MonoBehaviour { void Update() => Songs.Tick(Game.Mode == PlayerMode.Driving ? Songs.Ear.Car : Game.Mode == PlayerMode.OnFoot ? Songs.Ear.Pocket : Songs.Ear.Nobody, 1f, 0f); }

    // ---------------------------------------------------------------- one screen
    static void Make(string[] w)
    {
        Forget(); PlayerPrefs.SetInt("tip_phone", 1); PlayerPrefs.SetInt("tip_view", 1);
        bool Is(string s) => w.Skip(1).Contains(s);
        Screen.width = Is("narrow") ? 1920 : w.Skip(1).Where(x => x.StartsWith("wide_")).Select(x => int.Parse(x.Substring(5))).DefaultIfEmpty(2436).First();
        Screen.notchLeft = Is("notch") ? 98 : 0; Screen.notchRight = Is("notchright") ? 98 : 0;               // the user's phone keeps 98 points free beside its camera
        Ui.Skin = Skin(); var net = Town(); DayClock.Load(); DayClock.Set(w.Skip(1).Where(x => float.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out _)).Select(F).DefaultIfEmpty(17.5f).First());
        Settings.Steer = Is("wheel") ? SteerMode.Wheel : Is("tilt") ? SteerMode.Tilt : SteerMode.Buttons;
        var shop = Cars(); MyCars.Load(shop); Wallet.Pay(Wallet.Money, "-"); Wallet.Add(Is("poor") ? 60000 : 486350000, "Sovg‘a");
        new GameObject("Roads").AddComponent<GameRoot>().roads = net; Game.Roads = net;

        // where he is: in his car on a street, or on his feet on a pavement
        Vector3 at = new Vector3(-690f, 0f, 250f); foreach (var x in w) { var m = Regex.Match(x, @"^at_(-?\d+)_(-?\d+)$"); if (m.Success) at = new Vector3(F(m.Groups[1].Value), 0f, F(m.Groups[2].Value)); } var lane = net.lanes[net.NearestLane(at, 200f, out float s0)]; lane.Sample(s0, out at, out var dir);
        string which = w.Skip(1).Where(x => x.StartsWith("in_")).Select(x => x.Substring(3)).FirstOrDefault() ?? "cobalt";
        var car = CarFactory.Build(shop.Find(which)); car.transform.name = which; car.Teleport(at, Quaternion.LookRotation(dir)); CarPapers.Of(car).mine = true; CarLook.Of(car).Set("01A777AA");
        var ground = new GameObject("Ground") { layer = 6 }; var box = ground.AddComponent<BoxCollider>(); box.size = new Vector3(4000f, 2f, 4000f); ground.transform.position = new Vector3(0f, at.y - 1f, 0f);
        var cam = new GameObject("Camera").AddComponent<Camera>(); Camera.main = cam; var chase = cam.gameObject.AddComponent<ChaseCamera>();
        var hero = new GameObject("Hero").transform; hero.position = at + Quaternion.LookRotation(dir) * new Vector3(6f, 0f, 2f); hero.rotation = Quaternion.LookRotation(dir);

        // his house with its three places
        var house = new GameObject("House"); house.SetActive(false); var garage = house.AddComponent<HomeGarage>(); for (int i = 0; i < 3; i++) { garage.spots[i] = new GameObject("Spot").transform; garage.spots[i].position = new Vector3(-725.8f + 3.75f * i, at.y, 347.9f); } house.SetActive(true);
        if (Is("rich")) foreach (var id in new[] { "spark", "tesla", "zeekr" }) MyCars.Buy(shop.Find(id), new Color(0.75f, 0.1f, 0.1f), Plates.New(), out _);
        

        // what he did before, so that the bank has something to tell
        DayClock.Advance(0f); Wallet.Pay(174150, "Yoqilg‘i: AI-92, 13,5 l"); Wallet.Add(912000, "Taksi: Chorsu bozori"); Wallet.Pay(2500000, "Jarima"); Wallet.Add(40250000, "Mashina sotildi: Chumoli"); Wallet.Pay(100000, "Mashina keltirildi: Legenda 2"); Wallet.Pay(1500000, "Shifoxona");
        foreach (var x in w.Skip(1)) if (x.StartsWith("stars")) Wanted.Set(int.Parse(x.Substring(5)));

        var ui = new GameObject("UI"); ui.SetActive(false); var hud = ui.AddComponent<Hud>(); hud.chaseCamera = chase; var menus = ui.AddComponent<Menus>(); menus.catalog = shop; ui.SetActive(true);
        var phone = HeroPhone.Create(ui.transform); phone.Changed += () => hud.PhoneOn(phone.Open); phone.HomeAt = () => new Vector3(-715.8f, 0f, 352.9f); phone.TaxiOn = () => Is("work"); hud.CanEnterCar = () => Is("door") || Is("locked"); hud.CarLocked = () => Is("locked");
        Songs.Box = Is("refused") || Is("empty") || Is("reading") || Is("asking") ? new NoMusic { kind = w.Last() } : (IMusicBox)new PretendMusic();
        bool walks = Is("walk");
        ui.AddComponent<Ears>();
        if (w[0] == "home" || w[0] == "cars" || w[0] == "shop" || w[0] == "hero") Game.ShowMenu(car.transform);
        else if (walks) Game.Walk(hero); else { car.Driver = new PlayerDriver(); car.Ignition = true; Game.Drive(car); }
        Frames(3);
        if (Is("parts")) { car.Rig.pieces = new[] { CarPart.Hood, CarPart.Boot, CarPart.DoorR }.Select(x => new CarPiece { part = x }).ToArray(); car.Rig.door = new GameObject("Door").transform; car.Rig.door.SetParent(car.transform, false); if (walks) hero.position = car.transform.TransformPoint(new Vector3(-1.5f, 0f, 1f)); Frames(30); }
        if (Is("eyes")) { chase.remember = false; chase.SetView(CameraView.Driver); chase.Follow(car.transform, false); Frames(40); if (!chase.FirstPerson) throw new Exception("not in the driver's view"); }
        if (Is("propane")) CarFuel.Of(car).sheet.kit = (int)Fuel.Propane; if (Is("methane")) CarFuel.Of(car).sheet.kit = (int)Fuel.Methane;
        if (Is("battery") || Is("generator")) { var tank = CarFuel.Of(car).sheet; tank.petrol = 12f; tank.power = car.Spec.battery * 0.86f; if (Is("generator")) CarFuel.Of(car).Toggle(); Frames(10); }
        if (Is("hurt")) CarDamage.Of(car)?.Damage(40f); if (Is("dry")) { var tank = CarFuel.Of(car).sheet; tank.petrol = 99f; tank.gas = 99f; tank.power = 99f; Frames(30); }
        if (Is("struggle")) { Scuffle.Begin(w, walks ? "Politsiyachi ushladi: tez-tez bosing" : "Mashinadan tortyapti: tez-tez bosing").Clings(1f, 0.1f); Scuffle.Step(w, 0.01f); Frames(5); }
        if (Is("loot")) { Loot.Near = true; Frames(5); }
        if (Is("song")) { Songs.Open(); Frames(2); Songs.Pick(2); Frames(200); }

        string page = w[0]; object o = page.StartsWith("phone") ? (object)phone : menus;
        void Call(string name, params object[] v) => o.GetType().GetMethod(name, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic, null, v.Select(x => x.GetType()).ToArray(), null).Invoke(o, v);
        switch (page)
        {
            case "drive": case "walk": if (Is("racing")) Racing(w, Is, car, ground.transform, shop); break;
            case "race": Racers(shop, null); if (Is("best")) { RaceBook.Note("chilonzor", 2, 251.3f); RaceBook.Note("halqa", 1, 262.4f); } menus.ShowRace(w.Select(Races.Of).FirstOrDefault(x => x != null) ?? Races.All[1]); break;
            case "raceend": Racers(shop, null); menus.ShowRaceEnd(Result(w, shop)); break;
            case "jet": Fly(w.Skip(1).FirstOrDefault(x => System.IO.File.Exists(Application.dataPath + $"/Planes/Models/{x}.json")) ?? "f35", Is, hud, chase, hero); break;
            case "phone": phone.Toggle(); break;
            case "home": menus.ShowHome(); break;
            case "thieves": Caught(Is, car, shop, garage); menus.ShowThieves(car); break;
            case "cars": Call("GoCars"); break; case "shop": Call("GoShop"); break; case "settings": Call("GoSettings"); break; case "hero": Call("GoHero"); break;
            case "pause": menus.ShowPause(); break; case "map": menus.ShowMap(); foreach (var x in w.Skip(1)) if (x.StartsWith("pick_")) menus.PickOnMap(Enum.Parse<TownPlaces.Kind>(x.Substring(5))); break;
            default: if (page.StartsWith("phone.")) phone.Page(page.Substring(6)); else throw new Exception("no page " + page); break;
        }
        if (page.StartsWith("race") || page == "thieves") hud.Visible = false;                          // GameFlow does that behind every page
        Frames(40);
        if (Is("end")) { foreach (var l in UnityEngine.Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) l.verticalNormalizedPosition = 0f; Frames(3); }
        if (Is("parts") && !Is("shut")) { typeof(PartsPanel).GetMethod("Toggle", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(UnityEngine.Object.FindAnyObjectByType<PartsPanel>(), null); Frames(3); }
        foreach (var x in w) if (x.StartsWith("open_") || x.StartsWith("bent_") || x.StartsWith("gone_")) { var p = Enum.Parse<CarPart>(x.Substring(5)); if (x[0] == 'o') CarDoors.Set(car, p, true); else CarDamage.Of(car).Pieces.Break(p, x[0] == 'b' ? PieceState.Hanging : PieceState.Off); for (int i = 0; i < 40; i++) { CarDamage.Of(car).Pieces.Step(0.033f); Frames(1); } }
        if (Is("saw") || Is("calls")) { var eye = Camera.main.transform; var he = eye.position + eye.forward * 15f + eye.right * 2.2f - eye.up * 0.6f; for (int i = 0; i < 60; i++) { Witness.Show(Is("calls"), 0.62f, he); Frames(1); } }
        foreach (var x in w) if (x.StartsWith("say_")) { foreach (var l in Speech.Lines) if (l.id == x) { Sfx.Play(l.id, Game.Focus.position); ((Action<Speech.Line, Vector3>)typeof(Speech).GetField("Said", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null))?.Invoke(l, Game.Focus.position); } Frames(12); }
        if (Is("hot") || Is("reads")) { HotPlates.Here = CarLook.Of(car).Number; HotPlates.Look = Is("reads") ? 0.62f : 0f; Frames(30); }
        if (Is("police")) { var me = Game.Focus; foreach (float away in new[] { 45f, -120f, 330f }) { var t = new GameObject("Police car").transform; t.position = me.position + me.forward * away + me.right * 20f; Squad.Cars.Add(t); } Frames(10); }
        if (Is("wires") || Is("system")) { Work.Show("bolt", Is("wires") ? "Simlarni ulayapti" : "Tizimga ulanyapti", 0.62f); Frames(30); }
        var trap = w.FirstOrDefault(x => x.StartsWith("trap_"));                                             // the stolen car drives him to the police
        if (trap != null)
        {
            var station = new Vector3(201.3f, -0.8f, 360.9f); int metres = int.TryParse(trap.Substring(5), out int n) ? n : 420; Autopilot.Drive(station, metres * 1.6f); Frames(4); Autopilot.Drive(station, metres); Frames(60);
            if (trap == "trap_stands") Autopilot.Stand(); if (trap == "trap_there") Autopilot.Arrive(); if (Is("kicks")) Work.Show("kick", "Eshikni tepyapti", 0.45f); Frames(40);
        }
        if (Is("gps")) { Radar.Gps.SetTarget(new Vector3(-120f, 0f, 420f)); Frames(20); }
        if (Is("radio")) { ((TapButton)typeof(RadioStrip).GetField("note", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(UnityEngine.Object.FindAnyObjectByType<RadioStrip>())).Tapped(); Frames(30); }
        // what the driver has switched on
        if (Is("left")) GameInput.Touch.signalLeft = true; if (Is("right")) GameInput.Touch.signalRight = true; if (Is("hazard")) GameInput.Touch.hazard = true;
        if (Is("parked")) { Hand(true, 6); Hand(false, 30); } if (Is("fights")) { Hand(true, 6); Hand(false, 30); GameInput.Scripted = () => GameInput.Touch.throttle = 0.8f; Frames(60); GameInput.Scripted = null; }
        if (Is("left") || Is("right") || Is("hazard")) for (int i = 0; i < 60 && !(i > 2 && car.Signal.Bright); i++) Frames(1);
        if (Is("job")) { hud.ShowJob("Mijoz kutmoqda", "Chorsu bozori, 340 m"); Frames(5); }
    }

    /// At the thieves' garage: thieves[/hot][/his][/full][/gone][/poor][/hurt][/in_<car>]
    static void Caught(Func<string, bool> Is, CarController car, CarCatalog shop, HomeGarage garage)
    {
        var p = CarPapers.Of(car); p.mine = false; p.taken = true; car.spec = shop.Find(car.transform.name); car.Rig.SetPaint(car.spec.paints[car.spec.paints.Length - 2]);
        if (Is("his")) { var o = MyCars.Keep(car.spec.id, CarPapers.Number(car), car.Rig.Paint, null, -1); garage.Take(o, car); }
        if (Is("full")) for (int i = 0; i < 2; i++) MyCars.Keep("spark", Plates.New(), Color.white, null, -1);
        if (Is("gone")) for (int i = 0; i < Thieves.Most; i++) Thieves.Took();
        if (Is("hot")) HotPlates.Told(CarPapers.Number(car));
    }

    /// The thumb on the parking brake. PedalControl writes that every picture, so this comes after it.
    static void Hand(bool on, int frames) { for (int i = 0; i < frames; i++) { GameInput.Scripted = () => GameInput.Touch.handbrake = on; Frames(1); } GameInput.Scripted = null; }

    // ---------------------------------------------------------------- a street race
    static StreetRace Racers(CarCatalog shop, PlayerDriver hands) { var r = new GameObject("StreetRace").AddComponent<StreetRace>(); r.catalog = shop; r.hands = hands ?? new PlayerDriver(); return r; }

    /// The driving screen in a race: racing/<race>/count, race, lost, wrong or over.
    static void Racing(string[] w, Func<string, bool> Is, CarController car, Transform ground, CarCatalog shop)
    {
        var hands = new PlayerDriver(); car.Driver = hands; var race = Racers(shop, hands); var plan = w.Select(Races.Of).FirstOrDefault(x => x != null) ?? Races.All[0]; var c = race.Course(plan);
        void At(float m) { ground.position = new Vector3(0f, c.Point(m).y - 1f, 0f); } At(RaceRun.Line); DayClock.Set(22.4f);
        if (!race.Begin(plan)) throw new Exception("the race does not begin: " + StreetRace.NoStart(plan));
        for (int i = 0; i < 400 && race.Now != StreetRace.Stage.Race && !(Is("count") && race.Left < 1.75f && race.Now == StreetRace.Stage.Count); i++) Frames(1);
        if (Is("count")) return;
        Frames(70); float way = race.Run.Finish * 0.4f, at = way; At(at);
        for (int i = 0; i < race.field.Count; i++) { race.field[i].driver.Move(way + 55f - 31f * i); race.field[i].car.Teleport(c.Point(way + 55f - 31f * i), Quaternion.LookRotation(c.way[c.Near(way)])); }
        car.Teleport(c.Point(at), Quaternion.LookRotation(Is("wrong") ? -c.way[c.Near(at)] : c.way[c.Near(at)])); race.Run.Me.metres = at; Frames(20);
        if (Is("wrong")) for (int i = 0; i < 60; i++) { car.Body.linearVelocity = -c.way[c.Near(at)] * 14f; Frames(1); }
        if (Is("lost")) { car.Teleport(c.Point(at) + Vector3.Cross(Vector3.up, c.way[c.Near(at)]) * 70f, car.transform.rotation); Frames(150); }
        if (Is("over")) { race.Run.Me.metres = race.Run.Finish - 1f; At(race.Run.Finish); car.Teleport(c.Point(race.Run.Finish - 1f), Quaternion.LookRotation(c.way[c.Near(race.Run.Finish)])); for (int i = 0; i < 80 && race.Now != StreetRace.Stage.Over; i++) { car.Body.linearVelocity = c.way[c.Near(race.Run.Finish)] * 20f; Frames(1); } }
    }

    static StreetRace.Outcome Result(string[] w, CarCatalog shop)
    {
        int place = w.Skip(1).Select(x => int.TryParse(x, out int n) && n < 7 ? n : 0).DefaultIfEmpty(0).Max(); if (place == 0) place = 2; var plan = w.Select(Races.Of).FirstOrDefault(x => x != null) ?? Races.All[1];
        string[] names = { "Jasur", "Bekzod", "Dilshod", "Kamron" }, cars = { "To‘lqin Gibrid", "Safar", "Lochin", "Legenda 3" }; var rows = new StreetRace.Row[5]; int k = 0;
        for (int i = 0; i < 5; i++) { bool me = i == place - 1; rows[i] = new StreetRace.Row { place = i + 1, me = me, name = me ? "Siz" : names[k], car = me ? "Sardor" : cars[k++], time = i == 4 && !me ? -1f : 131.2f + 3.7f * i }; }
        return new StreetRace.Outcome { plan = plan, place = place, time = 131.2f + 3.7f * (place - 1), won = RaceRun.Prize(plan, place), record = w.Contains("record"), rows = rows };
    }

    // ---------------------------------------------------------------- a plane
    /// The flying screen of this plane, seen from behind it. air = high over the city, auto = on its way to the runway by itself, late = nearly there, rolls = just landed.
    /// The F-35 on its jets: turns = the doors are opening, ready = before it lifts, lifts = going up, stands = in the air, sinks = coming down by itself, leaves = flying away.
    static void Fly(string id, Func<string, bool> Is, Hud hud, ChaseCamera chase, Transform hero)
    {
        Vector3 a = new Vector3(-350f, 0f, -1320f), b = new Vector3(750f, 0f, -1320f); a.y = b.y = hero.position.y;
        var strip = new GameObject("Runway").AddComponent<Runway>(); strip.title = "Aeroport"; strip.a = a; strip.b = b;
        var jet = UnityEngine.Object.Instantiate((GameObject)Assets.Load($"Assets/Planes/Prefabs/{id}.prefab", typeof(GameObject)), a + Vector3.up * PlaneInfo.Read(id).stand, Quaternion.Euler(0f, 90f, 0f)).GetComponent<Jet>(); jet.gameObject.SetActive(true);
        var g = new GameObject("Pilot"); g.SetActive(false); var p = g.AddComponent<JetPilot>(); p.hud = hud; p.chase = chase; p.cam = Camera.main; p.player = hero.gameObject.AddComponent<PlayerOnFoot>(); g.SetActive(true); p.player.BeginOnFoot(a + new Vector3(0f, 0f, 20f), 180f); Frames(3);
        p.Board(jet); Frames(10);
        if (Is("turns") || Is("ready") || Is("lifts") || Is("stands") || Is("sinks") || Is("leaves"))
        {
            p.Vertical(); if (Is("turns")) { Frames(12); return; } Frames(100); if (Is("ready")) return;
            var lever = UnityEngine.Object.FindAnyObjectByType<JetThrottle>(); lever.Value = 0.86f; Frames(Is("lifts") ? 60 : 130); if (Is("lifts")) return;
            lever.Value = 0.5f; Frames(60); if (Is("sinks")) { p.Land(); Frames(30); } if (Is("leaves")) { p.Vertical(); Frames(40); } return;
        }
        if (!Is("air") && !Is("auto") && !Is("late") && !Is("rolls")) return;
        var f = jet.Flight; f.Place(new Vector3(900f, a.y + 260f, 500f), 250f); f.grounded = false; f.velocity = f.Forward * f.numbers.cruise * 0.9f; UnityEngine.Object.FindAnyObjectByType<JetHud>().Throttle = 0.7f; Frames(200);
        if (Is("air")) return;
        p.Land(); for (int i = 0; i < 12000 && p.Auto != null && !(Is("auto") && i > 250) && !(Is("late") && p.Auto.Left < 900f && p.Auto.Wheels) && !(Is("rolls") && p.Auto.Now == Landing.Phase.Roll); i++) Frames(1);
    }
}
