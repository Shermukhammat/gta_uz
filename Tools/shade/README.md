# Look at the car shaders without Unity

Draws the game's own car shaders (`Game/Assets/Cars/Shaders`) in Chromium without a window, with the meshes of a car
or meshes taken out of a finished app. Good for finding broken pixels, checking a new model or a shader change in seconds.

- `mesh.py <Assets folder> <out folder> <car id>...`: turns the car files into plain data (needs the `bpy` Python module).
- `bench.js <jobs.json> <folder of mesh.py> <out folder>`: one picture per job. Job fields: `name`, `car`, `eye`, `at`, `fov`, `size`,
  `sun`, `values` (shader values), `level` (0 near ... 3 far), `near`/`far` (clip planes), `report` (counts pixels that are no
  number or very bright), `quiet` (no picture, only the report).
- `HALF=1` calculates in 16 bit like the phone, `SHADERS=<folder>` takes other shaders, `glsl.py` translates HLSL to GLSL.

A pixel that is "no number" comes out black, and the glow (bloom) of the game makes a giant white ball of it. That happened with
a single point without a direction in the far model of the airliners (version 0.3.1).

# The whole city without Unity, at any hour

- `city.py <Assets folder> <pack folder>`: takes ground, houses, trees, lamps and pictures out of the city's files (6 seconds; landmarks and things
  that stand in the scene as objects are not in it).
- `../sim/sim.sh lamps <pack folder>` and then `lamps.py <pack folder>`: the light of all street lamps, with the game's own `LampMap` code.
- `sheet.py <out.jpg> <columns> <hours> <views> pack=<pack folder>`: several hours and places on one sheet, 1 second a picture. It asks
  `../sim/sim.sh look <hours>` for the numbers of `DayLook` and draws with `city.js`: sun map, sky, street, glow, tone mapping like the game.

After the kit or the city was built again in Unity, `Blender/kit/windows.py <Assets folder>` has to number the windows again, otherwise they stay dark at night.

## What the driver sees

`drive.py` puts a car on a street of the whole city, looks at it with the game's own camera (ChaseCamera runs in `Tools/sim`, `sim.sh measure view`)
and lays the real screen with its buttons over it. About twelve seconds for two pictures:

    python3 drive.py <out folder> pack=<pack of city.py> meshes=<folder of mesh.py> [at=x,z] [hour=15] [size=1218x540] [hud=drive/gps|no] [set=distance:6,height:2.3] nexia2:Near:50 damas:Far:50

One word per picture: car, view (Near, Far, Inside, Bonnet), km/h. `set=` tries other camera numbers without touching the game.
