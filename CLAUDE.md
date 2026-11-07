# gta_uz: Unity driving game (environment notes)

Small open-world driving game set in Uzbekistan, Android first. Current focus: the car itself
(look, physics, graphics, controls). The world is a flat test area for now.

## Tools on this machine
- Unity 6.3 LTS `6000.3.28f1`: `C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Unity.exe`
- Unity Hub is an MSIX app: `C:\Program Files\WindowsApps\UnityTechnologies.UnityHub_*\app\Unity Hub.exe`
- adb: `C:\Program Files\Unity\Hub\Editor\6000.3.28f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe`
- Blender 5.2: `C:\Program Files\Blender Foundation\Blender 5.2\blender.exe` (run headless with `-b --factory-startup --python`)
- Test phone: Infinix X6855 (Helio G99, Mali-G57, Android 16, 2436x1080), connected over USB
- Package id `com.birgroup.gtauz`, product name "UZ Drive"

## Layout
- `Game/`: Unity project (URP, template "Universal 3D"). Scene `Assets/Scenes/DriveTest.unity`.
- `Game/Assets/Editor/PrototypeBuilder.cs`: menu **Prototype > 1. Setup All** rebuilds scene, materials,
  URP/Player settings; **Prototype > 2. Build Android APK** writes `Game/Builds/UZDrive.apk`.
- `Game/Assets/Scripts/`: CarController (WheelCollider FWD car, handbrake), ChaseCamera (Forza-style +
  swipe orbit), CameraOrbitPad, TouchButton, DriveHud + HudStyle + HudArt (HUD drawn in code), CarContactShadow.
- `Blender/scripts/optimize_nexia.py`: turns the Sketchfab "nexia 2" (uzb_rx7, CC BY 4.0, credit required)
  into the game car (~89k tris, smooth normals transferred, arch liners). Flags: `USE_CUSTOM_HUBCAP`, `ADD_PLATES`.
  Output `Blender/nexia2/export/Nexia2.fbx` -> copy to `Game/Assets/Models/Nexia2.fbx`.
- `Blender/scripts/make_plate.py`, `make_hubcap.py`: texture generators (currently unused in the car).

## Workflow (what the user expects)
- The user keeps the Unity editor open and previews live: after code/model changes they press
  **Ctrl+R then Play**. The car in the scene is linked to the FBX, so model updates need no Setup All.
  Only builder changes need **Prototype > 1. Setup All**.
- Never build while the editor holds `Game/`. To build an APK without closing Unity: robocopy `Game/` to
  `C:\Users\sher\Projects\gta_uz_build\Game` (exclude Temp, Logs, Builds, .utmp), then batch-build there with
  `-executeMethod PrototypeBuilder.BuildApk`, then `adb install -r` and read `adb logcat -s Unity` for `[PERF]` lines.
- Unity.exe is a GUI app: run it with `Start-Process -Wait -PassThru` and always pass `-logFile`.
- Editor log for errors: `%LOCALAPPDATA%\Unity\Editor\Editor.log`.
- Keep it fast on typical phones: Mobile URP asset (MSAA 2x, render scale 0.8, 1 shadow cascade, 25 m shadows).
  Measure FPS on the phone, not in the editor (the editor uses the PC quality level).
- Unity mesh compression must stay Off for the car (it makes glossy paint look dented).
- Git: LFS for models/textures/.blend. Commit messages end with the Co-Authored-By line.
- Inspiration for feel/style: Extreme Car Driving Simulator (controls, physics, clean bright look). Don't copy assets.
