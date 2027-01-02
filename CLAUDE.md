# gta_uz: UZ Drive (notes for working on it)

Open world driving game in a simplified Tashkent, Android first. Design: `docs/superpowers/specs/2026-12-23-open-world-design.md`,
plan with the job of every part: `docs/superpowers/plans/2026-12-23-open-world.md`.

## Tools on this machine
- Unity 6.3 LTS `6000.3.28f1`: `C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe`
- Unity Hub is an MSIX app: `C:\Program Files\WindowsApps\UnityTechnologies.UnityHub_*\app\Unity Hub.exe`
- adb: `C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`
- Blender 5.2: `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe` (headless: `-b --factory-startup --python`)
- Test phone: Infinix X6855 (Helio G99, Mali-G57, Android 16, 2436x1080)
- Package id `com.birgroup.gtauz`, product name "UZ Drive"

## Layout
- `Game/Assets/Scenes/City.unity`: the game. Everything under its `GAME` object is made by code: menu **UZ Drive > 1. Rebuild game scene**
  (`Editor/Game/GameBuilder.cs`). Names, makes and prices of the cars are one table in that file.
- `Scripts/Core`: small shared contracts (`ICar`, `CarSpec`, `RoadNetwork`, `Game`, `GameInput`, `Quality`, `Combat`, `Arsenal`). Other folders only
  talk to each other through these. `Scripts/Game`: game flow, taxi, garage, shops. `Scripts/UI`: menus and HUD, all made in code.
- `Scripts/CarController.cs` + `Scripts/Vehicles`: own ray-cast wheel physics, gearboxes, driver help. Numbers of each car:
  `Editor/Vehicles/CarSpecLibrary.cs`. `CarBenchTests` compares every car with its real 0-100 and top speed.
- `Scripts/Life`: traffic, people, the hero on foot, doors. `Scripts/Guns`: guns and shooting. `Scripts/World`: draws the city.
- City: `Editor/City/CityPlan*.cs` holds the streets and places, `CityBuilder.BuildAll` makes meshes, road data and radar from it (2 to 3 minutes),
  then the game scene must be rebuilt. Building kit: `Assets/Kit`, made by `Blender/kit`.
- Cars: `Assets/Cars` + `Prefabs/Cars`, made by `Blender/cars` (one script per car). People: `Assets/People`.
- Jets: `Assets/Planes`, made by `Blender/planes` in this order: gear, levels, roof, lift, surfaces, holes, cockpit (each cuts the model once; port, truck and paint can run any time).
  A look from outside with the real paint shader: `Tools/shade/plane.py`.
- `Tools/`: `unity.ps1` (Unity without a window), `audio/` (all sounds are calculated), `ui/` (logo, buttons).

## Workflow (what the user expects)
- He keeps the Unity editor open and tries things live: after code changes **Ctrl+R then Play**. Only changes of cars, people, interface pictures,
  sounds or builder code need **UZ Drive > 1. Rebuild game scene**.
- Never run Unity on `Game/` while his editor has it open. Without a window: `Tools\unity.ps1 -Project <path> -Method GameBuilder.BuildApk`
  (`-Alone` waits for enough memory). Output `Game/Builds/UZDrive.apk`, then `adb install -r`, then `adb logcat -s Unity` for `[PERF]` lines.
- Test without hands: `PlayCaptureMenu.Run -NoQuit -Extra "-capture,<job>.json"` plays the scene with scripted input, saves pictures and sound.
- Measure frame rate on the phone, not in the editor. Budgets are in the design document. `SmoothKeeper` lowers quality by itself.
- Unity mesh compression stays Off for cars (glossy paint looks dented).
- Names, makes, shops and police are invented. No real brand logos, no real Uzbek police (IIV) signs. Models by others need a line in
  `Game/Assets/UI/credits.txt` (the "Mualliflar" page).
- Interface texts are Uzbek (Latin) with ‘ in o‘ and g‘.
- Git: LFS for models, textures, sounds and big meshes. Commit messages end with the Co-Authored-By line. Nothing is pushed without asking him.
