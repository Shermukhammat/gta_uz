# gta_uz

A small open-world driving game set in Uzbekistan, for Android phones.

## Tools

- **Unity 6.3 LTS** (6000.3.28f1), URP (Universal 3D template), Android build support
- **Blender** for cars and city models
- **VS Code** with the Unity extension for C#

## Folders

- `Game/` is the Unity project
- `Blender/` holds the `.blend` source files (cars, buildings)

Export models from Blender as FBX into `Game/Assets/Models/`.

## Rebuilding

- Car: `blender -b --factory-startup --python Blender/scripts/optimize_nexia.py -- Blender/nexia2/source/000.fbx Blender/nexia2/export/Nexia2.fbx Blender/nexia2/preview`, then copy the FBX to `Game/Assets/Models/`.
- Scene and settings: Unity menu **Prototype > 1. Setup All**.
- APK: Unity menu **Prototype > 2. Build Android APK** (writes `Game/Builds/UZDrive.apk`).

## Credits

- "nexia 2" 3D model by [uzb_rx7](https://sketchfab.com/uzbek_supra) on [Sketchfab](https://sketchfab.com/3d-models/nexia-2-7356a1413a384f7f8290ddfbdee11a7f), licensed [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). Optimized for mobile (reduced polygons, merged parts and materials).

## Git

Big binary files (`.blend`, `.fbx`, textures, audio) go through Git LFS, set in `.gitattributes`.
After cloning, run `git lfs install` once.
