#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// Plays a scene without a window, presses buttons on a timeline and saves pictures (editor only, never in builds):
///   Tools/unity.ps1 -Method PlayCaptureMenu.Run -NoQuit -Extra '-capture','C:\...\play.json'
/// play.json: { "scene":"Assets/Scenes/City.unity", "out":"C:/.../shots", "width":1600, "height":720, "ui":true, "seconds":12, "step":0.0333,
///   "keys":[ { "t":0, "throttle":1 }, { "t":4, "throttle":1, "steer":-1 }, { "t":9, "press":"enterExit" } ],
///   "shots":[1,3,5] }
/// "wav":true also records the sound into play.wav.
/// Each key sets all held inputs until the next key. "press" is one of enterExit jump camera lights reset pause
///   in_<car id> (sits in a new car of this kind) watch watchin unwatch (a still camera at the driver's door) engine
///   guns (all of them) money gunshop hide stars0..stars5 unseen hurt die caught
///   jet_<id> (on foot beside this plane) runway approach fly_x_y_z_yaw_km/h side_x_y_z_x_y_z (a camera that flies along beside his plane or his car)
///   near far driver bonnet (view in the car) eyes shoulder (view on foot) reload weapon
///   probe (how long does each part of the picture take on this computer)
///   racestart_<race id> (his car at the place where it starts) race_<race id> (begins at once) raceauto (a racing driver takes his wheel) racequiet (nobody calls the police) raceleave
///   taken_<car id> (not his) locked_<car id> steal_Calls|Chases|Fights hot patrol meetpolice foot_x_z_yaw eyecaller bind_police|other|him|car (what side_ counts from) until_<what> (the film waits)
///   start (leave the menu) home cars shop othertab mend sell yes lots buylot closesheet garage desk bay_Repair bay_CarPark dent hero settings map menu taxi aziza bolta auto (test driver follows the street) hands (the same with the buttons of the player) road (onto the nearest lane) manual.
/// "tap":true presses the button for the door again and again.
/// "look":[right,up] turns the view by degrees, like a swipe.
/// "to":[x,z,yaw] puts the player's car there first. "gear":2 moves the gear lever.
/// Also logs [PLAY] lines: time, mode, position, speed, gear, rpm.
[DefaultExecutionOrder(1000)]
public class PlayCapture : MonoBehaviour
{
    [Serializable] public class Key { public float t; public float throttle, brake, steer; public bool analog, handbrake, horn, run; public float moveX, moveY; public string press = ""; public float[] to; public int gear = -9; public float clutch; public bool aim, fire, tap; public float[] look; }
    [Serializable] public class Job { public string scene = ""; public string @out = "Shots"; public int width = 1600, height = 720; public bool ui = true, wav = false, real = false; public float hole = 98f / 2436f; public string car = ""; public float seconds = 10f; public float step = 1f / 30f; public Key[] keys = new Key[0]; public float[] shots = new float[0]; }

    Job job;
    float t, nextLog;
    int nextKey, nextShot;
    Key now = new Key();
    List<float> sound;
    Action render;
    DevAutopilot auto, hands;
    readonly SortedDictionary<string, float> loud = new SortedDictionary<string, float>();      // loudest moment of every sound since the last line
    Menus menu;
    Menus Menu => menu ? menu : menu = FindAnyObjectByType<Menus>();
    int busy, seesAll = -1;                  // pictures being taken, what the camera shows normally
    ChaseCamera eyeCamera;
    ChaseCamera Eye => eyeCamera ? eyeCamera : eyeCamera = FindAnyObjectByType<ChaseCamera>();

    public static string JobFile()
    {
        var a = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(a, "-capture");
        return i >= 0 && i + 1 < a.Length ? a[i + 1] : null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Boot()
    {
        string f = JobFile();
        if (f == null || !Application.isBatchMode) return;
        var c = new GameObject("PlayCapture").AddComponent<PlayCapture>();
        DontDestroyOnLoad(c.gameObject);
        c.job = new Job(); JsonUtility.FromJsonOverwrite(File.ReadAllText(f), c.job);
        Ui.Hole = c.job.hole;                                                     // the screen of the user's phone, with its camera hole
        Directory.CreateDirectory(c.job.@out);
        if (c.job.car != "") MyCars.Wish = c.job.car;
        Time.captureDeltaTime = c.job.step; EndScene.FilmStep = c.job.step;
        GameInput.Scripted = c.Feed;
        if (c.job.wav) { AudioRenderer.Start(); c.sound = new List<float>(48000 * 2 * (int)(c.job.seconds + 1f)); }
    }

    /// Sound for exactly one captured frame.
    void Listen()
    {
        int n = AudioRenderer.GetSampleCountForCaptureFrame() * (AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
        if (n <= 0) return;
        using (var b = new NativeArray<float>(n, Allocator.Temp)) if (AudioRenderer.Render(b)) for (int i = 0; i < n; i++) sound.Add(b[i]);
    }

    void SaveWav()
    {
        AudioRenderer.Stop();
        int rate = AudioSettings.outputSampleRate; short ch = (short)(AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2);
        using (var w = new BinaryWriter(File.Create(Path.Combine(job.@out, "play.wav"))))
        {
            int bytes = sound.Count * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt "));
            w.Write(16); w.Write((short)1); w.Write(ch); w.Write(rate); w.Write(rate * ch * 2); w.Write((short)(ch * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float f in sound) w.Write((short)(Mathf.Clamp(f, -1f, 1f) * 32767f));
        }
    }

    void Feed()
    {
        while (nextKey < job.keys.Length && job.keys[nextKey].t <= t)
        {
            now = job.keys[nextKey++];
            switch (now.press)
            {
                case "enterExit": GameInput.Touch.enterExit = true; break;
                case "jump": GameInput.Touch.jump = true; break;
                case "camera": GameInput.Touch.camera = true; break;
                case "lights": GameInput.Touch.lights = true; break;
                case "engine": GameInput.Touch.engine = true; break;
                case "reset": GameInput.Touch.reset = true; break;
                case "pause": GameInput.Touch.pause = true; break;
                case "signalLeft": GameInput.Touch.signalLeft = true; break;
                case "signalRight": GameInput.Touch.signalRight = true; break;
                case "hazard": GameInput.Touch.hazard = true; break;
                case "start": Menu.Hide(); Menu.StartPressed?.Invoke(); break;
                case "cars": Menu.SendMessage("GoCars"); break;
                case "shop": Menu.SendMessage("GoShop"); break;
                case "othertab": Menu.SendMessage("GoTab"); break;               // the other half of the page with the cars
                case "mend": Menu.SendMessage("MendCar"); break;
                case "sell": Menu.SendMessage("AskToSell"); break;
                case "yes": Menu.SendMessage("GoYes"); break;
                case "lots": Menu.SendMessage("OpenLots"); break;
                case "buylot": Menu.SendMessage("GoLot"); break;
                case "closesheet": Menu.SendMessage("CloseSheets"); break;
                case "garage": FindAnyObjectByType<GameFlow>().EnterGarage(); break;
                case "desk": PlayerOnFoot.Instance.BeginOnFoot(HomeGarage.Instance.desk.position, HomeGarage.Instance.desk.eulerAngles.y + 180f); break;
                case "settings": Menu.SendMessage("GoSettings"); break;
                case "hero": Menu.SendMessage("GoHero"); break;
                case "home": Menu.SendMessage("GoHome"); break;
                case "map": Menu.ShowMap(); break;
                case string s when s.StartsWith("mapkind_"): Menu.PickOnMap(System.Enum.Parse<TownPlaces.Kind>(s.Substring(8))); break;      // a tap on a kind in the list of the map
                case "menu": Menu.Hide(); Menu.ToMenuPressed?.Invoke(); break;
                case "aziza": Settings.Hero = 1; break;
                case "bolta": Settings.Hero = 0; break;
                case "taxi": FindAnyObjectByType<TaxiJob>().Toggle(); break;
                // ---- the phone of the hero and the radio
                case "pocket": FindAnyObjectByType<HeroPhone>().Close(false); break;
                case "radio": FindAnyObjectByType<RadioStrip>().SendMessage("Press"); break;
                case string s when s.StartsWith("phone."): FindAnyObjectByType<HeroPhone>().Page(s.Substring(6)); break;
                case string s when s.StartsWith("row"): FindAnyObjectByType<PhoneList>()?.Tapped(int.Parse(s.Substring(3))); break;          // a line of the list that is shown there
                case string s when s.StartsWith("press_"):       // any button, by the first words on it
                    foreach (var b in FindObjectsByType<TapButton>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (b.label && b.label.text.StartsWith(s.Substring(6))) { b.Tapped?.Invoke(); Debug.Log("[PLAY] pressed " + b.label.text); break; }
                    break;
                case string s when s.StartsWith("own_"):         // a second car
                    foreach (var oc in Menu.catalog.cars) if (oc && oc.id == s.Substring(4)) { MyCars.Buy(oc, oc.paints[0], null, out _); HomeGarage.Instance.Refresh(Game.Focus.position); }
                    break;
                case "near": case "far": case "driver": case "bonnet":
                    Eye.SetView(now.press == "near" ? CameraView.Near : now.press == "far" ? CameraView.Far : now.press == "driver" ? CameraView.Driver : CameraView.Bonnet); break;
                case "eyes": Eye.SetWalkView(true); break;
                case "shoulder": Eye.SetWalkView(false); break;
                case "guns": foreach (var w in Arsenal.All) { Arsenal.Give(w); Arsenal.AddAmmo(w, 200); } break;
                case "money": Wallet.Add(5000000, "Sinov"); break;
                case "rich": Wallet.Add(40000000000, "Sinov"); break;
                case "gunshop": Menu.ShowGuns(); break;
                case "hide": Menu.Hide(); break;
                case string s when s.StartsWith("in_"): Sit(s.Substring(3), true); break;             // sits in a new car of this kind, in the place of the one he has now
                // ---- crimes (Tools/ci/crime.py)
                case string s when s.StartsWith("paint_"): if (ColorUtility.TryParseHtmlString("#" + s.Substring(6), out var coat)) Game.PlayerCar.Rig.SetPaint(coat); break;      // paint_16171A = black: every dent shows
                case string s when s.StartsWith("taken_"): Sit(s.Substring(6), false); break;          // the same with a car that is not his; on foot: on the nearest lane
                case string s when s.StartsWith("locked_"):  // a locked car on the nearest parking place, and he beside its door
                    var ls = Menu.catalog.Find(s.Substring(7)); int lk = -1; float lb = 1e9f;
                    for (int k = 0; k < Game.Roads.parking.Length; k++) { float ld = (Game.Roads.parking[k].pos - Game.Focus.position).sqrMagnitude; if (ld < lb && !(Game.PlayerCar != null && (Game.Roads.parking[k].pos - Game.PlayerCar.transform.position).sqrMagnitude < 36f)) { lk = k; lb = ld; } }
                    Vector3 lp = Game.Roads.parking[lk].pos + Vector3.up * 0.05f; var lq = Quaternion.Euler(0f, Game.Roads.parking[lk].yaw, 0f);
                    TrafficManager.Instance.ClearAround(lp, 3.4f, true); other = Instantiate(ls.prefab, lp, lq); var lc2 = other.GetComponent<ICar>(); lc2.Teleport(lp, lq); lc2.Rig.SetPaint(ls.paints[1]); TrafficManager.Instance.Adopt(lc2);
                    PlayerOnFoot.Instance.BeginOnFoot(CarDoorway.DoorPoint(lc2, false) - lq * Vector3.right * 0.5f, lq.eulerAngles.y + 90f); CarPapers.Lock(lc2, 0.5f, 0.2f); Debug.Log($"[PLAY] {ls.id} locked={CarPapers.Of(lc2).locked} alarm={CarPapers.Of(lc2).alarm}"); break;
                case string s when s.StartsWith("steal_"):   // beside the door of the nearest car in the traffic, whose driver Calls, Chases or Fights
                    TrafficCar sv = null; float sf = 1e9f; var sw = System.Enum.Parse<OwnerRules.Way>(s.Substring(6));
                    foreach (var x in TrafficManager.Instance.Cars) if (x.use == TrafficCar.Use.Lane && x.home == null && !x.errand && x.car.Rig.door && (x.Position - Game.Focus.position).sqrMagnitude < sf) { sf = (x.Position - Game.Focus.position).sqrMagnitude; sv = x; }
                    if (sv == null) { Debug.LogError("[PLAY] no car to take"); break; }
                    for (int k = 0; k < 500; k++) { var who = PedestrianManager.Instance.KindOf(k); if (who && OwnerRules.Of(k, who.pace) == sw && !OwnerRules.Quick(k)) { sv.driverLook = k; break; } }
                    sv.agent.v = 0f; TrafficManager.Instance.HoldStill(sv.car); other = sv.go; var st2 = sv.go.transform;
                    PlayerOnFoot.Instance.BeginOnFoot(CarDoorway.DoorPoint(sv.car, false) - st2.right * 0.6f, st2.eulerAngles.y + 90f); Debug.Log($"[PLAY] {sv.spec.id} of somebody who {sw}, look {sv.driverLook}, at {sv.Position}"); break;
                case "hot": HotPlates.Told(CarPapers.Number(Game.PlayerCar)); break;      // the police look for the number of his car
                case "patrol": PoliceForce.Instance.PatrolNow(); break;
                case "meetpolice":                       // his car 18 m ahead of the nearest police car
                    var mp = NearPolice(); int ml = mp ? Game.Roads.NearestLane(mp.position, 12f, out float ms, mp.forward) : -1; if (ml < 0 || Game.PlayerCar == null) { Debug.LogError("[PLAY] no police car on a street"); break; }
                    var mr = Game.Roads.lanes[ml]; mr.Project(mp.position, out ms); mr.Sample(Mathf.Min(ms + 18f, mr.length - 2f), out Vector3 mo, out Vector3 mw); TrafficManager.Instance.ClearAround(mo, 6f); Game.PlayerCar.Teleport(mo, Quaternion.LookRotation(mw)); break;
                case string s when s.StartsWith("foot_"):    // on foot at x_z_yaw
                    var fp = s.Split('_'); float F(int i) => float.Parse(fp[i], System.Globalization.CultureInfo.InvariantCulture); var fh = Physics.Raycast(new Vector3(F(1), 60f, F(2)), Vector3.down, out var ff, 200f, Layers.GroundMask) ? ff.point : new Vector3(F(1), 0f, F(2));
                    PlayerOnFoot.Instance.BeginOnFoot(fh, F(3)); break;
                case "eyecaller":                        // the one who calls the police, from the front
                    Eye.enabled = false; Vector3 ce = Witness.Head, cf = Game.Focus.position - ce; cf.y = 0f; cf = cf.sqrMagnitude > 1f ? cf.normalized : Vector3.forward;
                    if (!Witness.On) Debug.LogError("[PLAY] nobody calls"); Camera.main.transform.position = ce + cf * 5.5f + Vector3.up * 0.3f; Camera.main.transform.LookAt(ce - Vector3.up * 0.5f); break;
                case string s when s.StartsWith("until_"):   // the film waits for this (at most 45 s of the game, 90 for the police station)
                    untilWhat = s.Substring(6); waited = 0f; break;
                case "bind_police": bind = NearPolice(); break;      // side_ counts from the nearest police car, from the last car of this film, from himself, from his car
                case "bind_other": bind = other ? other.transform : null; break;
                case "bind_him": bind = PlayerOnFoot.Instance.transform; break;
                case "bind_car": bind = null; break;
                case "watch":                            // the camera stands beside the driver's door and does not move
                    var wt = Game.PlayerCar.transform; Eye.enabled = false;
                    Camera.main.transform.position = wt.TransformPoint(new Vector3(-3.7f, 1.55f, 2.3f)); Camera.main.transform.LookAt(wt.TransformPoint(new Vector3(-0.75f, 0.85f, 0.05f))); break;
                case "watchin":                          // the same from behind, into the open door
                    var wi = Game.PlayerCar.transform; Eye.enabled = false;
                    Camera.main.transform.position = wi.TransformPoint(new Vector3(-3.1f, 1.5f, -2.4f)); Camera.main.transform.LookAt(wi.TransformPoint(new Vector3(-0.7f, 0.85f, 0.25f))); break;
                case string s when s.StartsWith("eyecar_"):      // a still camera in the axes of his car, or of the one he got out of: x_y_z that looks at x_y_z
                    var kp = s.Split('_'); float K(int i) => float.Parse(kp[i], System.Globalization.CultureInfo.InvariantCulture); var kt = (Game.PlayerCar ?? PlayerOnFoot.Last).transform;
                    Eye.enabled = false; Camera.main.transform.position = kt.TransformPoint(new Vector3(K(1), K(2), K(3))); Camera.main.transform.LookAt(kt.TransformPoint(new Vector3(K(4), K(5), K(6)))); break;
                case "partspanel": FindAnyObjectByType<PartsPanel>().SendMessage("Toggle"); break;
                case string s when s.StartsWith("part_"):        // opens or shuts Hood, Boot, DoorL, DoorR or all of them
                    var lc = Game.PlayerCar ?? PlayerOnFoot.Last; if (s == "part_all") { CarDoors.SetAll(lc, !CarDoors.Any(lc)); break; }
                    var lid = System.Enum.Parse<CarPart>(s.Substring(5)); Debug.Log($"[PLAY] {lid} {(CarDoors.Set(lc, lid, !CarDoors.Opened(lc, lid)) ? "moves" : "does not move")}"); break;
                case "unwatch": if (beside == null) Eye.enabled = true; beside = null; break;
                case "probe": render = Probe; break;     // how long does each part of the picture take on this computer?
                case "showroom":
                    FindAnyObjectByType<GameFlow>().EnterShowroom(new RoadNetwork.Poi { name = "Avtosalon", type = PoiType.CarDealer, pos = Game.Focus.position, yaw = Game.Focus.eulerAngles.y }); break;
                case "taxistop":                         // to the place where the passenger waits or wants to go
                    var at2 = (Vector3)typeof(TaxiJob).GetField("stop", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(FindAnyObjectByType<TaxiJob>());
                    int ln = Game.Roads.NearestLane(at2, 30f, out float along);
                    Vector3 dir2 = Vector3.forward; if (ln >= 0) Game.Roads.lanes[ln].Sample(along, out _, out dir2);
                    Game.PlayerCar?.Teleport(at2, Quaternion.LookRotation(dir2)); break;
                case "garage1": case "garage2": case "garage3":
                    var spot = FindAnyObjectByType<HomeGarage>().spots[now.press[6] - '1'];
                    Game.PlayerCar?.Teleport(spot.position, spot.rotation); break;
                case "nextcar": Menu.SendMessage("StepCar", 1); break;
                case "pick": Menu.SendMessage("PickCar"); break;
                case "leavecars": Menu.SendMessage("LeaveCars"); break;
                case "stars0": case "stars1": case "stars2": case "stars3": case "stars4": case "stars5": Wanted.Set(now.press[5] - '0'); Wanted.See(true, 0f); if (Wanted.Stars == 0 && PoliceForce.Instance) PoliceForce.Instance.Quiet(); break;
                case "unseen": Wanted.See(false, 0.3f); break;
                case "hurt": Health.Hurt(38f); break;
                case "burn": CarDamage.Of(Game.PlayerCar)?.Damage(200f); break;
                case "blow": CarDamage.Of(Game.PlayerCar)?.Explode(); break;
                case "carAhead": case "blowAhead":          // another car across the road, 16 m ahead
                    if (!other) { var me = Game.PlayerCar.transform; other = Instantiate(Game.PlayerCar.Spec.prefab, me.position + me.forward * 16f, me.rotation); other.GetComponent<ICar>().Teleport(me.position + me.forward * 16f, me.rotation * Quaternion.Euler(0f, 90f, 0f)); }
                    if (now.press == "blowAhead") other.GetComponent<CarDamage>().Explode(); break;
                case string s when s.StartsWith("crash"):   // straight into a wall 14 m ahead at this speed, km/h
                    if (Game.PlayerCar is CarController hc)
                    {
                        var wall = GameObject.CreatePrimitive(PrimitiveType.Cube).transform; wall.gameObject.layer = Layers.Building; var ht = hc.transform; float hv = int.Parse(s.Substring(5)) / 3.6f;
                        wall.SetPositionAndRotation(ht.position + ht.forward * 14f + Vector3.up, ht.rotation); wall.localScale = new Vector3(5f, 2f, 0.7f);
                        hc.Roll(ht.forward * hv);
                    }
                    break;
                case string s when s.StartsWith("go"):      // rolls at this speed now, km/h
                    if (Game.PlayerCar is CarController pc) { pc.Roll(pc.transform.forward * (int.Parse(s.Substring(2)) / 3.6f)); } break;
                case string s when s.StartsWith("at_"): Before(s.Substring(3)); break;     // 14 m in front of the nearest tree, lamp ... of this name
                case "person":                           // a step behind the nearest person who walks or stands alone, looking at him
                    CityPerson near1 = null; float far1 = 1e9f;
                    foreach (var q in FindObjectsByType<CityPerson>(FindObjectsSortMode.None)) { float d = (q.transform.position - Game.Focus.position).sqrMagnitude; if (!q.IsDown && d < far1) { far1 = d; near1 = q; } }
                    if (near1) { var nt = near1.transform; PlayerOnFoot.Instance.BeginOnFoot(nt.position - nt.forward * 1.3f, nt.eulerAngles.y); Eye.SetWalkView(false); Eye.Turn(Mathf.DeltaAngle(Eye.transform.eulerAngles.y, nt.eulerAngles.y), 0f); Debug.Log("[PLAY] person " + near1.name + " health " + near1.body.health); }
                    break;
                case "bench":
                    var bs = Benches.Instance; int bi = bs.Closest(Game.Focus.position, 400f);
                    if (bi >= 0) { Vector3 bp = bs.PlaceOf(bi, out Vector3 bf); PlayerOnFoot.Instance.BeginOnFoot(bp + bf * 0.9f, Quaternion.LookRotation(bf).eulerAngles.y); Debug.Log($"[PLAY] bench {bp}"); }
                    break;
                case "sit": Benches.Instance.Sit(); break;
                case "kick": GameInput.Touch.kick = true; break;
                case string s when s.StartsWith("place_"):  // on foot at the nearest place of this type
                    var kind = System.Enum.Parse<PoiType>(s.Substring(6)); float pd = 1e9f; RoadNetwork.Poi pp = default;
                    foreach (var q in Game.Roads.pois) if (q.type == kind && (q.pos - Game.Focus.position).sqrMagnitude < pd) { pd = (q.pos - Game.Focus.position).sqrMagnitude; pp = q; }
                    PlayerOnFoot.Instance.BeginOnFoot(pp.pos + Quaternion.Euler(0f, pp.yaw, 0f) * Vector3.forward * 7f, pp.yaw + 180f); Debug.Log($"[PLAY] {kind} {pp.name} {pp.pos}"); break;
                case string s when s.StartsWith("door_"):   // on foot at the door of the nearest place of this type or name
                    RoadNetwork.Poi dp = null; float dd = 1e9f;
                    foreach (var q in Game.Roads.pois) if ((q.type.ToString() == s.Substring(5) || q.name == s.Substring(5)) && (q.pos - Game.Focus.position).sqrMagnitude < dd) { dd = (q.pos - Game.Focus.position).sqrMagnitude; dp = q; }
                    if (dp == null) { Debug.LogError("[PLAY] no " + s); break; }
                    PlayerOnFoot.Instance.BeginOnFoot(ShopDoors.Place(dp), dp.yaw + 180f); Debug.Log($"[PLAY] door {dp.name} {dp.pos}"); break;
                case "door": FindAnyObjectByType<Hud>().DoorPressed?.Invoke(); Debug.Log($"[PLAY] door pressed: health {Health.Now:F0}, stars {Wanted.Stars}, money {Wallet.Money}, guns {Arsenal.Any}, held {Arsenal.Held}"); break;
                case string s when s.StartsWith("bay_") && s != "bay_Fuel" && s != "bay_Charge":    // his car on the place in front of the nearest repair shop or car park (Repair, CarPark)
                    RoadNetwork.Poi bp2 = null; float bd = 1e9f;
                    foreach (var q in Game.Roads.pois) if (q.type.ToString() == s.Substring(4) && (q.pos - Game.Focus.position).sqrMagnitude < bd) { bd = (q.pos - Game.Focus.position).sqrMagnitude; bp2 = q; }
                    int bay = bp2 == null ? -1 : bp2.type == PoiType.Repair ? RepairShop.Bay(Game.Roads, bp2) : -1;
                    if (bp2 == null || Game.PlayerCar == null) { Debug.LogError("[PLAY] no " + s); break; }
                    if (bay >= 0) Game.PlayerCar.Teleport(Game.Roads.parking[bay].pos + Vector3.up * 0.2f, Quaternion.Euler(0f, Game.Roads.parking[bay].yaw, 0f)); else Game.PlayerCar.Teleport(bp2.pos + Vector3.up * 0.2f, Quaternion.Euler(0f, bp2.yaw + 90f, 0f));
                    Debug.Log($"[PLAY] bay of {bp2.name} {bp2.pos}: place {bay}"); break;
                case "bay_Fuel": case "bay_Charge":          // his car at a free pump or plug of the nearest station
                    Stations.Station st = null; float sd = 1e9f; bool plug = now.press == "bay_Charge";
                    foreach (var q in Stations.All) if (q.charges == plug && (q.at - Game.Focus.position).sqrMagnitude < sd) { sd = (q.at - Game.Focus.position).sqrMagnitude; st = q; }
                    var free = Stations.Free(st, Game.Roads, Game.PlayerCar, Game.Focus.position);
                    if (TrafficManager.Instance) TrafficManager.Instance.ClearAround(free.pos, 2.6f, true);
                    Game.PlayerCar.Teleport(free.pos + Vector3.up * 0.05f, Quaternion.Euler(0f, free.yaw, 0f)); Debug.Log($"[PLAY] {st.Title} {free.pos}"); break;
                case "fuellow": case "fuelout": case "fuelfull":    // almost nothing, nothing or everything in all his stores
                    var tank = CarFuel.Of(Game.PlayerCar); var cs2 = Game.PlayerCar.Spec; float rest2 = now.press == "fuelout" ? 0f : now.press == "fuelfull" ? 1f : 0.12f;
                    for (var fk = Fuel.Petrol; fk <= Fuel.Methane; fk++) { Fuels.Fill(cs2, tank.sheet, fk, 1e9f); Fuels.Spill(cs2, tank.sheet, fk, 1f - rest2); }
                    tank.Look(); break;
                case "kit_propane": case "kit_methane":     // his car gets a gas bottle that is almost empty, and its tank is full
                    var gk = CarFuel.Of(Game.PlayerCar); gk.sheet.kit = (int)(now.press == "kit_propane" ? Fuel.Propane : Fuel.Methane);
                    for (var gf = Fuel.Petrol; gf <= Fuel.Methane; gf++) Fuels.Fill(Game.PlayerCar.Spec, gk.sheet, gf, 1e9f);
                    Fuels.Spill(Game.PlayerCar.Spec, gk.sheet, (Fuel)gk.sheet.kit, 0.88f); gk.Look(); break;
                case "pour": FindAnyObjectByType<PumpPage>().SendMessage("Press"); break;      // the main button of the page at the pump
                case "mendhere": Menu.SendMessage("MendHere"); break;
                case "methane": Menu.SendMessage("FitGas", Fuel.Methane); break;
                case "dent": CarDamage.Of(Game.PlayerCar)?.Damage(30f); break;
                case "confiscate": Arsenal.Confiscate(); break;
                case "caught": Arrest.Set(1f); break;
                case "officer":                          // one star, a police car on the nearest lane and an officer 4 m behind him
                    var oh = Game.Focus; int ol = Game.Roads.NearestLane(oh.position, 30f, out float os); var nearLane = Game.Roads.lanes[ol]; nearLane.Sample(Mathf.Clamp(os + 3f, 2f, nearLane.length - 2f), out Vector3 kerb, out Vector3 laneWay);
                    TrafficManager.Instance.ClearAround(kerb, 5f, true); var op = PoliceForce.Instance.Park(kerb + Vector3.up * 0.05f, laneWay); PoliceForce.Instance.Post(null, oh.position - oh.forward * 4f, null).home = op; other = op.gameObject; Wanted.Set(1); break;
                case "officerdoor":                      // the same beside the door of the car he sits in
                    var dt2 = Game.PlayerCar.transform; PoliceForce.Instance.Post(null, dt2.position - dt2.right * 4f - dt2.forward * 2f, null); Wanted.Set(1); break;
                case string s when s.StartsWith("resist_"): resistUntil = whole + float.Parse(s.Substring(7), System.Globalization.CultureInfo.InvariantCulture); break;      // quick fingers for so many seconds
                case "die": Health.Hurt(1000f); break;
                case string s when s.StartsWith("jet_"):    // on foot beside this jet
                    foreach (var j in Jet.All) if (j.id == s.Substring(4)) FindAnyObjectByType<PlayerOnFoot>().BeginOnFoot(j.transform.position - j.transform.right * 3.6f + j.transform.forward * 4f - Vector3.up * j.numbers.stand, j.transform.eulerAngles.y + 90f); break;
                case "runway":                           // the jet to the start of the runway of the air base
                    var fl = JetPilot.Instance.Now.Flight; fl.Place(new Vector3(1420f, fl.position.y - fl.numbers.stand, -360f), 0f); JetPilot.Instance.Now.transform.position = fl.position; break;
                case "approach":                         // coming in to land there
                    var fa = JetPilot.Instance.Now.Flight; fa.Place(new Vector3(1420f, 45f, -900f), 0f); fa.grounded = false; fa.velocity = new Vector3(0f, -2f, 78f); JetPilot.Instance.Now.transform.position = fa.position; break;
                case string s when s.StartsWith("fly_"):         // his plane into the air: x_y_z_yaw_km/h
                    var wp = s.Split('_'); float W(int i) => float.Parse(wp[i], System.Globalization.CultureInfo.InvariantCulture);
                    var fw = JetPilot.Instance.Now.Flight; fw.Place(new Vector3(W(1), W(2), W(3)), W(4)); fw.grounded = false; fw.velocity = fw.Forward * (W(5) / 3.6f); JetPilot.Instance.Now.transform.SetPositionAndRotation(fw.position, fw.Rotation); break;
                case string s when s.StartsWith("side_"):        // the camera flies along beside his plane: at x_y_z in its axes, looks at x_y_z
                    var sp = s.Split('_'); beside = new float[6]; for (int i = 0; i < 6; i++) beside[i] = float.Parse(sp[i + 1], System.Globalization.CultureInfo.InvariantCulture); break;
                // his own hangar: "hall" puts him, "carhall" his car, "jethall" his jet to x_z_yaw in its own axes; "eyehall" sets a still camera x_y_z that looks at x_y_z
                case string s when s.StartsWith("hall_") || s.StartsWith("carhall_") || s.StartsWith("jethall_") || s.StartsWith("eyehall_"):
                    var ha = Hangar.Instance.transform; var hp = s.Split('_'); float N(int i) => float.Parse(hp[i], System.Globalization.CultureInfo.InvariantCulture);
                    if (hp[0] == "eyehall") { Eye.enabled = false; Camera.main.transform.position = ha.TransformPoint(new Vector3(N(1), N(2), N(3))); Camera.main.transform.LookAt(ha.TransformPoint(new Vector3(N(4), N(5), N(6)))); break; }
                    Vector3 hat = ha.TransformPoint(new Vector3(N(1), 0f, N(2))); float hyaw = ha.eulerAngles.y + N(3);
                    if (hp[0] == "hall") PlayerOnFoot.Instance.BeginOnFoot(hat, hyaw);
                    else if (hp[0] == "carhall") Game.PlayerCar?.Teleport(hat + Vector3.up * 0.15f, Quaternion.Euler(0f, hyaw, 0f));
                    else { var hf = JetPilot.Instance.Now.Flight; hf.Place(hat, hyaw); JetPilot.Instance.Now.transform.SetPositionAndRotation(hf.position, hf.Rotation); }
                    break;
                case "buyhangar": Menu.SendMessage("BuyHangar"); break;
                case string s when s.StartsWith("hour_"): DayClock.Set(float.Parse(s.Substring(5), System.Globalization.CultureInfo.InvariantCulture)); break;
                case string s when s.StartsWith("eyecity_"):       // a still camera in the city, x_y_z that looks at x_y_z
                    var ep = s.Split('_'); float E(int i) => float.Parse(ep[i], System.Globalization.CultureInfo.InvariantCulture);
                    Eye.enabled = false; Camera.main.transform.position = new Vector3(E(1), E(2), E(3)); Camera.main.transform.LookAt(new Vector3(E(4), E(5), E(6))); break;
                case string s when s.StartsWith("buyjet_"): Menu.SendMessage("BuyJet", s.Substring(7)); break;
                case "selljet": Menu.SendMessage("AskToSellJet", 1); break;
                case "leavehangar": Menu.SendMessage("LeaveHangar"); break;
                case "rollin": JetPilot.Instance.RollIn(); break;
                case "eject": JetPilot.Instance.Eject(); break;
                case string s when s.StartsWith("jetfuel_"):     // his plane, or else all of his in the hangar, with this share of its tank
                    float share = float.Parse(s.Substring(8), System.Globalization.CultureInfo.InvariantCulture); foreach (var j in Jet.All) if (JetPilot.Instance.Now ? j == JetPilot.Instance.Now : j.Mine) j.Fuel(share); break;
                case "reload": GameInput.Touch.reload = true; break;
                case "weapon": GameInput.Touch.nextWeapon = true; break;
                case "auto": auto = new DevAutopilot(Game.Roads); if (Game.PlayerCar != null) Game.PlayerCar.Driver = auto; break;
                case "road":                             // on the nearest lane, in its direction
                    int near = Game.Roads.NearestLane(Game.Focus.position, 80f, out float place);
                    if (near >= 0) { Game.Roads.lanes[near].Sample(place, out Vector3 on, out Vector3 way); Game.PlayerCar?.Teleport(on, Quaternion.LookRotation(way)); }
                    break;
                case string s when s.StartsWith("racestart_"):   // his car at the place where this street race starts
                    foreach (var q in Game.Roads.pois) if (Races.At(q) is RacePlan at3 && at3.id == s.Substring(10)) { var way3 = Quaternion.Euler(0f, q.yaw, 0f); Game.PlayerCar?.Teleport(q.pos - way3 * Vector3.right * 1.2f, way3); Debug.Log($"[PLAY] start of {at3.name} {q.pos} {q.yaw:F0}"); }
                    break;
                case string s when s.StartsWith("race_"):        // everybody stands at the line at once
                    if (!StreetRace.Instance.Begin(Races.Of(s.Substring(5)))) Debug.LogError("[PLAY] no race: " + StreetRace.NoStart(Races.Of(s.Substring(5)))); break;
                case "raceauto": racing = true; break;           // a racing driver drives his car as soon as they start
                case "raceleave": racing = false; StreetRace.Instance.Leave(null); break;
                case "racequiet": StreetRace.Instance.quiet = true; break;
                case "hands": hands = new DevAutopilot(Game.Roads); break;
                case "manual": hands = null; auto = null; if (Game.PlayerCar != null) Game.PlayerCar.Driver = new PlayerDriver(); break;
            }
            if (now.gear > -9) GameInput.SetGear(now.gear);
            if (now.look != null && now.look.Length == 2) Eye.Orbit(new Vector2(now.look[0], now.look[1]) * Mathf.Max(1f, Screen.height) / Eye.degreesPerScreenHeight);
            if (now.to != null && now.to.Length == 3 && Game.PlayerCar != null)
            {
                var at = new Vector3(now.to[0], 60f, now.to[1]);
                at.y = Physics.Raycast(at, Vector3.down, out var hit, 200f, 1 << Layers.Ground) ? hit.point.y : 0f;
                Game.PlayerCar.Teleport(at, Quaternion.Euler(0f, now.to[2], 0f));
            }
        }
        if (racing && StreetRace.Instance && StreetRace.Instance.Now == StreetRace.Stage.Race && Game.PlayerCar != null)
        {
            racing = false; var sr = StreetRace.Instance; sr.hands.auto = new RaceDriver("", sr.Run.course, Game.PlayerCar.Spec, 0.97f, sr.Run.Me.metres) { go = true };
        }
        GameInput.Touch.throttle = now.throttle; GameInput.Touch.brake = now.brake;
        GameInput.Touch.steer = now.steer; GameInput.Touch.steerAnalog = now.analog;
        if (hands != null && Game.PlayerCar != null)
        {
            var want = hands.Read(Game.PlayerCar, Mathf.Max(0.001f, Time.deltaTime));
            GameInput.Touch.steer = Mathf.Abs(want.steer) > 0.05f ? Mathf.Sign(want.steer) : 0f; GameInput.Touch.steerAnalog = false;
            GameInput.Touch.throttle = want.throttle > 0.25f ? 1f : 0f; GameInput.Touch.brake = want.brake > 0.2f ? 1f : 0f;
        }
        GameInput.Touch.clutch = now.clutch; GameInput.Touch.handbrake = now.handbrake; GameInput.Touch.horn = now.horn;
        GameInput.Touch.aim = now.aim; GameInput.Touch.fire = now.fire;
        GameInput.Touch.run = now.run; GameInput.Touch.move = new Vector2(now.moveX, now.moveY);
        if (whole < resistUntil && whole >= nextTap) { nextTap = whole + 0.13f; GameInput.Touch.resist = true; }
        if (now.tap && whole >= nextTap) { nextTap = whole + 0.16f; GameInput.Touch.enterExit = true; }
    }

    GameObject other;
    Transform bind;
    string untilWhat; float waited, whole;

    bool Until() => untilWhat switch
    {
        "drives" => Autopilot.Now == Autopilot.Stage.Drives, "there" => Autopilot.Now == Autopilot.Stage.There,
        "driving" => PlayerOnFoot.Instance.Now == PlayerOnFoot.State.Driving, "foot" => PlayerOnFoot.Instance.Now == PlayerOnFoot.State.Walking, "down" => PlayerOnFoot.Instance.Now == PlayerOnFoot.State.Down,
        "stares" => Witness.On, "phones" => Witness.Phones, "stars" => Wanted.Stars > 0, "police" => NearPolice(), "read" => HotPlates.Look > 0.3f, "work" => Work.On,
        "held" => Arrest.Held, "cuffed" => PoliceForce.Instance.Custody.Cuffed, "inside" => PoliceForce.Instance.Custody.Now >= Custody.Stage.Shut, "pulls" => Arrest.Struggles,
        "engine" => Game.PlayerCar != null && Game.PlayerCar.EngineOn, _ => throw new ArgumentException("until_" + untilWhat)
    };
    float nextTap, resistUntil;

    static Transform NearPolice()
    {
        Transform best = null; float d = 1e9f; foreach (var c in FindObjectsByType<PoliceCar>(FindObjectsSortMode.None)) if (c.enabled && (c.transform.position - Game.Focus.position).sqrMagnitude < d) { d = (c.transform.position - Game.Focus.position).sqrMagnitude; best = c.transform; }
        return best;
    }

    /// He sits in a new car of this kind: in the place of the one he has now, or on the nearest lane. his = with papers.
    void Sit(string id, bool his)
    {
        var spec = Menu.catalog.Find(id); if (!spec || !spec.prefab) { Debug.LogError("[PLAY] no car " + id); return; }
        Vector3 p; Quaternion q;
        if (Game.PlayerCar != null) { var was = Game.PlayerCar.transform; p = was.position; q = was.rotation; was.gameObject.SetActive(false); Destroy(was.gameObject); }
        else
        {
            int l = Game.Roads.NearestLane(Game.Focus.position, 80f, out float s); if (l < 0) { Debug.LogError("[PLAY] no street here"); return; }
            Game.Roads.lanes[l].Sample(s, out p, out var way); q = Quaternion.LookRotation(way); TrafficManager.Instance.ClearAround(p, 9f, true);
        }
        var c = Instantiate(spec.prefab, p, q).GetComponent<ICar>(); c.Teleport(p, q); c.Rig.SetPaint(spec.paints[0]); CarPapers.Of(c).mine = his;
        PlayerOnFoot.Instance.BeginInCar(c); Eye.enabled = true; Eye.Follow(c.transform, false); Debug.Log($"[PLAY] in {id}{(his ? "" : ", not his")}");
    }

    float[] beside;
    bool racing; StreetRace.Outcome told;

    /// Who saw it, who phones, and where a car that drives by itself has got to.
    static string CrimeLine()
    {
        string s = Witness.On ? $" witness={(Witness.Phones ? "phones" : "stares")} {Witness.Progress:F2}" : ""; if (Work.On) s += $" work={Work.Words} {Work.Progress:F2}";
        if (Autopilot.On) s += $" trap={Autopilot.Now} {Autopilot.Metres}m"; if (HotPlates.Here != null) s += $" searched={HotPlates.Here} read={HotPlates.Look:F2}"; if (PlayerOnFoot.Instance) s += $" he={PlayerOnFoot.Instance.Now}";
        return s;
    }

    /// The race in one line, and the table once when he has arrived.
    string RaceLine()
    {
        var r = StreetRace.Instance; if (!r || r.Now == StreetRace.Stage.Off) return "";
        if (r.Result != null && r.Result != told) { told = r.Result; foreach (var w in told.rows) Debug.Log($"[RACE] {told.plan.id}: {w.place}. {w.name} {w.car} {(w.time < 0f ? "out" : RaceBook.Say(w.time))}{(w.me ? $" <- the player, won {told.won}" : "")}"); }
        string s = $" race={r.Now} {r.Run.Time:F1}s lap {r.Run.Lap} place {r.Run.Me.place} {r.Run.Me.metres:F0}/{r.Run.Finish:F0}m lost {r.Run.Lost:F0}";
        foreach (var x in r.field) s += $" [{x.racer.name} {x.racer.metres:F0}m {x.car.SpeedKmh:F0}km/h side {x.driver.Side:F1} held {x.driver.Held:F1} car={(CarDamage.Of(x.car) ? CarDamage.Of(x.car).Health : -1f):F0}{(x.racer.Home ? " home" : "")}{(x.racer.gone ? " gone" : "")}]";
        return s;
    }

    /// Puts the car 14 m in front of the nearest copy of this kit piece, where the way is free.
    ICar heardCar;
    void Before(string name)
    {
        var world = FindAnyObjectByType<CityWorld>(); var d = world.data; Vector3 me = Game.Focus.position;
        float best = 1e9f; Vector3 at = me; Quaternion q = Quaternion.identity;
        foreach (var c in d.copies)
        {
            float away = (c.pos - me).sqrMagnitude;
            if (away > best || !d.models[c.model].name.StartsWith(name)) continue;
            for (int i = 0; i < 16; i++)
            {
                Quaternion r = Quaternion.Euler(0f, i * 22.5f, 0f); Vector3 f = r * Vector3.forward, start = c.pos - f * 14f;
                if (Physics.CheckBox(start + Vector3.up * 1.5f, new Vector3(1.2f, 0.8f, 2.6f), r, Layers.StaticMask | 1 << Layers.Car) || Physics.BoxCast(start + Vector3.up * 1.5f, new Vector3(1f, 0.6f, 0.1f), f, r, 13f, Layers.StaticMask | 1 << Layers.Car)) continue;
                if (!Physics.Raycast(start + Vector3.up * 2f, Vector3.down, 3f, Layers.GroundMask)) continue;
                best = away; at = start; q = r; break;
            }
        }
        Debug.Log($"[PLAY] before {name}: {at}");
        Game.PlayerCar?.Teleport(at, q);
        if (Game.PlayerCar != null && Game.PlayerCar != heardCar) { heardCar = Game.PlayerCar; heardCar.Impact += h => Debug.Log($"[KNOCK] {(h.other ? h.other.name + " layer " + LayerMask.LayerToName(h.other.gameObject.layer) : "?")} at {h.point:F1} normal {h.normal:F1} speed {h.speed:F1} lost {h.impulse / 1200f:F1}"); }
    }

    void LateUpdate()
    {
        float passed = EndScene.Playing || Time.unscaledDeltaTime > 0.5f ? job.step : Time.deltaTime > 0f ? Time.deltaTime : job.step; whole += passed;
        if (untilWhat != null)
        {
            bool yes = Until(); waited += passed;
            if (yes || waited > (untilWhat == "there" ? 90f : 45f)) { Debug.Log($"[PLAY] until {untilWhat}: {(yes ? "yes" : "NO")} after {waited:F1} s, t={t:F1}"); untilWhat = null; } else passed = 0f;
        }
        t += passed;
        if (sound != null) Listen();
        var plane = JetPilot.Instance ? JetPilot.Instance.Now : null;
        var bound = bind ? bind : plane ? plane.transform : Game.PlayerCar != null ? Game.PlayerCar.transform : null;
        if (beside != null && bound && Camera.main)
        {
            var ct = Camera.main.transform; ct.position = bound.TransformPoint(new Vector3(beside[0], beside[1], beside[2])); ct.LookAt(bound.TransformPoint(new Vector3(beside[3], beside[4], beside[5])));
        }
        foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            if (a.isPlaying && a.volume > 0.02f) { string id = a.clip ? a.clip.name : a.name; loud[id] = Mathf.Max(loud.TryGetValue(id, out float l) ? l : 0f, a.volume); }
        if (whole >= nextLog)
        {
            nextLog = whole + 0.5f;
            var c = Game.PlayerCar;
            Vector3 p = Game.Focus ? Game.Focus.position : Vector3.zero;
            var force = FindAnyObjectByType<PoliceForce>();
            string chase = ""; foreach (var pc in FindObjectsByType<PoliceCar>(FindObjectsSortMode.None)) if (pc.enabled) chase += $" [{Vector3.Distance(pc.transform.position, p):F0}m {pc.car.SpeedKmh:F0}km/h in={pc.aboard}{(pc.Stopped ? " stop" : "")}]";
            Debug.Log($"[PLAY] t={t:F1} clock={Time.realtimeSinceStartup:F0} stars={Wanted.Stars} seen={Wanted.Seen} health={Health.Now:F0} police={(force ? force.Cars : -1)}/{(force ? force.Officers : -1)}{chase} landed={(PlayerOnFoot.Instance && PlayerOnFoot.Instance.TryGetComponent<PlayerFists>(out var pf) ? pf.Landed : -1)} mode={Game.Mode} pos=({p.x:F1},{p.y:F2},{p.z:F1})" + (c != null ? $" kmh={c.SpeedKmh:F0} gear={c.Gear} rpm={c.Rpm:F0} car={(CarDamage.Of(c) ? CarDamage.Of(c).Health : -1f):F0} me={Health.Now:F0}" : "") + (auto != null ? $" street={auto.Street} stuck={auto.Stuck}" : "") + RaceLine() + CrimeLine());
        }
        if (whole + 0.5f - nextLog < 1e-4f)
        {
            string line = "[HEAR]"; foreach (var l in loud) line += $" {l.Key}={l.Value:F2}";
            Debug.Log(line); loud.Clear();
        }
        // The game itself draws nothing but the sky: a computer without a graphics card needs minutes for some of its frames. Only the pictures are drawn (Render).
        var view = job.real ? null : Camera.main;
        if (view)
        {
            if (view.cullingMask != 0) seesAll = view.cullingMask;
            view.cullingMask = 0;
            if (busy > 0 || nextShot < job.shots.Length && t >= job.shots[nextShot] - 4.5f * job.step) Wake();
        }
        if (nextShot < job.shots.Length && t >= job.shots[nextShot]) StartCoroutine(Shoot(nextShot++));
        if (render != null) { var r = render; render = null; r(); }
        if (t >= job.seconds && sound != null) { SaveWav(); sound = null; }
        if (t >= job.seconds) { Debug.Log("[PLAY] done"); UnityEditor.EditorApplication.Exit(0); }
    }

    IEnumerator Shoot(int i)
    {
        busy++;
        yield return null;
        var cam = Camera.main;
        if (!cam) { Debug.LogWarning("[PLAY] no main camera"); busy--; yield break; }
        // Smooth edges: drawn twice as large and then reduced. The four samples of the usual way take minutes without a graphics card.
        int big = job.real ? 1 : 2;
        var rt = new RenderTexture(job.width * big, job.height * big, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = job.real ? 4 : 1 };
        rt.Create();
        cam.targetTexture = rt;
        var changed = new List<Canvas>();
        if (job.ui)
        {
            var over = Over(cam, job.real); over.targetTexture = rt;       // canvas scalers read the size from here
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay)
                { c.renderMode = RenderMode.ScreenSpaceCamera; c.worldCamera = over; c.planeDistance = 1f; changed.Add(c); }
        }
        yield return null;
        // A body that was not on the screen the frame before is still drawn in its old pose, so the game draws a few frames first.
        if (job.real) for (int k = 0; k < 3; k++) yield return null;
        if (job.real) SaveReal(i, rt);          // what the game's own frame drew
        // The picture is taken in LateUpdate, after the camera has moved. Here it would still stand where it was one frame ago.
        render = () => { Render(i, cam, rt, changed); busy--; };
    }

    /// Writes [PROBE] lines: seconds for one small picture, first and second time, layer by layer and with parts switched off.
    void Probe()
    {
        var cam = Camera.main; if (!cam) return;
        var rt = new RenderTexture(320, 200, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); rt.Create();
        var tex = new Texture2D(320, 200, TextureFormat.RGB24, false);
        var watch = new System.Diagnostics.Stopwatch();
        Debug.Log($"[PROBE] {SystemInfo.graphicsDeviceType}, ASTC {SystemInfo.SupportsTextureFormat(TextureFormat.ASTC_6x6)}, DXT {SystemInfo.SupportsTextureFormat(TextureFormat.DXT5)}, aniso {QualitySettings.anisotropicFiltering}, level {QualitySettings.names[QualitySettings.GetQualityLevel()]}, cores {SystemInfo.processorCount}");
        void One(string what)
        {
            string line = "[PROBE] " + what + ":";
            for (int k = 0; k < 2; k++)
            {
                watch.Restart();
                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
                float sent = watch.ElapsedMilliseconds * 0.001f;
                RenderTexture.active = rt; tex.ReadPixels(new Rect(0, 0, 320, 200), 0, 0); tex.Apply(); RenderTexture.active = null;
                line += $"  {watch.ElapsedMilliseconds * 0.001f:F1} s ({sent:F1} to send)";
            }
            Debug.Log(line);
        }
        var data = cam.GetUniversalAdditionalCameraData();
        bool post = data.renderPostProcessing, shade = data.renderShadows; int sees = cam.cullingMask;
        cam.targetTexture = rt; data.renderPostProcessing = false; data.renderShadows = false;
        cam.cullingMask = 0; One("sky");
        foreach (int layer in new[] { 0, 4, Layers.Ground, Layers.Building, Layers.Car, Layers.Ped, Layers.Prop, Layers.Player }) { cam.cullingMask = seesAll & 1 << layer; One(LayerMask.LayerToName(layer)); }
        cam.cullingMask = seesAll; One("all layers");
        var was = QualitySettings.anisotropicFiltering; QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable; One("all, no aniso"); QualitySettings.anisotropicFiltering = was;
        data.renderShadows = shade; One("all with shadows");
        data.renderPostProcessing = post; One("all with shadows and colours");
        cam.cullingMask = sees; cam.targetTexture = null; Destroy(tex); rt.Release(); Destroy(rt);
    }

    Camera over;
    /// The interface is drawn over the finished picture by a camera of its own, like on the phone: colour changes of the game's camera do not touch it.
    Camera Over(Camera game, bool now)
    {
        if (!over)
        {
            over = new GameObject("InterfaceCamera").AddComponent<Camera>(); DontDestroyOnLoad(over.gameObject);
            over.cullingMask = 1 << 5; over.nearClipPlane = 0.1f; over.farClipPlane = 5f;
            var d = over.GetUniversalAdditionalCameraData(); d.renderType = CameraRenderType.Overlay; d.renderPostProcessing = false; d.renderShadows = false;
        }
        var stack = game.GetUniversalAdditionalCameraData().cameraStack;
        if (now && !stack.Contains(over)) stack.Add(over);
        over.enabled = true;
        return over;
    }

    /// Bodies that nobody has looked at yet move their bones too, or the picture shows them in their old pose.
    void Wake()
    {
        foreach (var a in FindObjectsByType<Animator>(FindObjectsSortMode.None)) a.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (var s in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) s.updateWhenOffscreen = true;
    }

    void SaveReal(int i, RenderTexture rt)
    {
        var keep = RenderTexture.active; RenderTexture.active = rt;
        var tex = new Texture2D(job.width, job.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, job.width, job.height), 0, 0); tex.Apply();
        RenderTexture.active = keep;
        File.WriteAllBytes(Path.Combine(job.@out, $"real_{i:00}_{job.shots[i]:F1}s.png"), tex.EncodeToPNG());
        Destroy(tex);
    }

    void Render(int i, Camera cam, RenderTexture rt, List<Canvas> changed)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        Debug.Log($"[SHOT] {i} at {job.shots[i]:F1} s ...");
        // The picture has another size than the screen, so the font draws all its letters anew: the words written first would show letters of the old sheet.
        for (int n = 0; n < 2; n++) { foreach (var t in FindObjectsByType<UnityEngine.UI.Text>(FindObjectsSortMode.None)) t.SetAllDirty(); Canvas.ForceUpdateCanvases(); }
        // Bodies are skinned once per frame, after LateUpdate. A picture taken before that needs the bones of now.
        foreach (var skin in FindObjectsByType<SkinnedMeshRenderer>(FindObjectsSortMode.None)) skin.forceMatrixRecalculationPerRender = true;
        int sees = cam.cullingMask, all = sees != 0 ? sees : seesAll;                 // nothing to see: the mask was put away in LateUpdate
        cam.cullingMask = job.ui ? all & ~(1 << 5) : all;
        if (job.ui) Over(cam, true);
        var req = new RenderPipeline.StandardRequest { destination = rt };          // with the camera of the interface on top
        for (int n = i == 0 ? 2 : 1; n > 0; n--)                                     // the very first picture has no light from the sky yet
            if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req); else cam.Render();
        cam.cullingMask = sees;
        if (over) cam.GetUniversalAdditionalCameraData().cameraStack.Remove(over);
        var small = RenderTexture.GetTemporary(job.width, job.height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(rt, small);                                                    // half the size: each pixel is the middle of four
        RenderTexture.active = small;
        var tex = new Texture2D(job.width, job.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, job.width, job.height), 0, 0);
        tex.Apply();
        RenderTexture.active = null; RenderTexture.ReleaseTemporary(small);
        Debug.Log($"[SHOT] {i} took {watch.ElapsedMilliseconds * 0.001f:F1} s");
        File.WriteAllBytes(Path.Combine(job.@out, $"play_{i:00}_{job.shots[i]:F1}s.png"), tex.EncodeToPNG());
        cam.targetTexture = null;
        foreach (var c in changed) if (c) c.renderMode = RenderMode.ScreenSpaceOverlay;
        if (over) { over.targetTexture = null; over.enabled = false; }
        Destroy(tex); rt.Release(); Destroy(rt);
    }
}
#endif
