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
