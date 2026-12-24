# UZ Drive open world: implementation plan

> **For agentic workers:** the owner asked for parallel helpers and no check-ins, so tasks A to E run at the same time,
> each in its own copy of the Unity project, and the lead integrates. You get one task. Read this file and the spec first.

**Goal:** a realistic, optimised open world driving game in a simplified Tashkent, playable on a mid-range Android phone.
**Spec:** `docs/superpowers/specs/2026-12-23-open-world-design.md`
**Tech:** Unity 6000.3.28f1, URP 17.3 (Mobile asset), C#, Input System, uGUI, Blender 5.2 (laptop) / bpy 5.3.1 (container).

## Global constraints
1. **Shared code** in `Game/Assets/Scripts/Core` is the contract between tasks. Do not edit it or any file another task
   owns. If it is wrong or missing something, work around it locally and say so in your report.
2. **Places**
   - Container scratch: `/home/claude/work/<task>/`. Two CPU cores and 7.8 GB shared by everyone: no long renders here.
   - Your Unity copy on the laptop: `C:\Users\sher\Projects\gta_uz\.work\<task>\Game`
     (in `device_bash`: `$HOME/mnt/gta_uz/.work/<task>/Game`). Never touch `C:\Users\sher\Projects\gta_uz\Game`.
   - Container to laptop: write under `/mnt/user-data/outputs/gta_uz/.work/<task>/...`, then `device_commit_files`
     with `force: true` (25 MB per file, 50 files per call). Laptop to container: `device_stage_files`, files appear in
     `/mnt/user-data/uploads/gta_uz/...`. Small edits: python or sed in `device_bash`.
3. **Unity** only through `Tools\unity.ps1` (no window, low priority, waits for one of two slots):
   `powershell.exe -NoProfile -ExecutionPolicy Bypass -File C:\Users\sher\Projects\gta_uz\Tools\unity.ps1 -Project C:\Users\sher\Projects\gta_uz\.work\<task>\Game -Method Class.Method -Log name`
   started with the Desktop Commander `start_process` tool (timeout_ms up to 170000, then `read_process_output`).
   `ShotTool.Run` takes still pictures, `PlayCaptureMenu.Run -NoQuit` plays a scene with scripted input and takes pictures.
   Read the header comments of those files. Look at your pictures with the Read tool. `Shader.Find` materials made in code
   must be saved as assets, or their shaders are stripped from the phone build.
4. **The owner is working on this laptop.** No windows, no mouse or screen control, nothing in Chrome, no other folders.
   Long jobs (Blender, baking) at BelowNormal priority. Blender: `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe -b --factory-startup --python script.py -- args`.
5. **Third-party material**: CC0, CC BY, MIT or similar only, from npm, PyPI or GitHub in the container, or CC0 textures
   from ambientCG and Poly Haven. Downloaded models are ready in `/mnt/user-data/uploads/gta_uz/.work/downloads/`.
   Write each one (name, author, licence, link, what changed) in `.work/<task>/CREDITS.md`. Nothing that looks like a
   re-upload of paid or game-ripped work. No car maker or shop brand logos.
6. **Phone budgets** are in the spec. No garbage per frame, no searching the scene in Update, SRP Batcher friendly shaders,
   `half` precision where possible, few materials, texture atlases. Read `Quality.Now` for distances and counts.
7. **Units**: metres, Y up, +Z forward, drive on the right. Front of a building = +Z, origin on the ground in the middle.
8. **Style**: like the existing scripts. Small focused files, `///` summary in simple English on each class, public fields
   with sensible defaults, UI text in Uzbek (Latin).
9. **Check your own work with your eyes and with numbers.** "It compiles" is not done. Look at pictures from the player's
   camera height, compare with how the real thing looks, and improve until it looks professional.
10. No git commits, no pushes, no messages or questions to the owner, no further agents.
11. **Hand-over**: everything final sits in your copy under the folders you own, with `.meta` files. End with a short report:
    what works, measured results, files and folders to copy, what the lead must hook up, known weak points. Honest, no praise.

## Task A: driving (`.work/drive`)
Owns: `Scripts/CarController.cs` (keep the file and its .meta), `Scripts/Vehicles/`, `Scripts/ChaseCamera.cs`,
`Scripts/CameraOrbitPad.cs`, `Scripts/CarContactShadow.cs`, `Editor/Vehicles/`, `Tests/EditMode/Vehicles/`, `Data/Cars/`.

Produces: `CarController : MonoBehaviour, ICar` with `public CarSpec spec`; `PlayerDriver : ICarDriver`; `ChaseCamera` with
`Follow(Transform target, bool onFoot)`; ten `CarSpec` assets named by id (nexia1 nexia2 nexia3 spark cobalt tracker tico damas vaz2104 bus).

- Own wheel physics, no WheelCollider: sphere or ray cast per wheel, spring and damper from Hz and damping ratio, bump stops,
  anti-roll bars, tyre curve with combined slip, load sensitivity and relaxation length, surface grip from `Surfaces`,
  4 to 8 inner steps for wheel spin, engine inertia, clutch, automatic shifting with real ratios, open differential,
  engine braking, drag and rolling resistance, brake balance, ABS if the spec has it, handbrake that breaks the rear loose.
- Calm at rest: stands still on a 15 % slope, no creeping or shaking, no jump at spawn. Climbs a 15 cm kerb. Does not roll
  over on flat asphalt from steering alone. Slides are gradual and can be caught. Works at 50 Hz fixed step.
- Body leans and dives like a soft economy car (about 3 to 5 degrees roll at the limit).
- Touch steering must feel right with plain left/right buttons: speed-dependent rate and angle, quick return, light
  counter-steer help, and direct follow when `GameInput.SteerIsAnalog`. Brake pedal at standstill = reverse.
- Specs from real data (web search, note the source in the asset blurb or a comment). Real cars: Nexia 1 1.5 8V, Nexia 2 1.6,
  Nexia 3 1.5, Spark 1.25, Cobalt 1.5, Tracker 1.2T, Tico 0.8, Damas 0.8 (rear drive, mid engine, tall), VAZ-2104, town bus.
- Automated drive tests per car (EditMode, `Physics.simulationMode = Script`) that print `[BENCH]` lines: 0-100 km/h and top
  speed (real value within 12 % and 7 %), 100-0 braking (41 to 55 m, bus and Damas longer), steady cornering 0.70 to 0.90 g
  (Damas, bus less), rest speed under 5 mm/s, slope hold, kerb climb, slalom at 80 without spinning, lift-off in a bend.
- Effects: skid marks, tyre smoke, dust by surface, all pooled. Better contact shadow. Camera: chase near, chase far, bonnet,
  and on-foot orbit; keeps swipe orbit, pinch zoom, wall check; small speed and surface shake.
- `Simulated = false` hands the car to traffic code; switching back must not jump. The old HUD still reads the public
  `TouchButton` fields on CarController: keep those fields until the lead removes them.

## Task B: cars (`.work/cars`)
Owns: `Assets/Cars/` (models, textures, materials, shaders), `Prefabs/Cars/`, `Editor/Cars/`, `Scenes/Showroom.unity`, `Blender/cars/`.

Produces: prefabs `Prefabs/Cars/<id>.prefab` laid out as `CarRig` describes, with Rigidbody, `CarController`, box colliders on
layer Car, LODGroup; shader `UZ/CarPaint` with `_PaintColor`, `_LampsA` (head, high, tail, brake), `_LampsB` (reverse, left, right);
`CarAssembler.BuildAll` that rebuilds every prefab from the models.

- Sources: `car_nexia1_vsevolod_smoki`, `car_nexia3_creativelion` (T250 sedan = Nexia 3), `car_tico_jamshidbek`,
  `car_damas_jamshidbek`, `car_vaz2104_vsevolod_smoki`, `car_bus_own_guest` (repaint: white and green Tashkent bus), and
  `Blender/nexia2/source/000.fbx` for Nexia 2 (staged in uploads).
- **Nexia 2 first**, the owner says it looks unpolished: dented-looking doors, broken letters, missing plate, about 9 % too small
  (real 4.516 x 1.662 x 1.393, wheelbase 2.52). The source is a smoothed mesh, so un-subdividing gives clean quads. Clean panels,
  crisp door gaps, real lamps (reflector and lens), grille, plates, mirrors, believable steel wheels with hubcaps, dark interior.
- Clean, lightly used cars, not wrecks: repaint the dirty textures, keep a paint mask so any colour works, keep seams and trims.
- Spark, Cobalt and Tracker: no clean source exists. Make our own designs (Chaqqon: small tall 5-door hatch, Sardor: family sedan,
  Burgut: compact SUV) from the licensed meshes: new proportions, front, rear, lamps and wheels. Not copies of the GM cars, no badges.
- LOD0 up to 35k triangles, LOD1 12k, LOD2 4k, LOD3 900; one body material plus glass (opaque dark glass from LOD1 on).
  Plates in Uzbek format with several numbers. Usual colours in Uzbekistan: mostly white, then silver, black, grey, dark blue, wine red.
- Fill the `CarRig` fields. Check in the Showroom scene with ShotTool from the chase camera and close up, in white and in a dark colour.

## Task C: city (`.work/city`)
Owns: `Editor/City/`, `Scripts/World/`, `Assets/World/` (generated meshes, textures, materials, shaders, sky), `Data/City/`,
`Scenes/City.unity`, `Tests/EditMode/City/`.

Produces: `CityBuilder.BuildAll` (batch method) that creates the City scene; `Data/City/Roads.asset` (`RoadNetwork`); `Assets/World/radar.png`
(top view map, north up, plus its world rectangle in `Data/City/Radar.json`).

- Street graph planned by hand after the map plan in the spec, then generated: road surface with crown and gentle height changes,
  lane lines, arrows, stop lines, zebras, kerbs 15 cm, pavements, medians, corner radii, bus bays, yards, parking, canal with bridges,
  overpass. No holes, overlaps, z-fighting or steps in the road. Correct lanes, connectors, signals, walk graph, crosswalks, parking, POIs.
- Buildings, props and trees come from task D through `Assets/Kit/kit.json` and prefabs (list below). Until they arrive use boxes
  with the listed sizes. Fill blocks believably: buildings face the street, yards with trees, walls and gates in the mahalla.
- Phone rendering is part of the job: chunks, merged far city, LODs, instanced props and trees, occlusion, distances from `Quality.Now`.
  Report triangles and draw calls from at least 8 viewpoints against the budget.
- Light: warm late-afternoon sun, sky shader with soft clouds and the Chimgan mountains, haze, reflection probe, baked AO, and baked
  light if it pays off. Asphalt with wear, cracks and patches; texture variety without visible tiling.
- Colliders by layer and `Surface`. The world edge must stop cars naturally. Tests for the road network: every lane has a way on,
  no dead ends except marked ones, connectors meet their lanes within 5 cm, every signal group is used, spawn is on a road.

## Task D: city kit (`.work/kit`)
Owns: `Assets/Kit/` (models, textures, materials, shaders, prefabs, `kit.json`), `Editor/Kit/`, `Blender/kit/`.

Produces: `Assets/Kit/Prefabs/<name>.prefab` (LODGroup, colliders on the right layer) and `Assets/Kit/kit.json`:
`{ "items":[ { "name", "category", "size":[w,h,d], "tris":[lod0,lod1,lod2], "weight", "zones":["chilonzor","centre",...] } ] }`.
Deliver in waves so task C can start: first simple versions of everything with final names and sizes, then the good ones.

- Homes: `panel4 khrush5 panel5 panel7 panel9a panel9b tower16 stalin3 brick3u oldsoviet5` (from the downloaded models, sized to
  2.8 to 3 m per floor; several facade tints; Tashkent look: sun screens, mosaic end walls, balconies, air conditioners).
- Modern: `office_a office_b office_c mall hotel_uzbekistan nest_one city_tower_a city_tower_b school hospital`.
- Shops with Uzbek signs: `shop_a shop_b shop_c shop_d supermarket choyxona fuel_station kiosk market_stall`.
- Mahalla: `house_a house_b house_c house_d wall_3m wall_gate`.
- Landmarks: `chorsu_dome tv_tower minor_mosque oliy_majlis navoi_theatre ezgulik_arch circus station temur_statue metro_entrance fountain`.
- Street: `lamp_single lamp_double signal_vehicle signal_walk bus_stop bench bin billboard fence_3m guardrail_4m bollard utility_pole
  sign_crosswalk sign_speed60 sign_give_way sign_no_entry flower_bed container_bins`.
- Green: `chinar_a chinar_b poplar pine mulberry bush hedge_2m` with wind-free cutout leaves, LODs, last LOD crossed cards.
- Shared facade and prop atlases, one or two shaders (`UZ/SignalLamp` for `TrafficLightHead`: vertex colour r/g/b = lamp, `_Signal`).

## Task E: life (`.work/life`)
Owns: `Assets/People/` (models, textures, animations, prefabs), `Scripts/Life/`, `Editor/Life/`, `Tests/EditMode/Life/`, `Tests/PlayMode/Life/`,
`Scenes/LifeTest.unity`, `Blender/people/`.

Produces: `SignalController`, `TrafficManager`, `PedestrianManager`, `PlayerOnFoot`, `CarDoorway` (enter, leave, take a car), prefab
`Assets/People/Player.prefab`, prefab `Assets/People/LifeSystems.prefab` with everything ready to drop into a scene.

- People: MakeHuman base mesh, clothes, hair and skins (GitHub `makehumancommunity/makehuman`, CC0 assets) or better, posed with free
  motion capture (for example CMU) or hand-made curves. Player plus at least 8 different people: men and women, young and old, local look
  (do'ppi, ro'mol, atlas dress, shirt and trousers, sportswear, school uniform). LODs 3.5k / 1k / 250 triangles, one 1024 atlas each,
  same skeleton, clips: idle, walk, run, look around, phone, sit in car, get in, get out, fall, wave.
- Traffic: follows `RoadNetwork` lanes with a car-following model, stops at lights, stop lines and zebras, gives way, uses indicators,
  brake lights and lane changes, never overlaps, spawns out of sight around `Game.Focus`, count from `Quality.Now.trafficCars`.
  Uses `CarRig` and `ICar.Simulated = false` while calm; a hard hit or being taken switches the car to real physics. Horn when blocked.
- People walk the walk graph, wait for the light, cross, stand and chat at bus stops and shops, step back from a fast car, fall when hit
  (no blood), and get up. Update rates drop with distance; far people use cheap animation.
- Player on foot: joystick walk and run, jump, slopes and kerbs, camera through `ChaseCamera.Follow(transform, true)`, enter and leave any car
  within 3 m with a short door animation, driver of a taken car gets out and walks away.
- Until the real ones arrive: a small test town made in code (4 junctions, lights, zebras) and simple box cars behind `ICar`.
- Tests: 60 s simulations with 20 cars: no overlaps, nobody stuck over 25 s, red lights respected, lights never green for crossing groups.

## Lead
Audio (`Assets/Audio`, `Scripts/Audio`), HUD, radar, menus, logo, icon, quality settings, integration, phone build.

## Review focus
- Car spawned or left on a slope, half on a kerb, or touching a wall: no launch into the air.
- Phone goes to background and returns, or frame time spikes to 200 ms: physics and traffic stay sane.
- Player leaves the car at speed, beside a wall, in the canal or on the roof: always a valid place to stand.
- Player blocks a junction for minutes: traffic queues, does not explode or pile up on the spawn point.
- Low quality tier: no missing objects, only fewer and simpler ones.

## Second version: what the owner asked for
"The hero should find guns in the markets, a few types, and can use them. Police too, armed. No real Uzbek police (IIV) signs.
Cars are bought or found in the city like in GTA, each with a gear lever or an automatic. If the player robs a car, the police
notice and look for him." Shared contracts (Core, lead only): `Combat.cs` (`Shot`, `IHittable`, `Crime`, `Wanted`, `Health`, `Arrest`,
`Sight`, `Wallet`), `Arsenal.cs`, `WeaponSpec.cs`, `GameInput` (`Aim`, `Fire` held; `ReloadDown`, `NextWeaponDown`), `PoiType.GunShop,
CarDealer, Police, Hospital`. Rules for all of it: an action game for teenagers, no blood, no gore, people fall and later get up or are
carried off by a fade; children (Person.child) are never hurt: bullets pass, they run away. Shops, makes, signs and guns are invented.

## Task F: guns (`.work/guns`)
Owns: `Assets/Guns/` (models, textures, materials, prefabs, effects), `Scripts/Guns/`, `Editor/Guns/`, `Data/Weapons/`,
`Tests/EditMode/Guns/`, `Blender/guns/`, and `Scripts/ChaseCamera.cs` (task A is finished; keep everything it does now).

Produces, exact names, other tasks build on them:
- `Data/Weapons/{pistol,smg,shotgun,rifle}.asset` (`WeaponSpec`) with prefab, sounds and numbers; `WeaponBuilder.BuildAll` makes models,
  prefabs and assets again. Names: To‘pponcha, Kichik avtomat, Ov miltig‘i, Miltiq.
- `GunHold : MonoBehaviour` (`Scripts/Guns/GunHold.cs`), puts a gun into the hands of any `Person`, used by the player and by officers:
  `static GunHold On(Person p)`, `void Take(WeaponSpec w)` (null = hands empty), `bool Raised`, `Vector3 Target` (world point, only
  while Raised), `Transform Muzzle`, `bool Shoot(GameObject shooter, bool byPlayer, float extraSpread = 0f)` (one shot now with
  everything that belongs to it, false = not ready yet), `void PlayReload(float seconds)`, `bool Busy`.
- `Bullets.Fire(Vector3 from, Vector3 dir, WeaponSpec w, GameObject shooter, bool byPlayer)`: ray, damage, effects.
- `PlayerGuns : MonoBehaviour` on the player: reads `GameInput` and `Arsenal`, writes `Sight`, drives `GunHold` and the camera.

What it must do:
- Four guns of our own design, generic shapes, no copy of a real model, no maker names or numbers: pistol, small automatic with folding
  stock, wooden pump hunting shotgun, long hunting rifle with a box magazine. Up to 1500 triangles close, about 400 far, one material
  and one 1024 atlas for all, worn metal and wood that look right 0.5 m from the camera in first person.
  Grip at the origin, barrel +Z, child transforms `Muzzle`, `LeftHand`, `Eject`.
- Carrying: gun in the right hand, low while walking and running, long guns with both hands. Raised: the body turns to where the
  camera looks, arms and gun follow it up and down, the left hand stays on the gun, he walks forward, back and sideways slowly
  (no running), legs keep walking right. Changing guns, reloading (hand to the magazine, sound in step) and recoil are visible.
  Hands must hold the gun without gaps or going through it. Works for Bolta, Aziza and the other people.
- First person on foot: gun and arms in view like in a good shooter, the raised gun comes to the eye, own near plane problems solved.
- Camera: raised = over the right shoulder, about 1.6 m behind, field of view 48, crosshair in the middle of the screen, never
  through a wall. Swiping turns slower while raised. Kick up per shot that settles back. A soft aim help for thumbs: when the gun
  goes up, and while it stays up, the view is drawn a little to a target within 4 degrees and `range`.
- `GameInput.Fire` without `Aim` raises the gun first and shoots when it is up. It comes down 1.2 s after the last shot.
- Shots start at the camera ray, then go from the muzzle to that point, so a wall in front of the gun stops the bullet.
  `spread`, `spreadMoving`, `pellets`, `perSecond`, `automatic`, `range` (damage falls to 40 % at the end) as in `WeaponSpec`.
- Hits: `IHittable` on the collider or a parent gets `TakeHit`; `ICar` bodies get a push, sparks and a small dent mark that moves with
  the car, tyres and glass only an effect; the world gets a dust puff in the colour of the ground and a bullet mark (pool of 40);
  loose rigidbodies get a push. Tracer for every third bullet and every player shot, flash at the muzzle, empty shell with sound.
  All pooled, no garbage per shot, effects cheap enough for a phone (about 6 draw calls in a fight).
- `Crime.Report(CrimeKind.ShotsFired, place)` for player shots, at most twice a second. People who get frightened are not your task.
- Not in cars, water, menus, while getting in or out, or while he lies on the ground (`PlayerOnFoot.Now` must be Walking).
- Empty magazine: click and automatic reload if the pocket has rounds. The pump shotgun pumps after each shot.
- Sounds exist: `Assets/Audio/Sfx/gun_*.wav, hit_*.wav, bullet_by_*.wav`, played with `Sfx.Play(name without the _1 number, position)`.
- Tests for spread, damage over distance, ammunition, reload times, walls; a film or picture series of every gun raised, lowered, shooting,
  reloading, from behind, from the side and in first person, with both heroes. The screen (buttons, crosshair, ammunition) is the lead's.

## Task G: people react, police, stolen cars (`.work/life`, continues task E)
Owns what task E owns, plus `Scripts/Police/`, `Editor/Police/`, `Tests/EditMode/Police/`. Uses `GunHold` and `Bullets` of task F
(its copy: `.work/guns/Game/Assets/{Scripts/Guns,Guns,Data/Weapons}`), never changes them.

- **Hit and hurt.** `Person` bodies of the city implement `IHittable` (capsule or a simple hit test that also works for people without a
  walking capsule near the player). 100 damage = down: he falls (existing fall clips, both directions), lies some seconds, then
  fades out after the player looked away or 12 s. Less damage: he stumbles, then runs. `Person.child` is never hit and never falls.
  No blood. `Crime.Report(HurtPerson)` when the player did it, `HurtOfficer` for officers. A car of the player that knocks somebody down
  reports `HurtPerson` too (once per person, not for a light touch under 12 km/h).
- **Fear.** Shots (`Crime.Happened`, ShotsFired) within 45 m: people run away from the place for 10 to 20 s, some duck first, drivers
  close by drive off fast or leave the car and run. A raised gun pointed at a driver at the window: he gets out with hands up and runs.
- **Player health.** `PlayerOnFoot` implements `IHittable` and calls `Health.Hurt`; falls and car hits hurt too (a real fall from 3 m
  about 20, a car at 50 km/h about 45). `Health.WentDown`: he falls and stays down until the lead's `Downfall` calls `BeginOnFoot`.
  In a car: hits on the car body hurt the driver a little (10 % of the damage).
- **PATRUL.** Invented police: dark blue trousers, light blue shirt, plain cap, "PATRUL" in small letters on the back, a plain
  five-point star on the chest. Nothing from real Uzbek uniforms or signs. Two men and one woman from the existing people builder.
  Cars: white car model of the city with a blue stripe, "PATRUL" on the doors, a blue light bar (own small mesh, blinking without real
  lights, only a glow), siren `siren_wail` / `siren_yelp` as a loop with distance. Number and look by `Wanted.Stars`:
  0 stars: 2 to 4 patrol cars drive in normal traffic, a pair of officers stands at each `PoiType.Police`.
  1: officers come on foot or by car, order him to stop, arrest. No shooting unless he shoots first.
  2: two cars chase and block. 3: they shoot (pistol), up to 3 cars. 4: faster, small automatics. 5: up to 5 cars, road blocks.
- **Witness rule.** A crime gives stars only when an officer sees it (70 m, in front of him, line of sight), or people see it and
  call: 4 to 8 s later. `StoleCar`: 1 star, only when somebody sat in it or it was parked in sight of an officer. ShotsFired 1 star
  (2 when an officer is within 60 m), HurtPerson 2, HitPoliceCar 1 more, HurtOfficer 3 or 1 more. Never lower than now.
- **Search.** Officers know the last seen place and the car (`ICar`, colour) he sat in. `Wanted.See(true, 0)` while one of them sees him.
  Out of sight they drive there, look around, and `hidden` runs up: 20 s for 1 star, 12 s more for each further one. A change of car out of
  sight doubles the speed. At 1 the stars are gone. The radar shows patrol cars as blue dots: `PoliceForce.Units` (positions, read by the lead).
- **Arrest.** Officer within 2.2 m and the player slower than 1 m/s on foot, or in a car under 5 km/h: `Arrest.Set` runs to 1 in 2.5 s, else
  falls back. Not while he is shooting.
- **Driving of the police cars:** real physics near the player (`ICarDriver`), route over `RoadNetwork` lanes with a look ahead, they may
  use the other side and drive through red, brake for people, push the player's car gently from behind or the side, get free when stuck,
  never a pile of cars. At most 5 with physics. Far away they are normal traffic.
- **Phone cost:** at most 6 officers on foot with full brains, brains at 5 to 10 Hz, no garbage per frame.
- Tests: stars per crime, witness rule, search time, arrest, chase on a straight, round a block and through a junction without getting stuck,
  a film of: stealing a car in front of an officer, chase with 2 stars, shooting with 3 stars, hiding, arrest on foot.
